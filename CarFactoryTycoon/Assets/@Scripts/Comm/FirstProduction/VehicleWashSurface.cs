using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

internal readonly struct WashSprayCone
{
    internal const float NozzleRadius = .018f;
    internal const float Slope = 1.5f;
    internal const int CellTraceBudget = 96;
    internal const int ObstacleMask = ~((1 << 2) | (1 << 10));
    internal readonly Ray Ray;
    internal readonly float Radius, Range;
    readonly float rangeSquared;

    internal WashSprayCone(Ray ray, float radius, float range)
    {
        Ray = ray;
        Radius = radius;
        Range = range;
        rangeSquared = range * range;
    }

    internal float RadiusAt(float depth) => Mathf.Min(Radius, NozzleRadius + depth * Slope);

    internal bool ContainsOffset(Vector3 offset, out float distanceSquared, out float edge)
    {
        distanceSquared = offset.sqrMagnitude;
        edge = 0f;
        if (distanceSquared < .000001f || distanceSquared > rangeSquared) return false;
        float depth = Vector3.Dot(offset, Ray.direction);
        if (depth <= 0f) return false;
        float radius = RadiusAt(depth);
        float lateralSquared = Mathf.Max(0f, distanceSquared - depth * depth);
        if (lateralSquared > radius * radius) return false;
        edge = lateralSquared / (radius * radius);
        return true;
    }

    internal bool IntersectsSphere(Vector3 offset, float sphereRadius)
    {
        float reach = Range + sphereRadius;
        float distanceSquared = offset.sqrMagnitude;
        if (distanceSquared > reach * reach) return false;
        float depth = Vector3.Dot(offset, Ray.direction);
        if (depth < -sphereRadius) return false;
        float radius = sphereRadius + RadiusAt(depth + sphereRadius);
        return distanceSquared - depth * depth <= radius * radius;
    }

    internal float ParticleReach(Vector3 direction)
    {
        float depth = Vector3.Dot(Ray.direction, direction);
        float lateralSquared = 1f - depth * depth;
        return lateralSquared > .000001f ? Mathf.Min(Range, Radius / Mathf.Sqrt(lateralSquared)) : Range;
    }

    internal static int TraceSlot(int slot, int candidateCount, int traces, int phase)
        => (slot * candidateCount / traces + phase) % candidateCount;

    internal static Vector3 AimBarrel(Vector3 offset, Vector3 up, Vector3 fallbackUp, float tipHeight, out Vector3 barrelUp)
    {
        float distance = offset.magnitude;
        Vector3 sight = offset / distance;
        Vector3 tiltPlane = Vector3.ProjectOnPlane(up, sight);
        if (tiltPlane.sqrMagnitude < .0001f)
            tiltPlane = Vector3.ProjectOnPlane(fallbackUp, sight);
        tiltPlane.Normalize();
        float sine = Mathf.Clamp(tipHeight / distance, -.95f, .95f);
        float cosine = Mathf.Sqrt(1f - sine * sine);
        barrelUp = tiltPlane * cosine + sight * sine;
        return sight * cosine - tiltPlane * sine;
    }
}

internal struct WashSprayParticle
{
    internal Ray ray;
    internal float distance;
    internal Vector3 hitNormal;
    internal Transform hitOwner;
}

/// <summary>Five outward mesh projections; the underside and hidden cavity walls are not washing targets.
/// Owns only runtime materials, query colliders and one mask. Call Initialize after the car's initial
/// parts have been activated. Reuses those resources across pooled lifetimes.</summary>
public sealed class VehicleWashSurface : MonoBehaviour
{
    [Tooltip("Optional authored exterior. Unassigned vehicles use all visible body renderers.")]
    public Renderer[] exterior;
    const int Resolution = 48;
    const int Faces = 5;
    const float CleanPerSecond = 12f;
    sealed class Surface
    {
        public Renderer renderer;
        public MeshCollider query;
        public Mesh baked;
        public Material[] original, owned;
        public Bounds queryBounds;
        public Matrix4x4 worldToMesh, meshToWorld, normalToWorld;
        public bool queryActive;
    }
    struct Cell
    {
        public Vector3 point, normal, approach;
        public bool jump;
        public int pixel;
        public float clean;
    }
    struct ExteriorApproach { public Vector3 eye, feet, worldEye; public bool jump; }

    readonly struct IntakeSource
    {
        readonly Mesh mesh;
        readonly Bounds meshBounds, queryBounds;
        readonly Matrix4x4 meshToWorld, worldToMesh;
        readonly MeshColliderCookingOptions cookingOptions;
        readonly int vertexCount, subMeshCount;

        public IntakeSource(Surface surface, Mesh mesh)
        {
            this.mesh = mesh;
            meshBounds = mesh.bounds;
            queryBounds = surface.queryBounds;
            meshToWorld = surface.meshToWorld;
            worldToMesh = surface.worldToMesh;
            cookingOptions = surface.query.cookingOptions;
            vertexCount = mesh.vertexCount;
            subMeshCount = mesh.subMeshCount;
        }

        public bool Matches(IntakeSource other) =>
            mesh == other.mesh && cookingOptions == other.cookingOptions &&
            vertexCount == other.vertexCount && subMeshCount == other.subMeshCount &&
            Same(meshBounds, other.meshBounds) && Same(queryBounds, other.queryBounds) &&
            Same(meshToWorld, other.meshToWorld) && Same(worldToMesh, other.worldToMesh);
    }

    sealed class IntakeMesh
    {
        const int MaxBufferBytes = 2 * 1024 * 1024;
        readonly IndexFormat indexFormat;
        readonly SubMeshDescriptor[] subMeshes;
        readonly VertexAttributeDescriptor[] attributes;
        readonly int[] attributeOffsets, vertexStrides;
        readonly byte[][] vertexBuffers;
        readonly byte[] indexBuffer;

        public IntakeMesh(Mesh mesh, Mesh.MeshData data)
        {
            indexFormat = mesh.indexFormat;
            subMeshes = new SubMeshDescriptor[mesh.subMeshCount];
            for (int i = 0; i < subMeshes.Length; i++) subMeshes[i] = mesh.GetSubMesh(i);

            attributes = mesh.GetVertexAttributes();
            attributeOffsets = new int[attributes.Length];
            for (int i = 0; i < attributes.Length; i++)
                attributeOffsets[i] = mesh.GetVertexAttributeOffset(attributes[i].attribute);

            vertexStrides = new int[mesh.vertexBufferCount];
            for (int stream = 0; stream < vertexStrides.Length; stream++)
                vertexStrides[stream] = mesh.GetVertexBufferStride(stream);

            if (!mesh.isReadable) return;
            // Copy on a miss only. The read-only MeshData is disposed before this build returns.
            vertexBuffers = new byte[data.vertexBufferCount][];
            for (int stream = 0; stream < vertexBuffers.Length; stream++)
                vertexBuffers[stream] = data.GetVertexData<byte>(stream).ToArray();
            indexBuffer = data.GetIndexData<byte>().ToArray();
        }

        public static bool Fits(Mesh.MeshDataArray data)
        {
            long bytes = 0;
            for (int i = 0; i < data.Length; i++)
            {
                var mesh = data[i];
                bytes += mesh.GetIndexData<byte>().Length;
                for (int stream = 0; stream < mesh.vertexBufferCount; stream++)
                    bytes += mesh.GetVertexData<byte>(stream).Length;
                if (bytes > MaxBufferBytes) return false;
            }
            return true;
        }

        public bool Matches(Mesh mesh, Mesh.MeshData data)
        {
            if (mesh.indexFormat != indexFormat || mesh.subMeshCount != subMeshes.Length ||
                mesh.vertexAttributeCount != attributes.Length || mesh.vertexBufferCount != vertexStrides.Length ||
                mesh.isReadable != (vertexBuffers != null)) return false;

            for (int i = 0; i < subMeshes.Length; i++)
            {
                var previous = subMeshes[i];
                var current = mesh.GetSubMesh(i);
                if (previous.topology != current.topology || previous.indexStart != current.indexStart ||
                    previous.indexCount != current.indexCount || previous.baseVertex != current.baseVertex ||
                    previous.firstVertex != current.firstVertex || previous.vertexCount != current.vertexCount ||
                    !Same(previous.bounds, current.bounds)) return false;
            }
            for (int i = 0; i < attributes.Length; i++)
            {
                var attribute = attributes[i];
                if (!attribute.Equals(mesh.GetVertexAttribute(i)) ||
                    attributeOffsets[i] != mesh.GetVertexAttributeOffset(attribute.attribute)) return false;
            }
            for (int stream = 0; stream < vertexStrides.Length; stream++)
                if (vertexStrides[stream] != mesh.GetVertexBufferStride(stream)) return false;

            if (vertexBuffers == null) return true;
            if (data.vertexBufferCount != vertexBuffers.Length ||
                !data.GetIndexData<byte>().AsReadOnlySpan().SequenceEqual(indexBuffer)) return false;
            for (int stream = 0; stream < vertexBuffers.Length; stream++)
                if (!data.GetVertexData<byte>(stream).AsReadOnlySpan().SequenceEqual(vertexBuffers[stream])) return false;
            return true;
        }
    }

    sealed class IntakeGeometry
    {
        readonly IntakeSource[] sources;
        readonly IntakeMesh[] meshes;
        readonly ExteriorApproach[] approaches;
        readonly Bounds bounds;
        readonly Matrix4x4 bodyToWorld, worldToBody;
        readonly Vector3 position, scale;
        readonly Quaternion rotation;
        readonly int sceneHandle;
        readonly bool hitBackfaces;
        readonly Cell[] cells;
        readonly Color[] planes;
        readonly Vector3[] aimPoints, aimNormals;

        public IntakeGeometry(IntakeSource[] sources, List<Mesh> meshes, Mesh.MeshDataArray meshData, VehicleWashSurface wash)
        {
            this.sources = sources;
            this.meshes = new IntakeMesh[meshes.Count];
            int readableIndex = 0;
            for (int i = 0; i < meshes.Count; i++)
            {
                var mesh = meshes[i];
                this.meshes[i] = new IntakeMesh(mesh, mesh.isReadable ? meshData[readableIndex++] : default);
            }
            approaches = wash.approaches.ToArray();
            bounds = wash.bounds;
            var body = wash.transform;
            bodyToWorld = body.localToWorldMatrix;
            worldToBody = body.worldToLocalMatrix;
            body.GetPositionAndRotation(out position, out rotation);
            scale = body.lossyScale;
            sceneHandle = wash.queryRoot.gameObject.scene.handle;
            hitBackfaces = Physics.queriesHitBackfaces;
            cells = wash.cells.ToArray();
            planes = (Color[])wash.planePixels?.Clone();
            aimPoints = wash.aimPoints.ToArray();
            aimNormals = wash.aimNormals.ToArray();
        }

        public bool TryCopyTo(IntakeSource[] incoming, List<Mesh> incomingMeshes, Mesh.MeshDataArray meshData, VehicleWashSurface wash)
        {
            if (sources.Length != incoming.Length || meshes.Length != incomingMeshes.Count ||
                approaches.Length != wash.approaches.Count ||
                hitBackfaces != Physics.queriesHitBackfaces || sceneHandle != wash.queryRoot.gameObject.scene.handle ||
                (planes == null) != (wash.planePixels == null) || !Same(bounds, wash.bounds)) return false;

            var body = wash.transform;
            body.GetPositionAndRotation(out var currentPosition, out var currentRotation);
            if (!Same(position, currentPosition) || !Same(scale, body.lossyScale) ||
                !Same(rotation.x, currentRotation.x) || !Same(rotation.y, currentRotation.y) ||
                !Same(rotation.z, currentRotation.z) || !Same(rotation.w, currentRotation.w) ||
                !Same(bodyToWorld, body.localToWorldMatrix) || !Same(worldToBody, body.worldToLocalMatrix)) return false;

            for (int i = 0; i < sources.Length; i++)
                if (!sources[i].Matches(incoming[i])) return false;
            for (int i = 0; i < approaches.Length; i++)
            {
                var previous = approaches[i];
                var current = wash.approaches[i];
                if (previous.jump != current.jump || !Same(previous.feet, current.feet) ||
                    !Same(previous.eye, current.eye) || !Same(previous.worldEye, current.worldEye)) return false;
            }

            int readableIndex = 0;
            for (int i = 0; i < incomingMeshes.Count; i++)
            {
                var mesh = incomingMeshes[i];
                if (!meshes[i].Matches(mesh, mesh.isReadable ? meshData[readableIndex++] : default)) return false;
            }

            using var reuse = ReuseIntakeMarker.Auto();
            wash.cells.AddRange(cells);
            if (planes != null) Array.Copy(planes, wash.planePixels, planes.Length);
            wash.aimPoints.AddRange(aimPoints);
            wash.aimNormals.AddRange(aimNormals);
            return true;
        }
    }

    static IntakeGeometry lastIntakeGeometry;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearIntakeGeometry() => lastIntakeGeometry = null;

    static bool Same(float a, float b) =>
        BitConverter.SingleToInt32Bits(a) == BitConverter.SingleToInt32Bits(b);

    static bool Same(Vector3 a, Vector3 b) => Same(a.x, b.x) && Same(a.y, b.y) && Same(a.z, b.z);

    static bool Same(Bounds a, Bounds b) => Same(a.center, b.center) && Same(a.extents, b.extents);

    static bool Same(Matrix4x4 a, Matrix4x4 b)
    {
        for (int i = 0; i < 16; i++)
            if (!Same(a[i], b[i])) return false;
        return true;
    }
    struct SprayCandidate
    {
        public int index;
        public Vector3 offset;
        public float distanceSquared, edge;
    }
    readonly List<ExteriorApproach> approaches = new List<ExteriorApproach>();
    readonly List<Surface> surfaces = new List<Surface>();
    readonly List<Material> washMaterials = new List<Material>();
    Matrix4x4 boundWorldToLocal;
    bool hasBoundWorldToLocal;
    readonly List<Cell> cells = new List<Cell>();
    readonly List<SprayCandidate> sprayCandidates = new List<SprayCandidate>();
    readonly RaycastHit[] sprayObstacles = new RaycastHit[16];
    readonly List<Vector3> aimPoints = new List<Vector3>();
    readonly List<Vector3> aimNormals = new List<Vector3>();
    Texture2D mask, surfacePlanes;
    Color[] planePixels;
    Color32[] pixels;
    Transform queryRoot;
    CarController car;
    Bounds bounds;
    int lifeVersion = -1;
    double cleanTotal;
    int cleanCells;
    int sprayPhase;
    bool initialized;
    static readonly int MaskId = Shader.PropertyToID("_WashMask");
    static readonly int PlaneId = Shader.PropertyToID("_WashSurfacePlane");
    static readonly int PlaneEnabledId = Shader.PropertyToID("_WashSurfacePlaneEnabled");
    static readonly int MatrixId = Shader.PropertyToID("_WashWorldToLocal");
    static readonly ProfilerMarker InitializeMarker = new ProfilerMarker("Factory.VehicleWash.Initialize");
    static readonly ProfilerMarker CellMarker = new ProfilerMarker("Factory.VehicleWash.BuildCells");
    static readonly ProfilerMarker ReuseIntakeMarker = new ProfilerMarker("Factory.VehicleWash.ReuseIntakeGeometry");
    static readonly ProfilerMarker TraceCellMarker = new ProfilerMarker("Factory.VehicleWash.TraceCells");
    static readonly int MinId = Shader.PropertyToID("_WashMin");
    static readonly int SizeId = Shader.PropertyToID("_WashSize");
    public float Coverage => IsClean ? 1f : cells.Count == 0 ? 0f : Mathf.Clamp01((float)(cleanTotal / cells.Count));
    public bool IsClean => cells.Count > 0 && cleanCells == cells.Count;
    public int SampleCount => cells.Count;
    public IReadOnlyList<Vector3> AimPoints { get { UpdateAimPoints(); return aimPoints; } }
    public IReadOnlyList<Vector3> AimNormals { get { UpdateAimPoints(); return aimNormals; } }

    public void Initialize(CarController owner)
    {
        if (owner == null) return;
        if (initialized) { if (car == owner && lifeVersion != owner.LifeVersion) ResetWash(); return; }
        using var profile = InitializeMarker.Auto();
        car = owner;
        var shader = Shader.Find("CarFactory/VehicleWash");
        if (shader == null) { Debug.LogError("VehicleWash shader is missing.", this); return; }
        queryRoot = new GameObject("WashMeshQueries_" + GetInstanceID()) { hideFlags = HideFlags.HideAndDontSave }.transform;
        // Native query shapes stay at world identity. Each ray is transformed to the source mesh space.
        bool hasBounds = false;
        var materialCache = new Dictionary<Material, Material>();
        foreach (var renderer in exterior != null && exterior.Length > 0 ? exterior : owner.GetComponentsInChildren<Renderer>(false))
        {
            if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.GetComponentInParent<CarDolly>() != null) continue;
            Mesh mesh = null, baked = null;
            if (renderer.TryGetComponent<MeshFilter>(out var filter)) mesh = filter.sharedMesh;
            else if (renderer is SkinnedMeshRenderer skin) { baked = new Mesh(); skin.BakeMesh(baked); mesh = baked; }
            if (mesh == null) continue;
            var node = new GameObject("MeshQuery") { hideFlags = HideFlags.HideAndDontSave, layer = 2 };
            node.transform.SetParent(queryRoot, false);
            var query = node.AddComponent<MeshCollider>();
            query.enabled = false;
            query.sharedMesh = mesh;
            var original = renderer.sharedMaterials;
            var owned = new Material[original.Length];
            var assigned = (Material[])original.Clone();
            for (int i = 0; i < owned.Length; i++)
            {
                var source = original[i];
                // Opaque dirt shading must not turn glass into solid bodywork.
                // Keep its exact material binding and all query/cleaning geometry.
                if (source == null || IsTransparent(source)) continue;
                if (!materialCache.TryGetValue(source, out var material))
                {
                    material = new Material(source) { shader = shader, hideFlags = HideFlags.DontSave };
                    // Standard and URP property naming are both supported.
                    if (!source.HasProperty("_BaseMap") && source.HasProperty("_MainTex"))
                    {
                        material.SetTexture("_BaseMap", source.GetTexture("_MainTex"));
                        material.SetTextureScale("_BaseMap", source.GetTextureScale("_MainTex"));
                        material.SetTextureOffset("_BaseMap", source.GetTextureOffset("_MainTex"));
                    }
                    if (!source.HasProperty("_BaseColor") && source.HasProperty("_Color"))
                        material.SetColor("_BaseColor", source.GetColor("_Color"));
                    materialCache.Add(source, material);
                    washMaterials.Add(material);
                }
                assigned[i] = owned[i] = material;
            }
            renderer.sharedMaterials = assigned;
            surfaces.Add(new Surface { renderer = renderer, query = query, baked = baked, original = original, owned = owned });
            var b = mesh.bounds;
            for (int corner = 0; corner < 8; corner++)
            {
                var p = b.center + Vector3.Scale(b.extents, new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                p = transform.InverseTransformPoint(renderer.transform.TransformPoint(p));
                if (!hasBounds) { bounds = new Bounds(p, Vector3.zero); hasBounds = true; } else bounds.Encapsulate(p);
            }
        }
        pixels = new Color32[Resolution * Resolution * Faces];
        mask = new Texture2D(Resolution * Faces, Resolution, TextureFormat.RGBA32, false, true)
        { name = "VehicleWashMask", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
        // Float storage preserves signed plane offsets and normals; an all-zero normal
        // marks a pixel with no exterior cell. Unsupported devices keep legacy shading.
        if (SystemInfo.SupportsTextureFormat(TextureFormat.RGBAFloat))
        {
            planePixels = new Color[Resolution * Resolution * Faces];
            surfacePlanes = new Texture2D(Resolution * Faces, Resolution, TextureFormat.RGBAFloat, false, true)
            { name = "VehicleWashSurfacePlanes", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point, hideFlags = HideFlags.DontSave };
        }
        else Debug.LogWarning("Vehicle wash surface-plane texture unsupported; using legacy mask shading.", this);
        initialized = true;
        PrepareExteriorApproaches();
        BuildCells();
        if (surfacePlanes != null) { surfacePlanes.SetPixels(planePixels); surfacePlanes.Apply(false, true); planePixels = null; }
        BindMaterialInputs();
        ResetWash();
    }

    static bool IsTransparent(Material material)
    {
        return (material.HasProperty("_Surface") && material.GetFloat("_Surface") > .5f)
            || (material.HasProperty("_Mode") && material.GetFloat("_Mode") >= 2f)
            || material.renderQueue >= (int)UnityEngine.Rendering.RenderQueue.Transparent
            || material.GetTag("RenderType", false, "") == "Transparent";
    }

    static int Face(Vector3 normal)
    {
        var a = new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z));
        if (a.y >= a.x && a.y >= a.z) return normal.y > 0 ? 4 : -1;
        if (a.x >= a.z) return normal.x > 0 ? 0 : 1;
        return normal.z > 0 ? 2 : 3;
    }
    static Vector3 FaceNormal(int face) => face == 0 ? Vector3.right : face == 1 ? Vector3.left : face == 2 ? Vector3.forward : face == 3 ? Vector3.back : Vector3.up;
    Vector3 Project(int face, float u, float v)
    {
        var min = bounds.min; var size = bounds.size;
        if (face < 2) return new Vector3(face == 0 ? bounds.max.x : min.x, min.y + v * size.y, min.z + u * size.z);
        if (face < 4) return new Vector3(min.x + u * size.x, min.y + v * size.y, face == 2 ? bounds.max.z : min.z);
        return new Vector3(min.x + u * size.x, bounds.max.y, min.z + v * size.z);
    }
    bool TryCaptureIntakeSources(out IntakeSource[] sources, out List<Mesh> meshes, out List<Mesh> readableMeshes)
    {
        sources = null;
        meshes = null;
        readableMeshes = null;
        if (!Application.isPlaying || car.transform != transform ||
            (exterior != null && exterior.Length > 0) || surfaces.Count == 0 || surfaces.Count > 64) return false;

#if !UNITY_EDITOR
        // The player has no asset persistence API. Use the production prefab's
        // serialized mesh references to identify authored, shared sources.
        var progression = ProductionProgression.Current;
        var profile = progression ? progression.authoringProfile : null;
        var prefab = profile?.FindVehicle(profile.defaultVehicleId)?.prefab;
        if (!prefab || prefab.scene.IsValid()) return false;
        var prefabFilters = prefab.GetComponentsInChildren<MeshFilter>(true);
#endif
        var captured = new IntakeSource[surfaces.Count];
        meshes = new List<Mesh>(surfaces.Count);
        for (int i = 0; i < surfaces.Count; i++)
        {
            var surface = surfaces[i];
            if (!surface.queryActive || surface.baked || surface.query.convex ||
                !(surface.renderer is MeshRenderer renderer) || renderer.isPartOfStaticBatch ||
                !renderer.TryGetComponent<MeshFilter>(out var filter)) return false;

            var mesh = filter.sharedMesh;
            if (!mesh || mesh != surface.query.sharedMesh || mesh.lodCount > 1 || mesh.subMeshCount > 64) return false;
#if UNITY_EDITOR
            if (!UnityEditor.EditorUtility.IsPersistent(mesh)) return false;
#else
            bool authored = false;
            foreach (var prefabFilter in prefabFilters)
            {
                if (prefabFilter.sharedMesh != mesh) continue;
                authored = true;
                break;
            }
            if (!authored) return false;
#endif
            captured[i] = new IntakeSource(surface, mesh);
            if (!meshes.Contains(mesh))
            {
                meshes.Add(mesh);
                if (mesh.isReadable)
                {
                    readableMeshes ??= new List<Mesh>();
                    readableMeshes.Add(mesh);
                }
            }
        }
        sources = captured;
        return true;
    }

    void BuildCells()
    {
        using var profile = CellMarker.Auto();
        SetQueries(true);
        Mesh.MeshDataArray meshData = default;
        try
        {
            bool eligible = TryCaptureIntakeSources(out var sources, out var meshes, out var readableMeshes);
            if (eligible && readableMeshes != null) meshData = Mesh.AcquireReadOnlyMeshData(readableMeshes);
            if (!eligible || lastIntakeGeometry?.TryCopyTo(sources, meshes, meshData, this) != true)
            {
                using var trace = TraceCellMarker.Auto();
                TraceCells();
                lastIntakeGeometry = eligible && IntakeMesh.Fits(meshData)
                    ? new IntakeGeometry(sources, meshes, meshData, this) : null;
            }
        }
        finally
        {
            SetQueries(false);
            if (meshData.Length != 0) meshData.Dispose();
        }
#if UNITY_EDITOR
        if (debugEligibleSprayCells.Capacity < WashSprayCone.CellTraceBudget)
            debugEligibleSprayCells.Capacity = WashSprayCone.CellTraceBudget;
#endif
        sprayCandidates.Capacity = cells.Count;
    }

    void TraceCells()
    {
        var body = transform;
        var worldCenter = body.TransformPoint(bounds.center);
        var rayDistance = bounds.size.magnitude * body.lossyScale.magnitude + 1f;
        var normalToLocal = body.localToWorldMatrix.transpose;
        for (int face = 0; face < Faces; face++)
        {
            var normal = body.TransformDirection(FaceNormal(face)).normalized;
            for (int y = 0; y < Resolution; y++)
            for (int x = 0; x < Resolution; x++)
            {
                var start = body.TransformPoint(Project(face, (x + .5f) / Resolution, (y + .5f) / Resolution)) + normal * .15f;
                if (!Contact(new Ray(start, -normal), rayDistance, out var point, out var hitNormal)) continue;
                var localNormal = body.InverseTransformDirection(hitNormal).normalized;
                if (Face(localNormal) != face) continue;
                // Reject inward-facing geometry and require an unobstructed exterior jet.
                if (Vector3.Dot(hitNormal, point - worldCenter) <= .005f) continue;
                var localPoint = body.InverseTransformPoint(point);
                if (!FindExteriorApproach(localPoint, localNormal, out var approach, out var jump)) continue;
                int pixel = y * Resolution * Faces + face * Resolution + x;
                cells.Add(new Cell { point = localPoint, normal = localNormal, approach = approach, jump = jump, pixel = pixel });
                if (planePixels != null)
                {
                    // Transform covectors correctly even when the car root is nonuniformly scaled.
                    var localPlaneNormal = normalToLocal.MultiplyVector(hitNormal).normalized;
                    planePixels[pixel] = new Color(localPlaneNormal.x, localPlaneNormal.y, localPlaneNormal.z, Vector3.Dot(localPlaneNormal, localPoint));
                }
                aimPoints.Add(point); aimNormals.Add(hitNormal);
            }
        }
    }
    void PrepareExteriorApproaches(CharacterController walker = null)
    {
        approaches.Clear();
        Physics.SyncTransforms();
        int rings = walker ? 3 : 1;
        for (int ring = 0; ring < rings; ring++)
        {
            float clearance = 1.4f + (ring == 1 ? -.3f : ring == 2 ? .35f : 0f);
            for (int i = 0; i < 64; i++)
            {
                float angle = i * Mathf.PI / 32f;
                var probe = transform.TransformPoint(new Vector3(
                    bounds.center.x + Mathf.Cos(angle) * (bounds.extents.x + clearance), bounds.max.y + 5f,
                    bounds.center.z + Mathf.Sin(angle) * (bounds.extents.z + clearance)));
                // The factory floor and conveyor deck have different heights. Sample actual support.
                if (!Physics.Raycast(probe, Vector3.down, out var floor, 15f, ~((1 << 2) | (1 << 10)), QueryTriggerInteraction.Ignore)
                    || floor.normal.y < .7f || floor.transform.IsChildOf(transform)) continue;
                var feet = floor.point + Vector3.up * .03f; // CharacterController skin clearance.
                if (walker && !HasStandingRoom(walker, feet)) continue;
                for (int height = 0; height < 2; height++)
                {
                    var eye = transform.InverseTransformPoint(feet + Vector3.up * (height == 0 ? 1.62f : 2.58f));
                    approaches.Add(new ExteriorApproach { feet = transform.InverseTransformPoint(feet),
                        eye = eye, worldEye = transform.TransformPoint(eye), jump = height != 0 });
                }
            }
        }
    }

    static bool HasStandingRoom(CharacterController walker, Vector3 feet)
    {
        const int solid = (1 << 0) | (1 << 11);
        float radius = walker.radius;
        if (!UnityEngine.AI.NavMesh.SamplePosition(feet, out var nav, .45f, UnityEngine.AI.NavMesh.AllAreas)
            || Vector3.ProjectOnPlane(nav.position - feet, Vector3.up).sqrMagnitude > radius * radius)
            return false;
        return !Physics.CheckCapsule(feet + Vector3.up * (radius + .07f),
            feet + Vector3.up * (walker.height - radius), radius, solid, QueryTriggerInteraction.Ignore);
    }

    bool ClearSprayFrom(Vector3 origin, Vector3 point)
    {
        Vector3 direction = point - origin;
        float distance = direction.magnitude;
        return distance > .04f && (!Physics.Raycast(origin, direction / distance, out var blocker, distance - .04f,
            ~((1 << 2) | (1 << 10)), QueryTriggerInteraction.Ignore) || blocker.transform.IsChildOf(transform));
    }

    bool VisibleJet(Vector3 origin, Vector3 point, Vector3 normal)
    {
        var delta = point - origin; float distance = delta.magnitude;
        return distance <= 4.4f && distance > .01f && Vector3.Dot(normal, -delta / distance) > .08f &&
            Contact(new Ray(origin, delta / distance), distance + .025f, out var visible, out _) &&
            (visible - point).sqrMagnitude <= .04f * .04f;
    }
    bool FindExteriorApproach(Vector3 point, Vector3 normal, out Vector3 approach, out bool jump, bool checkObstacles = false)
    {
        approach = default; jump = false;
        var worldPoint = transform.TransformPoint(point);
        var worldNormal = transform.TransformDirection(normal).normalized;
        int closest = -1;
        float nearestScore = float.MaxValue;
        for (int i = 0; i < approaches.Count; i++)
        {
            var candidate = approaches[i];
            var delta = worldPoint - candidate.worldEye;
            float distance = delta.magnitude;
            float score = distance + (candidate.jump ? .25f : 0f);
            if (score >= nearestScore || distance > 4.4f || distance <= .01f ||
                Vector3.Dot(worldNormal, -delta / distance) <= .08f) continue;
            closest = i;
            nearestScore = score;
        }
        // The lowest-scoring candidate wins immediately when all its rays pass.
        // If it is obstructed, the ordinary scan still picks the best passing candidate.
        if (closest >= 0)
        {
            var candidate = approaches[closest];
            if (CanUseApproach(candidate.worldEye, worldPoint, worldNormal, checkObstacles))
            {
                approach = candidate.feet;
                jump = candidate.jump;
                return true;
            }
        }
        float best = float.MaxValue;
        for (int i = 0; i < approaches.Count; i++)
        {
            if (i == closest) continue;
            var candidate = approaches[i];
            var origin = candidate.worldEye;
            float score = Vector3.Distance(origin, worldPoint) + (candidate.jump ? .25f : 0f);
            if (score >= best || !CanUseApproach(origin, worldPoint, worldNormal, checkObstacles)) continue;
            best = score; approach = candidate.feet; jump = candidate.jump;
        }
        return best < float.MaxValue;
    }

    bool CanUseApproach(Vector3 origin, Vector3 point, Vector3 normal, bool checkObstacles)
    {
        if (!VisibleJet(origin, point, normal)) return false;
        if (checkObstacles) return ClearSprayFrom(origin, point);
        // A tiny pinhole view of internal sheet metal must not become a washing target.
        return VisibleJet(origin + Vector3.right * .12f, point, normal)
            && VisibleJet(origin - Vector3.right * .12f, point, normal)
            && VisibleJet(origin + Vector3.forward * .12f, point, normal)
            && VisibleJet(origin - Vector3.forward * .12f, point, normal)
            && VisibleJet(origin + Vector3.up * .25f, point, normal)
            && VisibleJet(origin - Vector3.up * .25f, point, normal);
    }
    void SetQueries(bool enabled)
    {
        for (int i = 0; i < surfaces.Count; i++)
        {
            var surface = surfaces[i];
            var renderer = surface.renderer;
            surface.queryActive = enabled && renderer && renderer.enabled && renderer.gameObject.activeInHierarchy;
            surface.query.enabled = surface.queryActive;
            if (!surface.queryActive) continue;
            // The next ray batch runs synchronously. Refresh for the car's current pose on every batch.
            var source = renderer.transform;
            surface.queryBounds = renderer.bounds;
            surface.worldToMesh = source.worldToLocalMatrix;
            surface.meshToWorld = source.localToWorldMatrix;
            surface.normalToWorld = surface.meshToWorld.inverse.transpose;
        }
    }
    bool Contact(Ray ray, float distance, out Vector3 point, out Vector3 normal)
    {
        point = normal = default;
        float closest = distance;
        bool found = false;
        for (int i = 0; i < surfaces.Count; i++)
        {
            var s = surfaces[i];
            if (!s.queryActive || !s.queryBounds.IntersectRay(ray, out var entry) || entry > closest) continue;
            var a = s.worldToMesh.MultiplyPoint3x4(ray.origin);
            var delta = s.worldToMesh.MultiplyPoint3x4(ray.GetPoint(closest)) - a;
            float length = delta.magnitude;
            if (length < .00001f || !s.query.Raycast(new Ray(a, delta / length), out var hit, length)) continue;
            var worldPoint = s.meshToWorld.MultiplyPoint3x4(hit.point);
            float d = Vector3.Dot(worldPoint - ray.origin, ray.direction);
            if (d < 0 || d > closest) continue;
            closest = d; point = worldPoint;
            normal = s.normalToWorld.MultiplyVector(hit.normal).normalized;
            found = true;
        }
        return found;
    }

    bool TryGetSprayBlocker(Ray ray, float distance, out RaycastHit closest)
        => TryGetSprayBlocker(ray, distance, car.transform, sprayObstacles, out closest);

    internal static bool TryGetSprayBlocker(Ray ray, float distance, Transform owner, RaycastHit[] scratch, out RaycastHit closest)
    {
        if (distance <= 0f || !Physics.Raycast(ray, out closest, distance, WashSprayCone.ObstacleMask, QueryTriggerInteraction.Ignore))
        {
            closest = default;
            return false;
        }
        if (!owner || !closest.transform.IsChildOf(owner)) return true;

        // Coarse colliders on this car can precede the visible mesh. Find the
        // first separate obstacle without mistaking those colliders for the paint.
        int count = Physics.RaycastNonAlloc(ray, scratch, distance, WashSprayCone.ObstacleMask, QueryTriggerInteraction.Ignore);
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            var hit = scratch[i];
            if (hit.distance >= distance || hit.transform.IsChildOf(owner)) continue;
            closest = hit;
            distance = hit.distance;
            found = true;
        }
        return found;
    }

    int GatherSprayCandidates(WashSprayCone cone, Matrix4x4 localToWorld)
    {
        sprayCandidates.Clear();
        var rotation = transform.rotation;
        int priority = 0;
        float priorityAlignment = -1f;
        for (int i = 0; i < cells.Count; i++)
        {
            var cell = cells[i];
            if (cell.clean >= 1f) continue;
            Vector3 offset = localToWorld.MultiplyPoint3x4(cell.point) - cone.Ray.origin;
            if (!cone.ContainsOffset(offset, out float distanceSquared, out float edge)) continue;
            float facing = Vector3.Dot(rotation * cell.normal, -offset);
            if (facing <= 0f || facing * facing <= .08f * .08f * distanceSquared) continue;
            float depth = Vector3.Dot(cone.Ray.direction, offset);
            float alignment = depth * depth / distanceSquared;
            if (alignment > priorityAlignment)
            {
                priorityAlignment = alignment;
                priority = sprayCandidates.Count;
            }
            sprayCandidates.Add(new SprayCandidate { index = i, offset = offset, distanceSquared = distanceSquared, edge = edge });
        }
        return priority;
    }

    bool CleanCandidate(WashSprayCone cone, SprayCandidate candidate, float exposure)
    {
        float distance = Mathf.Sqrt(candidate.distanceSquared);
        var ray = new Ray(cone.Ray.origin, candidate.offset / distance);
        if (!ClearCellJet(ray, distance, ray.origin + candidate.offset)) return false;

        var cell = cells[candidate.index];
#if UNITY_EDITOR
        debugEligibleSprayCells.Add(cell.point);
#endif
        float pressure = Mathf.Lerp(1f, .7f, Mathf.SmoothStep(0f, 1f, candidate.edge));
        float next = Mathf.Min(1f, cell.clean + Mathf.Min(.65f, exposure) * pressure);
        cleanTotal += next - cell.clean;
        if (next >= 1f) cleanCells++;
        cell.clean = next;
        cells[candidate.index] = cell;
        byte value = (byte)Mathf.RoundToInt(next * 255f);
        pixels[cell.pixel] = new Color32(value, value, value, 255);
        return true;
    }

    bool ClearCellJet(Ray ray, float distance, Vector3 point)
        => Contact(ray, distance + .025f, out var visiblePoint, out _)
            && (visiblePoint - point).sqrMagnitude <= .045f * .045f
            && !TryGetSprayBlocker(ray, distance - .025f, out _);
#if UNITY_EDITOR
    readonly List<Vector3> debugEligibleSprayCells = new List<Vector3>();
    Ray debugSprayRay;
    Vector3 debugSprayHit;
    float debugSprayRange;
    bool debugSprayHasTrace;
    bool debugSprayContact, debugSprayBlocked;
    // Selected-gun preview uses the same contact/obstruction tests, but does not
    // clean cells or overwrite the last actual shot's cached debug result.
    internal bool DebugPreviewContact(Ray ray, float range, out Vector3 hit, out bool blocked)
    {
        hit=default;blocked=false;
        if(!initialized || !car || range<=0f || ray.direction.sqrMagnitude<.00001f)return false;
        ray.direction=ray.direction.normalized;
        var previous=new bool[surfaces.Count];
        for(int i=0;i<surfaces.Count;i++)previous[i]=surfaces[i].query.enabled;
        try
        {
            SetQueries(true);
            if(!Contact(ray,range,out hit,out _))return false;
            blocked=TryGetSprayBlocker(ray,Vector3.Distance(ray.origin,hit)-.025f,out _);
            return true;
        }
        finally
        {
            for (int i = 0; i < surfaces.Count; i++)
            {
                var surface = surfaces[i];
                if (!surface.query) continue;
                surface.queryActive = previous[i];
                surface.query.enabled = previous[i];
            }
        }
    }
    internal void EditorDrawLastSprayGizmos() { OnDrawGizmosSelected(); }
    // Cache-only drawing: no queries, collider toggles, mask writes, allocations or cleaning.
    void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying || !debugSprayHasTrace) return;
        Gizmos.color = debugSprayBlocked ? Color.red : Color.cyan;
        Gizmos.DrawLine(debugSprayRay.origin, debugSprayRay.GetPoint(debugSprayRange));
        if (debugSprayContact)
        {
            Gizmos.color = new Color(1f, .7f, 0f, .7f);
            Gizmos.DrawWireSphere(debugSprayHit, .04f);
        }
        Gizmos.color = Color.green; // Actual eligible, still-dirty cells from the most recent Spray call.
        foreach (var localPoint in debugEligibleSprayCells) Gizmos.DrawSphere(transform.TransformPoint(localPoint), .018f);
    }
#endif

    public bool Spray(Ray ray, float seconds, float radius = .85f, float maxDistance = 4f)
    {
        int traces = WashSprayCone.CellTraceBudget;
        return Spray(new WashSprayCone(ray, radius, maxDistance), seconds, ref traces, null, 0);
    }

    internal bool Spray(WashSprayCone cone, float seconds, ref int remainingTraces, WashSprayParticle[] particles, int particleCount)
    {
        if (!initialized) Initialize(GetComponent<CarController>());
        if (!initialized || !car || seconds <= 0f || cone.Radius <= 0f || cone.Range <= 0f
            || cone.Ray.direction.sqrMagnitude < .00001f) return false;
        if (lifeVersion != car.LifeVersion) ResetWash();
#if UNITY_EDITOR
        debugEligibleSprayCells.Clear(); debugSprayRay = cone.Ray;
        debugSprayRange = cone.Range; debugSprayHasTrace = true;
        debugSprayContact = false; debugSprayBlocked = false;
#endif
        var localToWorld = transform.localToWorldMatrix;
        var extents = bounds.extents;
        var x = localToWorld.MultiplyVector(Vector3.right * extents.x);
        var y = localToWorld.MultiplyVector(Vector3.up * extents.y);
        var z = localToWorld.MultiplyVector(Vector3.forward * extents.z);
        float sphereRadius = Mathf.Sqrt(Mathf.Max(
            Mathf.Max((z + x + y).sqrMagnitude, (z + x - y).sqrMagnitude),
            Mathf.Max((z - x + y).sqrMagnitude, (z - x - y).sqrMagnitude)));
        var center = localToWorld.MultiplyPoint3x4(bounds.center);
        if (!cone.IntersectsSphere(center - cone.Ray.origin, sphereRadius)) return false;

        bool changed = false;
        bool touched = false;
        int priority = remainingTraces > 0 && !IsClean ? GatherSprayCandidates(cone, localToWorld) : 0;
        SetQueries(true);
        try
        {
            var ray = cone.Ray;
            if (remainingTraces > 0 && Contact(ray, cone.Range, out var hit, out _))
            {
                touched = !TryGetSprayBlocker(ray, Vector3.Distance(ray.origin, hit) - .025f, out _);
#if UNITY_EDITOR
                debugSprayContact = true; debugSprayHit = hit; debugSprayBlocked = !touched;
#endif
            }

            int count = sprayCandidates.Count;
            int traces = IsClean ? 0 : Mathf.Min(remainingTraces, count);
            if (traces > 0)
            {
                remainingTraces -= traces;
                // Prioritize a directly aimed isolated patch, then distribute the
                // remaining traces across the footprint. Advance the gaps each frame.
                changed = CleanCandidate(cone, sprayCandidates[priority], seconds * CleanPerSecond);
                int otherTraces = traces - 1;
                float exposure = seconds * CleanPerSecond * Mathf.Clamp((float)(count - 1) / Mathf.Max(1, otherTraces), 1f, 3f);
                for (int i = 0; i < otherTraces; i++)
                {
                    int index = WashSprayCone.TraceSlot(i, count - 1, otherTraces, sprayPhase);
                    if (index >= priority) index++;
                    changed |= CleanCandidate(cone, sprayCandidates[index], exposure);
                }
                if (count > 1) sprayPhase = (sprayPhase + 1) % (count - 1);
            }

            if (particleCount > 0)
            {
                var worldExtents = new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
                    Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
                var worldBounds = new Bounds(center, worldExtents * 2f);
                var owner = car.transform;
                for (int i = 0; i < particleCount; i++)
                {
                    var particle = particles[i];
                    if (!worldBounds.IntersectRay(particle.ray, out var entry) || entry > particle.distance
                        || !Contact(particle.ray, particle.distance, out var impact, out var normal)) continue;
                    particle.distance = Vector3.Distance(particle.ray.origin, impact);
                    particle.hitNormal = normal;
                    particle.hitOwner = owner;
                    particles[i] = particle;
                }
            }
        }
        finally { SetQueries(false); }
        if (changed) UploadMask();
        return touched || changed;
    }
    internal void RefreshAutoApproaches(CharacterController walker)
    {
        // The dirt map is generated from the body at intake. Sample physical footing again
        // after the conveyor stops at the wash bay without recreating the mask or dirt cells.
        PrepareExteriorApproaches(walker);
        SetQueries(true);
        try
        {
            for (int i = 0; i < cells.Count; i++)
            {
                var cell = cells[i];
                if (cell.clean >= 1f ||
                    !FindExteriorApproach(cell.point, cell.normal, out var stand, out var jump, true)) continue;
                cell.approach = stand;
                cell.jump = jump;
                cells[i] = cell;
            }
        }
        finally { SetQueries(false); }
    }

    internal float SampleWashAmount(int index) => cells[index].clean;

    static bool IsSameWashStand(Vector3 offset)
        => Mathf.Abs(offset.y) <= .24f && offset.x * offset.x + offset.z * offset.z <= .62f * .62f;

    internal int NearbyDirtySample(Vector3 feet, Vector3 eye, Vector3 aim, int previous, out Vector3 point)
    {
        point = default;
        int next = -1;
        float closest = 1.4f * 1.4f;
        var localToWorld = transform.localToWorldMatrix;
        var rotation = transform.rotation;
        Vector3 direction = (aim - eye).normalized;
        for (int i = 0; i < cells.Count; i++)
        {
            var candidate = cells[i];
            if (i == previous || candidate.clean >= 1f || candidate.jump ||
                !IsSameWashStand(localToWorld.MultiplyPoint3x4(candidate.approach) - feet)) continue;
            Vector3 target = localToWorld.MultiplyPoint3x4(candidate.point);
            float step = (target - aim).sqrMagnitude;
            if (step >= closest) continue;
            Vector3 offset = target - eye;
            float distanceSquared = offset.sqrMagnitude;
            float forward = Vector3.Dot(direction, offset);
            if (forward <= 0f || forward * forward < .45f * distanceSquared ||
                Vector3.Dot(rotation * candidate.normal, -offset) <= .12f * Mathf.Sqrt(distanceSquared)) continue;
            closest = step;
            next = i;
            point = target;
        }
        return next;
    }

    internal int NextDirtySample(int start, out Vector3 point, out Vector3 stand, out bool jump)
    {
        for (int i = 0; i < cells.Count; i++)
        {
            int index = (start + i) % cells.Count;
            var sample = cells[index];
            if (sample.clean >= 1f) continue;
            point = transform.TransformPoint(sample.point);
            stand = transform.TransformPoint(sample.approach);
            jump = sample.jump;
            return index;
        }
        point = stand = default;
        jump = false;
        return -1;
    }

    internal bool AlternateWashApproach(int sampleIndex, int attempt, out Vector3 stand, out bool jump)
    {
        var cell = cells[sampleIndex];
        Vector3 point = transform.TransformPoint(cell.point);
        Vector3 normal = transform.TransformDirection(cell.normal);
        Vector3 primary = transform.TransformPoint(cell.approach);
        stand = default; jump = false;
        if (approaches.Count == 0) return false;
        // An exterior patch can be accessed from several angles. Alternate the search direction
        // around the car so a temporarily obstructed foot position is never the only choice.
        int start = (sampleIndex + attempt * 17) % approaches.Count;
        SetQueries(true);
        try
        {
            for (int i=0;i<approaches.Count;i++)
            {
                var candidate = approaches[(start + i) % approaches.Count];
                Vector3 feet = transform.TransformPoint(candidate.feet);
                if (Vector3.ProjectOnPlane(feet-primary,Vector3.up).sqrMagnitude < .32f) continue;
                var eye = transform.TransformPoint(candidate.eye);
                if (!VisibleJet(eye, point, normal) || !ClearSprayFrom(eye, point)) continue;
                stand = feet; jump = candidate.jump; return true;
            }
            return false;
        }
        finally { SetQueries(false); }
    }

    static bool IsSameWashRetry(Vector3 offset, bool jump, bool priorJump)
        => jump == priorJump && offset.sqrMagnitude <= .22f * .22f;

    internal bool FinishingWashApproach(int sampleIndex, Vector3 currentFeet, List<(Vector3 feet, bool jump)> tried,
        List<Vector3> failedRoutes,
        out Vector3 stand, out bool jump)
    {
        var cell = cells[sampleIndex];
        var localToWorld = transform.localToWorldMatrix;
        Vector3 point = localToWorld.MultiplyPoint3x4(cell.point);
        Vector3 normal = transform.TransformDirection(cell.normal);
        stand = default;
        jump = false;
        float best = float.PositiveInfinity;
        bool Tried(Vector3 feet, bool airborne)
        {
            foreach (var previous in tried)
                if (IsSameWashRetry(feet - previous.feet, airborne, previous.jump)) return true;
            return false;
        }
        SetQueries(true);
        try
        {
            // A steady shot from the walker's actual position needs no path at all.
            for (int height = 0; height < 2; height++)
            {
                bool airborne = height != 0;
                if (Tried(currentFeet, airborne)) continue;
                Vector3 eye = currentFeet + Vector3.up * (airborne ? 2.58f : 1.62f);
                if (!ReachWashPatch(FirstProductionLoop.EstimateWashNozzle(eye, point, 1f), point, normal)
                    && !ReachWashPatch(FirstProductionLoop.EstimateWashNozzle(eye, point, .65f), point, normal)) continue;
                stand = currentFeet;
                jump = airborne;
                return true;
            }
            foreach (var candidate in approaches)
            {
                Vector3 feet = localToWorld.MultiplyPoint3x4(candidate.feet);
                float score = (feet - currentFeet).sqrMagnitude + (candidate.jump ? .5f : 0f);
                if (score >= best || Tried(feet, candidate.jump)) continue;
                bool failedRoute = false;
                foreach (var failed in failedRoutes)
                {
                    if ((feet - failed).sqrMagnitude > .28f * .28f) continue;
                    failedRoute = true;
                    break;
                }
                if (failedRoute) continue;

                Vector3 eye = localToWorld.MultiplyPoint3x4(candidate.eye);
                if (!ReachWashPatch(FirstProductionLoop.EstimateWashNozzle(eye, point, 1f), point, normal))
                {
                    // A shorter arm reach is common on steep pitches. If the pose
                    // estimate is inconclusive, keep the already walkable eye-visible option.
                    if (ReachWashPatch(FirstProductionLoop.EstimateWashNozzle(eye, point, .65f), point, normal)) score += 1f;
                    else if (ReachWashPatch(eye, point, normal)) score += 100f;
                    else continue;
                }
                if (score >= best) continue;
                best = score;
                stand = feet;
                jump = candidate.jump;
            }
        }
        finally { SetQueries(false); }
        return best < float.PositiveInfinity;
    }

    bool ReachWashPatch(Vector3 origin, Vector3 point, Vector3 normal)
    {
        Vector3 delta = point - origin;
        float distance = delta.magnitude;
        if (distance <= .04f || distance > 4.4f) return false;
        Vector3 direction = delta / distance;
        return Vector3.Dot(normal, -direction) > .08f && ClearCellJet(new Ray(origin, direction), distance, point);
    }

    static bool IsWashTexelNeighbor(int pixel, int other, out bool edge)
    {
        const int width = Resolution * Faces;
        int column = pixel % width, otherColumn = other % width;
        int dx = Mathf.Abs(column - otherColumn), dy = Mathf.Abs(pixel / width - other / width);
        edge = dx + dy == 1;
        return column / Resolution == otherColumn / Resolution && dx <= 1 && dy <= 1 && dx + dy > 0;
    }

    static bool IsContinuousWashFace(Vector3 offset, Vector3 normal, Vector3 neighborNormal)
        => Vector3.Dot(normal, neighborNormal) >= .90f
            && Mathf.Abs(Vector3.Dot(offset, normal)) <= .05f
            && Mathf.Abs(Vector3.Dot(offset, neighborNormal)) <= .05f;

    // Only the automatic operator calls this after its normal retries are exhausted.
    internal bool TryFinishIsolatedWashTexel(int sampleIndex)
    {
        const int maxResidualTexels = 3;
        int remaining = cells.Count - cleanCells;
        if (remaining <= 0 || remaining > maxResidualTexels || sampleIndex < 0 || sampleIndex >= cells.Count
            || cells[sampleIndex].clean >= 1f) return false;

        var residualIndices = new int[remaining];
        int residualCount = 0;
        var localToWorld = transform.localToWorldMatrix;
        var rotation = transform.rotation;
#if UNITY_EDITOR
        var washedNeighbors = new string[remaining];
#endif
        // Validate every dirty texel against the original spray results before
        // updating any cell. A recovered texel cannot support another one.
        for (int i = 0; i < cells.Count; i++)
        {
            var cell = cells[i];
            if (cell.clean >= 1f) continue;
            if (residualCount == remaining) return false;
            Vector3 normal = rotation * cell.normal;
            int neighbors = 0;
            bool sharesEdge = false;
            // For multiple residuals, the texel or an edge-sharing residual
            // on its panel must already have gained cleaning from the spray.
            bool hasLocalSprayContact = remaining == 1 || cell.clean > 0f;
#if UNITY_EDITOR
            string neighborPixels = "";
#endif
            foreach (var neighbor in cells)
            {
                if (!IsWashTexelNeighbor(cell.pixel, neighbor.pixel, out bool edge)) continue;
                Vector3 offset = localToWorld.MultiplyVector(neighbor.point - cell.point);
                if (!IsContinuousWashFace(offset, normal, rotation * neighbor.normal)) continue;
                if (neighbor.clean < 1f)
                {
                    hasLocalSprayContact |= edge && neighbor.clean > 0f;
                    continue;
                }
                neighbors++;
                sharesEdge |= edge;
#if UNITY_EDITOR
                if (neighborPixels.Length != 0) neighborPixels += ",";
                neighborPixels += neighbor.pixel;
#endif
            }
            if (neighbors < 2 || !sharesEdge || !hasLocalSprayContact) return false;
#if UNITY_EDITOR
            washedNeighbors[residualCount] = neighborPixels;
#endif
            residualIndices[residualCount++] = i;
        }
        if (residualCount != remaining) return false;

        foreach (int index in residualIndices)
        {
            var cell = cells[index];
            cleanTotal += 1f - cell.clean;
            cell.clean = 1f;
            cells[index] = cell;
            pixels[cell.pixel] = new Color32(255, 255, 255, 255);
        }
        cleanCells += residualCount;
        UploadMask();
#if UNITY_EDITOR
        for (int i = 0; i < residualCount; i++)
        {
            int index = residualIndices[i];
            Debug.Log($"WASH_ISOLATED_TEXEL sample={index + 1}/{cells.Count} pixel={cells[index].pixel} neighbors=[{washedNeighbors[i]}]", this);
        }
#endif
        return true;
    }

    public void CompleteForAdmin()
    {
        if (!initialized || IsClean) return;
        for (int i = 0; i < cells.Count; i++)
        {
            var cell = cells[i];
            cell.clean = 1f;
            cells[i] = cell;
            pixels[cell.pixel] = new Color32(255, 255, 255, 255);
        }
        cleanCells = cells.Count;
        cleanTotal = cleanCells;
        UploadMask();
    }

    public void ResetWash()
    {
#if UNITY_EDITOR
        debugSprayHasTrace = false; debugEligibleSprayCells.Clear();
#endif
        if (!initialized) return;
        sprayPhase = 0;
        lifeVersion = car != null ? car.LifeVersion : -1;
        cleanTotal = 0; cleanCells = 0;
        // Empty atlas cells represent air/openings, not unreachable dirt.
        for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
        for (int i = 0; i < cells.Count; i++)
        {
            var cell = cells[i]; cell.clean = 0; cells[i] = cell;
            pixels[cell.pixel] = new Color32(0, 0, 0, 255);
        }
        UploadMask(); UpdateMaterials();
    }
    void UploadMask() { mask.SetPixels32(pixels); mask.Apply(false, false); }
    void UpdateAimPoints()
    {
        for (int i = 0; i < cells.Count; i++)
        {
            aimPoints[i] = transform.TransformPoint(cells[i].point);
            aimNormals[i] = transform.TransformDirection(cells[i].normal).normalized;
        }
    }
    void BindMaterialInputs()
    {
        hasBoundWorldToLocal = false;
        foreach (var material in washMaterials)
        {
            if (material == null) continue;
            material.SetTexture(MaskId, mask);
            material.SetTexture(PlaneId, surfacePlanes); material.SetFloat(PlaneEnabledId, surfacePlanes != null ? 1f : 0f);
            material.SetVector(MinId, bounds.min); material.SetVector(SizeId, bounds.size);
        }
    }

    void UpdateMaterials()
    {
        var matrix = transform.worldToLocalMatrix;
        if (hasBoundWorldToLocal && matrix.Equals(boundWorldToLocal)) return;
        boundWorldToLocal = matrix;
        hasBoundWorldToLocal = true;
        foreach (var material in washMaterials)
            if (material != null) material.SetMatrix(MatrixId, matrix);
    }
    void LateUpdate()
    {
        if (!initialized) return;
        if (car != null && lifeVersion != car.LifeVersion) ResetWash();
        UpdateMaterials();
    }
    void OnEnable() { if (initialized) ResetWash(); }
#if UNITY_EDITOR
    void OnDisable() { debugSprayHasTrace = false; debugEligibleSprayCells.Clear(); }
#endif
    void OnDestroy()
    {
        foreach (var s in surfaces)
        {
            if (s.renderer != null) s.renderer.sharedMaterials = s.original;
            if (s.baked != null) Destroy(s.baked);
        }
        foreach (var material in washMaterials) if (material != null) Destroy(material);
        washMaterials.Clear();
        if (mask != null) Destroy(mask);
        if (surfacePlanes != null) Destroy(surfacePlanes);
        if (queryRoot != null) Destroy(queryRoot.gameObject);
    }
}

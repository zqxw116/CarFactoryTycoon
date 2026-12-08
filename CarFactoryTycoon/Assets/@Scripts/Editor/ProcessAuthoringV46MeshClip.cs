#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Extracts a metre-aligned work area from the production meshes, retaining material slots and UVs.</summary>
internal static class ProcessAuthoringV46MeshClip
{
    struct Vertex : System.IEquatable<Vertex>
    {
        internal Vector3 Position, Normal;
        internal Vector2 Uv;

        internal static Vertex Lerp(Vertex a, Vertex b, float t) => new Vertex {
            Position = Vector3.LerpUnclamped(a.Position, b.Position, t),
            Normal = Vector3.LerpUnclamped(a.Normal, b.Normal, t),
            Uv = Vector2.LerpUnclamped(a.Uv, b.Uv, t)
        };
        public bool Equals(Vertex other) => Position.Equals(other.Position) && Normal.Equals(other.Normal) && Uv.Equals(other.Uv);
        public override bool Equals(object other) => other is Vertex vertex && Equals(vertex);
        public override int GetHashCode() => (Position.GetHashCode()*397 ^ Normal.GetHashCode())*397 ^ Uv.GetHashCode();
    }

    internal static Mesh Create(IEnumerable<MeshRenderer> sources, Pose frame, Bounds box, out Material[] materials)
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uv = new List<Vector2>();
        var existing = new Dictionary<Vertex,int>();
        var materialOrder = new List<Material>();
        var indices = new List<List<int>>();
        var worldToLocal = Matrix4x4.TRS(frame.position,frame.rotation,Vector3.one).inverse;
        var polygon = new List<Vertex>(10);
        var clipped = new List<Vertex>(10);
        foreach (var renderer in sources)
        {
            if (!renderer || !renderer.enabled || !renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh)
                continue;
            var source = filter.sharedMesh;
            var localToRoom = worldToLocal * filter.transform.localToWorldMatrix;
            if (!box.Intersects(TransformBounds(source.bounds,localToRoom))) continue;
            var positions = source.vertices;
            var sourceNormals = source.normals;
            var sourceUv = source.uv;
            var sourceMaterials = renderer.sharedMaterials;
            var normalTransform = localToRoom.inverse.transpose;
            var data = new Vertex[positions.Length];
            for (int i = 0; i < positions.Length; i++)
                data[i] = new Vertex {
                    Position = localToRoom.MultiplyPoint3x4(positions[i]),
                    Normal = i < sourceNormals.Length ? normalTransform.MultiplyVector(sourceNormals[i]).normalized : Vector3.up,
                    Uv = i < sourceUv.Length ? sourceUv[i] : Vector2.zero
                };

            bool mirror = localToRoom.determinant < 0f;
            for (int submesh = 0; submesh < source.subMeshCount && submesh < sourceMaterials.Length; submesh++)
            {
                var material = sourceMaterials[submesh];
                if (!material || source.GetTopology(submesh) != MeshTopology.Triangles) continue;
                var triangles = source.GetTriangles(submesh);
                int outputSlot = -1;
                for (int t = 0; t + 2 < triangles.Length; t += 3)
                {
                    var a = data[triangles[t]];
                    var b = data[triangles[t + (mirror ? 2 : 1)]];
                    var c = data[triangles[t + (mirror ? 1 : 2)]];
                    Vector3 min = Vector3.Min(a.Position,Vector3.Min(b.Position,c.Position));
                    Vector3 max = Vector3.Max(a.Position,Vector3.Max(b.Position,c.Position));
                    if (min.x > box.max.x || max.x < box.min.x ||
                        min.y > box.max.y || max.y < box.min.y ||
                        min.z > box.max.z || max.z < box.min.z) continue;
                    polygon.Clear();
                    polygon.Add(a);
                    polygon.Add(b);
                    polygon.Add(c);
                    for (int axis = 0; axis < 3 && polygon.Count > 2; axis++)
                    {
                        ClipPlane(polygon,clipped,axis,box.min[axis],true);
                        ClipPlane(polygon,clipped,axis,box.max[axis],false);
                    }
                    if (polygon.Count < 3) continue;
                    if (outputSlot < 0)
                    {
                        outputSlot = materialOrder.IndexOf(material);
                        if (outputSlot < 0)
                        {
                            outputSlot = materialOrder.Count;
                            materialOrder.Add(material);
                            indices.Add(new List<int>());
                        }
                    }
                    int first = Add(polygon[0]);
                    for (int i = 1; i + 1 < polygon.Count; i++)
                    {
                        indices[outputSlot].Add(first);
                        indices[outputSlot].Add(Add(polygon[i]));
                        indices[outputSlot].Add(Add(polygon[i+1]));
                    }
                }
            }
        }
        materials = materialOrder.ToArray();
        if (vertices.Count == 0) return null;
        var result = new Mesh {indexFormat = IndexFormat.UInt32,subMeshCount = materials.Length};
        result.SetVertices(vertices);
        result.SetNormals(normals);
        result.SetUVs(0,uv);
        for (int i = 0; i < indices.Count; i++) result.SetTriangles(indices[i],i,false);
        result.RecalculateBounds();
        result.RecalculateTangents();
        return result;

        int Add(Vertex vertex)
        {
            if (existing.TryGetValue(vertex,out int placed)) return placed;
            int index = vertices.Count;
            existing.Add(vertex,index);
            vertices.Add(vertex.Position);
            normals.Add(vertex.Normal.normalized);
            uv.Add(vertex.Uv);
            return index;
        }
    }

    static Bounds TransformBounds(Bounds source, Matrix4x4 matrix)
    {
        var result = new Bounds(matrix.MultiplyPoint3x4(source.center),Vector3.zero);
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) == 0 ? source.min.x : source.max.x,
                (i & 2) == 0 ? source.min.y : source.max.y,(i & 4) == 0 ? source.min.z : source.max.z);
            result.Encapsulate(matrix.MultiplyPoint3x4(corner));
        }
        return result;
    }

    static void ClipPlane(List<Vertex> input, List<Vertex> output, int axis, float plane, bool keepHigher)
    {
        output.Clear();
        if (input.Count == 0) return;
        var previous = input[input.Count-1];
        bool previousIn = keepHigher ? previous.Position[axis]>=plane : previous.Position[axis]<=plane;
        foreach (var current in input)
        {
            bool currentIn = keepHigher ? current.Position[axis]>=plane : current.Position[axis]<=plane;
            if (previousIn != currentIn)
            {
                float factor = (plane-previous.Position[axis])/(current.Position[axis]-previous.Position[axis]);
                output.Add(Vertex.Lerp(previous,current,factor));
            }
            if (currentIn) output.Add(current);
            previous = current;
            previousIn = currentIn;
        }
        input.Clear();
        input.AddRange(output);
    }
}
#endif

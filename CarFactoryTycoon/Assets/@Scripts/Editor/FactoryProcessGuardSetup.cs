#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

/// <summary>Bakes the imported wire panels with a continuous 1.4m belt-side walking aisle.</summary>
[InitializeOnLoad]
public static class FactoryProcessGuardSetup
{
    const string Folder = "Assets/@Resource/Resources/FactoryGuards";
    const float InnerEdge = 2.65f;
    const float OuterEdge = 3.1f;

    static FactoryProcessGuardSetup()
    {
        UnityEditor.SceneManagement.EditorSceneManager.sceneOpened += (scene, mode) =>
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var preview in root.GetComponentsInChildren<ProcessAuthoringPreview>(true))
                    FactoryProcessGuards.ShowPreview(preview);
        };
    }

    [MenuItem("Tools/CarFactory/Blender 공정 철망 통로 갱신")]
    public static void Build()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Edit mode required.");
        var art = Object.FindFirstObjectByType<FactoryInteriorArt>();
        if (art == null || art.building == null) throw new InvalidOperationException("Open the main factory scene.");
        System.IO.Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();
        var main = new GameObject("Factory guards");
        var preview = new GameObject("Preview guards");
        try
        {
            var progression = art.building.progression;
            for (int rowIndex = 0; rowIndex < art.rows.Length; rowIndex++)
            {
                var source = art.rows[rowIndex];
                if (source == null) continue;
                var entry = progression.processes.First(e => e.row == rowIndex);
                float laneZ = ProcessAuthoringLayout.Frame(progression, entry).position.z;
                var row = Child(main.transform, source.name);
                var panels = new List<Bounds>();
                foreach (var renderer in source.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var filter = renderer.GetComponent<MeshFilter>();
                    if (filter == null || !IsGuard(renderer)) continue;
                    // A cloned imported mesh keeps its non-readable player flag. Build a fresh
                    // mesh because the moving delivery opening clips this baked geometry at runtime.
                    var sourceMesh = filter.sharedMesh;
                    var mesh = new Mesh { indexFormat = sourceMesh.indexFormat };
                    mesh.vertices = sourceMesh.vertices;
                    mesh.uv = sourceMesh.uv;
                    mesh.subMeshCount = sourceMesh.subMeshCount;
                    for (int sub = 0; sub < sourceMesh.subMeshCount; sub++)
                        mesh.SetTriangles(sourceMesh.GetTriangles(sub), sub);
                    var vertices = mesh.vertices;
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        var world = filter.transform.TransformPoint(vertices[i]);
                        float offset = world.z - laneZ;
                        // Preserve outer frames and compress only the side panel facing the belt.
                        if (Mathf.Abs(offset) >= 1.15f && Mathf.Abs(offset) < OuterEdge)
                            world.z = laneZ + Mathf.Sign(offset) * Mathf.Lerp(InnerEdge, OuterEdge,
                                Mathf.InverseLerp(1.2f, OuterEdge, Mathf.Abs(offset)));
                        vertices[i] = world;
                    }
                    mesh.vertices = vertices;
                    if (filter.transform.localToWorldMatrix.determinant < 0f)
                        for (int sub = 0; sub < mesh.subMeshCount; sub++)
                        {
                            var triangles = mesh.GetTriangles(sub);
                            for (int t = 0; t < triangles.Length; t += 3)
                            { int a = triangles[t]; triangles[t] = triangles[t + 1]; triangles[t + 1] = a; }
                            mesh.SetTriangles(triangles, sub);
                        }
                    mesh.RecalculateNormals(); mesh.RecalculateBounds();
                    mesh = SaveMesh(mesh, renderer.name);
                    Visual(row, renderer.name, mesh, renderer.sharedMaterials);
                    if (renderer.sharedMaterials.Any(m => m != null && m.name.Contains("Mesh_Dark")))
                        FindPanels(vertices, laneZ, panels);
                }
                foreach (var bounds in panels) SolidPanel(row, bounds);
                foreach (var process in PreviewProcesses(progression).Where(e => e.row == rowIndex))
                {
                    var frame = ProcessAuthoringLayout.Frame(progression, process);
                    var group = Child(preview.transform, process.authoringId);
                    var inverse = Matrix4x4.TRS(frame.position, frame.rotation, Vector3.one).inverse;
                    foreach (var filter in row.GetComponentsInChildren<MeshFilter>())
                    {
                        var clip = Clip(filter.sharedMesh, inverse);
                        if (clip == null) continue;
                        clip = SaveMesh(clip, process.authoringId + "_" + filter.name);
                        Visual(group, filter.name, clip, filter.GetComponent<MeshRenderer>().sharedMaterials);
                    }
                    foreach (var bounds in panels)
                    {
                        Vector3 center = inverse.MultiplyPoint3x4(bounds.center);
                        Vector3 size = frame.rotation * bounds.size;
                        size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
                        if (Mathf.Abs(center.z) > 4.2f + size.z * .5f) continue;
                        float low = Mathf.Max(-4.2f, center.z - size.z * .5f);
                        float high = Mathf.Min(4.2f, center.z + size.z * .5f);
                        center.z = (low + high) * .5f; size.z = high - low;
                        SolidPanel(group, new Bounds(center, size));
                    }
                    group.gameObject.SetActive(false);
                }
            }
            PrefabUtility.SaveAsPrefabAsset(main, Folder + "/Main.prefab");
            PrefabUtility.SaveAsPrefabAsset(preview, Folder + "/Preview.prefab");
            FactoryProcessGuards.Install(art);
            Debug.Log("Baked shared factory/workbench guards with belt-side aisles and solid panels.");
        }
        finally { Object.DestroyImmediate(main); Object.DestroyImmediate(preview); }
    }

    static IEnumerable<ProductionProgression.ProcessEntry> PreviewProcesses(ProductionProgression progression)
    {
        var entries = progression.processes;
        for (int index = 0; index < entries.Length; index++)
        {
            var entry = entries[index];
            if (entry.parts.Length != 4 || !entry.parts.All(WheelProcessMigration.IsWheel))
            { yield return entry; continue; }
            for (int wheel = 0; wheel < entry.parts.Length; wheel++)
            {
                float gate = entry.gateProgress;
                if (index > 0 && index + 1 < entries.Length)
                    gate = Mathf.Lerp(entries[index - 1].gateProgress, entries[index + 1].gateProgress, (wheel + 1f) / 5f);
                yield return new ProductionProgression.ProcessEntry {
                    authoringId = entry.authoringId + "/" + entry.parts[wheel], row = entry.row, gateProgress = gate
                };
            }
        }
    }

    static bool IsGuard(MeshRenderer renderer)
    {
        var bounds = renderer.bounds;
        return bounds.size.y > 1.7f && bounds.size.y < 2.2f &&
            renderer.sharedMaterials.Any(m => m != null && (m.name.Contains("Mesh_Dark") || m.name.Contains("Safety_Yellow")));
    }

    static void FindPanels(Vector3[] vertices, float laneZ, List<Bounds> panels)
    {
        // Wire meshes can merge several enclosures. Separate the two sides before finding
        // their vertical planes, so a collider never bridges the conveyor or the rear opening.
        for (int side = -1; side <= 1; side += 2)
        {
            var points = vertices.Where(v => (v.z - laneZ) * side > 2.6f).ToArray();
            foreach (var plane in points.GroupBy(v => Mathf.RoundToInt(v.x * 10f)))
            {
                var bounds = BoundsOf(plane);
                if (bounds.size.y < 1.5f || bounds.size.z < .25f) continue;
                bounds.Expand(new Vector3(.08f, .12f, .04f));
                AddUnique(panels, bounds);
            }
            // Each continuous rear segment has a gap for stock. Connected mesh components
            // are represented by the x clusters below, preserving that opening.
            var rear = points.Where(v => Mathf.Abs(v.z - laneZ) > 3.05f).OrderBy(v => v.x).ToArray();
            if (rear.Length == 0) continue;
            var segment = new List<Vector3>();
            float previous = rear[0].x;
            foreach (var point in rear)
            {
                if (point.x - previous > .2f) { AddRear(segment, panels); segment.Clear(); }
                segment.Add(point); previous = point.x;
            }
            AddRear(segment, panels);
        }
    }
    static void AddRear(List<Vector3> points, List<Bounds> panels)
    {
        if (points.Count == 0) return;
        var bounds = BoundsOf(points);
        if (bounds.size.y < 1.5f || bounds.size.x < .25f) return;
        bounds.Expand(new Vector3(.04f, .12f, .08f)); AddUnique(panels, bounds);
    }
    static void AddUnique(List<Bounds> panels, Bounds bounds)
    {
        if (!panels.Any(b => (b.center - bounds.center).sqrMagnitude < .01f && (b.size - bounds.size).sqrMagnitude < .01f)) panels.Add(bounds);
    }
    static Bounds BoundsOf(IEnumerable<Vector3> points)
    {
        var bounds = new Bounds(points.First(), Vector3.zero);
        foreach (var point in points) bounds.Encapsulate(point);
        return bounds;
    }
    static Transform Child(Transform parent, string name)
    { var go = new GameObject(name); go.transform.SetParent(parent, false); return go.transform; }
    static void Visual(Transform parent, string name, Mesh mesh, Material[] materials)
    {
        var go = Child(parent, name).gameObject;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = materials;
    }
    static void SolidPanel(Transform parent, Bounds bounds)
    {
        var go = Child(parent, "GuardCollider").gameObject;
        go.transform.localPosition = bounds.center;
        go.AddComponent<BoxCollider>().size = bounds.size;
        var obstacle = go.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box; obstacle.size = bounds.size;
        obstacle.carving = true;
    }
    static Mesh SaveMesh(Mesh mesh, string name)
    {
        mesh.name = name;
        string path = Folder + "/" + name.Replace('/', '_') + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
        EditorUtility.CopySerialized(mesh, existing); EditorUtility.SetDirty(existing); AssetDatabase.SaveAssetIfDirty(existing);
        Object.DestroyImmediate(mesh); return existing;
    }
    static Mesh Clip(Mesh original, Matrix4x4 inverse)
    {
        var points = original.vertices;
        for (int i = 0; i < points.Length; i++) points[i] = inverse.MultiplyPoint3x4(points[i]);
        var triangles = new List<int>();
        var indices = original.triangles;
        for (int i = 0; i < indices.Length; i += 3)
        {
            var center = (points[indices[i]] + points[indices[i + 1]] + points[indices[i + 2]]) / 3f;
            if (Mathf.Abs(center.z) > 4.2f) continue;
            triangles.Add(indices[i]); triangles.Add(indices[i + 1]); triangles.Add(indices[i + 2]);
        }
        if (triangles.Count == 0) return null;
        var remap = new Dictionary<int, int>();
        var compact = new List<Vector3>();
        var uv = original.uv;
        var compactUv = new List<Vector2>();
        for (int i = 0; i < triangles.Count; i++)
        {
            int old = triangles[i];
            if (!remap.TryGetValue(old, out int index))
            {
                index = compact.Count; remap.Add(old, index); compact.Add(points[old]);
                if (uv.Length == points.Length) compactUv.Add(uv[old]);
            }
            triangles[i] = index;
        }
        var mesh = new Mesh();
        mesh.SetVertices(compact); mesh.SetTriangles(triangles, 0);
        if (compactUv.Count == compact.Count) mesh.SetUVs(0, compactUv);
        mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
    }
}
#endif


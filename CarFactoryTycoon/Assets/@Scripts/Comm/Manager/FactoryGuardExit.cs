using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Opens a vehicle crossing along the delivery lift's retreat through the south guards.</summary>
public sealed class FactoryGuardExit : MonoBehaviour
{
    readonly List<MeshFilter> filters = new List<MeshFilter>();
    readonly List<Mesh> originals = new List<Mesh>();
    readonly List<Mesh> cuts = new List<Mesh>();
    readonly List<Panel> panels = new List<Panel>();
    Vector3 position, retreat;
    bool open;
    sealed class Panel
    {
        public BoxCollider collider;
        public Vector3 position, size;
        public bool enabled;
        public GameObject extra;
    }

    public void Open(Vector3 point) => Open(point, point);

    public void Open(Vector3 point, Vector3 retreatEnd)
    {
        if (open && (position - point).sqrMagnitude < .0001f
            && (retreat - retreatEnd).sqrMagnitude < .0001f) return;
        Close(); position = point; retreat = retreatEnd; open = true;
        Transform row = null;
        float closest = float.PositiveInfinity;
        foreach (Transform candidate in transform)
        {
            var renderers = candidate.GetComponentsInChildren<MeshRenderer>(true);
            if (renderers.Length == 0) continue;
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            float distance = Mathf.Abs(bounds.center.z - point.z);
            if (distance < closest) { closest = distance; row = candidate; }
        }
        if (row == null) return;
        // Curved belt exits retreat diagonally; keep the original clearance along the whole sweep.
        float left = Mathf.Min(point.x, retreatEnd.x) - 3f;
        float right = Mathf.Max(point.x, retreatEnd.x) + 3f, north = point.z - 1.2f;
        foreach (var filter in row.GetComponentsInChildren<MeshFilter>(true))
        {
            var bounds = filter.GetComponent<MeshRenderer>().bounds;
            if (bounds.max.x < left || bounds.min.x > right || bounds.min.z >= north) continue;
            filters.Add(filter); originals.Add(filter.sharedMesh);
            var mesh = Cut(filter.sharedMesh, left, right, north);
            cuts.Add(mesh); filter.sharedMesh = mesh;
        }
        foreach (var collider in row.GetComponentsInChildren<BoxCollider>(true))
        {
            var bounds = collider.bounds;
            if (bounds.max.x <= left || bounds.min.x >= right || bounds.min.z >= north) continue;
            var record = new Panel { collider = collider, position = collider.transform.localPosition,
                size = collider.size, enabled = collider.enabled };
            panels.Add(record);
            collider.enabled = false;
            var obstacle = collider.GetComponent<NavMeshObstacle>();
            if (obstacle != null) obstacle.enabled = false;
            if (bounds.min.x < left) Piece(collider.gameObject, bounds, bounds.min.x, left);
            if (bounds.max.x > right)
            {
                var target = collider.gameObject;
                if (bounds.min.x < left)
                {
                    record.extra = new GameObject("GuardExitEdge");
                    record.extra.transform.SetParent(row, false);
                    record.extra.AddComponent<BoxCollider>();
                    var extraObstacle = record.extra.AddComponent<NavMeshObstacle>();
                    extraObstacle.shape = NavMeshObstacleShape.Box; extraObstacle.carving = true;
                    target = record.extra;
                }
                Piece(target, bounds, right, bounds.max.x);
            }
        }
    }
    static void Piece(GameObject go, Bounds source, float low, float high)
    {
        var size = source.size; size.x = high - low;
        var center = source.center; center.x = (low + high) * .5f;
        go.transform.position = center;
        var box = go.GetComponent<BoxCollider>(); box.size = size; box.enabled = true;
        var obstacle = go.GetComponent<NavMeshObstacle>();
        if (obstacle != null) { obstacle.size = size; obstacle.enabled = true; }
    }
    public void Close()
    {
        for (int i = 0; i < filters.Count; i++) if (filters[i] != null) filters[i].sharedMesh = originals[i];
        foreach (var mesh in cuts) Release(mesh);
        filters.Clear(); originals.Clear(); cuts.Clear();
        foreach (var panel in panels)
        {
            if (panel.collider != null)
            {
                panel.collider.transform.localPosition = panel.position;
                panel.collider.size = panel.size; panel.collider.enabled = panel.enabled;
                var obstacle = panel.collider.GetComponent<NavMeshObstacle>();
                if (obstacle != null) { obstacle.size = panel.size; obstacle.enabled = panel.enabled; }
            }
            if (panel.extra != null) { panel.extra.SetActive(false); Release(panel.extra); }
        }
        panels.Clear(); open = false;
    }
    void OnDestroy() => Close();
    static void Release(Object value)
    { if (Application.isPlaying) Destroy(value); else DestroyImmediate(value); }

    struct Vertex
    {
        public Vector3 point;
        public Vector2 uv;
        public static Vertex Lerp(Vertex a, Vertex b, float t)
            => new Vertex { point = Vector3.LerpUnclamped(a.point, b.point, t), uv = Vector2.LerpUnclamped(a.uv, b.uv, t) };
    }
    static List<Vertex> Clip(List<Vertex> input, int axis, float boundary, bool positive)
    {
        var result = new List<Vertex>();
        if (input.Count == 0) return result;
        var previous = input[input.Count - 1];
        float from = (previous.point[axis] - boundary) * (positive ? 1 : -1);
        foreach (var current in input)
        {
            float to = (current.point[axis] - boundary) * (positive ? 1 : -1);
            if ((from >= 0) != (to >= 0)) result.Add(Vertex.Lerp(previous, current, from / (from - to)));
            if (to >= 0) result.Add(current);
            previous = current; from = to;
        }
        return result;
    }
    static Mesh Cut(Mesh source, float left, float right, float north)
    {
        var points = source.vertices; var uv = source.uv; var indices = source.triangles;
        var vertices = new List<Vector3>(); var texcoords = new List<Vector2>(); var triangles = new List<int>();
        void Append(List<Vertex> polygon)
        {
            if (polygon.Count < 3) return;
            int start = vertices.Count;
            foreach (var v in polygon) { vertices.Add(v.point); texcoords.Add(v.uv); }
            for (int i = 1; i < polygon.Count - 1; i++)
            { triangles.Add(start); triangles.Add(start + i); triangles.Add(start + i + 1); }
        }
        for (int i = 0; i < indices.Length; i += 3)
        {
            var face = new List<Vertex>(3);
            for (int j = 0; j < 3; j++)
            { int index = indices[i + j]; face.Add(new Vertex { point = points[index], uv = uv.Length > index ? uv[index] : Vector2.zero }); }
            Append(Clip(face, 2, north, true));
            var south = Clip(face, 2, north, false);
            Append(Clip(south, 0, left, false)); Append(Clip(south, 0, right, true));
        }
        var mesh = new Mesh { name = source.name + " · 납품 통로" };
        if (vertices.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(vertices); mesh.SetUVs(0, texcoords); mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
    }
}

using System;
using UnityEngine;

/// <summary>Paired flush curtains that retract horizontally into fixed edge guides.</summary>
[DisallowMultipleComponent]
public sealed class FactoryReturn07Shutter : MonoBehaviour
{
    [Serializable]
    sealed class Curtain
    {
        [SerializeField] MeshRenderer mesh;
        [SerializeField] BoxCollider contact;
        [SerializeField] Vector3 closedPosition;
        [SerializeField] Vector3 closedScale;
        [SerializeField] Vector3 slideToGuide;
        [SerializeField] bool clipAtGuide;

        MaterialPropertyBlock properties;
        Mesh movingMesh;
        Bounds closedBounds;
        Vector3[] closedVertices, clippedVertices;
        Vector2[] closedUv, clippedUv;

        internal bool IsBound => mesh && contact;

        internal void Pose(float opening, float lengthRepeats, float slatRepeats)
        {
            float remainder = 1f - opening;
            bool visible = remainder > .001f;
            var leaf = mesh.transform;
            leaf.localPosition = closedPosition + slideToGuide * opening;
            mesh.enabled = visible;
            contact.enabled = visible;

            properties ??= new MaterialPropertyBlock();
            if (clipAtGuide)
            {
                leaf.localScale = closedScale;
                if (visible && Application.isPlaying)
                    ClipVisibleEdge(opening);
                properties.SetVector(BaseMapST, new Vector4(lengthRepeats, slatRepeats, 0f, 0f));
            }
            else
            {
                leaf.localScale = new Vector3(closedScale.x, closedScale.y, closedScale.z * Mathf.Max(.001f, remainder));
                properties.SetVector(BaseMapST, new Vector4(lengthRepeats, slatRepeats * remainder, 0f, slatRepeats * opening));
            }
            mesh.SetPropertyBlock(properties);
        }

        void ClipVisibleEdge(float opening)
        {
            if (!movingMesh)
            {
                var filter = mesh.GetComponent<MeshFilter>();
                movingMesh = Instantiate(filter.sharedMesh);
                movingMesh.name = filter.sharedMesh.name + " (moving cover)";
                movingMesh.MarkDynamic();
                closedBounds = movingMesh.bounds;
                closedVertices = movingMesh.vertices;
                closedUv = movingMesh.uv;
                clippedVertices = new Vector3[closedVertices.Length];
                clippedUv = new Vector2[closedUv.Length];
                filter.sharedMesh = movingMesh;
            }
            float width = closedBounds.size.z;
            float guide = closedBounds.min.z + width * opening;
            for (int i = 0; i < closedVertices.Length; i++)
            {
                var vertex = closedVertices[i];
                var uv = closedUv[i];
                float hidden = Mathf.Max(0f, guide - vertex.z);
                vertex.z += hidden;
                uv.y += hidden / width;
                clippedVertices[i] = vertex;
                clippedUv[i] = uv;
            }
            movingMesh.vertices = clippedVertices;
            movingMesh.uv = clippedUv;
            float removed = width * opening;
            var center = closedBounds.center + Vector3.forward * (removed * .5f);
            var size = closedBounds.size - Vector3.forward * removed;
            movingMesh.bounds = new Bounds(center, size);
            contact.center = center;
            contact.size = size;
        }

        internal void Dispose()
        {
            if (movingMesh) Destroy(movingMesh);
        }
    }

    static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");

    [SerializeField] Curtain near = new Curtain(), far = new Curtain();
    [SerializeField] float lengthRepeats = 2.7344f;
    [SerializeField] float slatRepeats = 11.7778f;
    [SerializeField] Transform table;
    [SerializeField] Vector3 loadedTableLocal, parkedTableLocal;

    public float Opening { get; private set; }
    public bool IsBound => near.IsBound && far.IsBound && table && table.parent;
    public Vector3 LoadedTablePosition => table.parent.TransformPoint(loadedTableLocal);
    public Vector3 ParkedTablePosition => table.parent.TransformPoint(parkedTableLocal);

    public void SetOpening(float fraction)
    {
        if (!IsBound) return;
        Opening = Mathf.Clamp01(fraction);
        near.Pose(Opening, lengthRepeats, slatRepeats);
        far.Pose(Opening, lengthRepeats, slatRepeats);
    }

    void OnDestroy()
    {
        near.Dispose();
        far.Dispose();
    }
}

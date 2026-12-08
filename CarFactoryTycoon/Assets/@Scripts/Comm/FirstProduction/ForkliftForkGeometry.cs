using System;
using UnityEngine;

/// <summary>Editor-verified, conservative partition of one immutable fork mesh.</summary>
[DisallowMultipleComponent]
public sealed class ForkliftForkGeometry : MonoBehaviour
{
    [Serializable] public struct Part { public Bounds localBounds; public bool bladeOnly; }
    public Mesh verifiedMesh;
    public int verifiedVertexCount, verifiedTriangleCount, uncoveredTriangleCount;
    public bool coverageVerified;
    public Part[] parts;

    public bool IsValid(Renderer renderer)
    {
        if(!coverageVerified || uncoveredTriangleCount!=0 || !renderer || renderer.gameObject!=gameObject || !verifiedMesh || parts==null || parts.Length==0)return false;
        var filter=GetComponent<MeshFilter>();
        if(!filter || filter.sharedMesh!=verifiedMesh || verifiedMesh.vertexCount!=verifiedVertexCount)return false;
        long indexes=0;
        for(int i=0;i<verifiedMesh.subMeshCount;i++)
        { if(verifiedMesh.GetTopology(i)!=MeshTopology.Triangles)return false; indexes+=(long)verifiedMesh.GetIndexCount(i); }
        if(indexes!=3L*verifiedTriangleCount || verifiedTriangleCount<=0)return false;
        foreach(var part in parts)
        {
            var c=part.localBounds.center;var e=part.localBounds.extents;
            if(!Finite(c.x)||!Finite(c.y)||!Finite(c.z)||!Finite(e.x)||!Finite(e.y)||!Finite(e.z)||e.x<0||e.y<0||e.z<0)return false;
        }
        return true;
    }
    static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
}

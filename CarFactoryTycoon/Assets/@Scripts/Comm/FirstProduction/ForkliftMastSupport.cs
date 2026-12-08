using System;
using UnityEngine;


/// <summary>Two rig-local rails retain overlap between fixed and moving mast through level three.</summary>
public sealed class ForkliftMastSupport
{
    readonly Transform[] rails;
    readonly Vector3[] rest;
    ForkliftMastSupport(Transform[] rails)
    { this.rails=rails;rest=new Vector3[rails.Length];for(int i=0;i<rails.Length;i++)rest[i]=rails[i].localPosition; }

    static Bounds LocalBounds(Transform body,Renderer renderer)
    {
        var b=renderer.localBounds;var m=body.worldToLocalMatrix*renderer.transform.localToWorldMatrix;
        var result=new Bounds();bool initialized=false;
        for(int i=0;i<8;i++)
        {
            var corner=b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
            var p=m.MultiplyPoint3x4(corner);if(!initialized){result=new Bounds(p,Vector3.zero);initialized=true;}else result.Encapsulate(p);
        }
        return result;
    }
    public static ForkliftMastSupport Install(Transform body,Transform fork,Renderer fixedMast,Renderer movingMast,float currentHeight)
    {
        if(!body || !fork || !fixedMast || !movingMast || !fixedMast.enabled || !movingMast.enabled || !fixedMast.sharedMaterial)
            throw new InvalidOperationException("Measured fixed and moving mast renderers required");
        if(fixedMast.transform.IsChildOf(fork) || !movingMast.transform.IsChildOf(fork))
            throw new InvalidOperationException("Mast renderer hierarchy does not match rig");
        if((body.lossyScale-Vector3.one).sqrMagnitude>.000001f || Vector3.Dot(body.up,Vector3.up)<.9999f)
            throw new InvalidOperationException("Mast support requires level unit-scale body");
        var fixedBox=LocalBounds(body,fixedMast);var movingBox=LocalBounds(body,movingMast);
        movingBox.center-=Vector3.up*currentHeight;
        float x0=Mathf.Max(fixedBox.min.x,movingBox.min.x),x1=Mathf.Min(fixedBox.max.x,movingBox.max.x);
        float z0=Mathf.Max(fixedBox.min.z,movingBox.min.z),z1=Mathf.Min(fixedBox.max.z,movingBox.max.z);
        const float thickness=.07f,depth=.08f,maxTravel=4.524f,minOverlap=.10f;
        if(x1-x0 < 2*thickness || z1<=z0)throw new InvalidOperationException("Measured mast projections do not overlap");
        float bottom=fixedBox.min.y+.20f,top=fixedBox.max.y+.02f;
        if(top<=bottom || bottom+.5f*maxTravel>fixedBox.max.y-minOverlap || top-.5f*maxTravel<movingBox.min.y+minOverlap)
            throw new InvalidOperationException("Mast support cannot keep required level-three overlap");
        float centerX=(x0+x1)*.5f,offset=Mathf.Min(.27f,(x1-x0-thickness)*.5f),centerZ=(z0+z1)*.5f;
        var rails=new Transform[2];
        for(int i=0;i<rails.Length;i++)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=i==0?"MastSupport_Left":"MastSupport_Right";
            var t=go.transform;t.SetParent(body,false);t.localPosition=new Vector3(centerX+(i==0?-offset:offset),(bottom+top)*.5f,centerZ);
            t.localRotation=Quaternion.identity;t.localScale=new Vector3(thickness,top-bottom,depth);
            go.GetComponent<Renderer>().sharedMaterial=fixedMast.sharedMaterial;go.AddComponent<ForkliftMastRail>();rails[i]=t;
        }
        return new ForkliftMastSupport(rails);
    }
    public void SetHeight(float height)
    {
        for(int i=0;i<rails.Length;i++)if(rails[i])rails[i].localPosition=rest[i]+Vector3.up*(height*.5f);
    }
}




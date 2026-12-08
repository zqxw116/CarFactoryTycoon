using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Generates gameplay-only derivatives. The imported FBX and the open scene are never saved.
public static class FactoryReceivingMeshSetup
{
    const string Folder = "Assets/Resources/FactoryReceiving";
    struct Vertex
    {
        public Vector3 p, n;
        public Vector4 t;
        public Vector2 uv;
        public static Vertex Lerp(Vertex a, Vertex b, float t) => new Vertex {
            p = Vector3.LerpUnclamped(a.p,b.p,t), n = Vector3.LerpUnclamped(a.n,b.n,t).normalized,
            t = Vector4.LerpUnclamped(a.t,b.t,t), uv = Vector2.LerpUnclamped(a.uv,b.uv,t) };
    }
    static List<Vertex> Half(List<Vertex> input, int axis, float value, bool greater)
    {
        var result = new List<Vertex>();
        if (input.Count == 0) return result;
        var a = input[input.Count-1];
        float da = (a.p[axis]-value)*(greater?1:-1);
        foreach (var b in input)
        {
            float db = (b.p[axis]-value)*(greater?1:-1);
            if ((da>=0)!=(db>=0)) result.Add(Vertex.Lerp(a,b,da/(da-db)));
            if (db>=0) result.Add(b);
            a=b; da=db;
        }
        return result;
    }
    static void Append(List<List<Vertex>> output, List<Vertex> p) { if (p.Count>=3) output.Add(p); }
    static List<List<Vertex>> RemoveWindow(List<List<Vertex>> polygons, float x, float bottom, float top)
    {
        var output = new List<List<Vertex>>();
        float left=x-2.95f,right=x+2.95f;
        foreach(var p in polygons)
        {
            Append(output,Half(p,0,left,false));
            Append(output,Half(p,0,right,true));
            var middle=Half(Half(p,0,left,true),0,right,false);
            Append(output,Half(middle,1,bottom,false));
            Append(output,Half(middle,1,top,true));
        }
        return output;
    }
    static List<Vertex> Window(List<Vertex> p,float x,float bottom,float top)
    {
        p=Half(p,0,x-2.95f,true); p=Half(p,0,x+2.95f,false);
        p=Half(p,1,bottom,true); return Half(p,1,top,false);
    }
    static Mesh Generate(MeshFilter source, float[] windows, bool inside, string name)
    {
        var mesh=source.sharedMesh; var points=mesh.vertices; var normals=mesh.normals;
        var uv=mesh.uv; var tangents=mesh.tangents;
        var vertices=new List<Vector3>(); var ns=new List<Vector3>(); var ts=new List<Vector4>(); var uvs=new List<Vector2>();
        var all=new List<int>[mesh.subMeshCount];
        for(int s=0;s<all.Length;s++)
        {
            all[s]=new List<int>(); var indices=mesh.GetTriangles(s);
            for(int i=0;i<indices.Length;i+=3)
            {
                var tri=new List<Vertex>(3);
                for(int j=0;j<3;j++)
                {
                    int k=indices[i+j]; tri.Add(new Vertex { p=source.transform.TransformPoint(points[k]),
                        n=normals.Length==points.Length?source.transform.TransformDirection(normals[k]):Vector3.up,
                        t=tangents.Length==points.Length?tangents[k]:new Vector4(1,0,0,1), uv=uv.Length==points.Length?uv[k]:Vector2.zero });
                }
                var polygons=new List<List<Vertex>> {tri};
                if(inside) polygons=new List<List<Vertex>> {Window(tri,windows[0],-.41f,4.14f)};
                else foreach(float x in windows) polygons=RemoveWindow(polygons,x,-.41f,4.14f);
                foreach(var p in polygons)
                {
                    if(p.Count<3)continue; int start=vertices.Count;
                    foreach(var v in p){vertices.Add(source.transform.InverseTransformPoint(v.p));ns.Add(source.transform.InverseTransformDirection(v.n));ts.Add(v.t);uvs.Add(v.uv);}
                    for(int j=1;j<p.Count-1;j++){all[s].Add(start);all[s].Add(start+j);all[s].Add(start+j+1);}
                }
            }
        }
        var result=new Mesh { name=name, indexFormat=vertices.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16 };
        result.SetVertices(vertices); result.SetNormals(ns); result.SetTangents(ts); result.SetUVs(0,uvs); result.subMeshCount=all.Length;
        for(int i=0;i<all.Length;i++) result.SetTriangles(all[i],i); result.RecalculateBounds(); return result;
    }
    static MeshFilter Find(string name)
    {
        foreach(var f in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            if(f.name==name && f.gameObject.scene.IsValid()) return f;
        return null;
    }
    static void Save(Mesh mesh,string name)
    {
        string path=Folder+"/"+name+".asset"; var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(existing==null) { AssetDatabase.CreateAsset(mesh,path); AssetDatabase.SaveAssetIfDirty(mesh); }
        else { Debug.LogError("Existing derivative preserved: " + path); Object.DestroyImmediate(mesh); }
    }
    [MenuItem("Tools/CarFactory/Generate Receiving Door Meshes")]
    public static void Build()
    {
        var wall=Find("Rear_Wall_Side.003"); var first=Find("Tile_WarehouseProps_088"); var second=Find("Tile_WarehouseProps_093");
        if(!wall||!first||!second){Debug.LogError("Receiving source meshes not found in the open scene.");return;}
        if(!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets","Resources");
        if(!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Resources","FactoryReceiving");
        Save(Generate(wall,new[]{85f,93f},false,"ReceivingWallTwo"),"ReceivingWallTwo");
        
        
        
        
        Debug.Log("Receiving derivative meshes generated; scene unchanged.");
    }
}


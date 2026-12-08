#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Editor-time mesh split; never changes the imported FBX or the active scene.
internal static class WarehouseDecorSplit
{
    static readonly string[] Names={"Tile_WarehouseProps_011","Tile_WarehouseProps_014","Tile_WarehouseProps_017","Tile_WarehouseProps_020",
        "Tile_WarehouseProps_136","Tile_WarehouseProps_137","Tile_WarehouseProps_138","Tile_WarehouseProps_139","Tile_WarehouseProps_140","Tile_WarehouseProps_141",
        "Tile_WarehouseProps_142","Tile_WarehouseProps_143","Tile_WarehouseProps_144","Tile_WarehouseProps_145",
        "Warehouse_Top_Tier_Crate.027","Warehouse_Top_Tier_Crate.031"};
    static readonly Vector3[] Centers={new Vector3(85.3f,0,29.5f),new Vector3(85.3f,0,37.5f),new Vector3(92f,0,29.5f),new Vector3(92f,0,37.5f)};
    const string Folder="Assets/Resources/FactoryWarehouse/DerivedRackDecor";
    sealed class Part { internal MeshFilter filter; internal List<int>[][] triangles; }
    static int Region(Vector3 p) { for(int i=0;i<4;i++)if(Mathf.Abs(p.x-Centers[i].x)<3.05f && Mathf.Abs(p.z-Centers[i].z)<1.12f)return i;return 4; }
    [MenuItem("Tools/CarFactory/Generate Warehouse Decor Derivatives")]
    static void Build()
    {
        var parts=new List<Part>();
        foreach(var f in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude,FindObjectsSortMode.None))
        {
            if(Array.IndexOf(Names,f.name)<0 || !f.sharedMesh || !f.GetComponent<Renderer>())continue;
            var mesh=f.sharedMesh;var vertices=mesh.vertices;var groups=new List<int>[5][];
            for(int g=0;g<5;g++){groups[g]=new List<int>[mesh.subMeshCount];for(int k=0;k<mesh.subMeshCount;k++)groups[g][k]=new List<int>();}
            for(int sub=0;sub<mesh.subMeshCount;sub++)
            {
                var indices=mesh.GetTriangles(sub);
                for(int j=0;j<indices.Length;j+=3)
                {
                    int a=indices[j],b=indices[j+1],c=indices[j+2];
                    int region=Region(f.transform.TransformPoint(vertices[a]));
                    if(region!=Region(f.transform.TransformPoint(vertices[b])) || region!=Region(f.transform.TransformPoint(vertices[c])))
                    { Debug.LogError("Decoration crosses rack boundary: "+f.name);return; }
                    groups[region][sub].Add(a);groups[region][sub].Add(b);groups[region][sub].Add(c);
                }
            }
            parts.Add(new Part{filter=f,triangles=groups});
        }
        if(parts.Count==0){Debug.LogError("Warehouse decoration sources not found");return;}
        if(!AssetDatabase.IsValidFolder("Assets/Resources/FactoryWarehouse"))AssetDatabase.CreateFolder("Assets/Resources","FactoryWarehouse");
        if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/Resources/FactoryWarehouse","DerivedRackDecor");
        foreach(var part in parts)for(int group=0;group<5;group++)
        {
            string name=part.filter.name+"_Part_"+group;
            string path=Folder+"/"+name+".asset";
            if(AssetDatabase.LoadAssetAtPath<Mesh>(path)){Debug.LogError("Existing derivative preserved: "+path);continue;}
            var mesh=UnityEngine.Object.Instantiate(part.filter.sharedMesh);mesh.name=name;
            for(int sub=0;sub<mesh.subMeshCount;sub++)mesh.SetTriangles(part.triangles[group][sub],sub,false);
            mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,path);
        }
        Debug.Log("Warehouse decoration derivatives generated; scene and original FBX unchanged.");
    }
}
#endif

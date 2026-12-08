#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

// Creates a separate runtime prefab/material/mesh; the Warehouse FBX and HDRP materials remain untouched.
internal static class WarehouseCardboardSetup
{
    const string Source="Assets/UnityWarehouseSceneHDRP/Scene_Warehouse/Background/Models/Cardboard_A.fbx";
    const string Folder="Assets/Resources/FactoryWarehouse";
    [MenuItem("Tools/CarFactory/Generate Warehouse Cardboard Prefab")]
    static void Build()
    {
        var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Source);
        if(!asset){Debug.LogError("Cardboard FBX is missing");return;}
        MeshFilter source=null;
        foreach(var f in asset.GetComponentsInChildren<MeshFilter>(true))if(f.name=="Cardboard_A" && f.sharedMesh){source=f;break;}
        if(!source || !source.GetComponent<MeshRenderer>()){Debug.LogError("Cardboard mesh not found in source FBX");return;}
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!shader){Debug.LogError("URP Lit shader missing");return;}
        if(!AssetDatabase.IsValidFolder("Assets/Resources/FactoryWarehouse"))AssetDatabase.CreateFolder("Assets/Resources","FactoryWarehouse");
        string meshPath=Folder+"/WarehouseCardboardMesh.asset", matPath=Folder+"/WarehouseCardboardURP.mat", prefabPath=Folder+"/WarehouseCardboard.prefab";
        if(AssetDatabase.LoadAssetAtPath<Object>(meshPath) || AssetDatabase.LoadAssetAtPath<Object>(matPath) || AssetDatabase.LoadAssetAtPath<Object>(prefabPath))
        {Debug.LogError("Warehouse cardboard derivative already exists; preserving it");return;}
        var texture=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UnityWarehouseSceneHDRP/Scene_Warehouse/Background/Textures/Cardboard_A.tga");
        if(!texture){Debug.LogError("Cardboard albedo is missing");return;}
        var combined=new Mesh{name="WarehouseCardboardMesh"};
        combined.CombineMeshes(new[]{new CombineInstance{mesh=source.sharedMesh,transform=asset.transform.worldToLocalMatrix*source.transform.localToWorldMatrix}},true,true);
        var points=combined.vertices;var b=combined.bounds;var shift=new Vector3(b.center.x,b.min.y,b.center.z);
        for(int i=0;i<points.Length;i++)points[i]-=shift;
        combined.vertices=points;combined.RecalculateBounds();AssetDatabase.CreateAsset(combined,meshPath);
        var original=source.GetComponent<MeshRenderer>().sharedMaterial;
        var material=new Material(shader){name="WarehouseCardboardURP"};
        material.SetTexture("_BaseMap",texture);
        material.SetColor("_BaseColor",new Color(.72f,.52f,.32f,1f));material.SetFloat("_Metallic",0);material.SetFloat("_Smoothness",0);
        AssetDatabase.CreateAsset(material,matPath);
        var temp=EditorUtility.CreateGameObjectWithHideFlags("WarehouseCardboard",HideFlags.HideAndDontSave,typeof(MeshFilter),typeof(MeshRenderer),typeof(BoxCollider));
        try
        {
            temp.GetComponent<MeshFilter>().sharedMesh=combined;temp.GetComponent<MeshRenderer>().sharedMaterial=material;
            var box=temp.GetComponent<BoxCollider>();box.center=combined.bounds.center;box.size=combined.bounds.size;
            temp.hideFlags=HideFlags.None;
            PrefabUtility.SaveAsPrefabAsset(temp,prefabPath);
        }
        finally {Object.DestroyImmediate(temp);}
        Debug.Log("Cardboard derivative created; source FBX unchanged.");
    }
}
#endif

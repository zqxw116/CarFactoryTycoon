using System;
using System.Collections.Generic;
using UnityEngine;

// Runtime layout uses editor-generated decoration derivatives and authored rack collision meshes.
public sealed class WarehouseRackLayout : MonoBehaviour
{
    static readonly string[] DecorNames={"Tile_WarehouseProps_011","Tile_WarehouseProps_014","Tile_WarehouseProps_017","Tile_WarehouseProps_020",
        "Tile_WarehouseProps_136","Tile_WarehouseProps_137","Tile_WarehouseProps_138","Tile_WarehouseProps_139","Tile_WarehouseProps_140","Tile_WarehouseProps_141",
        "Tile_WarehouseProps_142","Tile_WarehouseProps_143","Tile_WarehouseProps_144","Tile_WarehouseProps_145",
        "Warehouse_Top_Tier_Crate.027","Warehouse_Top_Tier_Crate.031"};
    static readonly Vector3[] OldCenters={new Vector3(85.3f,0,29.5f),new Vector3(85.3f,0,37.5f),new Vector3(92f,0,29.5f),new Vector3(92f,0,37.5f)};
    static readonly Vector3[] NewCenters={new Vector3(85.3f,0,14f),new Vector3(85.3f,0,25f),new Vector3(85.3f,0,27.15f),new Vector3(85.3f,0,38.15f)};
    sealed class Part { internal MeshFilter source; internal Mesh[] groups; }
    [SerializeField] List<GameObject> generated=new List<GameObject>();
    [SerializeField] List<Transform> moved=new List<Transform>();
    [SerializeField] List<Vector3> originalPositions=new List<Vector3>();
    [SerializeField] List<Renderer> hidden=new List<Renderer>();
    [SerializeField] List<bool> hiddenValues=new List<bool>();
    [SerializeField] List<Collider> disabled=new List<Collider>();
    [SerializeField] List<bool> colliderValues=new List<bool>();
    public static WarehouseRackLayout Install(Transform art)
    {
        if(!art)return null;
        var existing=art.GetComponent<WarehouseRackLayout>();if(existing)return existing;
        var all=art.GetComponentsInChildren<Transform>(true);
        var racks=new Transform[4];var collision=new BoxCollider[4];
        foreach(var t in all)for(int i=0;i<4;i++)
        {
            if(t.name=="WarehouseRack_0"+(i+1)+" detail levels")racks[i]=t;
            if(t.name=="WarehouseRack_0"+(i+1) && t.GetComponent<BoxCollider>())collision[i]=t.GetComponent<BoxCollider>();
        }
        for(int i=0;i<4;i++)if(!racks[i] || !collision[i]){Debug.LogError("Rack source missing: "+i);return null;}
        var parts=new List<Part>();
        foreach(var f in art.GetComponentsInChildren<MeshFilter>(false))
        {
            if(Array.IndexOf(DecorNames,f.name)<0 || !f.sharedMesh || !f.GetComponent<Renderer>())continue;
            var meshes=new Mesh[5];
            for(int group=0;group<5;group++)
            {
                meshes[group]=Resources.Load<Mesh>("FactoryWarehouse/DerivedRackDecor/"+f.name+"_Part_"+group);
                if(!meshes[group]){Debug.LogError("Missing rack decor derivative: "+f.name+"/"+group);return null;}
            }
            parts.Add(new Part{source=f,groups=meshes});
        }
        if(parts.Count==0){Debug.LogError("Rack decor was not found");return null;}
        var layout=art.gameObject.AddComponent<WarehouseRackLayout>();
        foreach(var part in parts)layout.ApplyParts(part,racks);
        foreach(var t in all)if(t.name=="Tile_WarehouseProps_022" || t.name=="Tile_WarehouseProps_023")
        {
            var renderer=t.GetComponent<Renderer>();if(renderer)layout.Hide(renderer);
        }
        for(int i=0;i<4;i++)
        {
            layout.disabled.Add(collision[i]);layout.colliderValues.Add(collision[i].enabled);collision[i].enabled=false;
            foreach(var mf in racks[i].GetComponentsInChildren<MeshFilter>(false))
            {
                string n=mf.name;
                if(!n.Contains(" | Beam") && !n.Contains(" | Pillar") && !n.Contains(" | Guard") && !n.Contains(" | pallet "))continue;
                if(!mf.sharedMesh)continue;
                var proxy=new GameObject(n+"_Collider");proxy.transform.SetParent(mf.transform,false);
                proxy.AddComponent<MeshCollider>().sharedMesh=mf.sharedMesh;layout.generated.Add(proxy);
            }
            layout.Move(racks[i],NewCenters[i]-OldCenters[i]);
        }
        // Preserve the functional supply desk; move it against the east wall, clear of the aisle.
        var desk=GameObject.Find("ProductionProgression/PrototypeSupplyDesk");
        if(desk)layout.Move(desk.transform,new Vector3(94f-desk.transform.position.x,0,10f-desk.transform.position.z));
        return layout;
    }
    void ApplyParts(Part part,Transform[] racks)
    {
        var source=part.source;var renderer=source.GetComponent<Renderer>();Hide(renderer);
        for(int group=0;group<5;group++)
        {
            var mesh=part.groups[group];long count=0;
            for(int sub=0;sub<mesh.subMeshCount;sub++)count+=(long)mesh.GetIndexCount(sub);
            if(count==0)continue;
            var go=new GameObject(source.name+"_RackPart_"+group);go.transform.SetParent(source.transform.parent,false);
            go.transform.localPosition=source.transform.localPosition;go.transform.localRotation=source.transform.localRotation;go.transform.localScale=source.transform.localScale;
            go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterials=renderer.sharedMaterials;
            if(group<4)go.transform.SetParent(racks[group],true);
            generated.Add(go);
        }
    }
    internal void RegisterGenerated(GameObject go){if(go && !generated.Contains(go))generated.Add(go);}
    public static int InstallSupports(Transform art){return WarehouseFleet.FindSlots(art).Length;}
    void Hide(Renderer r){hidden.Add(r);hiddenValues.Add(r.enabled);r.enabled=false;}
    void Move(Transform t,Vector3 delta){moved.Add(t);originalPositions.Add(t.position);t.position+=delta;}
    void OnDestroy()
    {
        for(int i=0;i<moved.Count;i++)if(moved[i])moved[i].position=originalPositions[i];
        for(int i=0;i<hidden.Count;i++)if(hidden[i])hidden[i].enabled=hiddenValues[i];
        for(int i=0;i<disabled.Count;i++)if(disabled[i])disabled[i].enabled=colliderValues[i];
        foreach(var go in generated)if(go)
        {
            if(Application.isPlaying)Destroy(go);else DestroyImmediate(go);
        }
    }
}



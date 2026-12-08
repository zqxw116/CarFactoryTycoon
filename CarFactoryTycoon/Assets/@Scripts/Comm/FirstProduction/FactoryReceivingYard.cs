using System.Collections.Generic;
using UnityEngine;

// Runtime-owned modifications to the authored receiving wall; no scene or FBX is saved.
public sealed class FactoryReceivingYard : MonoBehaviour
{
    public sealed class Door
    {
        public Transform shutter, inset;
        public Vector3 shutterClosed, insetClosed, center;
        public bool requested;
        public float amount;
        public bool Open => amount >= 4.5f;
    }
    readonly Door[] doors=new Door[3];
    readonly List<Collider> driveFloors=new List<Collider>();
    readonly Collider[] overlaps=new Collider[64];
    MeshFilter wall, frameA, frameB;
    Mesh wallOriginal, frameAOriginal, frameBOriginal;
    BoxCollider wallCollider;
    bool wallColliderWasEnabled;
    Transform generated;
    public Door GetDoor(int index) => doors[Mathf.Clamp(index,0,2)];
    public Collider[] GetDriveFloors(Collider mainFloor)
    {
        if (!mainFloor) return null;
        if (!mainFloor.GetComponent<ForkliftDrivableFloor>()) mainFloor.gameObject.AddComponent<ForkliftDrivableFloor>();
        var result = new List<Collider>();
        if (mainFloor.enabled) result.Add(mainFloor);
        if (TryGetComponent<FactoryV46Production>(out var v46))
        {
            foreach (var floor in v46.floors)
            {
                if (!floor.GetComponent<ForkliftDrivableFloor>()) floor.gameObject.AddComponent<ForkliftDrivableFloor>();
                result.Add(floor);
            }
        }
        result.AddRange(driveFloors);
        return result.ToArray();
    }

    public static FactoryReceivingYard Install(FactoryInteriorArt art)
    {
        if(!art)return null;
        var existing=art.GetComponent<FactoryReceivingYard>(); if(existing)return existing;
        if (art.TryGetComponent<FactoryV46Production>(out var v46Layout)) return InstallV46(art, v46Layout);
        // The authored module has its own wall cut. Scenes without it keep the original receiving wall.
        bool hasClerestory = false;
        foreach (var child in art.GetComponentsInChildren<Transform>(false))
            if (child.name == "North clerestory above Dock_Shutter.003")
            {
                hasClerestory = true;
                break;
            }
        var wallMesh = hasClerestory
            ? Resources.Load<Mesh>("FactoryReceiving/ReceivingWallTwo_Clerestory93")
            : Resources.Load<Mesh>("FactoryReceiving/ReceivingWallTwo");
        var a=Resources.Load<Mesh>("FactoryReceiving/ReceivingFrameA");
        var b=Resources.Load<Mesh>("FactoryReceiving/ReceivingFrameB");
        var la=Resources.Load<Mesh>("FactoryReceiving/ReceivingLeafA");
        var lb=Resources.Load<Mesh>("FactoryReceiving/ReceivingLeafB");
        if(!wallMesh||!a||!b||!la||!lb){Debug.LogError("Receiving door meshes are missing; run Tools/CarFactory/Generate Receiving Door Meshes.");return null;}
        MeshFilter wall=null,fa=null,fb=null,sa=null,sb=null; BoxCollider wc=null;
        foreach(var t in art.GetComponentsInChildren<Transform>(true))
        {
            if(t.name=="Rear_Wall_Side.003")wall=t.GetComponent<MeshFilter>();
            if(t.name=="Tile_WarehouseProps_088")fa=t.GetComponent<MeshFilter>();
            if(t.name=="Tile_WarehouseProps_093")fb=t.GetComponent<MeshFilter>();
            if(t.name=="Dock_Shutter.002" && t.GetComponent<Renderer>() && t.GetComponent<Renderer>().bounds.center.z>40)sa=t.GetComponent<MeshFilter>();
            if(t.name=="Dock_Shutter.003" && t.GetComponent<Renderer>() && t.GetComponent<Renderer>().bounds.center.z>40)sb=t.GetComponent<MeshFilter>();
            if(t.name=="Receiving wall right")wc=t.GetComponent<BoxCollider>();
        }
        if(!wall||!fa||!fb||!sa||!sb||!wc){Debug.LogError("Receiving geometry is incomplete.");return null;}
        var yard=art.gameObject.AddComponent<FactoryReceivingYard>();
        yard.wall=wall;yard.frameA=fa;yard.frameB=fb;yard.wallCollider=wc;
        yard.wallOriginal=wall.sharedMesh;yard.frameAOriginal=fa.sharedMesh;yard.frameBOriginal=fb.sharedMesh;
        yard.wallColliderWasEnabled=wc.enabled; var bounds=wc.bounds;
        yard.generated=new GameObject("ReceivingYardRuntime").transform; yard.generated.SetParent(art.transform,true);
        wall.sharedMesh=wallMesh;fa.sharedMesh=a;fb.sharedMesh=b;wc.enabled=false;
        yard.doors[0]=yard.MakeDoor(fa,sa,la,Vector3.left*14.5f);
        yard.doors[1]=yard.MakeDoor(fa,sa,la,Vector3.zero);
        yard.doors[2]=yard.MakeDoor(fb,sb,lb,Vector3.zero);
        // Three 5.9m clear apertures; retain the original wall above and between openings.

        float[] edges={bounds.min.x,82.05f,87.95f,90.05f,95.95f,bounds.max.x};
        for(int i=0;i<edges.Length;i+=2) if(edges[i+1]>edges[i]) yard.Box("ReceivingWall",new Vector3((edges[i]+edges[i+1])*.5f,bounds.center.y,bounds.center.z),new Vector3(edges[i+1]-edges[i],bounds.size.y,bounds.size.z),null,false);
        float top=4.14f;
        if(bounds.max.y>top)yard.Box("ReceivingWallUpper",new Vector3(bounds.center.x,(top+bounds.max.y)*.5f,bounds.center.z),new Vector3(bounds.size.x,bounds.max.y-top,bounds.size.z),null,false);
        var floor=art.building!=null&&art.building.floor!=null?art.building.floor.GetComponent<Renderer>():null;
        bool v46 = art.GetComponent<FactoryV46Production>();
        yard.Box("North Yard Surface",new Vector3(77.5f,-.50f,75f),new Vector3(75f,.18f,60f),floor?floor.sharedMaterial:null,true);
        if (!v46)
        {
        yard.Box("Warehouse East Floor",new Vector3(94.5f,-.50f,12.5f),new Vector3(5f,.18f,65f),floor?floor.sharedMaterial:null,true);
        // A level route connects the existing south yard to the in-factory road.
        yard.Box("DispatchRoadCollider",new Vector3(65f,-.50f,-42.5f),new Vector3(32f,.18f,45f),floor?floor.sharedMaterial:null,false);
        yard.Box("DispatchRoadSurface",new Vector3(65f,-.50f,-24.25f),new Vector3(32f,.18f,8.5f),floor?floor.sharedMaterial:null,true);
        }
        var wallRenderer=wall.GetComponent<Renderer>();
        yard.Box("North Yard Screen",new Vector3(90f,2.1f,70f),new Vector3(20f,5f,.3f),wallRenderer?wallRenderer.sharedMaterial:null,true);
        yard.Box("Inbound Yard Screen",new Vector3(78.5f,2.1f,70f),new Vector3(3.2f,5f,.3f),wallRenderer?wallRenderer.sharedMaterial:null,true);
        yard.Box("Vehicle Yard Screen",new Vector3(68.5f,2.1f,70f),new Vector3(17f,5f,.3f),wallRenderer?wallRenderer.sharedMaterial:null,true);
        yard.Box("DispatchHandoffScreen",new Vector3(63f,2.1f,-41.5f),new Vector3(.3f,5f,19f),wallRenderer?wallRenderer.sharedMaterial:null,true);
        return yard;
    }
    static FactoryReceivingYard InstallV46(FactoryInteriorArt art, FactoryV46Production layout)
    {
        var yard = art.gameObject.AddComponent<FactoryReceivingYard>();
        for (int i = 0; i < yard.doors.Length; i++)
        {
            var leaf = layout.receivingLeaves[i];
            yard.doors[i] = new Door
            {
                shutter = leaf, inset = leaf, shutterClosed = leaf.position, insetClosed = leaf.position,
                center = leaf.GetComponent<BoxCollider>().bounds.center
            };
        }
        return yard;
    }

    void Box(string name,Vector3 pos,Vector3 size,Material material,bool visible)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube); go.name=name;go.transform.SetParent(generated,true);
        go.transform.SetPositionAndRotation(pos,Quaternion.identity);go.transform.localScale=size;
        var renderer=go.GetComponent<Renderer>();renderer.enabled=visible;if(material)renderer.sharedMaterial=material;
        if(name=="North Yard Surface" || name=="Warehouse East Floor" || name=="DispatchRoadCollider")
        { go.AddComponent<ForkliftDrivableFloor>();driveFloors.Add(go.GetComponent<Collider>()); }
    }
    Door MakeDoor(MeshFilter frame,MeshFilter shutter,Mesh leafMesh,Vector3 offset)
    {
        var leaf=Instantiate(frame.gameObject,frame.transform.parent);leaf.name="ReceivingShutterLeaf";leaf.GetComponent<MeshFilter>().sharedMesh=leafMesh;
        var bladeCollider=leaf.GetComponent<BoxCollider>(); if(!bladeCollider)bladeCollider=leaf.AddComponent<BoxCollider>();
        var leafBounds=leafMesh.bounds; bladeCollider.center=leafBounds.center;
        bladeCollider.size=new Vector3(Mathf.Max(.08f,leafBounds.size.x),Mathf.Max(.08f,leafBounds.size.y),Mathf.Max(.08f,leafBounds.size.z));
        leaf.transform.position+=offset;leaf.transform.SetParent(generated,true);
        Transform doorShutter;
        if(offset==Vector3.zero) doorShutter=shutter.transform;
        else
        {
            var frameCopy=Instantiate(frame.gameObject,frame.transform.parent);frameCopy.name="ReceivingDoorFrame";frameCopy.transform.position+=offset;frameCopy.transform.SetParent(generated,true);
            var copy=Instantiate(shutter.gameObject,shutter.transform.parent);copy.name="ReceivingShutter";copy.transform.position+=offset;copy.transform.SetParent(generated,true);doorShutter=copy.transform;
        }
        return new Door { shutter=doorShutter,inset=leaf.transform,shutterClosed=doorShutter.position,insetClosed=leaf.transform.position,center=shutter.GetComponent<Renderer>().bounds.center+offset };
    }
    void Update()
    {
        for(int i=0;i<doors.Length;i++)
        {
            var door=doors[i]; if(door==null)continue;
            bool hold=door.requested||Occupied(door.center);
            float next = Mathf.MoveTowards(door.amount, hold ? 4.5f : 0f, 3.5f * Time.deltaTime);
            if (next == door.amount) continue;
            door.amount = next;
            door.shutter.position=door.shutterClosed+Vector3.up*door.amount;
            if (door.inset != door.shutter)
                door.inset.position = door.insetClosed + Vector3.up * door.amount;
        }
    }
    bool Occupied(Vector3 center)
    {
        int count=Physics.OverlapBoxNonAlloc(center,new Vector3(3f,2.5f,1.6f),overlaps,Quaternion.identity,~0,QueryTriggerInteraction.Ignore);
        if (count >= overlaps.Length) return true;
        for (int i = 0; i < count; i++)
            if (FactoryDispatchShutter.IsTraffic(overlaps[i])) return true;
        return false;
    }

    void OnDestroy()
    {
        if(wall)wall.sharedMesh=wallOriginal;if(frameA)frameA.sharedMesh=frameAOriginal;if(frameB)frameB.sharedMesh=frameBOriginal;
        if(wallCollider)wallCollider.enabled=wallColliderWasEnabled;
        if(generated)Destroy(generated.gameObject);
        for(int i=0;i<doors.Length;i++)if(doors[i]!=null&&doors[i].shutter)doors[i].shutter.position=doors[i].shutterClosed;
    }
}




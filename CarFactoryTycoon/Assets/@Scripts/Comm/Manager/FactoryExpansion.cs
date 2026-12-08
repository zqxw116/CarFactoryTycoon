using System;
using UnityEngine;

/// <summary>The building footprint grows with unlocked rows; future floor and props do not exist visually.</summary>
[DefaultExecutionOrder(-100)]
public sealed class FactoryExpansion : MonoBehaviour
{
    [Serializable] public struct Prop { public GameObject root; public float minZ; public bool authoredActive; }
    public ProductionProgression progression;
    public MeshFilter floor;
    public MeshCollider floorCollider;
    public Mesh finishedFloor;
    public Transform[] walls;
    public Transform[] wallCaps;
    public Prop[] props;
    public UnityEngine.AI.NavMeshObstacle futureArea;
    public float minX=22,maxX=92,maxZ=45,finalMinZ=-20;
    [SerializeField] int visiblePrefix=1;
    Mesh temporaryFloor;
    FactoryProductionFence productionFence;
    float warehouseMinZ;
    float deliveryMinZ;
    public int VisiblePrefix => visiblePrefix;
    public Bounds ActiveBounds => GetBoundsForPrefix(visiblePrefix);
    public event Action<Bounds> BoundsChanged;

    void Awake(){if(progression!=null)ApplyPrefix(progression.prototypeMode?progression.processes.Length:progression.HiredPrefix);}
    public Bounds GetBoundsForPrefix(int prefix)
    {
        int count=progression.processes.Length;
        int i=Mathf.Clamp(prefix-1,0,count-1);
        float bottom=prefix>=count?finalMinZ:25f-9f*progression.processes[i].row;
        if (productionFence != null)
            bottom = Mathf.Max(finalMinZ, Mathf.Min(bottom, warehouseMinZ, productionFence.RowEdge(i), deliveryMinZ));
        return new Bounds(new Vector3((minX+maxX)*.5f,2.8f,(bottom+maxZ)*.5f),new Vector3(maxX-minX,6.4f,maxZ-bottom));
    }
    public void ApplyProductionArea(int prefix, Vector3 deliveryPoint, PrototypeServicesInteraction services)
    {
        if (FirstProductionLoop.IsBlenderScenario(gameObject.scene.name))
        {
            ApplyPrefix(prefix);
            return;
        }
        if (productionFence == null)
        {
            productionFence = gameObject.AddComponent<FactoryProductionFence>();
            productionFence.Initialize(this);
            foreach (Transform wall in walls)
                if (wall != null && wall.GetComponent<Collider>() == null)
                    wall.gameObject.AddComponent<BoxCollider>();
        }

        Vector3 desk = services.warehousePost.position;
        Vector3 loading = services.supply.LoadPoint;
        const float aisleClearance = 3f;
        warehouseMinZ = Mathf.Min(desk.z, loading.z) - aisleClearance;
        // A buffered outlet can already be on the return bend of the next row.
        // Reserve its loaded-forklift apron before placing walls or carving navigation.
        deliveryMinZ = deliveryPoint.z - FactoryProductionFence.DeliveryClearance;
        ApplyPrefix(prefix);
        float aisleX = Mathf.Min(desk.x, loading.x) - aisleClearance;
        var fleet = FindFirstObjectByType<FactoryForkliftTransport>();
        if (fleet != null) aisleX = Mathf.Min(aisleX, fleet.RoadWestEdge);
        productionFence.SetOpenArea(visiblePrefix, deliveryPoint, aisleX);
    }

    /// <summary>Presentation only. Does not hire workers, modify contracts or write the production save.</summary>
    public void ApplyPrefix(int prefix)
    {
        if(progression==null||floor==null)return;
        visiblePrefix=progression.prototypeMode && productionFence == null?progression.processes.Length:Mathf.Clamp(prefix,1,progression.processes.Length);
        var b=ActiveBounds;float bottom=b.min.z;
        bool complete=visiblePrefix==progression.processes.Length;
        if(complete || productionFence != null) floor.sharedMesh=finishedFloor;
        else
        {
            if(temporaryFloor==null){temporaryFloor=new Mesh{name="Active factory floor"};temporaryFloor.hideFlags=HideFlags.DontSave;}
            temporaryFloor.Clear();
            var t=floor.transform;float y=t.position.y;
            temporaryFloor.vertices=new[]{t.InverseTransformPoint(new Vector3(minX,y,bottom)),t.InverseTransformPoint(new Vector3(minX,y,maxZ)),t.InverseTransformPoint(new Vector3(maxX,y,maxZ)),t.InverseTransformPoint(new Vector3(maxX,y,bottom))};
            temporaryFloor.triangles=new[]{0,1,2,0,2,3};
            temporaryFloor.uv=new[]{new Vector2(0,(bottom-finalMinZ)/(maxZ-finalMinZ)),new Vector2(0,1),new Vector2(1,1),new Vector2(1,(bottom-finalMinZ)/(maxZ-finalMinZ))};
            temporaryFloor.RecalculateNormals();temporaryFloor.RecalculateBounds();floor.sharedMesh=temporaryFloor;
        }
        if(floorCollider!=null)floorCollider.sharedMesh=floor.sharedMesh;
        foreach(var prop in props)if(prop.root!=null)prop.root.SetActive(prop.authoredActive&&prop.minZ>=bottom-.01f);
        for(int i=0;i<4;i++)
        {
            bool horizontal=i<2;
            var center=horizontal?new Vector3(b.center.x,-.405f,i==0?maxZ:bottom):new Vector3(i==2?minX:maxX,-.405f,b.center.z);
            var size=horizontal?new Vector3(b.size.x,1.2f,.22f):new Vector3(.22f,1.2f,b.size.z);
            if(walls!=null&&i<walls.Length&&walls[i]!=null){walls[i].gameObject.SetActive(productionFence == null);walls[i].position=center+Vector3.up*.6f;walls[i].localScale=size;}
            if(wallCaps!=null&&i<wallCaps.Length&&wallCaps[i]!=null){wallCaps[i].gameObject.SetActive(productionFence == null);wallCaps[i].position=center+Vector3.up*1.21f;wallCaps[i].localScale=new Vector3(size.x+.03f,.08f,size.z+.03f);}
        }
        if(futureArea!=null)
        {
            float depth=Mathf.Max(0,bottom-finalMinZ);
            futureArea.gameObject.SetActive(productionFence == null && depth>.01f);
            futureArea.transform.position=new Vector3(b.center.x,0,finalMinZ+depth*.5f-.25f);
            futureArea.size=new Vector3(b.size.x+4,8,depth+.5f);
        }
        BoundsChanged?.Invoke(b);
    }
    public Transform authoredDispatchDoor;
    Transform outboundDoor;

    public Transform OpenOutboundDoor()
    {
        if (FirstProductionLoop.IsBlenderScenario(gameObject.scene.name)) return authoredDispatchDoor;
        if (productionFence != null && authoredDispatchDoor != null) return authoredDispatchDoor;
        if (outboundDoor != null) return authoredDispatchDoor != null ? authoredDispatchDoor : outboundDoor;
        var b = ActiveBounds;
        float y = floor != null ? floor.transform.position.y : -.405f;
        outboundDoor = new GameObject("MainOutboundDoor").transform;
        outboundDoor.SetParent(transform, false);
        outboundDoor.position = new Vector3(b.center.x, y, b.min.z);
        const float opening = 5.5f;
        float sideWidth = (b.size.x - opening) * .5f;
        if (walls != null && walls.Length > 1 && walls[1] != null)
        {
            var wall = walls[1];
            var cap = wallCaps != null && wallCaps.Length > 1 ? wallCaps[1] : null;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var segment = GameObject.CreatePrimitive(PrimitiveType.Cube);
                segment.name = "OutboundDoorSideWall";
                segment.transform.SetParent(outboundDoor, false);
                segment.transform.localPosition = new Vector3(sign * (opening + sideWidth) * .5f, .6f, 0);
                segment.transform.localScale = new Vector3(sideWidth, 1.2f, .22f);
                if (wall.TryGetComponent<Renderer>(out var original))
                    segment.GetComponent<Renderer>().sharedMaterial = original.sharedMaterial;
            }
            wall.gameObject.SetActive(false);
            if (cap != null) cap.gameObject.SetActive(false);
        }
        if (authoredDispatchDoor != null) return authoredDispatchDoor;
        // Keep the yard road level with the interior floor where the perimeter opens.
        var apron = GameObject.CreatePrimitive(PrimitiveType.Cube);
        apron.name = "OutboundApron";
        apron.transform.SetParent(outboundDoor, false);
        apron.transform.localPosition = new Vector3(0, -.09f, -4f);
        apron.transform.localScale = new Vector3(opening + 1f, .18f, 8f);
        if (floor != null && floor.TryGetComponent<Renderer>(out var floorRenderer))
            apron.GetComponent<Renderer>().sharedMaterial = floorRenderer.sharedMaterial;
        return outboundDoor;
    }

    void OnDestroy(){if(temporaryFloor!=null){if(Application.isPlaying)Destroy(temporaryFloor);else DestroyImmediate(temporaryFloor);}}
}

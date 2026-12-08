using System;
using System.Collections.Generic;
using UnityEngine;

// Runtime setup. Called once after the normal receiving rig is created, using
// three unmodified model copies captured before the first rig re-parents its parts.
internal static class WarehouseFleetBootstrap
{
    static readonly string[] Derivatives = { "010", "012", "013", "015", "016", "019", "021" };
    internal static bool AssetsReady(bool requireLegacyRacks = true)
    {
        if (!Resources.Load<GameObject>("FactoryWarehouse/WarehouseCardboard")) return false;
        if (!requireLegacyRacks) return true;
        foreach (var id in Derivatives)
            if (!Resources.Load<Mesh>("FactoryWarehouse/DerivedRackVisuals/Tile_WarehouseProps_" + id + "_RackCleared")) return false;
        return true;
    }
    internal static WarehouseFleet Install(FactoryInteriorArt art, FactoryLiftRig line, FactoryLiftRig first, Transform[] rawModels,
        FactoryReceivingYard yard, Func<uint> beginInbound, Action<uint> completeInbound, Action<uint> cancelInbound)
    {
        if (!art || line == null || first == null || rawModels == null || yard == null) return null;
        var productionLayout = art.GetComponent<FactoryV46Production>();
        bool v46 = productionLayout;
        int warehouseCount = v46 ? 2 : 4;
        if (rawModels.Length != warehouseCount - 1 || !AssetsReady(!v46)) return null;
        var prefab=Resources.Load<GameObject>("FactoryWarehouse/WarehouseCardboard");
        var mainFloor=art.building && art.building.floor ? art.building.floor.GetComponent<Collider>() : null;
        if(!mainFloor){Debug.LogError("Warehouse main floor is missing");return null;}
        for(int i=0;i<3;i++)
        {
            var door=yard.GetDoor(i);
            if(door==null || !door.inset || !door.inset.GetComponent<Collider>()){Debug.LogError("Warehouse shutter is missing: "+i);return null;}
        }
        for(int i=0;i<rawModels.Length;i++)if(!rawModels[i]){Debug.LogError("Warehouse rig model is missing");return null;}
        if (prefab.GetComponentsInChildren<Collider>(true).Length != 1 || !prefab.GetComponent<BoxCollider>() || !prefab.GetComponent<MeshFilter>() || !prefab.GetComponent<Renderer>())
        { Debug.LogError("Warehouse cardboard prefab must have one root box collider, mesh and renderer."); return null; }
        bool hadVisuals=art.GetComponent<WarehouseRackVisuals>();
        bool hadLayout=art.GetComponent<WarehouseRackLayout>();
        WarehouseRackVisuals visuals = null;
        WarehouseRackLayout layout = null;
        if (!v46)
        {
            visuals = WarehouseRackVisuals.Install(art.transform);
            if (!visuals) return null;
            layout = WarehouseRackLayout.Install(art.transform);
            if (!layout) { if (!hadVisuals) UnityEngine.Object.Destroy(visuals); return null; }
        }
        var slots=WarehouseFleet.FindSlots(art.transform);
        int expected = v46 ? 144 : 48;
        if (slots.Length != expected)
        {
            Debug.LogError("Warehouse slots: expected " + expected + ", got " + slots.Length);
            if(!hadLayout) UnityEngine.Object.Destroy(layout);
            if(!hadVisuals) UnityEngine.Object.Destroy(visuals);
            return null;
        }
        var root=new GameObject("Warehouse_Background_Fleet").transform; root.SetParent(art.transform,false);
        var poolRoot=new GameObject("Warehouse_Box_Pool").transform; poolRoot.SetParent(root,false);
        var free=new Queue<Transform>();
        for(int i=0;i<slots.Length+8;i++)
        {
            var box=UnityEngine.Object.Instantiate(prefab,poolRoot).transform;
            box.name="Warehouse_Box_"+(i+1).ToString("00"); box.gameObject.SetActive(false); free.Enqueue(box);
        }
        Func<Transform> acquire=()=>free.Count>0?free.Dequeue():null;
        Action<Transform> release=box=>{ if(!box)return; box.gameObject.SetActive(false);box.SetParent(poolRoot,true);free.Enqueue(box); };
        var initial=new Transform[slots.Length];
        for(int i=0;i<slots.Length;i++)
        {
            if(i%4!=0)continue;
            var box=acquire();box.gameObject.SetActive(true);SetBase(box,slots[i].Point);initial[i]=box;
        }
        var positions = v46
            ? new[] {new Vector3(76f, first.Floor, 76f), new Vector3(110f, first.Floor, 76f)}
            : new[] {new Vector3(76f, first.Floor, 76f), new Vector3(76f, first.Floor, 88f),
                new Vector3(110f, first.Floor, 76f), new Vector3(110f, first.Floor, 88f)};
        var names = v46 ? new[] {"Forklift_Inbound_01", "Forklift_Outbound_01"} :
            new[] {"Forklift_Inbound_01", "Forklift_Inbound_02", "Forklift_Outbound_01", "Forklift_Outbound_02"};
        int inboundCount = warehouseCount / 2;
        var rigs = new FactoryLiftRig[warehouseCount];
        rigs[0] = first;
        first.Body.name = names[0];
        first.Body.SetPositionAndRotation(positions[0],Quaternion.Euler(0,270f,0));
        for(int i=1;i<rigs.Length;i++)
        {
            var model=rawModels[i-1];model.name=v46 ? names[i] + " Geometry" : names[i];
            model.position=positions[i]; // Preserve the FBX import axes until the rig has been constructed.
            var obstacle=new GameObject(names[i]+"_Collider").transform; obstacle.SetParent(root,false);
            obstacle.SetPositionAndRotation(positions[i],model.rotation);obstacle.gameObject.AddComponent<BoxCollider>();
            rigs[i]=new FactoryLiftRig(art.transform,model,obstacle); rigs[i].Body.name=names[i];
            rigs[i].Body.SetPositionAndRotation(positions[i],Quaternion.Euler(0,i<inboundCount?270f:0f,0));
        }
        var floors=yard.GetDriveFloors(mainFloor);
        if(floors==null) { Debug.LogError("Warehouse floor collider is missing"); return null; }
        var gateAdapters=new WarehouseDoorGate[3];
        for(int i=0;i<3;i++)
        {
            var go=new GameObject("WarehouseGate_"+(i+1));go.transform.SetParent(root,false);
            gateAdapters[i]=go.AddComponent<WarehouseDoorGate>();gateAdapters[i].Initialize(yard.GetDoor(i));
            if(!gateAdapters[i].CanOpen){Debug.LogError("Shutter collider missing: "+i);return null;}
        }
        var traffic=root.gameObject.AddComponent<ForkliftTrafficCoordinator>();
        var network = WarehouseNavigationSetup.BuildWarehouseDraft(root.gameObject, floors, gateAdapters[0], gateAdapters[1],
            gateAdapters[2], first.Floor, v46, productionLayout ? productionLayout.RejectRoadX : 25.15f);
        line.ConfigureNavigation(network,traffic);
        for(int i=0;i<rigs.Length;i++)rigs[i].ConfigureNavigation(network,traffic);
        traffic.RegisterPrivateBay(line.Body.GetInstanceID(),new Vector3(45f,line.Floor,90f));
        for(int i=0;i<rigs.Length;i++)traffic.RegisterPrivateBay(rigs[i].Body.GetInstanceID(),positions[i]);
        var inboundLeases=new WarehouseDoorLeases();var outboundLeases=new WarehouseDoorLeases();
        var fleet = new WarehouseFleet.Worker[warehouseCount];
        for (int i = 0; i < fleet.Length; i++)
        {
            bool inbound = i < inboundCount;var door=yard.GetDoor(inbound?1:2);var center=door.center; center.y=rigs[i].Floor;
            fleet[i]=new WarehouseFleet.Worker {
                Rig=rigs[i],Door=door,DoorLeases=inbound?inboundLeases:outboundLeases,Inbound=inbound,
                InsideWarehouse=false,Inside=new Vector3(center.x,center.y,47f),Outside=new Vector3(center.x,center.y,61f),
                Hidden=positions[i],HiddenFacing=inbound?Vector3.left:Vector3.forward,Clear=v46 ? new Vector3(77f,center.y,44.4f) : new Vector3(inbound?77f:94f,center.y,inbound?38f:39f),AcquireExternalBox=acquire,ReturnExternalBox=release,
                BeginInbound=inbound?beginInbound:null,CompleteInbound=inbound?completeInbound:null,CancelInbound=inbound?cancelInbound:null
            };
            if (v46)
            {
                fleet[i].SharedTransit &= ~ForkliftTrafficCoordinator.EastSpine;
                fleet[i].ClearRetreatMeters = 2.1f;
            }
        }
        // Outbound rigs start outside, enter empty, and only then reserve an occupied slot.
        var runner=root.gameObject.AddComponent<WarehouseFleet>();
        runner.Initialize(poolRoot,slots,initial,fleet);
        return runner;
    }
    static void SetBase(Transform box,Vector3 point)
    {
        var b=box.GetComponent<Renderer>().bounds;box.position+=point-new Vector3(b.center.x,b.min.y,b.center.z);
    }
}


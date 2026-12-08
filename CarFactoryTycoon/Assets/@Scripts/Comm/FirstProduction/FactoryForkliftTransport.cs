using System.Collections;
using UnityEngine;

// The production lift carries the existing pooled vehicle. The receiving lift moves reusable cargo.
public sealed class FactoryForkliftTransport : MonoBehaviour
{
    FactoryLiftRig line, receiving;
    WarehouseFleet backgroundFleet;
    Transform staging;
    readonly Transform[] boxes = new Transform[3];
    Vector3 intake, rack, lineParking;
    float outerAisleX, frontAxleOffset;
    public float RoadWestEdge => outerAisleX - 3.5f;
    public string TransportStatus => cargoMissing ? "차량 외형 확인 대기" : line == null ? "지게차 준비 중" : line.Obstruction;
    ProductionDispatch owner;
    FactoryReceivingYard yard;
    FactoryDispatchShutter shipping;
    Transform lineBox;
    bool lineBusy, shippingHeld, cargoMissing;
    // Prototype values count supply-worker loading trips, not individual parts.
    [SerializeField] int initialSupplyLoads=12, loadsPerPallet=12, lowWaterLoads=6, maxSupplyLoads=24;
    InboundBatchGate supplyGate;
    public bool TryTakeSupplyLoad() => supplyGate == null || supplyGate.TryConsume();
    Coroutine haul, warehouse;
    uint receivingTicket;
    public int DeliveredLoads => line == null ? 0 : line.Trips;
    public int WarehouseMoves => receiving == null ? 0 : receiving.Trips;
    public int RackDeposits => backgroundFleet ? backgroundFleet.Deposits : 0;
    public int RackPickups => backgroundFleet ? backgroundFleet.Pickups : 0;
    public int StoredBoxes { get; private set; }
    public bool Available => line != null && owner == null && !lineBusy;

    public static FactoryForkliftTransport Install(FactoryInteriorArt art)
    {
        if (!art) return null;
        if (art.TryGetComponent<FactoryForkliftTransport>(out var existing)) return existing;
        Transform production = null, dock = null;
        Renderer box = null, pallet = null;
        foreach (var t in art.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("Forklift_drive.")) production = t;
            if (t.name.StartsWith("Receiving_Forklift_parked.")) dock = t;
            if (t.name == "Sealed_Supply_Crate.079") box = t.GetComponent<Renderer>();
            if (t.name.StartsWith("UW rack 02 | pallet 01-01") && t.GetComponent<Renderer>()) pallet = t.GetComponent<Renderer>();
        }
        bool v46 = art.TryGetComponent<FactoryV46Production>(out _);
        if (!production || !dock || (!v46 && (!box || !pallet))) return null;
        var fleet = art.gameObject.AddComponent<FactoryForkliftTransport>();
        Transform collision = art.transform.Find("Facility collision");
        Transform[] backgroundModels = null;
        if (WarehouseFleetBootstrap.AssetsReady(!v46))
        {
            backgroundModels = new Transform[v46 ? 1 : 3];
            for (int i=0;i<backgroundModels.Length;i++) { backgroundModels[i]=Instantiate(dock,art.transform); backgroundModels[i].SetPositionAndRotation(dock.position,dock.rotation); }
        }
        fleet.line = new FactoryLiftRig(art.transform, production, collision.Find("Forklift_Supply"));
        fleet.receiving = new FactoryLiftRig(art.transform, dock, collision.Find("Forklift_Dock"));
        fleet.lineParking = fleet.line.Body.position;
        // Match the rig's front-axle reference when laying out the loaded 3.2 m turns.
        int fronts=0;
        foreach(var tire in fleet.line.Body.GetComponentsInChildren<Renderer>())
            if(tire.name.Contains("Lift_tire_") && tire.name.Contains("tire_F"))
            { fleet.frontAxleOffset += fleet.line.Body.InverseTransformPoint(tire.transform.position).z; fronts++; }
        if(fronts>0)fleet.frontAxleOffset/=fronts;
        // Staging bays in front of the warehouse racks; their fixed shelves already carry stock.
        Vector3 origin = v46 ? new Vector3(85.3f, -.41f, 25f) : collision.Find("WarehouseRack_02").position;
        fleet.rack = new Vector3(origin.x - 6.3f, production.position.y, origin.z + 1.25f);
        fleet.intake = new Vector3(origin.x + 2.1f, production.position.y, origin.z + 4.8f);
        // Source Blender route runs at x=19.2 (world 76.2), west of the warehouse racks.
        fleet.outerAisleX = origin.x - 9.1f;
        // The export parks the receiving truck beyond the north gameplay railing.
        fleet.receiving.Body.SetPositionAndRotation(fleet.intake + new Vector3(-4.1f, 0, 0), Quaternion.LookRotation(Vector3.right));
        fleet.yard = FactoryReceivingYard.Install(art);
        fleet.shipping = art.dispatchDoor ? art.dispatchDoor.GetComponent<FactoryDispatchShutter>() : null;
        if (fleet.yard != null) fleet.supplyGate = new InboundBatchGate(fleet.initialSupplyLoads, fleet.loadsPerPallet, fleet.lowWaterLoads, fleet.maxSupplyLoads);
        fleet.staging = new GameObject("WarehouseStaging").transform;
        fleet.staging.SetParent(art.transform, false);
        if (!v46)
        {
        fleet.MakePallet(pallet, fleet.rack);
        fleet.MakePallet(pallet, fleet.intake);
        for (int i = 0; i < fleet.boxes.Length; i++)
        {
            var item = fleet.CopyMesh(box, "InboundCargo_" + (i + 1));
            fleet.boxes[i] = item;
            fleet.SetBase(item, fleet.StackPoint(fleet.intake, 0));
            item.gameObject.SetActive(i == 0);
        }
        fleet.lineBox = fleet.CopyMesh(box, "ReturnedSupplyCrate");
        fleet.lineBox.gameObject.SetActive(false);
        }
        if (fleet.yard != null && backgroundModels != null)
        {
            fleet.backgroundFleet=WarehouseFleetBootstrap.Install(art,fleet.line,fleet.receiving,backgroundModels,fleet.yard,
                () => fleet.supplyGate != null && fleet.supplyGate.TryBeginTrip(out uint ticket) ? ticket : 0,
                ticket => fleet.supplyGate?.CompleteTrip(ticket), ticket => fleet.supplyGate?.CancelTrip(ticket));
            if (fleet.backgroundFleet != null)
            {
                fleet.lineParking=new Vector3(45f,fleet.line.Floor,90f);
                fleet.line.Body.name="Forklift_VehicleDelivery";
                fleet.line.Body.SetPositionAndRotation(fleet.lineParking,Quaternion.Euler(0,180f,0));
                fleet.CompleteLineTrip(); // Establish verified stationary private-home state after placement.
            }
            if (fleet.backgroundFleet == null)
                foreach (var model in backgroundModels) if (model) Destroy(model.gameObject);
        }
        if (fleet.yard != null && fleet.backgroundFleet == null && !v46) fleet.warehouse=fleet.StartCoroutine(fleet.WarehouseCycle());
        return fleet;
    }

    Transform CopyMesh(Renderer source, string name)
    {
        var copy = new GameObject(name).transform;
        copy.SetParent(staging, false);
        copy.rotation = source.transform.rotation;
        copy.localScale = source.transform.lossyScale;
        copy.gameObject.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
        copy.gameObject.AddComponent<MeshRenderer>().sharedMaterials = source.sharedMaterials;
        return copy;
    }

    void SetBase(Transform item, Vector3 basePoint)
    {
        Bounds b = item.GetComponent<Renderer>().bounds;
        item.position += basePoint - new Vector3(b.center.x, b.min.y, b.center.z);
    }

    void MakePallet(Renderer source, Vector3 position) => SetBase(CopyMesh(source, "CargoPallet"), position);

    Vector3 StackPoint(Vector3 bay, int level) => bay + Vector3.up * (.14f + level * .72f);

    IEnumerator WarehouseCycle()
    {
        int previous=0;
        if(receiving.Body.position.z > 45.54f)
        {
            int nearest=0;float best=float.PositiveInfinity;
            for(int i=0;i<3;i++){float d=Mathf.Abs(yard.GetDoor(i).center.x-receiving.Body.position.x);if(d<best){best=d;nearest=i;}}
            var recoveryDoor=yard.GetDoor(nearest); recoveryDoor.requested=true;
            while(!recoveryDoor.Open)yield return null;
            var inside=recoveryDoor.center+Vector3.back*7f; inside.y=receiving.Floor;
            yield return receiving.Drive(inside,true,Vector3.forward);
            recoveryDoor.requested=false;
        }
        while (true)
        {
            if (supplyGate == null || !supplyGate.TryBeginTrip(out uint ticket))
            { yield return new WaitForSeconds(.25f); continue; }
            receivingTicket=ticket;
            int index=(WarehouseMoves+1)%boxes.Length;
            var item=boxes[index];
            var door=yard.GetDoor(WarehouseMoves%3);
            Vector3 center=door.center; center.y=receiving.Floor;
            Vector3 inside=center+Vector3.back*7f;
            Vector3 outside=center+Vector3.forward*8f;
            yield return receiving.Lift(0);
            yield return receiving.Drive(inside,false,Vector3.forward);
            door.requested=true;
            while(!door.Open) yield return null;
            yield return receiving.Drive(outside,false,Vector3.forward);
            item.gameObject.SetActive(true);
            item.SetParent(receiving.Fork,true);
            SetBase(item,receiving.Support+Vector3.up*.14f);
            receiving.Carry(item,item.GetComponent<MeshFilter>().sharedMesh.bounds);
            yield return receiving.Lift(.25f);
            yield return receiving.Drive(inside,true,Vector3.forward);
            door.requested=false;
            Vector3 direction=Vector3.right;
            yield return receiving.Drive(intake-direction*4.1f,false,direction);
            float reach=Vector3.ProjectOnPlane(receiving.Support-receiving.Body.position,Vector3.up).magnitude;
            yield return receiving.Drive(intake-direction*reach,false,direction);
            yield return receiving.Lift(0);
            receiving.ReleaseCargo(); item.SetParent(staging,true);
            SetBase(item,StackPoint(intake,0));
            boxes[previous].gameObject.SetActive(false); previous=index;
            StoredBoxes=1; receiving.Trips++; supplyGate.CompleteTrip(ticket); receivingTicket=0;
            yield return receiving.Drive(intake-direction*4.1f,true,direction);
        }
    }

    float LiftHeight(int level) => Mathf.Max(0, StackPoint(rack, level).y - (receiving.Floor + .14f));

    IEnumerator AccessBay(Vector3 bay, Vector3 direction, int level)
    {
        yield return receiving.Drive(bay - direction * 4.1f, false, direction);
        yield return receiving.Lift(LiftHeight(level));
        float reach = Vector3.ProjectOnPlane(receiving.Support - receiving.Body.position, Vector3.up).magnitude;
        yield return receiving.Drive(bay - direction * reach);
    }

    // Draft for capture-time cargo bounds. Child renderers are transformed directly into
    // vehicle local space; the root station trigger is intentionally never used.
    static bool TryGetVisibleCargoBounds(CarController car, out Bounds bounds, bool includeDolly = true)
    {
        bounds = default;
        bool found = false;
        foreach (var renderer in car.GetComponentsInChildren<Renderer>(false))
        {
            if (!renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                (!includeDolly && car.Dolly && renderer.transform.IsChildOf(car.Dolly.transform))) continue;
            if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer)) continue;
            if (renderer.GetComponentInParent<TMPro.TMP_Text>() != null) continue;
            var local = renderer.localBounds;
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                var corner = local.center + Vector3.Scale(local.extents, new Vector3(x, y, z));
                var point = car.transform.InverseTransformPoint(renderer.transform.TransformPoint(corner));
                if (!found) { bounds = new Bounds(point, Vector3.zero); found = true; }
                else bounds.Encapsulate(point);
            }
        }
        return found;
    }

    public bool TryTransport(ProductionDispatch outlet, CarController car)
    {
        if (!Available || !car || (TryGetComponent<FactoryV46Production>(out _) && !backgroundFleet)) return false;
        bool reject = car.TryGetComponent<ProductionContract>(out var promise) && promise.isCompleteVehicle &&
            TryGetComponent<FactoryV46Production>(out _);
        float bladeBottom,bladeTop;
        if (!TryGetVisibleCargoBounds(car, out var cargoBounds, !reject) || (backgroundFleet != null && (!car.GetComponent<BoxCollider>() || !car.Dolly || !TryBladeHeights(line,out bladeBottom,out bladeTop) || !HasDollyBase(car))))
        { cargoMissing = true; return false; }
        cargoMissing = false;
        owner = outlet;
        lineBusy = true;
        haul = StartCoroutine(backgroundFleet != null ? Transport(outlet, car, cargoBounds) : LegacyTransport(outlet, car, cargoBounds));
        return true;
    }

    public void Cancel(ProductionDispatch outlet)
    {
        if (owner != outlet) return;
        if (haul != null) StopCoroutine(haul);
        line?.CancelDrive();
        line?.RetainBayClaim(lineParking);
        load = null;
        if(shippingHeld && shipping != null){shipping.ReleaseHold();shippingHeld=false;}
        if(lineBox!=null)lineBox.gameObject.SetActive(false);
        line?.ReleaseCargo();
        if (TripTraffic && line != null) TripTraffic.CancelPendingOperation(line.Body.GetInstanceID());
        owner = null;
        haul = null;
        lineBusy = false;
        if (backgroundFleet != null && LineAtHome()) CompleteLineTrip();
        if(Application.isPlaying && gameObject.activeInHierarchy && isActiveAndEnabled && line != null && (backgroundFleet != null ? !LineAtHome() : line.Body.position.z < -23.5f))
        { lineBusy=true; haul=StartCoroutine(backgroundFleet != null ? RecoverLine() : LegacyRecoverLine()); }
    }

    ForkliftTrafficCoordinator TripTraffic => backgroundFleet ? backgroundFleet.GetComponent<ForkliftTrafficCoordinator>() : null;
    bool LineAtHome() { if(line==null || !line.Body)return false; var d=line.Body.position-lineParking; d.y=0; return d.sqrMagnitude<=.0009f && !line.HasActivePath; }
    const int LineOuter=ForkliftTrafficCoordinator.WestYard|ForkliftTrafficCoordinator.VehicleDoor;
    const int LineInner=ForkliftTrafficCoordinator.NorthHub|ForkliftTrafficCoordinator.WestSpine;
    IEnumerator AcquireLineTrip(bool egress=false) { int mask=ForkliftTrafficCoordinator.Production|LineOuter|LineInner;while(!TripTraffic.TryAcquireOperation(line.Body.GetInstanceID(),mask,egress)) yield return new WaitForSeconds(.25f); }
    IEnumerator ReleaseLineOperation(int mask) { while(!TripTraffic.ReleaseOperationWhenClear(line.Body.GetInstanceID(),mask))yield return new WaitForSeconds(.25f); }
    void CompleteLineTrip() { if(TripTraffic && LineAtHome() && TripTraffic.ReleaseOperationWhenClear(line.Body.GetInstanceID(),ForkliftTrafficCoordinator.Production)) TripTraffic.ReleaseTransitAtPrivateHome(line.Body.GetInstanceID(),lineParking); }
    IEnumerator Transport(ProductionDispatch outlet, CarController car, Bounds cargoBounds)
    {
        var layout = GetComponent<FactoryV46Production>();
        bool v46Reject = layout && car.TryGetComponent<ProductionContract>(out var promise) && promise.isCompleteVehicle;
        var westClear = v46Reject ? new Vector3(layout.RejectRoadX, line.Floor, 40f) : new Vector3(77f, line.Floor, 38f);
        // Claim the destination and the connected gate/hub route while still parked.
        // An ingress waiting outside a door must not hold the resource an egress needs.
        while(!line.TryClaimBay(lineParking,Vector3.forward))yield return new WaitForSeconds(.25f);

        yield return AcquireLineTrip();
        var vehicleDoor=yard.GetDoor(0);
        Vector3 inside=new Vector3(70.5f,line.Floor,47f);
        Vector3 outside=new Vector3(70.5f,line.Floor,61f);
        vehicleDoor.requested=true;
        yield return line.Drive(outside,false,Vector3.back);
        while(!vehicleDoor.Open)yield return null;
        yield return line.Drive(inside,false,Vector3.back);
        yield return ReleaseLineOperation(ForkliftTrafficCoordinator.WestYard);
        yield return line.Drive(westClear,false,Vector3.back);
        // The west reject route stays inside production after this clear waypoint.
        // Return the north hub to warehouse work before driving south to pickup.
        if (v46Reject) yield return ReleaseLineOperation(ForkliftTrafficCoordinator.Transit);
        else TripTraffic.ReleaseOperationWhenClear(line.Body.GetInstanceID(), ForkliftTrafficCoordinator.VehicleDoor);

        vehicleDoor.requested=false;
        Vector3 origin=car.transform.position;
        Vector3 forward=Vector3.ProjectOnPlane(car.transform.forward,Vector3.up).normalized;
        Vector3 side=Vector3.Cross(Vector3.up,forward).normalized;
        if(side.z>.1f || (Mathf.Abs(side.z)<=.1f && side.x<0f))side=-side;
        float reach=Vector3.ProjectOnPlane(line.Support-line.Body.position,Vector3.up).magnitude;
        Vector3 approach=origin+side*(v46Reject ? 6.8f : 11f);
        GetComponentInChildren<FactoryGuardExit>(true)?.Open(origin,approach);
        float groundLift; if(!TryVehicleGroundLift(line,out groundLift)){cargoMissing=true;outlet.AbortForkliftDelivery();yield break;}
        yield return LiftSafely(line,groundLift);
        var road=new Vector3(outerAisleX,line.Floor,approach.z);
        var dock=origin+side*(reach+.45f); dock.y=line.Floor; approach.y=line.Floor;
        var dockStage=dock+side*3f;
        if (!v46Reject)
        {
            line.SetProductionPickupAnchors(road,approach,dock,-side);
            yield return line.Drive(road,false,-side);
        }
        yield return line.Drive(approach,false,-side);
        yield return ReleaseLineOperation(ForkliftTrafficCoordinator.Transit);
        line.SetPickupContact(car.GetComponent<BoxCollider>());
        yield return line.DriveDock(dockStage,false,-side);
        yield return line.DriveDock(dock,false,-side);
        float bladeBottom, bladeTop;
        if (!TryBladeHeights(line, out bladeBottom, out bladeTop))
        { cargoMissing=true; Debug.LogError("Vehicle pickup has no verified blade geometry."); outlet.AbortForkliftDelivery(); yield break; }
        float supportBottom=float.PositiveInfinity;
        if (v46Reject)
            supportBottom = car.transform.TransformPoint(new Vector3(0f, cargoBounds.min.y, 0f)).y;
        else if (car.Dolly != null)
            foreach (var part in car.Dolly.GetComponentsInChildren<Renderer>())
                if (part.enabled && part.name == "Base") supportBottom = Mathf.Min(supportBottom, part.bounds.min.y);
        if(float.IsPositiveInfinity(supportBottom) || supportBottom < bladeTop-.002f)
        { cargoMissing=true; Debug.LogError("Vehicle pickup has no clear dolly support surface."); outlet.AbortForkliftDelivery(); yield break; }
        float contact=line.CurrentLiftHeight+supportBottom-bladeTop;
        yield return LiftSafely(line,contact);
        if (v46Reject && car.Dolly) car.Dolly.DetachInPlace();
        load=car;loadOffset=line.Fork.InverseTransformPoint(car.transform.position);
        loadRotation=Quaternion.Inverse(line.Fork.rotation)*car.transform.rotation;
        line.Carry(car.transform,cargoBounds);
        yield return LiftSafely(line,contact+.38f);
        yield return line.DriveDock(dockStage,true,-side);
        yield return line.DriveDock(approach,true,-side);
        car.LeaveLine();
        while (!line.TryClaimBay(lineParking, Vector3.forward)) yield return new WaitForSeconds(.25f);
        if (v46Reject)
        {
            layout.DefectClearOfLine(car);
            yield return line.Drive(new Vector3(layout.RejectRoadX, line.Floor, -16.8f), false, Vector3.forward);
            yield return line.Drive(new Vector3(layout.RejectRoadX, line.Floor, 40f), false, Vector3.forward);
            yield return AcquireLineTrip(true);
        }
        else
        {
            yield return AcquireLineTrip(true);
            var returnEast = new Vector3(50f, line.Floor, 27.98f);
            float spineX = layout ? 75.05f : 76.2f;
            var returnRoad = new Vector3(spineX, line.Floor, 30.4f);
            var returnTransition = new Vector3(spineX, line.Floor, 37f);
            var returnClear = new Vector3(spineX, line.Floor, layout ? 40.5f : 40f);
            line.SetProductionReturnAnchors(returnEast, returnRoad, returnTransition, returnClear, inside);
            yield return line.Drive(returnEast, false, Vector3.right);
            yield return line.Drive(returnRoad, false, Vector3.forward);
            yield return line.Drive(returnTransition, false, Vector3.forward);
            yield return line.Drive(returnClear, false, Vector3.forward);
            if (!layout) yield return ReleaseLineOperation(ForkliftTrafficCoordinator.Production);
        }
        vehicleDoor.requested=true;
        yield return line.Drive(inside,false,Vector3.forward);
        if (layout) yield return ReleaseLineOperation(ForkliftTrafficCoordinator.Production);
        while(!vehicleDoor.Open)yield return null;
        yield return line.Drive(outside, false, Vector3.forward);
        TripTraffic.ReleaseOperationWhenClear(line.Body.GetInstanceID(), LineInner);
        yield return line.Drive(lineParking, false, Vector3.forward);
        line.MarkBayArrived(lineParking);
        vehicleDoor.requested=false;
        if(!TryVehicleGroundLift(line,out groundLift)){cargoMissing=true;outlet.AbortForkliftDelivery();yield break;}
        yield return LiftSafely(line,groundLift);
        UpdateLoad();load=null;line.ReleaseCargo();line.Trips++;
        line.ClearProductionPickupAnchors();
        owner=null;
        outlet.FinishForkliftDelivery(car);
        CompleteLineTrip();
        lineBusy=false;haul=null;
    }
    internal static bool TryBladeHeights(FactoryLiftRig rig,out float bottom,out float top)
    {
        bottom=float.PositiveInfinity;top=float.NegativeInfinity;
        foreach(var g in rig.Fork.GetComponentsInChildren<ForkliftForkGeometry>(false))
        {
            var r=g.GetComponent<Renderer>();if(!g.IsValid(r))continue;
            foreach(var part in g.parts)
            {
                if(!part.bladeOnly)continue;
                var b=part.localBounds;
                for(int i=0;i<8;i++)
                {
                    var p=b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                    float y=g.transform.TransformPoint(p).y;bottom=Mathf.Min(bottom,y);top=Mathf.Max(top,y);
                }
            }
        }
        return !float.IsPositiveInfinity(bottom) && !float.IsNegativeInfinity(top);
    }
    static bool HasDollyBase(CarController car)
    {
        if(!car || !car.Dolly)return false;
        foreach(var r in car.Dolly.GetComponentsInChildren<Renderer>())if(r.enabled && r.name=="Base")return true;
        return false;
    }
    static bool TryVehicleGroundLift(FactoryLiftRig rig,out float lift)
    {
        float bottom,top;lift=0f;
        if(!TryBladeHeights(rig,out bottom,out top))return false;
        lift=Mathf.Max(0,rig.CurrentLiftHeight+rig.Floor+.01f-bottom);
        return !float.IsNaN(lift) && !float.IsInfinity(lift);
    }
    static IEnumerator LiftSafely(FactoryLiftRig rig,float target)
    {
        while(true)
        {
            if(rig.EvaluateLiftClearance(target))
            {
                yield return rig.Lift(target);
                if(rig.LastLiftReached && Mathf.Abs(rig.CurrentLiftHeight-target)<.01f)yield break;
            }
            yield return new WaitForSeconds(.5f);
        }
    }

    IEnumerator LegacyTransport(ProductionDispatch outlet, CarController car, Bounds cargoBounds)
    {
        Vector3 origin = car.transform.position;
        Vector3 forward = Vector3.ProjectOnPlane(car.transform.forward, Vector3.up).normalized;
        // Carry crosswise as authored. The cargo's 4.82m width uses the dedicated outer road.
        Vector3 side = Vector3.Cross(Vector3.up, forward).normalized;
        if (side.z > .1f || (Mathf.Abs(side.z) <= .1f && side.x < 0f)) side = -side;
        // Clear the hiring posts before the fork offset and crosswise load sweep through a turn.
        const float outerRoadOffset = 11f;
        Vector3 approach = origin + side * outerRoadOffset;
        GetComponentInChildren<FactoryGuardExit>(true)?.Open(origin, approach);
        yield return line.Lift(0);
        Vector3 aisle = new Vector3(outerAisleX, line.Floor, approach.z);
        // These waypoints follow the reserved outer transport road. Its expanded apron
        // can lie outside the connected pedestrian bake; Drive still sweeps body and cargo.
        yield return line.Drive(aisle);
        yield return line.Drive(approach, false, -side);
        float reach = Vector3.ProjectOnPlane(line.Support - line.Body.position, Vector3.up).magnitude;
        yield return line.Drive(origin + side * (reach + .45f), false, -side);
        float contact = 0f;
        if (car.Dolly != null)
        {
            float underside = float.PositiveInfinity;
            foreach (var part in car.Dolly.GetComponentsInChildren<Renderer>())
                underside = Mathf.Min(underside, part.bounds.min.y);
            if (!float.IsPositiveInfinity(underside)) contact = Mathf.Max(0, underside - line.Support.y);
        }
        yield return line.Lift(contact);
        Vector3 offset = line.Fork.InverseTransformPoint(car.transform.position);
        Quaternion orientation = Quaternion.Inverse(line.Fork.rotation) * car.transform.rotation;
        load = car;
        loadOffset = offset;
        loadRotation = orientation;
        line.Carry(car.transform, cargoBounds);
        yield return line.Lift(contact + .38f);
        // Stay square to the belt while reversing. Start steering only after the whole car
        // has reached the wide road outside the last open production row.
        yield return line.Drive(approach, true, -side);
        car.LeaveLine();
        Vector3 perimeter = new Vector3(outerAisleX, line.Floor, approach.z);
        yield return line.Drive(perimeter, false, Vector3.right);
        // Stay on the reserved eastern roadway until south of the progression fence.
        float axle=frontAxleOffset;
        Vector3 roadSouth=new Vector3(outerAisleX,line.Floor,-19.8f);
        Vector3 turnWest=new Vector3(outerAisleX-3.2f+axle,line.Floor,-23f-axle);
        Vector3 alignWest=new Vector3(60.2f+axle,line.Floor,-23f-axle);
        Vector3 doorInside=new Vector3(57f,line.Floor,-26.2f);
        Vector3 doorOutside=new Vector3(57f,line.Floor,-36f);
        if(shipping!=null)
        {
            shipping.Hold(); shippingHeld=true;
            while(!shipping.IsOpen){shipping.Move(true,Time.deltaTime);yield return null;}
        }
        yield return line.Drive(roadSouth,false,Vector3.back);
        yield return line.Drive(turnWest,false,Vector3.left);
        yield return line.Drive(alignWest,false,Vector3.left);
        yield return line.Drive(doorInside,false,Vector3.back);
        yield return line.Drive(doorOutside,false,Vector3.back);
        // The handoff is around the exterior corner, outside the sightline of the opening.
        Vector3 corner=new Vector3(57f,line.Floor,-55f);
        Vector3 handoff=new Vector3(70f,line.Floor,-55f);
        yield return line.Drive(corner,false,Vector3.back);
        yield return line.Drive(handoff,false,Vector3.right);
        yield return line.Lift(0);
        UpdateLoad(); load=null; line.ReleaseCargo(); line.Trips++;
        owner=null;
        outlet.FinishForkliftDelivery(car);
        // Reuse the same lift and a pre-created crate; neither lift nor crate is spawned at the door.
        lineBox.gameObject.SetActive(false); lineBox.SetParent(line.Fork,true);
        lineBox.gameObject.SetActive(true);
        SetBase(lineBox,line.Support);
        line.Carry(lineBox,lineBox.GetComponent<MeshFilter>().sharedMesh.bounds);
        yield return line.Lift(.25f);
        yield return line.Drive(corner,true,Vector3.right);
        yield return line.Drive(doorOutside,false,Vector3.forward);
        yield return line.Drive(doorInside,false,Vector3.forward);
        if(shippingHeld && shipping!=null){shipping.ReleaseHold();shippingHeld=false;}
        yield return line.Drive(new Vector3(60.2f-axle,line.Floor,-23f+axle),false,Vector3.right);
        // Combine the eastbound straight, 3.2 m corner, and northbound warehouse road.
        var northEntry = new Vector3(outerAisleX, line.Floor, intake.z + 3.5f - 3.2f - axle);
        yield return line.DriveAxis(northEntry, Vector3.forward);
        yield return CompleteWarehouseDelivery(axle);
    }

    IEnumerator LegacyRecoverLine()
    {
        if(shipping!=null){shipping.Hold();shippingHeld=true;while(!shipping.IsOpen){shipping.Move(true,Time.deltaTime);yield return null;}}
        if(line.Body.position.x > 63f && line.Body.position.z < -51f)
            yield return line.Drive(new Vector3(57f,line.Floor,-55f),false,Vector3.left);
        yield return line.Drive(new Vector3(57f,line.Floor,-36f),false,Vector3.forward);
        yield return line.Drive(new Vector3(57f,line.Floor,-26.2f),false,Vector3.forward);
        if(shippingHeld&&shipping!=null){shipping.ReleaseHold();shippingHeld=false;}
        float axle=frontAxleOffset;
        yield return line.Drive(new Vector3(60.2f-axle,line.Floor,-23f+axle),false,Vector3.right);
        yield return line.Drive(new Vector3(73f-axle,line.Floor,-23f+axle),false,Vector3.right);
        yield return line.Drive(new Vector3(outerAisleX,line.Floor,-19.8f),false,Vector3.forward);
        lineBusy=false; haul=null;
    }

    // Shared, resumable final leg: the lift is on the eastern road, facing north with inbound cargo.
    IEnumerator CompleteWarehouseDelivery(float axle)
    {
        // Keep the production unloading bay north of the receiving lift's parked position.
        Vector3 bay=intake+Vector3.forward*3.5f;
        Vector3 direction=Vector3.right;
        Vector3 eastEntry=new Vector3(outerAisleX+3.2f-axle,line.Floor,bay.z);
        yield return line.Drive(eastEntry,false,direction);
        yield return line.Drive(bay-direction*4.1f,false,direction);
        float bayReach=Vector3.ProjectOnPlane(line.Support-line.Body.position,Vector3.up).magnitude;
        yield return line.Drive(bay-direction*bayReach,false,direction);
        yield return line.Lift(0); line.ReleaseCargo();
        lineBox.SetParent(staging,true); SetBase(lineBox,StackPoint(bay,0));
        // This load replenishes the same warehouse staging supply as an inbound pallet.
        if(supplyGate!=null) supplyGate.AddPallet();
        // After unloading, the rig uses its 1.8 m empty turning radius.
        Vector3 reverseEast=new Vector3(outerAisleX+1.8f-axle,line.Floor,bay.z);
        Vector3 reverseNorth=new Vector3(outerAisleX,line.Floor,bay.z-1.8f-axle);
        yield return line.Drive(reverseEast,true,direction);
        yield return line.Drive(reverseNorth,true,Vector3.forward);
        yield return line.Drive(lineParking,true,Vector3.forward);
        lineBusy=false; haul=null;

    }

    void OnEnable()
    {
        if(yard==null)return;
        if(backgroundFleet!=null) backgroundFleet.enabled=true;
        else if(warehouse==null)warehouse=StartCoroutine(WarehouseCycle());
        if(line!=null && haul==null && (backgroundFleet != null ? Vector3.Distance(line.Body.position,lineParking)>.25f : line.Body.position.z < -23.5f))
        { lineBusy=true; haul=StartCoroutine(backgroundFleet != null ? RecoverLine() : LegacyRecoverLine()); }
    }
    IEnumerator RecoverLine()
    {
        if(yard==null){lineBusy=false;haul=null;yield break;}
        line.RetainBayClaim(lineParking);
        while(!line.TryClaimBay(lineParking,Vector3.forward))yield return new WaitForSeconds(.25f);
        yield return AcquireLineTrip(true);
        var door=yard.GetDoor(0);door.requested=true;
        var inside=new Vector3(70.5f,line.Floor,47f);var outside=new Vector3(70.5f,line.Floor,61f);
        if(line.Body.position.z<52.44f)
        {
            yield return line.Drive(inside,false,Vector3.forward);
            while(!door.Open)yield return null;
            yield return line.Drive(outside, false, Vector3.forward);
            TripTraffic.ReleaseOperationWhenClear(line.Body.GetInstanceID(), LineInner);
        }
        yield return line.Drive(lineParking,false,Vector3.forward);
        line.MarkBayArrived(lineParking);
        door.requested=false;CompleteLineTrip();lineBusy=false;haul=null;
    }
    void OnDisable()
    {
        var pending=owner;
        if(TripTraffic && line != null) TripTraffic.CancelPendingOperation(line.Body.GetInstanceID());
        StopAllCoroutines(); warehouse=null; haul=null;
        if(backgroundFleet!=null) backgroundFleet.enabled=false;
        line?.CancelDrive(); line?.ReleaseBayClaims(); if(backgroundFleet==null)receiving?.CancelDrive();
        if(pending!=null){Cancel(pending);pending.AbortForkliftDelivery();}
        else
        {
            if(shippingHeld&&shipping!=null){shipping.ReleaseHold();shippingHeld=false;}
            line?.ReleaseCargo();lineBusy=false;load=null;
            if(lineBox)lineBox.gameObject.SetActive(false);
        }
        if(supplyGate!=null && receivingTicket!=0)supplyGate.CancelTrip(receivingTicket);
        receivingTicket=0; if(backgroundFleet==null)receiving?.ReleaseCargo();
        if(yard!=null)for(int i=0;i<3;i++){var door=yard.GetDoor(i);if(door!=null)door.requested=false;}
        if(staging!=null)for(int i=0;i<boxes.Length;i++)if(boxes[i]!=null)
        { boxes[i].SetParent(staging,true);boxes[i].gameObject.SetActive(i==0);if(i==0)SetBase(boxes[i],StackPoint(intake,0)); }
    }

    CarController load;
    Vector3 loadOffset;
    Quaternion loadRotation;
    void LateUpdate() => UpdateLoad();
    void UpdateLoad()
    {
        if (load == null) return;
        if (owner == null || !load.gameObject.activeInHierarchy) { load = null; return; }
        load.transform.SetPositionAndRotation(line.Fork.TransformPoint(loadOffset), line.Fork.rotation * loadRotation);
    }
}













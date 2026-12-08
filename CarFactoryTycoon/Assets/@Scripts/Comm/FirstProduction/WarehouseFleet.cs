using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Host configures persistent background rigs and owns real supply credits.
// Never run the old receiving coroutine on a rig also registered here.
internal sealed class WarehouseFleet : MonoBehaviour
{
    internal sealed class Slot
    {
        internal Vector3 Point, Facing;
        internal Vector3? Approach;
        internal BoxCollider[] Supports;
    }
    internal sealed class Worker
    {
        internal FactoryLiftRig Rig;
        internal FactoryReceivingYard.Door Door;
        internal WarehouseDoorLeases DoorLeases;
        internal bool Inbound, InsideWarehouse, Cleared, Settling, Returning, SwitchedAtHome;
        internal Vector3 Inside, Outside, Hidden, HiddenFacing, Clear;
        internal Func<Transform> AcquireExternalBox;
        internal Action<Transform> ReturnExternalBox;
        internal Func<uint> BeginInbound;
        internal Action<uint> CompleteInbound, CancelInbound;
        internal uint InboundTicket;
        internal WarehouseSlots.Ticket Ticket;
        internal WarehouseDoorLeases.Lease Lease;
        internal bool HasLease;
        internal int ServiceMask;
        internal float ClearRetreatMeters = 4.5f;
        internal float BladeRestHeight;
        internal bool UsedRack;
        internal readonly Dictionary<int, float> RetrySlotAt = new Dictionary<int, float>();
        internal int SharedTransit = ForkliftTrafficCoordinator.NorthHub | ForkliftTrafficCoordinator.WestSpine |
            ForkliftTrafficCoordinator.EastSpine;
        internal Transform Cargo, PendingPickup;
        internal Vector3 PendingPosition;
        internal Quaternion PendingRotation;
    }
    readonly List<Worker> workers = new List<Worker>();
    Slot[] slots;
    WarehouseRackInventory<Transform> stock;
    Transform rackCargoParent;
    const float DriveTimeout = 30f;
    const float SlotApproachDistance = 2.44f;
    // Mount the carton near the fitted blades' forward support, leaving the
    // carriage behind the front rack beam at the final dock.
    const float V46CargoForward = .26f;
    const float ShelfInsertionClearance = .020f;
    const float ShelfWithdrawalClearance = .012f;
    const float ShelfPickupClearance = .030f;
    // Prototype clearance attempt, used once only if the normal exit route is unavailable.
    const float ExitClearanceReverseDistance = 1f;
    int lastCandidateFrame = -1;
    internal int Deposits { get; private set; }
    internal int Pickups { get; private set; }
    ForkliftTrafficCoordinator Traffic => GetComponent<ForkliftTrafficCoordinator>();
    bool AtHome(Worker w) { var d=w.Rig.Body.position-w.Hidden; d.y=0; return d.sqrMagnitude<=.0009f && !w.Rig.HasActivePath; }
    int ServiceFor(Slot slot)
    {
        bool southern = slot.Approach.HasValue ? slot.Approach.Value.z < 23.95f : slot.Point.z < 26f;
        return southern ? ForkliftTrafficCoordinator.ServiceA : ForkliftTrafficCoordinator.ServiceB;
    }
    IEnumerator AcquireTrip(Worker w)
    {
        w.ServiceMask=ServiceFor(slots[w.Ticket.Slot]);
        int owner = w.Rig.Body.GetInstanceID();
        if (w.ClearRetreatMeters < 4f && AtHome(w) && !TryAdmit(w))
        {
            // Approach the dedicated closed shutter while the other truck is in
            // a service aisle. Do not enter the shared hub without its lease.
            Traffic.CancelPendingOperation(owner);
            if (Traffic.TryAcquireOperation(owner, Yard(w) | Door(w)))
            {
                var stage = new DriveResult();
                yield return DriveOnce(w, w.Outside, false, Vector3.back, stage, yieldWhenStalled: true);
            }
        }
        float nextProbe=Time.time+2f;
        while (!TryAdmit(w))
        {
            int alternate=w.ServiceMask==ForkliftTrafficCoordinator.ServiceA?ForkliftTrafficCoordinator.ServiceB:ForkliftTrafficCoordinator.ServiceA;
            bool completedFirstRack = w.UsedRack || w.ClearRetreatMeters >= 4f;
            if(completedFirstRack && !w.SwitchedAtHome && AtHome(w) && Time.time>=nextProbe && Traffic.ServiceOwnedByOther(owner,w.ServiceMask) && !Traffic.ServiceOwnedByOther(owner,alternate))
            { yield return TrySwitchAtHome(w,alternate);nextProbe=Time.time+2f; }
            yield return new WaitForSeconds(.25f);
        }
    }
    bool TryAdmit(Worker w)
    {
        int owner = w.Rig.Body.GetInstanceID();
        if (!Traffic.TryAcquireOperation(owner, w.ServiceMask | TransitFor(w))) return false;
        if (w.InsideWarehouse || w.Rig.TryClaimBay(w.Clear, Vector3.back)) return true;

        // Leave the connected route available for the vehicle clearing the bay.
        // The requesting truck is still stopped in its own exterior parking space.
        Traffic.ReleaseOperationWhenClear(owner, w.ServiceMask | w.SharedTransit);
        if (AtHome(w)) Traffic.ReleaseTransitAtPrivateHome(owner, w.Hidden);
        return false;
    }

    IEnumerator TrySwitchAtHome(Worker w,int alternate)
    {
        int owner=w.Rig.Body.GetInstanceID();
        var reachability = new DriveResult();
        foreach(int i in ShuffledSlots())
        {
            if(!AtHome(w) || w.SwitchedAtHome || Traffic.ServiceOwnedByOther(owner,alternate))yield break;
            // If the original becomes available while scanning, retain its place.
            if (TryAdmit(w)) yield break;
            if (ServiceFor(slots[i]) != alternate || !MayTrySlot(w, i)) continue;
            while(lastCandidateFrame==Time.frameCount)yield return null;
            lastCandidateFrame=Time.frameCount;
            var slot = slots[i];
            if (!slot.Approach.HasValue)
            {
                var stocked = stock.CargoAt(i);
                if (w.Inbound ? stocked : !stocked || !stocked.GetComponent<BoxCollider>()) continue;
                yield return ProbeRoute(w.Rig, ApproachTarget(w.Rig, slot), slot.Facing, reachability);
                if (!AtHome(w) || w.SwitchedAtHome || Traffic.ServiceOwnedByOther(owner, alternate) || TryAdmit(w))
                    yield break;
                if (!reachability.Success) continue;
            }
            var candidate=stock.ReserveAt(w.Inbound,i);
            if(!candidate.Valid){yield return null;continue;}
            bool switched=false;
            try
            {
                var cargo=stock.CargoAt(i);
                bool eligible = slot.Approach.HasValue ? CanChooseShelfSlot(w, slot, cargo) :
                    w.Inbound || cargo && cargo.GetComponent<BoxCollider>();
                if(eligible && !Traffic.ServiceOwnedByOther(owner,alternate))
                {
                    var prior=w.Ticket;
                    stock.Cancel(prior);Traffic.CancelPendingOperation(owner);
                    w.Ticket=candidate;candidate=default;w.ServiceMask=alternate;w.SwitchedAtHome=true;switched=true;
                }
            }
            finally { if(candidate.Valid)stock.Cancel(candidate); }
            if(switched)yield break;
            yield return null;
        }
    }
    int Yard(Worker w)=>w.Inbound?ForkliftTrafficCoordinator.WestYard:ForkliftTrafficCoordinator.EastYard;
    // Inbound's authored west hold passes the vehicle-door volume as well.
    int Door(Worker w)=>w.Inbound?ForkliftTrafficCoordinator.InboundDoor|ForkliftTrafficCoordinator.VehicleDoor:ForkliftTrafficCoordinator.OutboundDoor;
    int TransitFor(Worker w) => Yard(w) | Door(w) | w.SharedTransit;
    IEnumerator AcquireEgress(Worker w)
    {
        yield return WaitForBay(w, w.Hidden, w.HiddenFacing);
        // The surveyed outbound return curve also crosses the inbound-door volume.
        int crossing = w.Inbound || w.ClearRetreatMeters < 4f ? 0 : ForkliftTrafficCoordinator.InboundDoor;
        while(!Traffic.TryAcquireOperation(w.Rig.Body.GetInstanceID(),w.ServiceMask|TransitFor(w)|crossing,true))yield return new WaitForSeconds(.25f);
    }
    IEnumerator ReleaseTransit(Worker w)
    { while(!Traffic.ReleaseOperationWhenClear(w.Rig.Body.GetInstanceID(),ForkliftTrafficCoordinator.Transit))yield return new WaitForSeconds(.25f); }
    IEnumerator ReleaseService(Worker w)
    { while(w.ServiceMask!=0 && !Traffic.ReleaseOperationWhenClear(w.Rig.Body.GetInstanceID(),w.ServiceMask))yield return new WaitForSeconds(.25f); w.ServiceMask=0; }
    void CompleteTrip(Worker w)
    {
        if(!AtHome(w))return;
        if(w.ServiceMask!=0 && !Traffic.ReleaseOperationWhenClear(w.Rig.Body.GetInstanceID(),w.ServiceMask))return;
        w.ServiceMask=0; if(Traffic.ReleaseTransitAtPrivateHome(w.Rig.Body.GetInstanceID(),w.Hidden))w.Returning=false;
    }


    // Called before sourceModel is reparented into the first rig. The source remains intact.
    internal static FactoryLiftRig CloneRig(Transform art, Transform sourceModel, string name, Vector3 start, Quaternion facing)
    {
        var model = Instantiate(sourceModel, art);
        model.name = name;
        model.SetPositionAndRotation(start, facing);
        var obstacle = new GameObject(name + "_Collider").transform;
        obstacle.SetParent(art, false);
        obstacle.SetPositionAndRotation(start, facing);
        obstacle.gameObject.AddComponent<BoxCollider>();
        var rig = new FactoryLiftRig(art, model, obstacle);
        rig.Body.name = name;
        return rig;
    }
    // Pallet rows 01-03 are operational. Higher rows and source tiles are never disabled here.
    internal static Slot[] FindSlots(Transform art)
    {
        var authored = art.GetComponentsInChildren<FactoryV46RackSlot>();
        if (authored.Length != 0)
        {
            var sale = new Slot[authored.Length];
            for (int i = 0; i < authored.Length; i++)
                sale[i] = new Slot { Point = authored[i].transform.position, Facing = authored[i].transform.forward,
                    Approach = authored[i].approach, Supports = authored[i].GetComponentsInChildren<BoxCollider>() };
            return sale;
        }
        var found = new List<Slot>();
        foreach (var renderer in art.GetComponentsInChildren<Renderer>(false))
        {
            string n = renderer.name;
            int p = n.IndexOf(" | pallet ", StringComparison.Ordinal);
            if (p < 0 || !n.StartsWith("UW rack 0", StringComparison.Ordinal)) continue;
            p += " | pallet ".Length;
            if (n.Length < p + 2 || !int.TryParse(n.Substring(p, 2), out int row) || row < 1 || row > 3) continue;
            var b = renderer.bounds;
            var facing = (b.center.z < 19f || (b.center.z > 26f && b.center.z < 31f)) ? Vector3.back : Vector3.forward;
            // Keep the 1.02m-deep box wholly supported, close enough to the front that
            // the actual chassis/mast stay outside the rack while the forks enter.
            float frontOffset = Mathf.Max(0f, b.extents.z - .51f - .05f);
            var point = new Vector3(b.center.x, b.max.y + .23f, b.center.z) - facing * frontOffset;
            EnsureRails(renderer, point, art.GetComponent<WarehouseRackLayout>());
            found.Add(new Slot { Point = point, Facing = facing });
        }
        return found.ToArray();
    }
    static void EnsureRails(Renderer pallet, Vector3 point, WarehouseRackLayout layout)
    {
        if (pallet.transform.Find("Warehouse_SupportRail_Left")) return;
        for (int side = -1; side <= 1; side += 2)
        {
            var rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rail.name = side < 0 ? "Warehouse_SupportRail_Left" : "Warehouse_SupportRail_Right";
            rail.transform.SetParent(pallet.transform, true);
            rail.transform.SetPositionAndRotation(new Vector3(point.x + side * .485f, point.y - .115f, point.z), Quaternion.identity);
            var scale = pallet.transform.lossyScale;
            rail.transform.localScale = new Vector3(.035f / scale.x, .23f / scale.y, .75f / scale.z);
            rail.GetComponent<Renderer>().sharedMaterial = pallet.sharedMaterial;
            if (layout) layout.RegisterGenerated(rail);
        }
    }
    internal void Initialize(Transform rackParent, Slot[] rackSlots, Transform[] initialCargo, Worker[] fleet)
    {
        if (!rackParent || rackSlots == null || initialCargo == null || rackSlots.Length != initialCargo.Length || fleet == null || (fleet.Length != 4 && fleet.Length != 2))
            throw new ArgumentException("Warehouse fleet configuration is incomplete.");
        rackCargoParent = rackParent;
        slots = rackSlots;
        stock = new WarehouseRackInventory<Transform>(initialCargo);
        bool authored = Array.Exists(rackSlots, slot => slot.Approach.HasValue);
        foreach (var worker in fleet)
        {
            if (worker == null || worker.Rig == null || worker.Door == null || worker.DoorLeases == null || worker.AcquireExternalBox == null || worker.ReturnExternalBox == null)
                throw new ArgumentException("Warehouse vehicle configuration is incomplete.");
            if (worker.BeginInbound != null && (worker.CompleteInbound == null || worker.CancelInbound == null))
                throw new ArgumentException("Supply gate callbacks must be paired.");
            if (authored)
            {
                if (!FactoryForkliftTransport.TryBladeHeights(worker.Rig, out _, out float top))
                    throw new ArgumentException("Fitted rack forklift blades are missing from " + worker.Rig.Body.name);
                worker.BladeRestHeight = top - worker.Rig.Floor - worker.Rig.CurrentLiftHeight;
            }
            workers.Add(worker);
        }
        foreach (var worker in workers) StartCoroutine(Cycle(worker));
    }
    IEnumerator Cycle(Worker w)
    {
        var rig = w.Rig;
        while (true)
        {
            // After an interrupted owner loses its ticket, recover before selecting a new one.
            if ((w.ServiceMask!=0 || w.Returning) && !w.Ticket.Valid)
            {
                if (!AtHome(w))
                {
                    yield return AcquireEgress(w);
                }
                if (!AtHome(w))
                {
                    if (w.InsideWarehouse || rig.Body.position.z < w.Door.center.z) yield return Cross(w,true);
                    else { yield return WaitForBay(w,w.Hidden,w.HiddenFacing); yield return DriveUntilArrived(w,w.Hidden,false,w.HiddenFacing); rig.MarkBayArrived(w.Hidden); }
                }
                if (!w.Inbound && w.Cargo) { rig.ReleaseCargo(); w.Cargo.SetParent(rackCargoParent,true); w.ReturnExternalBox(w.Cargo); w.Cargo=null; }
                CompleteTrip(w);
            }
            if (w.Inbound && !w.Cargo)
            {
                // Hidden is the sole location where a box is created/activated for a trip.
                var toHidden=rig.Body.position-w.Hidden;toHidden.y=0;
                if(toHidden.sqrMagnitude>.0009f)
                {
                    if(w.InsideWarehouse || rig.Body.position.z<w.Door.center.z)
                        yield return Cross(w,true);
                    else
                    {
                        yield return WaitForBay(w,w.Hidden,w.HiddenFacing);
                        yield return DriveUntilArrived(w,w.Hidden,false,w.HiddenFacing);
                        w.Rig.MarkBayArrived(w.Hidden);
                    }
                }
                w.Cargo = w.AcquireExternalBox();
                if (!w.Cargo) { yield return new WaitForSeconds(1); continue; }
                w.InboundTicket = w.BeginInbound != null ? w.BeginInbound() : 0;
                w.Cargo.gameObject.SetActive(true);
                Attach(w);
                yield return LiftUntilReached(rig, .25f);
            }
            if (w.Inbound && w.Cargo && w.InboundTicket == 0 && w.BeginInbound != null) w.InboundTicket = w.BeginInbound();
            // A committed pickup may resume on the way home without a slot ticket.
            if (!w.Inbound && w.Cargo)
            {
                if (!AtHome(w))
                {
                    yield return AcquireEgress(w);
                    if (w.InsideWarehouse || rig.Body.position.z<w.Door.center.z) yield return Cross(w,true);
                    else { yield return WaitForBay(w,w.Hidden,w.HiddenFacing); yield return DriveUntilArrived(w,w.Hidden,false,w.HiddenFacing); rig.MarkBayArrived(w.Hidden); }
                }
                rig.ReleaseCargo();w.Cargo.SetParent(rackCargoParent,true);w.ReturnExternalBox(w.Cargo);w.Cargo=null;
                CompleteTrip(w);continue;
            }
            if (!w.InsideWarehouse && (w.Inbound || !w.Cargo)) yield return SelectSlot(w);
            // Only ticket-ready jobs request ingress; never infer a slot from a default ticket.
            if(!w.Ticket.Valid) { yield return new WaitForSeconds(.25f); continue; }
            yield return AcquireTrip(w);
            if (w.Inbound && !w.InsideWarehouse) yield return Cross(w, false);
            if (!w.Inbound && !w.Cargo && !w.InsideWarehouse) yield return Cross(w, false);
            if (w.InsideWarehouse && !w.Cleared)
            {
                // On re-enable the vehicle may already be in the shared zone;
                // resume the actual movement before selecting another job.

                yield return DriveUntilArrived(w,w.Clear,false,Vector3.back);
                rig.MarkBayArrived(w.Clear);
                w.Cleared=true;
            }
            // The one ticket selected outside is the only in-zone attempt.
            if(!w.Ticket.Valid) { yield return RetreatWithoutCommit(w); continue; }
            var slot = slots[w.Ticket.Slot];
            Vector3 goal = BodyTarget(rig, slot);
            Vector3 approach = ApproachTarget(rig, slot);
            var slotDrive = new DriveResult();
            yield return DriveOnce(w, approach, false, slot.Facing, slotDrive);
            if (!slotDrive.Success) { ReportBlocked(w, "rack approach"); yield return RetreatWithoutCommit(w); continue; }
            if (slot.Approach.HasValue)
                Traffic.ReleaseOperationWhenClear(rig.Body.GetInstanceID(), ForkliftTrafficCoordinator.Transit);
            else
                yield return ReleaseTransit(w); // The original aisle approach fully clears transit.
            float height = ShelfLift(w, slot);
            var slotLift = new LiftResult();
            yield return LiftOnce(rig, InsertionLift(w, slot), slotLift);
            if (!slotLift.Success) { ReportBlocked(w, "raise at rack approach"); yield return RetreatWithoutCommit(w); continue; }
            if (!w.Inbound)
            {
                var pickup = stock.CargoAt(w.Ticket.Slot);
                if(!pickup || !pickup.GetComponent<BoxCollider>()) { yield return RetreatWithoutCommit(w); continue; }
                rig.SetPickupContact(pickup.GetComponent<BoxCollider>());
            }
            yield return DriveOnce(w, goal, false, slot.Facing, slotDrive, true, yieldWhenStalled: slot.Approach.HasValue);
            if (!slotDrive.Success) { ReportBlocked(w, "fork insertion"); yield return RetreatWithoutCommit(w,approach,slot.Facing); continue; }
            if (w.Inbound)
            {
                // Leave a small gap above the rails for the swept forklift.
                // Gravity closes that gap once the load is released.
                yield return LiftOnce(rig, height + .010f, slotLift);
                var box = w.Cargo;
                rig.ReleaseCargo();
                box.SetParent(rackCargoParent, true);
                var body = box.GetComponent<Rigidbody>();
                if (!body) body = box.gameObject.AddComponent<Rigidbody>();
                body.isKinematic = false; body.useGravity = true;
                w.Settling = true;
                float deadline = Time.time + 3f;
                while (Time.time < deadline && !body.IsSleeping()) yield return new WaitForFixedUpdate();
                var bounds = box.GetComponent<Renderer>().bounds;
                bool supported = body.IsSleeping() && IsSeated(slot, bounds, box.up);
                body.isKinematic = true;
                w.Settling = false;
                if (!supported || !stock.Deposit(w.Ticket, box))
                {
                    Attach(w);
                    Debug.LogWarning("Warehouse box did not settle on both supports; deposit cancelled.");
                    yield return RetreatWithoutCommit(w,approach,slot.Facing);
                    continue;
                }
                Deposits++;
                rig.SetPickupContact(box.GetComponent<BoxCollider>());
                w.Cargo = null; w.Ticket = default;
                w.UsedRack = true;
                if (w.InboundTicket != 0) w.CompleteInbound?.Invoke(w.InboundTicket);
                w.InboundTicket = 0;
                if (slot.Approach.HasValue)
                    yield return LiftOnce(rig, height - ShelfWithdrawalClearance, slotLift);
            }
            else
            {
                var box = stock.CargoAt(w.Ticket.Slot);
                if (slot.Approach.HasValue)
                {
                    // Reach the underside before putting the existing box on the forks.
                    yield return LiftOnce(rig, height, slotLift);
                    if (!slotLift.Success)
                    {
                        ReportBlocked(w, "reach underside of carton");
                        yield return RetreatWithoutCommit(w,approach,slot.Facing);
                        continue;
                    }
                }
                w.PendingPickup = box; w.PendingPosition = box.position; w.PendingRotation = box.rotation;
                var body = box.GetComponent<Rigidbody>(); if (body) body.isKinematic = true;
                box.SetParent(rig.Fork, true);
                var filter = box.GetComponent<MeshFilter>();
                if (filter && filter.sharedMesh) rig.Carry(box, filter.sharedMesh.bounds, true);
                var pickupLift=new LiftResult();
                yield return LiftOnce(rig,height+(slot.Approach.HasValue ? ShelfPickupClearance : .046f),pickupLift);
                if(!pickupLift.Success)
                {
                    rig.ReleaseCargo();box.SetParent(rackCargoParent,true);box.SetPositionAndRotation(w.PendingPosition,w.PendingRotation);
                    w.PendingPickup=null;rig.SetPickupContact(box.GetComponent<BoxCollider>());
                    ReportBlocked(w, "raise carton off rack");
                    yield return RetreatWithoutCommit(w,approach,slot.Facing);continue;
                }
                var pickupTicket=w.Ticket;
                w.Cargo=stock.Pickup(pickupTicket);
                if(!w.Cargo)
                {
                    rig.ReleaseCargo();box.SetParent(rackCargoParent,true);box.SetPositionAndRotation(w.PendingPosition,w.PendingRotation);
                    w.PendingPickup=null;rig.SetPickupContact(box.GetComponent<BoxCollider>());
                    yield return RetreatWithoutCommit(w,approach,slot.Facing);continue;
                }
                Pickups++;
                w.PendingPickup = null; w.Ticket = default;
                w.UsedRack = true;
            }
            yield return DriveUntilArrived(w, approach, true, slot.Facing, true);
            if (slot.Approach.HasValue && approach.z > 39f && slot.Facing.z < -.5f)
                yield return DriveUntilArrived(w, approach - slot.Facing * 2.1f, true, slot.Facing, true);
            // Surveyed 3_2 bay: the normal forward departure swings through the fixed rack here.
            bool southernExit = !w.Inbound && w.Cargo && slot.Approach.HasValue &&
                Mathf.Abs(approach.x - 89.48f) < .05f && approach.z < 8f && slot.Facing.z > .5f;
            if (southernExit)
            {
                // Back straight out before steering the loaded truck away from the rack.
                var turnPocket = approach - slot.Facing * 2.1f;
                yield return DriveUntilArrived(w, turnPocket, true, slot.Facing, true);
            }
            rig.ClearPickupContact();
            yield return LiftUntilReached(rig, .25f);
            if (southernExit)
            {
                yield return AcquireEgress(w);
                yield return rig.ReverseAisleExit(75.70f);
                int owner = rig.Body.GetInstanceID();
                Traffic.ReleaseOperationWhenClear(owner, ForkliftTrafficCoordinator.Transit);
            }
            // One safe reverse attempt if no exit route is currently available.
            // BlockedOrUnknown is not treated as proof of static geometry failure.
            if (!southernExit)
            {
                var exit = new DriveResult();
                yield return ProbeRoute(rig, w.Inside, Vector3.forward, exit);
                if (!exit.Success)
                {
                    var exitClearance = rig.Body.position - slot.Facing * ExitClearanceReverseDistance;
                    yield return DriveUntilArrived(w, exitClearance, true, slot.Facing, true);
                    do
                    {
                        yield return ProbeRoute(rig, w.Inside, Vector3.forward, exit);
                        if (!exit.Success) yield return new WaitForSeconds(.5f);
                    } while (!exit.Success);
                }
            }
            yield return Cross(w, true, southernExit);
            if (!w.Inbound)
            {
                rig.ReleaseCargo();
                w.Cargo.SetParent(rackCargoParent, true);
                w.ReturnExternalBox(w.Cargo); // Only at Hidden; may deactivate there.
                w.Cargo = null;
            }
            CompleteTrip(w);
        }
    }
    // A failed, uncommitted in-zone attempt is abandoned before any reselection.
    // Cargo and inbound ticket remain attached/owned until the normal successful flow.
    IEnumerator RetreatWithoutCommit(Worker w,Vector3? approach=null,Vector3? facing=null)
    {
        if (w.Ticket.Valid)
        {
            if (slots[w.Ticket.Slot].Approach.HasValue) w.RetrySlotAt[w.Ticket.Slot] = Time.time + 90f;
            stock.Cancel(w.Ticket);
            w.Ticket = default;
        }
        if(w.ServiceMask!=0)yield return AcquireEgress(w);
        if (approach.HasValue && facing.HasValue)
        {
            yield return DriveUntilArrived(w, approach.Value, true, facing.Value, true);
            if (w.ClearRetreatMeters < 4f && approach.Value.z > 39f && facing.Value.z < -.5f)
                yield return DriveUntilArrived(w, approach.Value - facing.Value * 2.1f, true, facing.Value, true);
        }
        w.Rig.ClearPickupContact();
        yield return LiftUntilReached(w.Rig,.25f);
        if(w.InsideWarehouse)yield return Cross(w,true);
        CompleteTrip(w);
    }
    int[] ShuffledSlots()
    {
        var order=new int[slots.Length];for(int i=0;i<order.Length;i++)order[i]=i;
        for(int i=order.Length-1;i>0;i--){int j=UnityEngine.Random.Range(0,i+1);int t=order[i];order[i]=order[j];order[j]=t;}
        return order;
    }
    IEnumerator SelectSlot(Worker w)
    {
        var rig=w.Rig;w.SwitchedAtHome=false;
        var reachability = new DriveResult();
        while (!w.Ticket.Valid)
        {
            // Shuffle first, then examine at most one available candidate per frame.
            // A temporary block is retried in a future shuffle, never permanently excluded.
            var order = ShuffledSlots();
            int owner = rig.Body.GetInstanceID();
            bool chooseNearest = !w.UsedRack && w.ClearRetreatMeters < 4f;
            if (chooseNearest)
                Array.Sort(order, (a, b) =>
                {
                    int distance = ShelfApproachDistance(w, slots[a]).CompareTo(ShelfApproachDistance(w, slots[b]));
                    return distance != 0 ? distance : slots[a].Point.y.CompareTo(slots[b].Point.y);
                });
            for(int pass=0;pass<2 && !w.Ticket.Valid;pass++)foreach(int i in order)
            {
                if (!MayTrySlot(w, i)) continue;
                bool busy=!chooseNearest && AtHome(w) && Traffic.ServiceOwnedByOther(owner,ServiceFor(slots[i]));
                if((pass==0 && busy) || (pass==1 && !busy))continue;
                var candidate=stock.ReserveAt(w.Inbound,i);
                if(!candidate.Valid)continue;
                w.Ticket=candidate;
                var cargo=stock.CargoAt(i);
                if(!w.Inbound && (!cargo || !cargo.GetComponent<BoxCollider>()))
                { stock.Cancel(w.Ticket);w.Ticket=default;continue; }
                while(lastCandidateFrame==Time.frameCount)yield return null;
                lastCandidateFrame=Time.frameCount;
                var slot = slots[i];
                if (slot.Approach.HasValue)
                {
                    if (CanChooseShelfSlot(w, slot, cargo)) break;
                }
                else
                {
                    yield return ProbeRoute(rig, ApproachTarget(rig, slot), slot.Facing, reachability);
                    if (reachability.Success) break;
                }
                stock.Cancel(w.Ticket);w.Ticket=default;
                yield return null;
            }
            if(!w.Ticket.Valid)yield return new WaitForSeconds(1f);
        }
    }
    // v46 uses independently authorized yard, gate and aisle stages. Checking
    // the full shelf route while parked outside would evaluate a closed shutter
    // and multiple future service lanes from the wrong starting pose.
    static bool MayTrySlot(Worker w, int slot) =>
        !w.RetrySlotAt.TryGetValue(slot, out float retry) || Time.time >= retry;

    static float ShelfApproachDistance(Worker w, Slot slot) =>
        (w.Clear - (slot.Approach ?? slot.Point)).sqrMagnitude;

    bool CanChooseShelfSlot(Worker w, Slot slot, Transform stocked)
    {
        var pickup = stocked ? stocked.GetComponent<BoxCollider>() : null;
        if (!w.Inbound && !pickup) return false;
        var rig = w.Rig;
        return slot.Supports.Length == 2 &&
            rig.CanTransferAtRack(ApproachTarget(rig, slot), BodyTarget(rig, slot), slot.Facing,
                InsertionLift(w, slot), pickup, out _);
    }

    static float ShelfLift(Worker w, Slot slot) =>
        Mathf.Max(0f, slot.Point.y - w.Rig.Floor - (slot.Approach.HasValue ? w.BladeRestHeight : .14f));

    static float InsertionLift(Worker w, Slot slot) =>
        ShelfLift(w, slot) + (slot.Approach.HasValue
            ? w.Inbound ? ShelfInsertionClearance : -ShelfWithdrawalClearance
            : .016f);

    static bool IsSeated(Slot slot, Bounds carton, Vector3 up)
    {
        if (Mathf.Abs(carton.min.y - slot.Point.y) >= .006f ||
            Mathf.Abs(carton.center.x - slot.Point.x) >= .025f ||
            Mathf.Abs(carton.center.z - slot.Point.z) >= .025f || Vector3.Angle(up, Vector3.up) >= 2f) return false;
        if (slot.Supports == null) return true;
        foreach (var rail in slot.Supports)
        {
            if (!rail || !rail.enabled) return false;
            var bounds = rail.bounds;
            if (Mathf.Abs(bounds.max.y - carton.min.y) >= .006f ||
                bounds.center.x <= carton.min.x || bounds.center.x >= carton.max.x ||
                bounds.center.z <= carton.min.z || bounds.center.z >= carton.max.z) return false;
        }
        return true;
    }

    static void ReportBlocked(Worker w, string stage)
    {
        if (!w.Ticket.Valid) return;
        Debug.LogWarning($"{w.Rig.Body.name}: {stage} at warehouse slot {w.Ticket.Slot}: {w.Rig.Obstruction ?? "incomplete motion"}");
    }

    IEnumerator ProbeRoute(FactoryLiftRig rig, Vector3 target, Vector3 facing, DriveResult result)
    {
        result.Success = false;
        using var plan = rig.BeginReachability(target, false, facing);
        if (plan == null) yield break;
        while (!plan.AdvanceBudgeted(Time.frameCount)) yield return null;
        result.Success = plan.Path != null && plan.IsCurrent;
    }
    Vector3 ApproachTarget(FactoryLiftRig rig, Slot slot)
    {
        var target = BodyTarget(rig, slot) - slot.Facing * SlotApproachDistance;
        if (slot.Approach.HasValue)
        {
            // A source approach marks the aisle side. The fitted production
            // forks require measured room outside the rack before raising.
            var authored = slot.Approach.Value;
            float extra = Vector3.Dot(target - authored, -slot.Facing);
            target = authored - slot.Facing * Mathf.Max(0f, extra);
        }
        target.y = rig.Floor;
        return target;
    }
    Vector3 BodyTarget(FactoryLiftRig rig, Slot slot)
    {
        float reach = Vector3.ProjectOnPlane(rig.Support - rig.Body.position, Vector3.up).magnitude;
        if (slot.Approach.HasValue) reach += V46CargoForward;
        var p = slot.Point - slot.Facing * reach; p.y = rig.Floor; return p;
    }
    IEnumerator WaitForBay(Worker w,Vector3 target,Vector3 facing)
    { while(!w.Rig.TryClaimBay(target,facing))yield return new WaitForSeconds(.25f); }
    IEnumerator Cross(Worker w, bool outward, bool surveyedSouth = false)
    {
        if(outward)w.Returning=true;
        if(outward && w.ServiceMask!=0 && !surveyedSouth)yield return AcquireEgress(w);
        Vector3 destination=outward?w.Hidden:w.Clear;
        Vector3 destinationFacing=outward?w.HiddenFacing:Vector3.back;
        // Private outside destinations are reserved before entering the shared zone.
        if(outward)yield return WaitForBay(w,destination,destinationFacing);
        var facing = outward ? Vector3.forward : Vector3.back;
        w.Lease = w.DoorLeases.Acquire(); w.HasLease = true; w.Door.requested = true;
        // If the east clear has to retreat facing south, back straight into the
        // hub before turning north. Each local reverse is below the 8m limit.
        var fromClear=w.Rig.Body.position-w.Clear;fromClear.y=0;
        if(outward && !w.Inbound && fromClear.sqrMagnitude<=.0009f && Vector3.Angle(w.Rig.Body.forward,Vector3.back)<1f)
        {
            var mid = w.Clear + Vector3.forward * w.ClearRetreatMeters;
            var turn = w.Clear + Vector3.forward * (2f * w.ClearRetreatMeters);
            yield return DriveUntilArrived(w,mid,true,Vector3.back,true);
            yield return DriveUntilArrived(w,turn,true,Vector3.back,true);
        }
        if (surveyedSouth) yield return DriveSurveyedSouthToDoor(w, facing);
        else if (outward && w.ServiceMask != 0) yield return DriveEgressToDoor(w, facing);
        else yield return DriveUntilArrived(w, outward ? w.Inside : w.Outside, false, facing);
        if(outward && w.ServiceMask!=0)yield return ReleaseService(w);
        while (!w.Door.Open) yield return null;
        yield return DriveUntilArrived(w, outward ? w.Outside : w.Inside, false, facing);
        if (outward && w.ClearRetreatMeters < 4f)
            Traffic.ReleaseOperationWhenClear(w.Rig.Body.GetInstanceID(), w.SharedTransit);
        if(!outward)while(!Traffic.ReleaseOperationWhenClear(w.Rig.Body.GetInstanceID(),Yard(w)))yield return new WaitForSeconds(.25f);
        w.DoorLeases.Release(w.Lease); w.HasLease = false;
        w.Door.requested = w.DoorLeases.Held;
        w.InsideWarehouse = !outward; w.Cleared=false;
        if (outward) yield return DriveUntilArrived(w, w.Hidden, false, w.HiddenFacing);
        else
        {
            yield return DriveUntilArrived(w, w.Clear, false, Vector3.back);
            w.Rig.MarkBayArrived(w.Clear);
            w.Cleared = true;
            Traffic.ReleaseOperationWhenClear(w.Rig.Body.GetInstanceID(), Door(w));
        }
        if(outward)w.Rig.MarkBayArrived(destination);
    }
    IEnumerator DriveSurveyedSouthToDoor(Worker w, Vector3 facing)
    {
        var rig = w.Rig;
        int owner = rig.Body.GetInstanceID();
        while (true)
        {
            using var plan = rig.PrepareAisleEgress(w.Inside, facing);
            while (!plan.AdvanceBudgeted(Time.frameCount)) yield return null;
            if (plan.Path == null || !plan.IsCurrent)
            {
                yield return new WaitForSeconds(.5f);
                continue;
            }

            // Retain any approach lease which the prepared route uses again. Request the
            // complete remaining route atomically; the controller still rechecks each move.
            int required = plan.RequiredMask;
            Traffic.ReleaseOperationWhenClear(owner, w.ServiceMask & ~required);
            w.ServiceMask |= required & ~ForkliftTrafficCoordinator.Transit;
            while (plan.IsCurrent && !Traffic.TryAcquireOperation(owner, required | TransitFor(w), true))
                yield return new WaitForSeconds(.25f);
            if (!plan.IsCurrent)
            {
                Traffic.CancelPendingOperation(owner);
                continue;
            }
            yield return rig.FollowAisleEgress(w.Inside, facing, plan);
            yield break;
        }
    }

    IEnumerator DriveEgressToDoor(Worker w, Vector3 facing)
    {
        var result = new DriveResult();
        while (true)
        {
            yield return AcquireEgress(w);
            yield return DriveOnce(w, w.Inside, false, facing, result, yieldWhenStalled: true);
            if (result.Success) yield break;

            // Keep the occupied aisle protected while a stalled route is retried.
            // A truck still deep in a rack must not hold the clear hub and doors.
            Traffic.ReleaseOperationWhenClear(w.Rig.Body.GetInstanceID(), ForkliftTrafficCoordinator.Transit);
            yield return new WaitForSeconds(.5f);
        }
    }

    sealed class DriveResult { internal bool Success; }
    IEnumerator DriveUntilArrived(Worker w, Vector3 target, bool reverse, Vector3 facing, bool dock=false)
    {
        var result = new DriveResult();
        do
        {
            yield return DriveOnce(w, target, reverse, facing, result, dock);
            if (!result.Success) yield return new WaitForSeconds(.5f);
        } while (!result.Success);
    }
    IEnumerator DriveOnce(Worker w, Vector3 target, bool reverse, Vector3 facing, DriveResult result, bool dock=false, bool yieldWhenStalled=false)
    {
        result.Success = false;
        bool done = false;
        var child = StartCoroutine(DriveChild(w.Rig, target, reverse, facing, dock, () => done = true));
        float end = Time.time + DriveTimeout;
        // A valid moving/waiting follower owns a safe route and must survive the
        // watchdog; only a drive with no route is released for slot reselection.
        var lastPosition = w.Rig.Body.position;
        float lastMotion = Time.time;
        while (!done && (Time.time < end || w.Rig.HasActivePath))
        {
            if (yieldWhenStalled)
            {
                var position = w.Rig.Body.position;
                if ((position - lastPosition).sqrMagnitude > .0001f)
                {
                    lastPosition = position;
                    lastMotion = Time.time;
                }
                if (!string.IsNullOrEmpty(w.Rig.Obstruction) && Time.time - lastMotion > 6f) break;
            }
            yield return null;
        }
        if (!done) { StopCoroutine(child); w.Rig.CancelDrive(); yield break; }
        Vector3 delta = w.Rig.Body.position - target; delta.y = 0;
        result.Success = delta.sqrMagnitude < .04f && Vector3.Angle(w.Rig.Body.forward, facing) < 5f;
    }
    sealed class LiftResult { internal bool Success; }
    IEnumerator LiftOnce(FactoryLiftRig rig, float target, LiftResult result)
    {
        result.Success = false;
        if (!rig.EvaluateLiftClearance(target)) yield break;
        yield return rig.Lift(target);
        result.Success = rig.LastLiftReached && Mathf.Abs(rig.CurrentLiftHeight-target) < .01f;
    }
    IEnumerator LiftUntilReached(FactoryLiftRig rig, float target)
    {
        while (true)
        {
            if (rig.EvaluateLiftClearance(target))
            {
                yield return rig.Lift(target);
                if (rig.LastLiftReached && Mathf.Abs(rig.CurrentLiftHeight - target) < .01f) yield break;
            }
            yield return new WaitForSeconds(.5f);
        }
    }
    IEnumerator DriveChild(FactoryLiftRig rig, Vector3 target, bool reverse, Vector3 facing, bool dock, Action done)
    { if(dock)yield return rig.DriveDock(target,reverse,facing);else yield return rig.Drive(target,reverse,facing);done(); }
    static void Attach(Worker w)
    {
        var rig = w.Rig; var cargo = w.Cargo;
        var point = rig.Support;
        if (w.ClearRetreatMeters < 4f)
        {
            cargo.rotation = rig.Body.rotation;
            point += rig.Body.forward * V46CargoForward;
            point.y = rig.Floor + w.BladeRestHeight + rig.CurrentLiftHeight;
        }
        cargo.SetParent(rig.Fork, true);
        SetBase(cargo, point);
        var mesh = cargo.GetComponent<MeshFilter>();
        if (mesh && mesh.sharedMesh) rig.Carry(cargo, mesh.sharedMesh.bounds, true);
    }
    static void SetBase(Transform cargo, Vector3 point)
    {
        var renderer = cargo.GetComponent<Renderer>();
        if (!renderer) return;
        var b = renderer.bounds;
        cargo.position += point - new Vector3(b.center.x, b.min.y, b.center.z);
    }
    void OnEnable()
    {
        if (stock != null) foreach (var worker in workers) StartCoroutine(Cycle(worker));
    }
    void OnDestroy()
    { foreach(var w in workers)if(w?.Rig!=null)w.Rig.ReleaseBayClaims(); }
    void OnDisable()
    {
        StopAllCoroutines();
        foreach (var w in workers)
        {
            Traffic.CancelPendingOperation(w.Rig.Body.GetInstanceID());
            w.Rig.CancelDrive(); w.Rig.ClearPickupContact(); // Keep active trip and bay admission across disable/re-enable.
            if (w.PendingPickup) { w.Rig.ReleaseCargo(); w.PendingPickup.SetParent(rackCargoParent, true); w.PendingPickup.SetPositionAndRotation(w.PendingPosition, w.PendingRotation); w.PendingPickup=null; }
            if (w.Settling && w.Cargo) { var rb=w.Cargo.GetComponent<Rigidbody>(); if(rb)rb.isKinematic=true; Attach(w); w.Settling=false; }
            if (w.InboundTicket != 0) { w.CancelInbound?.Invoke(w.InboundTicket); w.InboundTicket = 0; }
            if (w.Ticket.Valid) { stock.Cancel(w.Ticket); w.Ticket = default; }
            if (w.HasLease) { w.DoorLeases.Release(w.Lease); w.HasLease = false; }
            w.Door.requested = w.DoorLeases.Held;
        }
    }
}
























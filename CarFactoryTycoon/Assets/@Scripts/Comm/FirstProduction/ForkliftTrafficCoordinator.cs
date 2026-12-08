using System.Collections.Generic;
using UnityEngine;

/// <summary>Shared lane ownership and explicit fleet registration for planning and safe motion.</summary>
public sealed class ForkliftTrafficCoordinator : MonoBehaviour
{
    readonly ForkliftLaneReservations reservations = new ForkliftLaneReservations();
    // Warehouse operations use independent resource bits; multiple overlapping
    // volumes are legal and each bit is held until the whole footprint clears it.
    public const int ServiceALaneEast=1, ServiceALaneWest=2, ServiceBLaneEast=4, ServiceBLaneWest=8;
    public const int WestYard=16, EastYard=32, VehicleDoor=64, InboundDoor=128, OutboundDoor=256;
    public const int NorthHub=512, WestSpine=1024, EastSpine=2048, Production=4096;
    public const int ServiceA=ServiceALaneEast|ServiceALaneWest, ServiceB=ServiceBLaneEast|ServiceBLaneWest;
    public const int Transit=WestYard|EastYard|VehicleDoor|InboundDoor|OutboundDoor|NorthHub|WestSpine|EastSpine;
    sealed class OperationRequest { public int Owner,Mask; public bool Egress; }
    readonly Dictionary<int,int> operationOwners = new Dictionary<int,int>();
    readonly Dictionary<int,List<Collider>> operationVolumes = new Dictionary<int,List<Collider>>();
    readonly List<OperationRequest> operationQueue = new List<OperationRequest>();
    sealed class OperationPresence { public Transform Body,Cargo; }
    readonly Dictionary<int,OperationPresence> operationPresence = new Dictionary<int,OperationPresence>();
    void PruneAbsentOperations()
    {
        var absent=new List<int>();
        foreach(var item in operationPresence)
            if((!item.Value.Body || !item.Value.Body.gameObject.activeInHierarchy) && (!item.Value.Cargo || !item.Value.Cargo.gameObject.activeInHierarchy))absent.Add(item.Key);
        foreach(int owner in absent)
        {
            var bits=new List<int>();foreach(var held in operationOwners)if(held.Value==owner)bits.Add(held.Key);
            foreach(int bit in bits)operationOwners.Remove(bit);
            operationPresence.Remove(owner);CancelPendingOperation(owner);
        }
    }
    public void ConfigureOperationVolume(int bit,Collider volume)
    {
        if(bit<=0 || (bit & (bit-1))!=0 || !volume || !volume.isTrigger || !volume.GetComponent<ForkliftNonBlockingSensor>() )
            throw new System.ArgumentException("Operation resource needs one unique bit and sensor volume");
        if(!operationVolumes.TryGetValue(bit,out var volumes)){volumes=new List<Collider>();operationVolumes.Add(bit,volumes);}
        if(volumes.Contains(volume))throw new System.ArgumentException("Duplicate operation volume");
        volumes.Add(volume);
    }
    // Read-only masks for short concurrent-motion and yield diagnostics.
    public int OperationHeldMask(int owner) { int mask=0;foreach(var item in operationOwners)if(item.Value==owner)mask|=item.Key;return mask; }
    public bool ServiceOwnedByOther(int owner,int mask)
    { foreach(var item in operationOwners)if((item.Key & mask)!=0 && item.Value!=owner)return true;return false; }
    public int OperationPendingMask(int owner) { var r=operationQueue.Find(x=>x.Owner==owner);return r==null?0:r.Mask; }
    public bool OperationPendingIsEgress(int owner) { var r=operationQueue.Find(x=>x.Owner==owner);return r!=null && r.Egress; }
    public bool OwnsOperation(int owner,int mask)
    {
        foreach(var item in operationVolumes)if((mask & item.Key)!=0 && (!operationOwners.TryGetValue(item.Key,out int held) || held!=owner))return false;
        int known=0;foreach(var item in operationVolumes)known|=item.Key;
        return mask!=0 && (mask & ~known)==0;
    }
    bool PeerInOperation(int owner,int bit,Collider volume)
    {
        if(!volume || !volume.enabled || !volume.gameObject.activeInHierarchy)return true;
        foreach(var item in registered)
        {
            var peer=item.Value;if(item.Key==owner || !peer.Body || !peer.Body.gameObject.activeInHierarchy)continue;
            bool hasLease=false;foreach(var held in operationOwners)if(held.Value==item.Key){hasLease=true;break;}
            bool parked=false;
            if((bit & Transit)!=0 && !hasLease)foreach(var bay in privateBays)
                if(bay.Owner==item.Key && bay.SafeParked){var delta=peer.Body.position-bay.Target;delta.y=0;if(delta.sqrMagnitude<=.0009f)parked=true;}
            if(!parked && peer.Footprint.Occupies(volume,peer.Body.position,peer.Body.rotation))return true;
        }
        return false;
    }
    bool OperationAvailable(int owner,int mask)
    {
        foreach(var item in operationVolumes)
        {
            if((mask & item.Key)==0)continue;
            if(operationOwners.TryGetValue(item.Key,out int held) && held!=owner)return false;
            // A retained own lease remains valid; collision safety still applies to motion.
            if(held==owner)continue;
            foreach(var volume in item.Value)if(PeerInOperation(owner,item.Key,volume))return false;
        }
        return true;
    }
    public bool TryAcquireOperation(int owner,int mask,bool egress=false)
    {
        PruneAbsentOperations();
        if(!registered.TryGetValue(owner,out var entry) || !entry.Body || !entry.Body.gameObject.activeInHierarchy || mask==0)return false;
        int known=0;foreach(var item in operationVolumes)known|=item.Key;
        if((mask & ~known)!=0)return false;
        if(OwnsOperation(owner,mask)) { CancelPendingOperation(owner);return true; }
        var request=operationQueue.Find(x=>x.Owner==owner);
        if(request==null){request=new OperationRequest{Owner=owner};operationQueue.Add(request);}
        request.Mask=mask;request.Egress=egress;
        if(!OperationAvailable(owner,mask))return false;
        foreach(var earlier in operationQueue)
        {
            if(earlier==request)break;
            if((earlier.Mask & mask)!=0 && (earlier.Egress || !egress) && OperationAvailable(earlier.Owner,earlier.Mask))return false;
        }
        // Runnable egress outranks ingress. A blocked older job cannot serialize
        // an unrelated service area merely because it also needs transit.
        if(!egress)foreach(var other in operationQueue)if(other!=request && other.Egress && (other.Mask & mask)!=0 && OperationAvailable(other.Owner,other.Mask))return false;
        foreach(var item in operationVolumes)if((mask & item.Key)!=0)operationOwners[item.Key]=owner;
        operationPresence[owner]=new OperationPresence{Body=entry.Body,Cargo=entry.Cargo};
        foreach(var bay in privateBays)if(bay.Owner==owner)bay.SafeParked=false;
        operationQueue.Remove(request);return true;
    }
    public void CancelPendingOperation(int owner) { operationQueue.RemoveAll(x=>x.Owner==owner); }
    public bool OperationMotionAllowed(int owner,ForkliftFootprint footprint,Vector3 position,Quaternion rotation)
    {
        foreach(var item in operationVolumes)
            foreach(var volume in item.Value)
                if(footprint.Occupies(volume,position,rotation) && (!operationOwners.TryGetValue(item.Key,out int held) || held!=owner))return false;
        return true;
    }
    public bool OperationSweepAllowed(int owner,ForkliftFootprint footprint,Vector3 start,Quaternion startRotation,Vector3 end,Quaternion endRotation,bool preciseDock=false) =>
        OperationSweepAllowed(owner, footprint, start, startRotation, end, endRotation, out _, preciseDock);

    internal bool OperationSweepAllowed(int owner, ForkliftFootprint footprint, Vector3 start,
        Quaternion startRotation, Vector3 end, Quaternion endRotation, out int blocked, bool preciseDock = false)
    {
        blocked = 0;
        foreach (var item in operationVolumes)
        {
            if (operationOwners.TryGetValue(item.Key, out int held) && held == owner) continue;
            foreach (var volume in item.Value)
            {
                if (!footprint.OccupiesMotion(volume, start, startRotation, end, endRotation, preciseDock)) continue;
                blocked = item.Key;
                return false;
            }
        }
        return true;
    }
    internal int OperationSweepMask(ForkliftFootprint footprint, Vector3 start, Quaternion startRotation,
        Vector3 end, Quaternion endRotation)
    {
        int mask = 0;
        foreach (var item in operationVolumes)
            foreach (var volume in item.Value)
            {
                if (!footprint.OccupiesMotion(volume, start, startRotation, end, endRotation)) continue;
                mask |= item.Key;
                break;
            }
        return mask;
    }

    public bool OperationLiftAllowed(int owner,ForkliftFootprint footprint,Vector3 position,Quaternion rotation,float delta)
    {
        var swept=footprint.WorldLiftSweepAabbs(position,rotation,delta);
        bool atPrivateHome=false;
        foreach(var bay in privateBays)if(bay.Owner==owner){var d=position-bay.Target;d.y=0;if(d.sqrMagnitude<=.0009f)atPrivateHome=true;}
        foreach(var item in operationVolumes)
        {
            if(operationOwners.TryGetValue(item.Key,out int held) && held==owner)continue;
            // Lifting a box while stationary in its own private home is allowed;
            // actual solid and peer lift sweeps still run before any movement.
            if(atPrivateHome && (item.Key & Transit)!=0)continue;
            foreach(var volume in item.Value)foreach(var box in swept)if(volume.bounds.Intersects(box))return false;
        }
        return true;
    }
    public bool ReleaseOperationWhenClear(int owner,int mask)
    {
        if(!registered.TryGetValue(owner,out var entry) || !entry.Body || entry.Footprint==null)return false;
        bool fullyClear = true;
        foreach (var item in operationVolumes)
        {
            if ((mask & item.Key) == 0 || !operationOwners.TryGetValue(item.Key, out int held) || held != owner) continue;
            bool occupied = false;
            foreach (var volume in item.Value)
                if (entry.Footprint.Occupies(volume, entry.Body.position, entry.Body.rotation))
                {
                    occupied = true;
                    break;
                }
            if (occupied) fullyClear = false;
            else operationOwners.Remove(item.Key);
        }
        return fullyClear;
    }

    // Call only after the rig is stopped and the caller has verified its own private home.
    public bool ReleaseTransitAtPrivateHome(int owner,Vector3 home)
    {
        if(!registered.TryGetValue(owner,out var entry) || !entry.Body)return false;
        bool matches=false;foreach(var bay in privateBays)if(bay.Owner==owner && (bay.Target-home).sqrMagnitude<.0001f)matches=true;
        var delta=entry.Body.position-home;delta.y=0;
        if(!matches || delta.sqrMagnitude>.0009f)return false;
        var release=new List<int>();foreach(var item in operationOwners)if(item.Value==owner && (item.Key & Transit)!=0)release.Add(item.Key);
        foreach(int bit in release)operationOwners.Remove(bit);
        foreach(var bay in privateBays)if(bay.Owner==owner && (bay.Target-home).sqrMagnitude<.0001f)bay.SafeParked=true;
        ReleaseBays(owner);return true;
    }
    sealed class FleetEntry { public Transform Body,Cargo; public ForkliftFootprint Footprint; }
    readonly Dictionary<int, FleetEntry> registered = new Dictionary<int, FleetEntry>();
    sealed class BayClaim { public int Owner; public Vector3 Target; public Bounds Space; public bool Arrived; }
    readonly List<BayClaim> bays=new List<BayClaim>();
    // A bay conflict means that the recorded corridor sweep overlaps that bay's
    // protected space, not merely that the corridor leads to the bay.
    sealed class BayConflict { public Vector3 Target;public Bounds Area;public int[] CorridorIds; }
    readonly List<BayConflict> bayConflicts=new List<BayConflict>();
    readonly Dictionary<int,Collider> conflictVolumes=new Dictionary<int,Collider>();
    readonly Dictionary<int,int> corridorOwners=new Dictionary<int,int>();
    public void ConfigureBayCorridorConflict(Vector3 target,Bounds area,int[] ids,Collider[] volumes)
    {
        if(ids==null || volumes==null || ids.Length==0 || ids.Length!=volumes.Length)throw new System.ArgumentException("Bay conflict configuration incomplete");
        foreach(var existing in bayConflicts)if(SameTarget(existing.Target,target))throw new System.ArgumentException("Duplicate bay conflict target");
        for(int i=0;i<ids.Length;i++)
        {
            if(ids[i]<=0 || !volumes[i] || !volumes[i].isTrigger)throw new System.ArgumentException("Invalid conflict corridor");
            if(conflictVolumes.TryGetValue(ids[i],out var current) && current!=volumes[i])throw new System.ArgumentException("Corridor volume mismatch");
            conflictVolumes[ids[i]]=volumes[i];
        }
        bayConflicts.Add(new BayConflict{Target=target,Area=area,CorridorIds=(int[])ids.Clone()});
    }
    static bool SameTarget(Vector3 a,Vector3 b){var d=a-b;d.y=0;return d.sqrMagnitude<.01f;}
    BayConflict ConflictFor(Vector3 target){foreach(var c in bayConflicts)if(SameTarget(c.Target,target))return c;return null;}
    static bool Contains(BayConflict conflict,int id){foreach(int value in conflict.CorridorIds)if(value==id)return true;return false;}
    static bool Intersects(BayConflict a,BayConflict b){foreach(int id in a.CorridorIds)if(Contains(b,id))return true;return false;}
    bool PeerInArea(int ownerId,Bounds area)
    {
        foreach(var entry in registered)
        {
            var peer=entry.Value;if(entry.Key==ownerId || !peer.Body || !peer.Body.gameObject.activeInHierarchy)continue;
            foreach(var b in peer.Footprint.WorldAabbs(peer.Body.position,peer.Body.rotation))if(area.Intersects(b))return true;
        }
        return false;
    }
    bool PeerInCorridor(int ownerId,Collider volume)
    {
        if(!volume || !volume.enabled || !volume.gameObject.activeInHierarchy)return true;
        foreach(var entry in registered)
        {
            var peer=entry.Value;if(entry.Key==ownerId || !peer.Body || !peer.Body.gameObject.activeInHierarchy)continue;
            if(peer.Footprint.Occupies(volume,peer.Body.position,peer.Body.rotation))return true;
        }
        return false;
    }
    void ForgetCorridors(int ownerId)
    {
        var remove=new List<int>();foreach(var entry in corridorOwners)if(entry.Value==ownerId)remove.Add(entry.Key);
        foreach(int id in remove)corridorOwners.Remove(id);
    }
    sealed class PrivateBay { public int Owner; public Vector3 Target; public bool SafeParked; }
    readonly List<PrivateBay> privateBays=new List<PrivateBay>();
    public void RegisterPrivateBay(int ownerId,Vector3 target)
    {
        foreach(var bay in privateBays)if((bay.Target-target).sqrMagnitude<.0001f)
        { if(bay.Owner!=ownerId)throw new System.InvalidOperationException("Private bay already assigned");return; }
        bool parked=false;
        if(registered.TryGetValue(ownerId,out var entry) && entry.Body){var delta=entry.Body.position-target;delta.y=0;parked=delta.sqrMagnitude<=.0009f;}
        privateBays.Add(new PrivateBay{Owner=ownerId,Target=target,SafeParked=parked});
    }

    // Destination is claimed before entering a shared corridor and retained until
    // the complete footprint has subsequently left the reserved bay space.
    public bool TryClaimBay(int ownerId,Vector3 target,Quaternion rotation)
    {
        if(!registered.TryGetValue(ownerId,out var entry) || !entry.Body || entry.Footprint==null)return false;
        var conflict=ConflictFor(target);
        if(conflict!=null)
        {
            foreach(var other in bays)
            {
                if(other.Owner==ownerId)continue;
                var otherConflict=ConflictFor(other.Target);
                if(otherConflict!=null && Intersects(conflict,otherConflict))return false;
            }
            foreach(int id in conflict.CorridorIds)
            {
                if(corridorOwners.TryGetValue(id,out int holder) && holder!=ownerId)return false;
                if(!conflictVolumes.TryGetValue(id,out var volume) || PeerInCorridor(ownerId,volume))return false;
            }
        }
        foreach(var bay in privateBays)if((bay.Target-target).sqrMagnitude<.0001f && bay.Owner!=ownerId)return false;
        BayClaim existing=null;foreach(var own in bays)if(own.Owner==ownerId && (own.Target-target).sqrMagnitude<.0001f){existing=own;break;}
        var boxes=entry.Footprint.WorldAabbs(target,rotation);if(boxes.Count==0)return false;
        var space=boxes[0];for(int i=1;i<boxes.Count;i++)space.Encapsulate(boxes[i]);
        space.Expand(new Vector3(1f,.1f,1f));
        foreach(var other in bays)if(other.Owner!=ownerId && other.Space.Intersects(space))return false;
        foreach(var peer in registered)
        {
            if(peer.Key==ownerId || !peer.Value.Body || !peer.Value.Body.gameObject.activeInHierarchy)continue;
            foreach(var b in peer.Value.Footprint.WorldAabbs(peer.Value.Body.position,peer.Value.Body.rotation))if(space.Intersects(b))return false;
        }
        // Drop competing queued tickets only, never an active corridor lease.
        if(conflict!=null)foreach(int id in conflict.CorridorIds)reservations.CancelPendingExcept(id,ownerId);
        if(existing!=null){existing.Space=space;existing.Arrived=false;}else bays.Add(new BayClaim{Owner=ownerId,Target=target,Space=space});return true;
    }
    public void MarkBayArrived(int ownerId,Vector3 target)
    { foreach(var bay in bays)if(bay.Owner==ownerId && (bay.Target-target).sqrMagnitude<.0001f)bay.Arrived=true; }
    public void ReleaseBaysWhenClear(int ownerId,ForkliftFootprint footprint,Vector3 position,Quaternion rotation)
    {
        var boxes=footprint.WorldAabbs(position,rotation);
        for(int i=bays.Count-1;i>=0;i--)
        {
            var bay=bays[i];if(bay.Owner!=ownerId || !bay.Arrived)continue;
            bool overlaps=false;foreach(var b in boxes)if(bay.Space.Intersects(b)){overlaps=true;break;}
            if(!overlaps)bays.RemoveAt(i);
        }
    }
    public void ReleaseBays(int ownerId) { bays.RemoveAll(x=>x.Owner==ownerId); }
    public void RetainBay(int ownerId,Vector3 target) { bays.RemoveAll(x=>x.Owner==ownerId && !x.Arrived && (x.Target-target).sqrMagnitude>=.0001f); }

    public void Register(int ownerId, Transform body, Transform cargo, ForkliftFootprint footprint)
    {
        if(!body || footprint==null)throw new System.ArgumentException("Fleet body and footprint required");
        registered[ownerId] = new FleetEntry{Body=body,Cargo=cargo,Footprint=footprint};
        if(operationPresence.TryGetValue(ownerId,out var operation)){operation.Body=body;operation.Cargo=cargo;}
    }
    public void Unregister(int ownerId) { CancelPendingOperation(ownerId); reservations.Release(ownerId);ForgetCorridors(ownerId);ReleaseBays(ownerId);privateBays.RemoveAll(x=>x.Owner==ownerId);registered.Remove(ownerId); }
    public bool TryReserve(int ownerId, int corridorId, int priority, Collider volume)
    {
        if(corridorId==0)return true;
        if(!registered.ContainsKey(ownerId) || !volume || !volume.enabled || !volume.gameObject.activeInHierarchy || !volume.isTrigger)return false;
        bool tracked=conflictVolumes.TryGetValue(corridorId,out var expected);
        if(tracked && volume!=expected){reservations.CancelPending(ownerId,corridorId);return false;}
        // Verify authoritative ownership before checking new admissions. The same
        // owner retains its lease across follower segments; motion still sweeps.
        if(reservations.Owns(ownerId,corridorId))
        {
            if(tracked)
            {
                if(corridorOwners.TryGetValue(corridorId,out int mirrorOwner) && mirrorOwner!=ownerId)return false;
                corridorOwners[corridorId]=ownerId;
            }
            return true;
        }
        if(tracked)
        {
            foreach(var bay in bays)
            {
                var conflict=ConflictFor(bay.Target);
                if(bay.Owner!=ownerId && conflict!=null && Contains(conflict,corridorId))
                {reservations.CancelPending(ownerId,corridorId);return false;}
            }
            foreach(var conflict in bayConflicts)
                if(Contains(conflict,corridorId) && PeerInArea(ownerId,conflict.Area))
                {reservations.CancelPending(ownerId,corridorId);return false;}
        }
        // Reservation cancellation cannot make an active vehicle occupying the corridor disappear.
        foreach(var entry in registered)
        {
            var peer=entry.Value;if(entry.Key==ownerId || !peer.Body || !peer.Body.gameObject.activeInHierarchy)continue;
            if(peer.Footprint.Occupies(volume,peer.Body.position,peer.Body.rotation))return false;
        }
        bool acquired=reservations.TryAcquire(ownerId,corridorId,priority);
        if(acquired && conflictVolumes.ContainsKey(corridorId))corridorOwners[corridorId]=ownerId;
        return acquired;
    }
    public void Cancel(int ownerId) { reservations.Release(ownerId);ForgetCorridors(ownerId); }

    public bool ReleaseWhenClear(int ownerId, Collider corridorVolume, ForkliftFootprint footprint, Vector3 position, Quaternion rotation)
    {
        if(!corridorVolume || footprint==null || footprint.Occupies(corridorVolume,position,rotation))return false;
        reservations.Release(ownerId);ForgetCorridors(ownerId);return true;
    }

    // This is for planning only. Actual movement always checks all other fleet colliders.
    public List<Transform> OtherFleetForPlanning(int ownerId)
    {
        var result=new List<Transform>();foreach(var entry in registered)
            if(entry.Key!=ownerId){if(entry.Value.Body)result.Add(entry.Value.Body);if(entry.Value.Cargo)result.Add(entry.Value.Cargo);}
        return result;
    }

    // Include same-tick peer poses and collider-free payloads before PhysX's next step.
    public bool ClearLiftOfFleet(int ownerId, ForkliftFootprint footprint, Vector3 position,
        Quaternion rotation, float deltaMeters) =>
        ClearOfFleet(ownerId, footprint.WorldLiftSweepAabbs(position, rotation, deltaMeters));

    public bool ClearOfFleet(int ownerId, ForkliftFootprint footprint, Vector3 position, Quaternion rotation) =>
        ClearOfFleet(ownerId, footprint.WorldAabbs(position, rotation));

    internal bool ClearMotionOfFleet(int ownerId, ForkliftFootprint footprint, Vector3 start,
        Quaternion startRotation, Vector3 end, Quaternion endRotation) =>
        ClearOfFleet(ownerId, footprint.WorldMotionSweepAabbs(start, startRotation, end, endRotation));

    bool ClearOfFleet(int ownerId, List<Bounds> own)
    {
        foreach (var bay in bays)
            if (bay.Owner != ownerId)
                foreach (var bounds in own)
                    if (bay.Space.Intersects(bounds)) return false;

        foreach (var entry in registered)
        {
            var peer = entry.Value;
            if (entry.Key == ownerId || !peer.Body || !peer.Body.gameObject.activeInHierarchy) continue;
            var other = peer.Footprint.WorldAabbs(peer.Body.position, peer.Body.rotation);
            foreach (var a in own)
                foreach (var b in other)
                    if (a.Intersects(b)) return false;
        }
        return true;
    }
}
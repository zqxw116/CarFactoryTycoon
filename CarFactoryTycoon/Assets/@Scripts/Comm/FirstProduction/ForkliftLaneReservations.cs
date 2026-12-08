using System.Collections.Generic;
/// <summary>One exclusive reservation per truck; no vehicle may hold one lane while waiting for another.</summary>
public sealed class ForkliftLaneReservations
{
    sealed class Request { public int Owner,Lane,Priority; public long Ticket; }
    readonly Dictionary<int,int> laneOwners=new Dictionary<int,int>();
    readonly Dictionary<int,int> ownerLanes=new Dictionary<int,int>();
    readonly List<Request> waiting=new List<Request>();
    long nextTicket;
    public bool Owns(int owner,int lane)
        => ownerLanes.TryGetValue(owner,out int held) && held==lane && laneOwners.TryGetValue(lane,out int actualOwner) && actualOwner==owner;
    public bool TryAcquire(int owner,int lane,int priority)
    {
        int existing;
        if(ownerLanes.TryGetValue(owner,out existing))return existing==lane;
        var request=waiting.Find(x=>x.Owner==owner);
        if(request!=null && request.Lane!=lane){waiting.Remove(request);request=null;}
        if(request==null){request=new Request{Owner=owner,Lane=lane,Priority=priority,Ticket=nextTicket++};waiting.Add(request);}
        if(laneOwners.ContainsKey(lane))return false;
        Request winner=null;
        foreach(var item in waiting)
            if(item.Lane==lane && (winner==null || item.Priority<winner.Priority || (item.Priority==winner.Priority && item.Ticket<winner.Ticket)))winner=item;
        if(winner!=request)return false;
        waiting.Remove(request);laneOwners.Add(lane,owner);ownerLanes.Add(owner,lane);return true;
    }
    // Cancel queued requests only; an active lane owner must never be revoked.
    public void CancelPending(int owner,int lane) { waiting.RemoveAll(x=>x.Owner==owner && x.Lane==lane); }
    public void CancelPendingExcept(int lane,int owner) { waiting.RemoveAll(x=>x.Lane==lane && x.Owner!=owner); }
    public void Release(int owner)
    {
        int lane;if(ownerLanes.TryGetValue(owner,out lane)){ownerLanes.Remove(owner);laneOwners.Remove(lane);}
        waiting.RemoveAll(x=>x.Owner==owner);
    }
}



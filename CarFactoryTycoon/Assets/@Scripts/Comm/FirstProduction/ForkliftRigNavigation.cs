using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum ForkliftReachability { Reachable, BlockedOrUnknown }

/// <summary>Navigation implementation behind the existing forklift coroutine API.</summary>
internal sealed class ForkliftRigNavigation
{
    readonly Transform body, fork;
    readonly ForkliftMastSupport mastSupport;
    readonly Vector3 frontAxle, restFork;
    readonly Action<Vector3,Quaternion,bool> move;
    readonly Func<Transform> cargo;
    readonly Func<Bounds?> cargoBounds;
    readonly Func<bool> warehouseBox;
    readonly Func<float> floor;
    readonly ForkliftLaneNetwork network;
    readonly ForkliftTrafficCoordinator traffic;
    readonly int ownerId, priority;
    Collider pickupContact;
    ForkliftNavigationRuntime.PickupAnchors pickupAnchors;
    int generation;
    int planningRevision;
    ForkliftNavigationFollower follower;
    ForkliftNavigationRuntime.BlockedSegments previousBlocks;
    public string Obstruction {get;private set;}
    public Vector3? CurrentDriveTarget {get;private set;}
    public bool IsDocking {get;private set;}
    public bool DriveReverse {get;private set;}
    public bool HasActivePath => follower!=null && follower.State!=ForkliftNavigationFollower.Result.Arrived && follower.State!=ForkliftNavigationFollower.Result.Cancelled;
    public bool LastLiftReached {get;private set;}
    public float CurrentLiftHeight => fork.localPosition.y-restFork.y;

    internal ForkliftRigNavigation(Transform body,Transform fork,Vector3 frontAxle,Vector3 restFork,
        Func<Transform> cargo,Func<Bounds?> cargoBounds,Func<bool> warehouseBox,Func<float> floor,Action<Vector3,Quaternion,bool> move,
        ForkliftLaneNetwork network,ForkliftTrafficCoordinator traffic,int priority,ForkliftMastSupport mastSupport)
    {
        this.body=body;this.fork=fork;this.frontAxle=frontAxle;this.restFork=restFork;
        this.cargo=cargo;this.cargoBounds=cargoBounds;this.warehouseBox=warehouseBox;this.floor=floor;this.move=move;
        this.network=network;this.traffic=traffic;this.priority=priority;this.mastSupport=mastSupport;ownerId=body.GetInstanceID();
    }
    ForkliftFootprint Snapshot()
    {
        if(!network || !traffic || !body || !fork)throw new InvalidOperationException("Navigation configuration missing");
        return ForkliftFootprint.Capture(body,fork,cargo(),cargoBounds(),network.floors,pickupContact);
    }
    Quaternion GoalRotation(Vector3 target,bool reverse,Vector3? facing)
    {
        Vector3 d=facing.HasValue?Vector3.ProjectOnPlane(facing.Value,Vector3.up):Vector3.ProjectOnPlane(target-body.position,Vector3.up)*(reverse?-1:1);
        return d.sqrMagnitude<.000001f?body.rotation:Quaternion.LookRotation(d.normalized);
    }
    static bool AtGoal(Transform body,Vector3 target,Quaternion desired)
        => Vector3.Distance(body.position,target)<=.03f && Quaternion.Angle(body.rotation,desired)<=1f;
    float TurningRadius(ForkliftFootprint footprint)
    {
        if(!cargo())return 1.8f;
        return warehouseBox() && footprint.CargoFitsWithinBody ? 1.8f : 3.2f;
    }
    IEnumerable<object> Plan(ForkliftNavigationRuntime.PlanningRequest request, Vector3 target, bool reverse,
        Quaternion desired, int token, bool localDock = false, bool reverseAisleExit = false, bool prepareEgress = false,
        bool readOnly = false)
    {
        if (token != generation) yield break;
        var position = body.position;
        var rotation = body.rotation;
        var forkPosition = fork.localPosition;
        var carried = cargo();
        var revision = planningRevision;
        request.Validate = () => token == generation && revision == planningRevision && body && fork &&
            (body.position - position).sqrMagnitude <= .000001f && Quaternion.Angle(body.rotation, rotation) <= .05f &&
            (fork.localPosition - forkPosition).sqrMagnitude <= .000001f && cargo() == carried;
        var footprint = Snapshot();
        request.Footprint = footprint;
        if (readOnly && !prepareEgress && AtGoal(body, target, desired))
        {
            request.Path = new List<ForkliftRoadPlanner.Leg>();
            yield break;
        }
        if (!readOnly) traffic.Register(ownerId, body, carried, footprint);
        yield return null;

        float radius = TurningRadius(footprint);
        if (reverseAisleExit)
        {
            foreach (var step in PlanReverseAisleExit(request, target, desired, footprint, radius)) yield return step;
            yield break;
        }

        if (!readOnly) previousBlocks ??= new ForkliftNavigationRuntime.BlockedSegments();
        foreach (var step in ForkliftNavigationRuntime.PlanSteps(request, network, traffic, ownerId, body, frontAxle,
            target, desired, reverse, radius, prepareEgress ? null : pickupAnchors, localDock, !readOnly,
            readOnly ? null : previousBlocks)) yield return step;

        if (prepareEgress && request.Path != null)
        {
            var path = request.Path;
            request.Path = null;
            foreach (var step in BuildEgressMask(request, path, position.y)) yield return step;
            request.Path = path;
        }
    }
    public ForkliftReachability EvaluateReachability(Vector3 target,bool reverse,Vector3? facing)
    {
        try
        {
            // Registering or reserving is prohibited in a read-only query. Existing registration
            // is established on Configure/Carry/Release and updated by RefreshFootprint.
            var footprint=Snapshot();
            target.y=floor();
            if(AtGoal(body,target,GoalRotation(target,reverse,facing)))return ForkliftReachability.Reachable;
            return ForkliftNavigationRuntime.Plan(network,traffic,ownerId,body,frontAxle,footprint,target,GoalRotation(target,reverse,facing),reverse,TurningRadius(footprint),pickupAnchors)!=null
                ? ForkliftReachability.Reachable:ForkliftReachability.BlockedOrUnknown;
        }
        catch(Exception) { return ForkliftReachability.BlockedOrUnknown; }
    }
    internal ForkliftNavigationRuntime.PlanningRequest BeginReachability(Vector3 target, bool reverse, Vector3? facing)
    {
        int token = generation;
        target.y = floor();
        var desired = GoalRotation(target, reverse, facing);
        return new ForkliftNavigationRuntime.PlanningRequest(request =>
            Plan(request, target, reverse, desired, token, readOnly: true));
    }
    public bool TryClaimBay(Vector3 target,Vector3 facing)
    {
        try
        {
            target.y=floor();var d=Vector3.ProjectOnPlane(facing,Vector3.up);
            if(d.sqrMagnitude<.0001f)return false;
            var footprint = Snapshot();
            var rotation = Quaternion.LookRotation(d);
            traffic.Register(ownerId, body, cargo(), footprint);
            if (!footprint.ClearPose(target, rotation, .005f, out var obstacle))
            {
                Obstruction = obstacle;
                return false;
            }
            bool claimed = traffic.TryClaimBay(ownerId, target, rotation);
            Obstruction = claimed ? null : "Exit bay is occupied";
            return claimed;
        }
        catch(Exception e){Obstruction=e.Message;return false;}
    }
    public void MarkBayArrived(Vector3 target){target.y=floor();traffic.MarkBayArrived(ownerId,target);}
    public void ReleaseBayClaims(){if(traffic)traffic.ReleaseBays(ownerId);}
    public void RetainBayClaim(Vector3 target){target.y=floor();if(traffic)traffic.RetainBay(ownerId,target);}
    public void RefreshFootprint()
    { planningRevision++;try{traffic.Register(ownerId,body,cargo(),Snapshot());}catch(Exception e){Obstruction=e.Message;} }
    public void SetProductionPickupAnchors(Vector3 road,Vector3 approach,Vector3 dock,Vector3 facing)
    {
        var direction=Vector3.ProjectOnPlane(facing,Vector3.up);
        if(direction.sqrMagnitude<.0001f)throw new ArgumentException("Pickup facing required");
        planningRevision++;
        pickupAnchors=new ForkliftNavigationRuntime.PickupAnchors{Road=road,Approach=approach,Dock=dock,Facing=Quaternion.LookRotation(direction.normalized)};
    }
    public void SetProductionReturnAnchors(Vector3 east,Vector3 road,Vector3 transition,Vector3 clear,Vector3 inside)
    {
        if(pickupAnchors==null)throw new InvalidOperationException("Pickup anchors required before return anchors");
        planningRevision++;
        pickupAnchors.Returning=true;pickupAnchors.ReturnEast=east;pickupAnchors.ReturnRoad=road;
        pickupAnchors.ReturnTransition=transition;pickupAnchors.ReturnClear=clear;pickupAnchors.ReturnInside=inside;
    }
    public void ClearProductionPickupAnchors() { planningRevision++;pickupAnchors=null; }
    public void SetPickupContact(Collider target) { pickupContact=target;RefreshFootprint(); }
    public void ClearPickupContact() { pickupContact=null;RefreshFootprint(); }
    public bool EvaluateLiftClearance(float targetMeters)
    {
        try { return LiftClear(Snapshot(), targetMeters - CurrentLiftHeight); }
        catch (Exception e) { Obstruction = e.Message; return false; }
    }

    internal bool CanTransferAtRack(Vector3 approach, Vector3 dock, Vector3 facing, float lift, Collider pickup, out string obstruction)
    {
        var footprint = ForkliftFootprint.Capture(body, fork, cargo(), cargoBounds(), network.floors, pickup);
        var rotation = Quaternion.LookRotation(facing);
        float delta = lift - CurrentLiftHeight;
        if (!footprint.ClearLift(approach, rotation, delta, out obstruction)) return false;
        footprint.ShiftLift(delta);
        return footprint.ClearMotion(approach, rotation, dock, rotation, out obstruction, preciseDock: true);
    }

    bool LiftClear(ForkliftFootprint footprint, float delta)
    {
        if (!traffic.OperationLiftAllowed(ownerId, footprint, body.position, body.rotation, delta))
            Obstruction = "Operation resource blocks lift";
        else if (!footprint.ClearLift(body.position, body.rotation, delta, out var reason))
            Obstruction = reason;
        else if (!traffic.ClearLiftOfFleet(ownerId, footprint, body.position, body.rotation, delta))
            Obstruction = "Fleet footprint blocks lift";
        else
            return true;
        return false;
    }

    public IEnumerator Lift(float targetMeters)
    {
        LastLiftReached = false;
        int token = generation;
        ForkliftFootprint footprint = null;
        Transform capturedCargo = null;
        while (Mathf.Abs(targetMeters - CurrentLiftHeight) > .001f)
        {
            if (token != generation) { while (true) yield return null; }
            var carried = cargo();
            if (footprint == null || carried != capturedCargo)
            {
                try
                {
                    footprint = Snapshot();
                    capturedCargo = carried;
                    traffic.Register(ownerId, body, carried, footprint);
                }
                catch (Exception e) { Obstruction = e.Message; footprint = null; }
            }

            float beforeHeight = CurrentLiftHeight;
            float next = Mathf.MoveTowards(beforeHeight, targetMeters, Time.fixedDeltaTime * 1.5f);
            if (footprint == null || !LiftClear(footprint, next - beforeHeight))
            {
                yield return new WaitForSeconds(.2f);
                continue;
            }

            var before = fork.position;
            fork.localPosition = restFork + Vector3.up * next;
            mastSupport?.SetHeight(next);
            if (carried && !carried.IsChildOf(fork)) carried.position += fork.position - before;
            footprint.ShiftLift(next - beforeHeight);
            Obstruction = null;
            yield return new WaitForFixedUpdate();
        }
        LastLiftReached = Mathf.Abs(targetMeters - CurrentLiftHeight) <= .001f;
    }

    IEnumerable<object> PlanReverseAisleExit(ForkliftNavigationRuntime.PlanningRequest request, Vector3 target,
        Quaternion desired, ForkliftFootprint footprint, float radius)
    {
        var currentAxle = body.position + body.rotation * frontAxle;
        var targetAxle = target + desired * frontAxle;
        Vector3 currentFacing = body.forward;
        Vector3 targetFacing = desired * Vector3.forward;
        var from = new ForkliftRoadPlanner.Pose(currentAxle.x, currentAxle.z, Math.Atan2(currentFacing.z, currentFacing.x));
        var to = new ForkliftRoadPlanner.Pose(targetAxle.x, targetAxle.z, Math.Atan2(targetFacing.z, targetFacing.x));
        double maximumLength = Vector3.Distance(body.position, target) + 3f * radius;
        foreach (var curve in ForkliftRoadPlanner.BuildCurves(from, to, radius, true))
        {
            if (curve.Length > maximumLength) continue;
            var leg = new ForkliftRoadPlanner.Leg { Geometry = curve, Reverse = true };
            var last = body.position;
            var lastRotation = body.rotation;
            int steps = Mathf.CeilToInt((float)curve.Length / .08f);
            bool clear = true;
            for (int step = 1; step <= steps; step++)
            {
                ForkliftNavigationRuntime.ToBody(leg.Sample(curve.Length * step / steps), body.position.y,
                    frontAxle, out var next, out var nextRotation);
                if (!traffic.OperationSweepAllowed(ownerId, footprint, last, lastRotation, next, nextRotation) ||
                    !footprint.ClearMotion(last, lastRotation, next, nextRotation, out _) ||
                    !traffic.ClearMotionOfFleet(ownerId, footprint, last, lastRotation, next, nextRotation))
                {
                    clear = false;
                    yield return null;
                    break;
                }
                last = next;
                lastRotation = nextRotation;
                yield return null;
            }
            if (!clear) continue;
            request.Path = new List<ForkliftRoadPlanner.Leg> { leg };
            yield break;
        }
        request.Failure = "No safe reverse aisle exit";
    }

    internal IEnumerator ReverseAisleExit(float spineX)
    {
        float radius = TurningRadius(Snapshot());
        float targetZ = (body.position + body.rotation * frontAxle).z - radius;
        return Drive(new Vector3(spineX, body.position.y, targetZ), true, Vector3.right, reverseAisleExit: true);
    }

    internal ForkliftNavigationRuntime.PlanningRequest PrepareAisleEgress(Vector3 target, Vector3 facing)
    {
        int token = generation;
        return new ForkliftNavigationRuntime.PlanningRequest(request =>
            Plan(request, target, false, GoalRotation(target, false, facing), token, prepareEgress: true, readOnly: true));
    }

    IEnumerable<object> BuildEgressMask(ForkliftNavigationRuntime.PlanningRequest request,
        List<ForkliftRoadPlanner.Leg> path, float y)
    {
        int required = 0;
        foreach (var leg in path)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt((float)leg.Geometry.Length / .08f));
            ForkliftNavigationRuntime.ToBody(leg.Sample(0), y, frontAxle, out var previous, out var previousRotation);
            for (int step = 1; step <= steps; step++)
            {
                ForkliftNavigationRuntime.ToBody(leg.Sample(leg.Geometry.Length * step / steps), y,
                    frontAxle, out var next, out var nextRotation);
                required |= traffic.OperationSweepMask(request.Footprint, previous, previousRotation, next, nextRotation);
                previous = next;
                previousRotation = nextRotation;
                yield return null;
            }
        }
        request.RequiredMask = required;
    }

    public IEnumerator Drive(Vector3 target,bool reverse,Vector3? facing,bool localDock=false,bool reverseAisleExit=false,
        ForkliftNavigationRuntime.PlanningRequest preparedPath=null)
    {
        if (preparedPath != null && !preparedPath.IsCurrent) preparedPath = null;
        int token=++generation;target.y=floor();
        CurrentDriveTarget=target;IsDocking=localDock;DriveReverse=reverse;
        // An explicit new target replaces a previous active drive. A finished leg may
        // still own its corridor until the next follower leaves its full footprint.
        if(follower!=null && follower.State!=ForkliftNavigationFollower.Result.Arrived)follower.Cancel();
        follower=null;
        var desired=GoalRotation(target,reverse,facing);
        if(AtGoal(body,target,desired)){Obstruction=null;CurrentDriveTarget=null;yield break;}
        while(true)
        {
            if(token!=generation){while(true)yield return null;}
            ForkliftFootprint footprint = preparedPath?.Footprint;
            List<ForkliftRoadPlanner.Leg> path = preparedPath?.Path;
            string failure = null;
            preparedPath = null;
            if (path == null)
            {
                using var request = new ForkliftNavigationRuntime.PlanningRequest(plan =>
                    Plan(plan, target, reverse, desired, token, localDock, reverseAisleExit));
                Obstruction = null;
                while (token == generation && !request.AdvanceBudgeted(Time.frameCount)) yield return null;
                if (token == generation && request.IsCurrent)
                {
                    footprint = request.Footprint;
                    path = request.Path;
                    failure = request.Failure;
                }
                else failure = request.Failure ?? "Forklift changed while planning";
            }
            if (token != generation) continue;
            if (path == null || path.Count == 0)
            {
                Obstruction = failure ?? "No safe lane route";
                // Keep the half-second retry delay in both simulation time and wall time.
                float retryGameTime = Time.time + .5f;
                double retryWallTime = Time.realtimeSinceStartupAsDouble + .5;
                do { yield return null; }
                while (token == generation &&
                    (Time.time < retryGameTime || Time.realtimeSinceStartupAsDouble < retryWallTime));
                continue;
            }
            follower=new ForkliftNavigationFollower(body,frontAxle,footprint,traffic,network,ownerId,priority,path,move,enforceOperations:true);
            while(true)
            {
                if(token!=generation){while(true)yield return null;}
                var state=follower.Step(Time.fixedDeltaTime,cargo()?2.24f:3.2f);
                if(state==ForkliftNavigationFollower.Result.Arrived)
                {
                    if(AtGoal(body,target,desired)){Obstruction=null;CurrentDriveTarget=null;yield break;}
                    Obstruction="Final pose not reached";break;
                }
                // A blocked vehicle keeps its route and reservations. Resume the
                // same tangent when the swept footprint is clear again.
                Obstruction=state==ForkliftNavigationFollower.Result.Waiting ? follower.Blocker : null;
                yield return new WaitForFixedUpdate();
            }
            follower.Cancel();follower=null;yield return new WaitForSeconds(.25f);
        }
    }
    public void CancelDrive()
    {generation++;CurrentDriveTarget=null;IsDocking=false;DriveReverse=false;if(follower!=null){follower.Cancel();follower=null;}if(traffic)traffic.Cancel(ownerId);pickupContact=null;pickupAnchors=null;}
    public void Dispose() { CancelDrive();if(traffic)traffic.Unregister(ownerId); }
}













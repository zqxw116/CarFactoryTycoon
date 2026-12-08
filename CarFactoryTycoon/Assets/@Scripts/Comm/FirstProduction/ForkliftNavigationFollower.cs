using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Fixed-tick lane follower; never reports arrival while blocked or cancelled.</summary>
internal sealed class ForkliftNavigationFollower
{
    internal enum Result { Following, Waiting, Arrived, Cancelled }
    readonly Transform body;
    readonly Vector3 frontAxle;
    readonly ForkliftFootprint footprint;
    readonly ForkliftTrafficCoordinator traffic;
    readonly ForkliftLaneNetwork network;
    readonly int ownerId, priority;
    readonly bool enforceOperations;
    readonly List<ForkliftRoadPlanner.Leg> route;
    readonly Action<Vector3,Quaternion,bool> move;
    int index,heldCorridor;
    double distance;
    public string Blocker {get;private set;}
    public Result State {get;private set;}=Result.Following;

    public ForkliftNavigationFollower(Transform body,Vector3 frontAxle,ForkliftFootprint footprint,ForkliftTrafficCoordinator traffic,
        ForkliftLaneNetwork network,int ownerId,int priority,List<ForkliftRoadPlanner.Leg> route,Action<Vector3,Quaternion,bool> move,bool enforceOperations=false)
    { this.body=body;this.frontAxle=frontAxle;this.footprint=footprint;this.traffic=traffic;this.network=network;this.ownerId=ownerId;this.priority=priority;this.route=route;this.move=move;this.enforceOperations=enforceOperations; }

    public Result Step(float dt,float speed)
    {
        if(State==Result.Cancelled || State==Result.Arrived)return State;
        if(!body || route==null || route.Count==0){Blocker="Missing route";return State=Result.Waiting;}
        var leg=route[index];
        if(heldCorridor!=0 && heldCorridor!=leg.Corridor)
        {
            var prior=Corridor(heldCorridor);if(!prior || !traffic.ReleaseWhenClear(ownerId,prior,footprint,body.position,body.rotation))
            {Blocker="Previous corridor not clear";return State=Result.Waiting;}
            heldCorridor=0;
        }
        if(leg.Corridor!=0 && heldCorridor!=leg.Corridor)
        {
            var volume=Corridor(leg.Corridor);if(!volume){Blocker="Missing corridor volume";return State=Result.Waiting;}
            if(heldCorridor!=0 || !traffic.TryReserve(ownerId,leg.Corridor,priority,volume)){Blocker="Corridor reserved";return State=Result.Waiting;}
            heldCorridor=leg.Corridor;
        }
        double remaining=Math.Min(.2,Math.Max(0,speed*dt));
        while(remaining>1e-8 && distance<leg.Geometry.Length-1e-8)
        {
            double step=Math.Min(.04,Math.Min(remaining,leg.Geometry.Length-distance));
            var p=leg.Sample(distance+step);Vector3 next;Quaternion nextRotation;
            ForkliftNavigationRuntime.ToBody(p,body.position.y,frontAxle,out next,out nextRotation);
            bool preciseDock=leg.Gate==ForkliftNavigationRuntime.PreciseDockMarker;
            if(enforceOperations && !traffic.OperationSweepAllowed(ownerId,footprint,body.position,body.rotation,next,nextRotation,preciseDock))
            { Blocker="Operation resource reserved";return State=Result.Waiting; }
            string obstruction;
            if(!footprint.ClearMotion(body.position,body.rotation,next,nextRotation,out obstruction,null,null,preciseDock) || !traffic.ClearMotionOfFleet(ownerId, footprint, body.position, body.rotation, next, nextRotation))
            { Blocker=obstruction ?? "Other forklift";return State=Result.Waiting; }
            move(next, nextRotation, leg.Reverse);
            traffic.ReleaseBaysWhenClear(ownerId, footprint, body.position, body.rotation);
            distance += step;
            remaining -= step;
        }
        if(distance>=leg.Geometry.Length-1e-8)
        {
            var end=leg.Sample(leg.Geometry.Length);Vector3 expected;Quaternion expectedRotation;
            ForkliftNavigationRuntime.ToBody(end,body.position.y,frontAxle,out expected,out expectedRotation);
            if(Vector3.Distance(body.position,expected)>.03f || Quaternion.Angle(body.rotation,expectedRotation)>1f)
            {Blocker="Pose not reached";return State=Result.Waiting;}
            index++;distance=0;
            if(heldCorridor!=0 && (index>=route.Count || route[index].Corridor!=heldCorridor))
            {
                var volume=Corridor(heldCorridor);if(volume && traffic.ReleaseWhenClear(ownerId,volume,footprint,body.position,body.rotation)){heldCorridor=0;}
            }
            if(index>=route.Count){Blocker=null;return State=Result.Arrived;}
        }
        Blocker=null;return State=Result.Following;
    }

    Collider Corridor(int id)
    { foreach(var corridor in network.corridors)if(corridor!=null && corridor.id==id)return corridor.volume;return null; }
    public void Cancel(){traffic.Cancel(ownerId);State=Result.Cancelled;Blocker=null;}
}




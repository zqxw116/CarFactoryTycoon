using System;
using System.Collections.Generic;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

/// <summary>Builds a lane-network plan without moving a truck or reserving a lane.</summary>
internal static class ForkliftNavigationRuntime
{
    // Negative Gate values are not authored gate indices; this marks a strict local dock leg.
    internal const int PreciseDockMarker = -1;
    internal static string LastFailure { get; private set; }
    static readonly Unity.Profiling.ProfilerMarker PlanProfile = new Unity.Profiling.ProfilerMarker("V46.Forklift.Plan");
    static readonly PlanningBudget FrameBudget = new();

    // Main-thread planning only. Fixed-update motion and traffic leases do not
    // consume this budget. A slice can exceed its time target by one work unit.
    internal sealed class PlanningBudget
    {
        internal const int FrameSteps = 192;
        const int SliceSteps = 64;
        static readonly long FrameTicks = Math.Max(1L, Stopwatch.Frequency / 500); // 2 ms
        static readonly long SliceTicks = Math.Max(1L, Stopwatch.Frequency * 3 / 4000); // 0.75 ms
        int frame = int.MinValue;
        int steps;
        long ticks;

        internal bool CanStart(int renderedFrame)
        {
            if (frame != renderedFrame)
            {
                frame = renderedFrame;
                steps = 0;
                ticks = 0;
            }
            return steps < FrameSteps && ticks < FrameTicks;
        }

        internal bool CanContinue(int sliceSteps, long sliceTicks) =>
            sliceSteps < SliceSteps && steps + sliceSteps < FrameSteps &&
            sliceTicks < SliceTicks && ticks + sliceTicks < FrameTicks;

        internal void Record(int sliceSteps, long sliceTicks)
        {
            steps += sliceSteps;
            ticks += sliceTicks;
        }
    }

    internal sealed class PlanningRequest : IDisposable
    {
        IEnumerator<object> work;
        int lastFrame = int.MinValue;
        ForkliftFootprint planningFootprint;
        List<Transform> peers;

        internal PlanningRequest(Func<PlanningRequest, IEnumerable<object>> run)
        {
            work = run(this).GetEnumerator();
        }

        internal ForkliftFootprint Footprint { get; set; }
        internal List<ForkliftRoadPlanner.Leg> Path { get; set; }
        internal string Failure { get; set; }
        internal int RequiredMask { get; set; }
        internal Func<bool> Validate { get; set; }
        internal bool IsCurrent => Validate == null || Validate();
        internal int Slice { get; private set; }

        internal IReadOnlyList<Transform> PlanningPeers(ForkliftTrafficCoordinator traffic, int owner)
        {
            if (planningFootprint == null)
            {
                peers = traffic.OtherFleetForPlanning(owner);
                Footprint.BeginPlanning();
                planningFootprint = Footprint;
            }
            return peers;
        }

        void EndSlice()
        {
            planningFootprint?.EndPlanning();
            planningFootprint = null;
            peers = null;
        }

        internal bool AdvanceBudgeted(int renderedFrame)
        {
            if (work == null) return true;
            if (lastFrame == renderedFrame || !FrameBudget.CanStart(renderedFrame)) return false;
            lastFrame = renderedFrame;
            long start = Stopwatch.GetTimestamp();
            int steps = 0;
            using var sample = PlanProfile.Auto();
            try
            {
                if (!IsCurrent)
                {
                    Failure = "Forklift changed while planning";
                    Dispose();
                    return true;
                }

                Slice++;
                do
                {
                    steps++;
                    if (work.MoveNext()) continue;
                    Finish();
                    return true;
                } while (FrameBudget.CanContinue(steps, Stopwatch.GetTimestamp() - start));
                return false;
            }
            catch (Exception e)
            {
                Failure = e.Message;
                Path = null;
                Dispose();
                return true;
            }
            finally
            {
                EndSlice();
                FrameBudget.Record(steps, Stopwatch.GetTimestamp() - start);
            }
        }

        internal void CompleteSynchronously()
        {
            using var sample = PlanProfile.Auto();
            try
            {
                Slice++;
                while (work.MoveNext()) { }
                Finish();
            }
            finally
            {
                EndSlice();
                Dispose();
            }
        }

        public void Dispose()
        {
            if (work == null) return;
            Path = null;
            Finish();
        }

        void Finish()
        {
            work.Dispose();
            work = null;
        }
    }
    // A previous collision only supplies a sample to test first. Probe it with
    // today's footprint, PhysX scene, gates and reservations before rejecting.
    internal sealed class BlockedSegments
    {
        const int Capacity = 512;
        readonly Dictionary<(int from, int to, int gate, bool reverse, double length),
            (FactoryLiftRouteSolver.Route route, int step)> segments = new();

        public int Find(ForkliftRoadPlanner.Leg leg)
        {
            var key = (leg.From, leg.To, leg.Gate, leg.Reverse, leg.Geometry.Length);
            return segments.TryGetValue(key, out var previous) && leg.Geometry.HasSameGeometry(previous.route)
                ? previous.step : 0;
        }

        public void Remember(ForkliftRoadPlanner.Leg leg, int step)
        {
            var key = (leg.From, leg.To, leg.Gate, leg.Reverse, leg.Geometry.Length);
            if (segments.Count >= Capacity && !segments.ContainsKey(key)) segments.Clear();
            segments[key] = (leg.Geometry, step);
        }
    }

    internal sealed class PickupAnchors
    {
        public Vector3 Road, Approach, Dock;
        public Quaternion Facing;
        public bool Returning; public Vector3 ReturnEast,ReturnRoad,ReturnTransition,ReturnClear,ReturnInside;
    }
    internal static List<ForkliftRoadPlanner.Leg> Plan(ForkliftLaneNetwork network, ForkliftTrafficCoordinator traffic,
        int ownerId, Transform body, Vector3 frontAxle, ForkliftFootprint footprint,
        Vector3 target, Quaternion targetRotation, bool reverse, float radius, PickupAnchors pickup = null, bool localDock = false, bool enforceOperations = false, BlockedSegments previousBlocks = null)
    {
        using var request = new PlanningRequest(plan => PlanSteps(plan, network, traffic, ownerId, body, frontAxle,
            target, targetRotation, reverse, radius, pickup, localDock, enforceOperations, previousBlocks))
        { Footprint = footprint };
        request.CompleteSynchronously();
        LastFailure = request.Failure;
        return request.Path;
    }

    internal static IEnumerable<object> PlanSteps(PlanningRequest request, ForkliftLaneNetwork network,
        ForkliftTrafficCoordinator traffic, int ownerId, Transform body, Vector3 frontAxle, Vector3 target,
        Quaternion targetRotation, bool reverse, float radius, PickupAnchors pickup = null, bool localDock = false,
        bool enforceOperations = false, BlockedSegments previousBlocks = null)
    {
        request.Failure = "Lane network or its required anchors are unavailable";
        var footprint = request.Footprint;
        if(!network || !traffic || !body || footprint==null || network.nodes==null || network.nodes.Length==0)yield break;
        var origin = body.position;
        var startRotation = body.rotation;
        var corridorIds=new HashSet<int>();foreach(var c in network.corridors)
            if(c==null||c.id==0||!corridorIds.Add(c.id)||!c.volume||!c.volume.enabled||!c.volume.gameObject.activeInHierarchy||!c.volume.isTrigger||!c.volume.GetComponent<ForkliftNonBlockingSensor>())yield break;
        int baseCount=network.nodes.Length, pickupCount=pickup==null?0:(pickup.Returning?7:3); var nodes=new ForkliftRoadPlanner.Pose[baseCount+pickupCount+2]; int pickupRoad=baseCount, pickupApproach=baseCount+1, pickupDock=baseCount+2, returnEast=baseCount+3, returnRoad=baseCount+4, returnTransition=baseCount+5, returnClear=baseCount+6; int start=nodes.Length-2,goal=nodes.Length-1;
        for(int i=0;i<network.nodes.Length;i++)
        {
            if(network.nodes[i]==null||!network.nodes[i].pose)yield break;
            nodes[i]=Pose(network.nodes[i].pose.position,network.nodes[i].pose.rotation,frontAxle);
        }
        if(pickup!=null)
        {
            nodes[pickupRoad]=Pose(pickup.Road,pickup.Facing,frontAxle);
            nodes[pickupApproach]=Pose(pickup.Approach,pickup.Facing,frontAxle);
            nodes[pickupDock]=Pose(pickup.Dock,pickup.Facing,frontAxle);
            if(pickup.Returning){nodes[returnEast]=Pose(pickup.ReturnEast,Quaternion.Euler(0,90,0),frontAxle);nodes[returnRoad]=Pose(pickup.ReturnRoad,Quaternion.identity,frontAxle);nodes[returnTransition]=Pose(pickup.ReturnTransition,Quaternion.identity,frontAxle);nodes[returnClear]=Pose(pickup.ReturnClear,Quaternion.identity,frontAxle);}
        }
        nodes[start]=Pose(origin,startRotation,frontAxle);nodes[goal]=Pose(target,targetRotation,frontAxle);
        int startCorridor=OccupiedCorridor(network,footprint,origin,startRotation);
        int goalCorridor=OccupiedCorridor(network,footprint,target,targetRotation);
        if(startCorridor<0 || goalCorridor<0)yield break; // ambiguous overlapping corridors fail closed
        var links=new List<ForkliftRoadPlanner.Link>();
        for(int i=0;i<network.links.Length;i++)
        {
            var link=network.links[i];if(link==null || link.reverse!=reverse)continue;
            if(link.from<0 || link.from>=network.nodes.Length || link.to<0 || link.to>=network.nodes.Length)yield break;
            if(network.nodes[link.from].disabled || network.nodes[link.to].disabled)continue;
            links.Add(new ForkliftRoadPlanner.Link
            {
                From = link.from, To = link.to, Reverse = reverse, Corridor = link.corridorId,
                Gate = i + 1, ShortestOnly = link.shortestOnly,
                LaneCurves = network.LaneCurves(i, nodes[link.from], nodes[link.to], radius, reverse)
            });
            yield return null;
        }
        double max=network.maxConnectorDistance;
        HashSet<int> permittedGoalNodes=null, permittedStartNodes=null;
        if(network.goalAnchors!=null) foreach(var anchor in network.goalAnchors)
        {
            if(anchor==null)continue;
            float dx=target.x-anchor.position.x,dz=target.z-anchor.position.z;
            if(dx*dx+dz*dz<=anchor.tolerance*anchor.tolerance)
            {
                if(permittedGoalNodes!=null)yield break;
                permittedGoalNodes=new HashSet<int>(anchor.allowedNodes ?? Array.Empty<int>());
            }
            dx=origin.x-anchor.position.x;dz=origin.z-anchor.position.z;
            if(dx*dx+dz*dz<=anchor.tolerance*anchor.tolerance)
            {
                if(permittedStartNodes!=null)yield break;
                permittedStartNodes=new HashSet<int>(anchor.allowedNodes ?? Array.Empty<int>());
            }
        }
        for(int i=0;i<network.nodes.Length;i++)
        {
            var node=network.nodes[i];if(node.disabled || node.blockVirtual)continue;
            bool startLaneAllowed=LaneStartAllowed(node,origin,startRotation);
            bool goalLaneAllowed=LaneGoalAllowed(node,target);
            if(startLaneAllowed && (!node.requireAnchor || (permittedStartNodes!=null && permittedStartNodes.Contains(i))) && (permittedStartNodes==null || permittedStartNodes.Contains(i)) && Distance(nodes[start],nodes[i])<=max)links.Add(new ForkliftRoadPlanner.Link{From=start,To=i,Reverse=reverse,Corridor=startCorridor,Gate=0});
            if(goalLaneAllowed && (!node.requireAnchor || (permittedGoalNodes!=null && permittedGoalNodes.Contains(i))) && (permittedGoalNodes==null || permittedGoalNodes.Contains(i)) && Distance(nodes[goal],nodes[i])<=max)links.Add(new ForkliftRoadPlanner.Link{From=i,To=goal,Reverse=reverse,Corridor=goalCorridor,Gate=0});
        }
        // Short direct maneuvers (including reverse docking) still use the same curvature
        // solver and complete physical sweep below. They cannot cross an unrelated
        // reserved corridor; the existing per-sample test rejects it. An occupied
        // corridor is reserved on the resulting leg. Closed gates are never exempted.
        // A strict local dock may enter or leave one corridor, provided its leg
        // carries that corridor reservation before any physical movement.
        bool dockCorridorCompatible=startCorridor==goalCorridor || (localDock && (startCorridor==0 || goalCorridor==0));
        int directCorridor=startCorridor!=0?startCorridor:goalCorridor;
        if((reverse || localDock) && permittedGoalNodes==null && dockCorridorCompatible && Distance(nodes[start],nodes[goal])<=max
            && Quaternion.Angle(startRotation,targetRotation)<1f
            && Vector3.Dot(Vector3.ProjectOnPlane(target-origin,Vector3.up),startRotation*Vector3.forward)*(reverse?-1f:1f)>.001f
            && Mathf.Abs(Vector3.Dot(Vector3.ProjectOnPlane(target-origin,Vector3.up),startRotation*Vector3.right))<.03f)
            links.Add(new ForkliftRoadPlanner.Link{From=start,To=goal,Reverse=reverse,Corridor=directCorridor,Gate=localDock?PreciseDockMarker:0});
        if(pickup!=null && !localDock)
        {
            // Scoped to one rig and one pickup; all edges use the normal physical sweep.
            // The road point links only to nearby existing road candidates.
            for(int i=0;i<baseCount;i++) if(!network.nodes[i].disabled && !network.nodes[i].blockVirtual && !network.nodes[i].requireAnchor && Distance(nodes[pickupRoad],nodes[i])<=16.0)
            {
                if(LaneGoalAllowed(network.nodes[i],pickup.Road))links.Add(new ForkliftRoadPlanner.Link{From=i,To=pickupRoad,Reverse=reverse});
                if(LaneStartAllowed(network.nodes[i],pickup.Road,pickup.Facing))links.Add(new ForkliftRoadPlanner.Link{From=pickupRoad,To=i,Reverse=reverse});
            }
            links.Add(new ForkliftRoadPlanner.Link{From=pickupRoad,To=pickupApproach,Reverse=reverse});
            links.Add(new ForkliftRoadPlanner.Link{From=pickupApproach,To=pickupRoad,Reverse=reverse});
            links.Add(new ForkliftRoadPlanner.Link{From=pickupApproach,To=pickupDock,Reverse=reverse});
            links.Add(new ForkliftRoadPlanner.Link{From=pickupDock,To=pickupApproach,Reverse=reverse});
            if(pickup.Returning){links.RemoveAll(e=>e.From==pickupApproach || e.From==pickupRoad || e.From==pickupDock);links.Add(new ForkliftRoadPlanner.Link{From=pickupApproach,To=returnEast});links.Add(new ForkliftRoadPlanner.Link{From=returnEast,To=returnRoad});links.Add(new ForkliftRoadPlanner.Link{From=returnRoad,To=returnTransition});links.Add(new ForkliftRoadPlanner.Link{From=returnTransition,To=returnClear});if(Near(target,pickup.ReturnInside))links.Add(new ForkliftRoadPlanner.Link{From=returnClear,To=goal});}
            int startAnchor=Near(origin,pickup.Road)?pickupRoad:Near(origin,pickup.Approach)?pickupApproach:Near(origin,pickup.Dock)?pickupDock:pickup.Returning && Near(origin,pickup.ReturnEast)?returnEast:pickup.Returning && Near(origin,pickup.ReturnRoad)?returnRoad:pickup.Returning && Near(origin,pickup.ReturnTransition)?returnTransition:pickup.Returning && Near(origin,pickup.ReturnClear)?returnClear:-1;
            int goalAnchor=Near(target,pickup.Road)?pickupRoad:Near(target,pickup.Approach)?pickupApproach:Near(target,pickup.Dock)?pickupDock:pickup.Returning && Near(target,pickup.ReturnEast)?returnEast:pickup.Returning && Near(target,pickup.ReturnRoad)?returnRoad:pickup.Returning && Near(target,pickup.ReturnTransition)?returnTransition:pickup.Returning && Near(target,pickup.ReturnClear)?returnClear:-1;
            if(startAnchor>=0)
            {
                links.RemoveAll(e=>e.From==start);
                links.Add(new ForkliftRoadPlanner.Link{From=start,To=startAnchor,Reverse=reverse,Corridor=startCorridor});
            }
            else if(Distance(nodes[start],nodes[pickupRoad])<=max)
                links.Add(new ForkliftRoadPlanner.Link{From=start,To=pickupRoad,Reverse=reverse,Corridor=startCorridor});
            if(goalAnchor>=0)
            {
                links.RemoveAll(e=>e.To==goal);
                links.Add(new ForkliftRoadPlanner.Link{From=goalAnchor,To=goal,Reverse=reverse,Corridor=goalCorridor});
            }
        }
        if(localDock)links.RemoveAll(e=>e.From!=start || e.To!=goal);
        bool scenario = FirstProductionLoop.Current?.IsScenario == true;
        int goalCheckSlice = request.Slice;
        // Every route into this virtual goal must fit at its destination.
        // No connector to the virtual goal carries an openable-gate exemption.
        if (scenario)
        {
            if (!ClearGoal()) yield break;
            yield return null;
        }

        string firstBlock = null;
        var query = new ForkliftRoadPlanner.Query(nodes, links.ToArray(), start, goal, radius, reverse, Sweep, CheckTerminal);
        foreach (var step in query.Run()) yield return step;
        if (query.Path == null)
        {
            request.Failure = firstBlock ?? "No connected lane route";
            yield break;
        }

        if (scenario && goalCheckSlice != request.Slice && !ClearGoal()) yield break;
        request.Path = query.Path;
        request.Failure = null;

        bool ClearGoal()
        {
            if (footprint.ClearPose(target, targetRotation, .004f, out var blocker, null, request.PlanningPeers(traffic, ownerId)) &&
                (!enforceOperations || traffic.OperationMotionAllowed(ownerId, footprint, target, targetRotation)))
                return true;
            request.Failure = (blocker ?? "Reserved traffic area") + " at " + target;
            return false;
        }

        bool CheckTerminal(ForkliftRoadPlanner.Leg leg)
        {
            if (leg.Gate > 0) return true;
            // Check the same projected endpoint and margin as ClearMotion.
            ToBody(leg.Sample(leg.Geometry.Length), origin.y, frontAxle, out var point, out var rotation);
            float padding = leg.Gate == PreciseDockMarker ? .0051f : .005f;
            bool clear = footprint.ClearPose(point, rotation, padding, out var blocker, null, request.PlanningPeers(traffic, ownerId));
            if (clear && (!enforceOperations || traffic.OperationMotionAllowed(ownerId, footprint, point, rotation)))
                return true;
            firstBlock ??= (blocker ?? "Reserved traffic area") + " at " + point;
            return false;
        }

        IEnumerable<bool> Sweep(ForkliftRoadPlanner.Leg leg)
        {
            // A local docking candidate must be straight, not a long looping Dubins path.
            if (leg.From == start && leg.To == goal && leg.Geometry.Length > Distance(nodes[start], nodes[goal]) + .05)
            {
                yield return false;
                yield break;
            }

            HashSet<Collider> gateSet = leg.Gate > 0 ? new HashSet<Collider>() : null;
            int gateSlice = -1;
            bool precise = leg.Gate == PreciseDockMarker;
            double sample = Math.Max(.01, Math.Min(.10, leg.Geometry.Length));
            int steps = Math.Max(1, (int)Math.Ceiling(leg.Geometry.Length / sample));

            bool CheckGate()
            {
                if (gateSet == null || gateSlice == request.Slice) return true;
                gateSet.Clear();
                gateSlice = request.Slice;
                var mb = network.links[leg.Gate - 1].openableGate;
                if (!mb) return true;
                if (!(mb is IForkliftOpenableGate gate) || !gate.CanOpen || gate.GateColliders == null) return false;
                foreach (var col in gate.GateColliders) if (col) gateSet.Add(col);
                return true;
            }

            bool ClearSegment(Vector3 from, Quaternion fromRotation, Vector3 to, Quaternion toRotation, int step)
            {
                if (!CheckGate()) return false;
                if (enforceOperations &&
                    !traffic.OperationSweepAllowed(ownerId, footprint, from, fromRotation, to, toRotation, out int blockedResource, precise))
                {
                    firstBlock ??= "Reserved traffic area " + blockedResource + " at " + to;
                }
                else if (!footprint.ClearMotion(from, fromRotation, to, toRotation, out string reason,
                    gateSet, request.PlanningPeers(traffic, ownerId), precise))
                {
                    firstBlock ??= reason + " at " + to;
                }
                else return true;
                previousBlocks?.Remember(leg, step);
                return false;
            }

            int previous = previousBlocks?.Find(leg) ?? 0;
            if (previous > 0 && previous <= steps)
            {
                ToBody(leg.Sample(leg.Geometry.Length * (previous - 1) / steps), origin.y, frontAxle, out var from, out var fromRotation);
                ToBody(leg.Sample(leg.Geometry.Length * previous / steps), origin.y, frontAxle, out var to, out var toRotation);
                bool clear = ClearSegment(from, fromRotation, to, toRotation, previous);
                yield return clear;
                if (!clear) yield break;
            }

            // The coarse probes are also covered by the complete sweep below.
            if (scenario)
            {
                float padding = precise ? .0051f : .005f;
                for (int probe = steps; probe > 0; probe -= 8)
                {
                    if (!CheckGate())
                    {
                        yield return false;
                        yield break;
                    }
                    ToBody(leg.Sample(leg.Geometry.Length * probe / steps), origin.y, frontAxle, out var point, out var rotation);
                    bool clear = footprint.ClearPose(point, rotation, padding, out var blockedPoint,
                        gateSet, request.PlanningPeers(traffic, ownerId)) &&
                        (!enforceOperations || traffic.OperationMotionAllowed(ownerId, footprint, point, rotation));
                    if (!clear)
                    {
                        firstBlock ??= (blockedPoint ?? "Reserved traffic area") + " at " + point;
                        previousBlocks?.Remember(leg, probe);
                    }
                    yield return clear;
                    if (!clear) yield break;
                }
            }

            ToBody(leg.Sample(0), origin.y, frontAxle, out var prev, out var prevRot);
            for (int i = 1; i <= steps; i++)
            {
                ToBody(leg.Sample(leg.Geometry.Length * i / steps), origin.y, frontAxle, out var next, out var nextRot);
                bool clear = ClearSegment(prev, prevRot, next, nextRot, i);
                if (clear)
                {
                    foreach (var corridor in network.corridors)
                    {
                        if (corridor == null || !corridor.volume) continue;
                        bool touches = footprint.Occupies(corridor.volume, prev, prevRot) || footprint.Occupies(corridor.volume, next, nextRot);
                        if (!touches) continue;
                        // A direct dock must already have the corridor it touches.
                        if (leg.Corridor == 0 && !(leg.From == start && leg.To == goal)) leg.Corridor = corridor.id;
                        if (corridor.id == leg.Corridor) continue;
                        clear = false;
                        break;
                    }
                }
                yield return clear;
                if (!clear) yield break;
                prev = next;
                prevRot = nextRot;
            }
        }
    }
    static bool Near(Vector3 a,Vector3 b) { float x=a.x-b.x,z=a.z-b.z;return x*x+z*z<.01f; }
    static bool LaneStartAllowed(ForkliftLaneNetwork.Node node,Vector3 start,Quaternion heading)
    {
        if(node.laneDirectionX==0)return true;
        float dx=node.pose.position.x-start.x;
        if(dx*node.laneDirectionX<-.15f)return false;
        if(Mathf.Abs(dx)<.15f && Quaternion.Angle(heading,node.pose.rotation)>45f)return false;
        return true;
    }
    static bool LaneGoalAllowed(ForkliftLaneNetwork.Node node,Vector3 target)
    {
        return node.laneDirectionX==0 || (target.x-node.pose.position.x)*node.laneDirectionX>=-.15f;
    }
    static int OccupiedCorridor(ForkliftLaneNetwork network,ForkliftFootprint footprint,Vector3 position,Quaternion rotation)
    {
        int found=0;foreach(var c in network.corridors){if(c==null||!c.volume||c.id==0)continue;if(!footprint.Occupies(c.volume,position,rotation))continue;if(found!=0 && found!=c.id)return -1;found=c.id;}return found;
    }
    static double Distance(ForkliftRoadPlanner.Pose a,ForkliftRoadPlanner.Pose b){double x=a.X-b.X,z=a.Z-b.Z;return Math.Sqrt(x*x+z*z);}
    static ForkliftRoadPlanner.Pose Pose(Vector3 position,Quaternion rotation,Vector3 frontAxle)
    { var p=position+rotation*frontAxle;var f=rotation*Vector3.forward;return new ForkliftRoadPlanner.Pose(p.x,p.z,Math.Atan2(f.z,f.x)); }
    internal static void ToBody(ForkliftRoadPlanner.Pose pose,float y,Vector3 frontAxle,out Vector3 position,out Quaternion rotation)
    {
        var forward=new Vector3((float)Math.Cos(pose.Heading),0,(float)Math.Sin(pose.Heading));
        rotation=Quaternion.LookRotation(forward);position=new Vector3((float)pose.X,0,(float)pose.Z)-rotation*frontAxle;position.y=y;
    }
}



















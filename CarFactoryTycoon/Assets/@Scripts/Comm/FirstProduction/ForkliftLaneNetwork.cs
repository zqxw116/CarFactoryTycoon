using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Scene-authored one-way lane poses and links. Duplicate poses express different headings.</summary>
public sealed class ForkliftLaneNetwork : MonoBehaviour
{
    [Serializable] public sealed class Node
    {
        public Transform pose;
        [Tooltip("A fully clear waiting/yield position, not merely a path corner.")]
        public bool yieldBay;
        [Tooltip("Warehouse lane: +1 eastbound, -1 westbound, 0 unrestricted.")]
        public int laneDirectionX;
        [Tooltip("Unused opposite-heading placeholder; never use as route or connector.")]
        public bool disabled;
        [Tooltip("Directed staging node: do not attach arbitrary virtual connectors.")]
        public bool blockVirtual;
        [Tooltip("Only attach virtual connectors when this node is the matched endpoint anchor.")]
        public bool requireAnchor;
    }
    [Serializable] public sealed class Link
    {
        public int from, to;
        public bool reverse;
        [Tooltip("For a surveyed bottleneck, reject alternative long loops if the shortest curve is blocked.")]
        public bool shortestOnly;
        [Tooltip("Zero means unrestricted. Opposite directions in the same narrow corridor share a non-zero id.")]
        public int corridorId;
        [Tooltip("Planning may treat only this explicit gate as openable; actual movement must still wait for it to clear.")]
        public MonoBehaviour openableGate;
    }
    [Serializable] public sealed class Corridor
    {
        public int id;
        [Tooltip("Trigger volume covering the entire narrow corridor and clearance beyond each end.")]
        public Collider volume;
    }
    [Serializable] public sealed class GoalAnchor
    {
        [Tooltip("World position of the door target or hidden bay; Y is ignored.")]
        public Vector3 position;
        [Min(.01f)] public float tolerance = .35f;
        public int[] allowedNodes = Array.Empty<int>();
    }
    [Tooltip("Optional local goal bindings prevent a goal connector from using the opposing lane.")]
    public GoalAnchor[] goalAnchors = Array.Empty<GoalAnchor>();    public Node[] nodes = Array.Empty<Node>();
    public Link[] links = Array.Empty<Link>();
    public Corridor[] corridors = Array.Empty<Corridor>();
    [Tooltip("Explicit drivable floor colliders only; racks, conveyors and walls must never be listed here.")]
    public Collider[] floors = Array.Empty<Collider>();
    [Min(.1f)] public float maxConnectorDistance = 8f;

    // The main haul lane is defined by its authored endpoint poses and gear.
    // Arc/straight splines keep the surveyed curvature exactly. Clearance, cargo
    // and reservation state are intentionally outside this geometry cache.
    readonly Dictionary<(int index, double radius, bool reverse), CachedLane> laneCurves =
        new Dictionary<(int, double, bool), CachedLane>();

    sealed class CachedLane
    {
        public ForkliftRoadPlanner.Pose From, To;
        public IReadOnlyList<FactoryLiftRouteSolver.Route> Curves;
    }

    internal IReadOnlyList<FactoryLiftRouteSolver.Route> LaneCurves(int index,
        ForkliftRoadPlanner.Pose from, ForkliftRoadPlanner.Pose to, double radius, bool reverse)
    {
        var key = (index, radius, reverse);
        if (!laneCurves.TryGetValue(key, out var lane) || !SamePose(lane.From, from) || !SamePose(lane.To, to))
        {
            lane = new CachedLane { From = from, To = to, Curves = ForkliftRoadPlanner.BuildCurves(from, to, radius, reverse) };
            laneCurves[key] = lane;
        }
        return lane.Curves;
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        if (nodes == null || links == null) return;
        Color previousColor = Gizmos.color;
        foreach (var link in links)
        {
            if (link == null || link.from < 0 || link.from >= nodes.Length || link.to < 0 || link.to >= nodes.Length)
                continue;
            var from = nodes[link.from];
            var to = nodes[link.to];
            if (from == null || to == null || from.disabled || to.disabled || !from.pose || !to.pose) continue;
            Vector3 start = from.pose.position + Vector3.up * .25f;
            Vector3 end = to.pose.position + Vector3.up * .25f;
            Vector3 delta = end - start;
            if (delta.sqrMagnitude < .001f) continue;

            // Separate reciprocal links enough to see both directions.
            Vector3 travel = delta.normalized;
            Vector3 right = Vector3.Cross(Vector3.up, travel);
            start += right * .16f;
            end += right * .16f;
            Gizmos.color = link.reverse ? new Color(1f, .64f, .12f) : new Color(.13f, .9f, 1f);
            Gizmos.DrawLine(start, end);

            Vector3 arrow = Vector3.Lerp(start, end, .65f);
            float size = Mathf.Min(.75f, delta.magnitude * .2f);
            Vector3 back = arrow - travel * size;
            Gizmos.DrawLine(arrow, back + right * size * .45f);
            Gizmos.DrawLine(arrow, back - right * size * .45f);
        }
        Gizmos.color = previousColor;
    }
#endif

    static bool SamePose(ForkliftRoadPlanner.Pose a, ForkliftRoadPlanner.Pose b)
        => a.X == b.X && a.Z == b.Z && a.Heading == b.Heading;
}

/// <summary>Only an explicitly configured, operable door may be provisionally ignored during planning.</summary>
public interface IForkliftOpenableGate
{
    bool CanOpen { get; }
    Collider[] GateColliders { get; }
}

/// <summary>Marks this exact trigger as a gameplay sensor, never a physical obstruction.</summary>
[DisallowMultipleComponent]
public sealed class ForkliftNonBlockingSensor : MonoBehaviour { }

/// <summary>Invisible pedestrian exclusion. Solid machinery still participates in forklift sweeps.</summary>
[DisallowMultipleComponent]
public sealed class FactoryPlayerSafetyBarrier : MonoBehaviour { }

/// <summary>Explicitly marks this exact collider as drivable floor, not equipment or storage.</summary>
[DisallowMultipleComponent]
public sealed class ForkliftDrivableFloor : MonoBehaviour { }





using System;
using System.Collections.Generic;

/// <summary>Directed lane routes with bounded-curvature axle splines and fixed gear.</summary>
internal static class ForkliftRoadPlanner
{
    internal struct Pose
    {
        public double X, Z, Heading;
        public Pose(double x, double z, double heading) { X = x; Z = z; Heading = heading; }
    }

    internal struct Link
    {
        public int From, To, Corridor, Gate;
        public bool Reverse, ShortestOnly;
        public IReadOnlyList<FactoryLiftRouteSolver.Route> LaneCurves;
    }

    internal sealed class Leg
    {
        public int From, To, Corridor, Gate;
        public bool Reverse;
        public FactoryLiftRouteSolver.Route Geometry;

        public Pose Sample(double distance)
        {
            var p = Geometry.Sample(distance);
            return new Pose(p.X, p.Z, p.Heading - (Reverse ? Math.PI : 0));
        }
    }

    sealed class Candidate
    {
        readonly Link link;
        readonly IReadOnlyList<FactoryLiftRouteSolver.Route> curves;
        int curveIndex;

        public Leg Current { get; private set; }
        public bool Validated { get; set; }
        public bool TerminalValidated { get; set; }

        public Candidate(Link link, Pose from, Pose to, double radius)
        {
            this.link = link;
            curves = link.LaneCurves ?? BuildCurves(from, to, radius, link.Reverse);
            SetCurrent();
        }

        public void Reject()
        {
            curveIndex = link.ShortestOnly ? curves.Count : curveIndex + 1;
            SetCurrent();
        }

        void SetCurrent()
        {
            TerminalValidated = false;
            Current = curveIndex < curves.Count ? new Leg
            {
                From = link.From, To = link.To, Corridor = link.Corridor, Gate = link.Gate,
                Reverse = link.Reverse, Geometry = curves[curveIndex]
            } : null;
        }
    }

    internal static IReadOnlyList<FactoryLiftRouteSolver.Route> BuildCurves(Pose from, Pose to, double radius, bool reverse)
    {
        var gear = reverse ? Math.PI : 0;
        return FactoryLiftRouteSolver.Build(
            new FactoryLiftRouteSolver.Pose(from.X, from.Z, from.Heading + gear),
            new FactoryLiftRouteSolver.Pose(to.X, to.Z, to.Heading + gear), radius);
    }

    internal static int LastEvaluatedLinks { get; private set; }
    internal static int LastSweptCandidates { get; private set; }
    internal static long LastQueryMilliseconds { get; private set; }

    internal static List<Leg> Find(Pose[] nodes, Link[] links, int start, int goal, double radius, bool reverse,
        Func<Leg, bool> clearance, Func<Leg, bool> terminalClearance = null)
    {
        if (nodes == null || links == null || clearance == null) throw new ArgumentNullException();
        if (radius <= 0) throw new ArgumentOutOfRangeException(nameof(radius));
        var timer = System.Diagnostics.Stopwatch.StartNew();
        IEnumerable<bool> Sweep(Leg leg) { yield return clearance(leg); }
        var query = new Query(nodes, links, start, goal, radius, reverse, Sweep, terminalClearance);
        try
        {
            foreach (var step in query.Run()) { }
            return query.Path;
        }
        finally
        {
            LastEvaluatedLinks = query.EvaluatedLinks;
            LastSweptCandidates = query.SweptCandidates;
            LastQueryMilliseconds = timer.ElapsedMilliseconds;
        }
    }

    internal sealed class Query
    {
        readonly Pose[] nodes;
        readonly Link[] links;
        readonly int start, goal;
        readonly double radius;
        readonly bool reverse;
        readonly Func<Leg, IEnumerable<bool>> clearance;
        readonly Func<Leg, bool> terminalClearance;
        readonly List<Link>[] outgoing;
        readonly List<Candidate>[] candidates;
        List<Candidate> proposed;

        internal List<Leg> Path { get; private set; }
        internal int EvaluatedLinks { get; private set; }
        internal int SweptCandidates { get; private set; }

        internal Query(Pose[] nodes, Link[] links, int start, int goal, double radius, bool reverse,
            Func<Leg, IEnumerable<bool>> clearance, Func<Leg, bool> terminalClearance = null)
        {
            if (nodes == null || links == null || clearance == null) throw new ArgumentNullException();
            if (radius <= 0) throw new ArgumentOutOfRangeException(nameof(radius));
            if ((uint)start >= (uint)nodes.Length || (uint)goal >= (uint)nodes.Length)
                throw new ArgumentException("Invalid route endpoints");
            this.nodes = nodes;
            this.links = links;
            this.start = start;
            this.goal = goal;
            this.radius = radius;
            this.reverse = reverse;
            this.clearance = clearance;
            this.terminalClearance = terminalClearance;
            outgoing = new List<Link>[nodes.Length];
            candidates = new List<Candidate>[nodes.Length];
        }

        // Each step builds one part of the graph, searches one node, or consumes
        // one clearance sample. All in-progress candidates belong to this query.
        internal IEnumerable<object> Run()
        {
            foreach (var link in links)
            {
                if (link.Reverse != reverse) continue;
                if (link.From < 0 || link.From >= nodes.Length || link.To < 0 || link.To >= nodes.Length)
                    throw new ArgumentException("Invalid lane link");
                (outgoing[link.From] ??= new List<Link>()).Add(link);
                yield return null;
            }

            // Search using curve lengths first. Sweep only the proposed route, then
            // update an invalid edge's cost and retry. Cleared legs are reused within
            // this query; physical clearance is always evaluated afresh next query.
            while (true)
            {
                foreach (var step in Search()) yield return step;
                if (proposed == null) yield break;
                // Reject an occupied destination before sweeping the rest of its path.
                if (terminalClearance != null && proposed.Count > 0)
                {
                    var terminal = proposed[proposed.Count - 1];
                    if (!terminal.Validated && !terminal.TerminalValidated)
                    {
                        bool clear = terminalClearance(terminal.Current);
                        yield return null;
                        if (!clear)
                        {
                            terminal.Reject();
                            continue;
                        }
                        terminal.TerminalValidated = true;
                    }
                }
                bool retry = false;
                foreach (var edge in proposed)
                {
                    if (edge.Validated) continue;
                    SweptCandidates++;
                    foreach (bool clear in clearance(edge.Current))
                    {
                        yield return null;
                        if (clear) continue;
                        edge.Reject();
                        retry = true;
                        break;
                    }
                    if (retry) break;
                    edge.Validated = true;
                }
                if (retry) continue;
                Path = proposed.ConvertAll(edge => edge.Current);
                yield break;
            }
        }

        IEnumerable<object> Search()
        {
            proposed = null;
            int count = nodes.Length;
            var score = new double[count];
            var prior = new Candidate[count];
            var closed = new bool[count];
            for (int i = 0; i < count; i++) score[i] = double.PositiveInfinity;
            score[start] = 0;

            while (true)
            {
                int current = -1;
                double best = double.PositiveInfinity;
                for (int i = 0; i < count; i++)
                {
                    if (closed[i] || double.IsPositiveInfinity(score[i])) continue;
                    double estimate = score[i] + Distance(nodes[i], nodes[goal]);
                    if (estimate >= best) continue;
                    best = estimate;
                    current = i;
                }
                if (current < 0) yield break;
                if (current == goal)
                {
                    proposed = new List<Candidate>();
                    for (var node = goal; node != start; node = prior[node].Current.From)
                        proposed.Add(prior[node]);
                    proposed.Reverse();
                    yield break;
                }

                closed[current] = true;
                var currentLinks = outgoing[current];
                if (currentLinks != null)
                {
                    if (candidates[current] == null)
                    {
                        candidates[current] = new List<Candidate>(currentLinks.Count);
                        foreach (var link in currentLinks)
                        {
                            EvaluatedLinks++;
                            candidates[current].Add(new Candidate(link, nodes[link.From], nodes[link.To], radius));
                            yield return null;
                        }
                    }
                    foreach (var edge in candidates[current])
                    {
                        var leg = edge.Current;
                        if (leg == null || closed[leg.To]) continue;
                        double cost = score[current] + Math.Max(leg.Geometry.Length, Distance(nodes[current], nodes[leg.To]));
                        if (cost >= score[leg.To]) continue;
                        score[leg.To] = cost;
                        prior[leg.To] = edge;
                    }
                }
                yield return null;
            }
        }
    }

    static double Distance(Pose from, Pose to)
    {
        double x = from.X - to.X, z = from.Z - to.Z;
        return Math.Sqrt(x * x + z * z);
    }
}

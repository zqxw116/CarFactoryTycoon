using System;
using System.Collections.Generic;

// Fixed-gear bounded-curvature routes at the non-steering front axle.
// Circle tangents/intersections enumerate CSC and CCC Dubins families; the caller
// chooses a collision-free candidate. Coordinates use atan2(worldZ, worldX).
internal static class FactoryLiftRouteSolver
{
    internal readonly struct Pose
    {
        public readonly double X, Z, Heading;
        public Pose(double x, double z, double heading) { X = x; Z = z; Heading = heading; }
    }

    internal sealed class Route
    {
        readonly Pose start;
        readonly double radius, first, middle, last;
        readonly int firstTurn, middleTurn, lastTurn;
        public double Length => first + middle + last;

        internal bool HasSameGeometry(Route other) =>
            start.X == other.start.X && start.Z == other.start.Z && start.Heading == other.start.Heading &&
            radius == other.radius && firstTurn == other.firstTurn && middleTurn == other.middleTurn &&
            lastTurn == other.lastTurn && first == other.first && middle == other.middle && last == other.last;

        public Route(Pose start, double radius, int a, double first, int b, double middle, int c, double last)
        {
            this.start = start; this.radius = radius;
            firstTurn = a; middleTurn = b; lastTurn = c;
            this.first = first; this.middle = middle; this.last = last;
        }

        public Pose Sample(double distance)
        {
            double remaining = Math.Max(0, Math.Min(Length, distance));
            var pose = start;
            Advance(ref pose, ref remaining, first, firstTurn);
            Advance(ref pose, ref remaining, middle, middleTurn);
            Advance(ref pose, ref remaining, last, lastTurn);
            return pose;
        }

        void Advance(ref Pose pose, ref double remaining, double length, int turn)
        {
            double travel = Math.Min(remaining, length);
            remaining -= travel;
            double heading = pose.Heading + turn * travel / radius;
            if (turn == 0)
                pose = new Pose(pose.X + Math.Cos(heading) * travel, pose.Z + Math.Sin(heading) * travel, heading);
            else
                pose = new Pose(pose.X + radius / turn * (Math.Sin(heading) - Math.Sin(pose.Heading)),
                    pose.Z + radius / turn * (Math.Cos(pose.Heading) - Math.Cos(heading)), heading);
        }
    }

    struct Point
    {
        public double x, z;
        public Point(double x, double z) { this.x = x; this.z = z; }
    }

    static Point Center(Pose pose, int turn, double radius) =>
        new Point(pose.X - turn * radius * Math.Sin(pose.Heading), pose.Z + turn * radius * Math.Cos(pose.Heading));

    static double Arc(double from, double to, int turn)
    {
        double angle = (to - from) * turn;
        angle -= Math.Floor(angle / (2 * Math.PI)) * (2 * Math.PI);
        // Float-derived authored headings can differ by a few millionths of a radian.
        return angle < 1e-6 || 2 * Math.PI - angle < 1e-6 ? 0 : angle;
    }

    internal static List<Route> Build(Pose start, Pose goal, double radius)
    {
        var routes = new List<Route>(8);
        if (radius <= 0) throw new ArgumentOutOfRangeException(nameof(radius));
        for (int a = -1; a <= 1; a += 2)
        {
            Point origin = Center(start, a, radius);
            for (int b = -1; b <= 1; b += 2)
            {
                Point end = Center(goal, b, radius);
                double dx = end.x - origin.x, dz = end.z - origin.z;
                double distance = Math.Sqrt(dx * dx + dz * dz);
                if (distance < 1e-8)
                {
                    if (a == b) Add(routes, new Route(start, radius, a, Arc(start.Heading, goal.Heading, a) * radius, 0, 0, a, 0), goal);
                    continue;
                }
                double offset = (b - a) * radius / distance;
                if (Math.Abs(offset) <= 1 + 1e-10)
                {
                    double tangent = Math.Atan2(dz, dx) - Math.Asin(Math.Max(-1, Math.Min(1, offset)));
                    double straight = Math.Sqrt(Math.Max(0, distance * distance - (b - a) * (b - a) * radius * radius));
                    Add(routes, new Route(start, radius, a, Arc(start.Heading, tangent, a) * radius,
                        0, straight, b, Arc(tangent, goal.Heading, b) * radius), goal);
                }
                if (a != b || distance > 4 * radius) continue;
                // Opposite-turn middle circle touches both endpoint circles externally.
                double height = Math.Sqrt(Math.Max(0, 4 * radius * radius - distance * distance * .25));
                for (int side = -1; side <= 1; side += 2)
                {
                    var center = new Point((origin.x + end.x) * .5 - side * dz / distance * height,
                        (origin.z + end.z) * .5 + side * dx / distance * height);
                    double entry = Math.Atan2(center.z - origin.z, center.x - origin.x) + a * Math.PI * .5;
                    double exit = Math.Atan2(center.z - end.z, center.x - end.x) + a * Math.PI * .5;
                    Add(routes, new Route(start, radius, a, Arc(start.Heading, entry, a) * radius,
                        -a, Arc(entry, exit, -a) * radius, a, Arc(exit, goal.Heading, a) * radius), goal);
                }
            }
        }
        routes.Sort((a, b) => a.Length.CompareTo(b.Length));
        return routes;
    }

    static void Add(List<Route> routes, Route route, Pose goal)
    {
        // Reject numeric degeneracies instead of correcting the final pose with a snap.
        var end = route.Sample(route.Length);
        double dx = end.X - goal.X, dz = end.Z - goal.Z;
        double heading = Math.Atan2(Math.Sin(end.Heading - goal.Heading), Math.Cos(end.Heading - goal.Heading));
        if (dx * dx + dz * dz < .000004 && Math.Abs(heading) < .00001) routes.Add(route);
    }
}

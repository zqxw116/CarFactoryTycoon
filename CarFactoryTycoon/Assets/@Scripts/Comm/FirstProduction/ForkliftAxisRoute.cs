using System;
using System.Collections.Generic;
/// <summary>Forward fixed-front-axle path: heading alignment, X, quarter turn, Z.</summary>
public sealed class ForkliftAxisRoute
{
    public enum SegmentKind { Align, XStraight, Turn, ZStraight }
    public struct Pose { public double X,Z,Heading; public Pose(double x,double z,double heading){X=x;Z=z;Heading=heading;} }
    public sealed class Segment
    {
        public Pose Start; public double Length, Curvature; public SegmentKind Kind;
        public Pose Sample(double distance)
        {
            double d=Math.Max(0,Math.Min(Length,distance)); double h=Start.Heading+Curvature*d;
            if(Math.Abs(Curvature)<1e-12)return new Pose(Start.X+Math.Sin(h)*d,Start.Z+Math.Cos(h)*d,h);
            return new Pose(Start.X+(Math.Cos(Start.Heading)-Math.Cos(h))/Curvature,
                Start.Z+(Math.Sin(h)-Math.Sin(Start.Heading))/Curvature,h);
        }
    }
    public readonly List<Segment> Segments = new List<Segment>();
    public double Length {get {double n=0;foreach(var s in Segments)n+=s.Length;return n;}}
    public Pose Sample(double distance)
    {
        var last=Segments[0].Start;double remaining=Math.Max(0,distance);
        foreach(var s in Segments){if(remaining<=s.Length)return s.Sample(remaining);remaining-=s.Length;last=s.Sample(s.Length);}return last;
    }
    static double Delta(double target,double origin) {return Math.Atan2(Math.Sin(target-origin),Math.Cos(target-origin));}
    static Pose Add(ForkliftAxisRoute route,Pose start,double length,double curvature,SegmentKind kind)
    {
        var s=new Segment{Start=start,Length=Math.Max(0,length),Curvature=curvature,Kind=kind};route.Segments.Add(s);return s.Sample(s.Length);
    }
    public static ForkliftAxisRoute Build(Pose start,double goalX,double goalZ,double radius)
    {
        if(radius<=0 || double.IsNaN(radius))return null;
        double gx=goalX-start.X,gz=goalZ-start.Z;
        if(Math.Abs(gx)<1e-6 && Math.Abs(gz)>1e-6 && Math.Abs(Delta(gz>0?0:Math.PI,start.Heading))<1e-6)
        {var direct=new ForkliftAxisRoute();Add(direct,start,Math.Abs(gz),0,SegmentKind.ZStraight);return direct;}
        if(Math.Abs(gz)<1e-6 && Math.Abs(gx)>1e-6 && Math.Abs(Delta(gx>0?Math.PI*.5:-Math.PI*.5,start.Heading))<1e-6)
        {var direct=new ForkliftAxisRoute();Add(direct,start,Math.Abs(gx),0,SegmentKind.XStraight);return direct;}
        if(Math.Abs(gx)<1e-6)return null;
        double sx=Math.Sign(goalX-start.X), xHeading=sx*Math.PI*.5;
        double align=Delta(xHeading,start.Heading);
        var route=new ForkliftAxisRoute();var p=Add(route,start,Math.Abs(align)*radius,Math.Sign(align)/radius,SegmentKind.Align);
        double dx=(goalX-p.X)*sx-radius;if(dx < -1e-6)return null;
        p=Add(route,p,Math.Max(0,dx),0,SegmentKind.XStraight);
        double zdelta=goalZ-p.Z;if(Math.Abs(zdelta)<1e-6)return null;
        double sz=Math.Sign(zdelta), zHeading=sz>0?0:Math.PI;
        double turn=Delta(zHeading,xHeading), dz=Math.Abs(zdelta)-radius;if(dz < -1e-6)return null;
        p=Add(route,p,Math.Abs(turn)*radius,Math.Sign(turn)/radius,SegmentKind.Turn);
        p=Add(route,p,Math.Max(0,dz),0,SegmentKind.ZStraight);
        if(Math.Abs(p.X-goalX)>1e-6||Math.Abs(p.Z-goalZ)>1e-6)return null;
        return route;
    }
}

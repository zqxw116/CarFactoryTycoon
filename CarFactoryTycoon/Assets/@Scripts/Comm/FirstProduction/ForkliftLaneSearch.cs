using System;
using System.Collections.Generic;
public static class ForkliftLaneSearch
{
    public struct Node { public double X,Z; public Node(double x,double z){X=x;Z=z;} }
    public struct Edge { public int From,To,Id; public double Cost; public Edge(int from,int to,double cost,int id=0){From=from;To=to;Cost=cost;Id=id;} }
    public static List<Edge> Find(Node[] nodes,Edge[] edges,int start,int goal,Func<Edge,bool> permitted)
    {
        if(nodes==null || edges==null || permitted==null) throw new ArgumentNullException();
        if(start<0 || start>=nodes.Length || goal<0 || goal>=nodes.Length) throw new ArgumentOutOfRangeException();
        var count=nodes.Length;var score=new double[count];var prior=new int[count];var closed=new bool[count];
        for(int i=0;i<count;i++){score[i]=double.PositiveInfinity;prior[i]=-1;}
        for(int i=0;i<edges.Length;i++)
        {
            var e=edges[i];if(e.From<0||e.From>=count||e.To<0||e.To>=count||double.IsNaN(e.Cost)||e.Cost<Distance(nodes[e.From],nodes[e.To])-1e-9)throw new ArgumentException("Invalid edge or cost shorter than its geometric distance.");
        }
        score[start]=0;
        while(true)
        {
            int current=-1;double best=double.PositiveInfinity;
            for(int i=0;i<count;i++)if(!closed[i] && !double.IsPositiveInfinity(score[i]))
            {double f=score[i]+Distance(nodes[i],nodes[goal]);if(f<best){best=f;current=i;}}
            if(current<0)return null;
            if(current==goal)
            {
                var path=new List<Edge>();for(int n=goal;n!=start;){int e=prior[n];if(e<0)throw new InvalidOperationException("Broken route predecessor");path.Add(edges[e]);n=edges[e].From;}path.Reverse();return path;
            }
            closed[current]=true;
            for(int i=0;i<edges.Length;i++)
            {
                var e=edges[i];if(e.From!=current || closed[e.To] || !permitted(e))continue;
                double candidate=score[current]+e.Cost;if(candidate<score[e.To]){score[e.To]=candidate;prior[e.To]=i;}
            }
        }
    }
    static double Distance(Node a,Node b){double x=a.X-b.X,z=a.Z-b.Z;return Math.Sqrt(x*x+z*z);}
}

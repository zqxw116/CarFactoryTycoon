using System.Collections.Generic;
using UnityEngine;

/// <summary>Test-only axis-aligned route selector; target transforms remain editable in the scene.</summary>
public sealed class ForkliftAxisTestDriver : MonoBehaviour
{
    public ForkliftDriveTestController drive;
    public Transform[] targets = new Transform[3];
    public float turnRadius = 2f, speed = 3f;
    ForkliftAxisRoute route;
    double distance;
    int targetIndex;
    bool circuit;
    int pendingNext = -1;
    bool pendingArrival;
    Vector3 plannedTarget;
    string status = "Choose A, B, C or loop";
    readonly List<GameObject> lines = new List<GameObject>();
    readonly List<Material> lineMaterials = new List<Material>();
    static readonly Color[] colors = { new Color(.7f,.4f,1), Color.cyan, new Color(1,.55f,.05f), Color.green };
    public bool HasAutomation => route != null || pendingArrival || pendingNext >= 0;

    void Awake() { if (!drive) drive = GetComponent<ForkliftDriveTestController>(); }

    public void StartTarget(int index, bool loop = false)
    {
        Cancel(null);
        if (!drive || drive.steeringAxle != ForkliftDriveTestController.SteeringAxle.Rear || index < 0 || index >= targets.Length || !targets[index])
        { status = "Rear steering and a valid target are required"; return; }
        Vector3 axle = drive.body.position + drive.body.rotation * drive.frontAxleLocal;
        Vector3 forward = drive.body.rotation * Vector3.forward;
        var start = new ForkliftAxisRoute.Pose(axle.x, axle.z, System.Math.Atan2(forward.x, forward.z));
        var target = targets[index].position;
        route = ForkliftAxisRoute.Build(start, target.x, target.z, turnRadius);
        if (route == null) { status = "No X-turn-Z route: target too close or incompatible heading"; return; }
        targetIndex = index; circuit = loop; distance = 0; plannedTarget = target; drive.routeDriving = true;
        status = "Driving to " + targets[index].name; DrawRoute();
    }

    public void Cancel(string reason)
    {
        route = null; circuit = false; pendingNext = -1; pendingArrival = false; if (drive) drive.EndRoute();
        if (!string.IsNullOrEmpty(reason)) status = reason;
        foreach (var line in lines) if (line) Destroy(line); lines.Clear();
        foreach (var material in lineMaterials) if (material) Destroy(material); lineMaterials.Clear();
    }

    void FixedUpdate()
    {
        if(pendingNext >= 0) { int next=pendingNext; pendingNext=-1; StartTarget(next,true); return; }
        if(pendingArrival)
        {
            if((targets[targetIndex].position-plannedTarget).sqrMagnitude > .0001f)
            { int index=targetIndex;bool resumeLoop=circuit;StartTarget(index,resumeLoop);return; }
            var axle=drive.body.position+drive.body.rotation*drive.frontAxleLocal;
            var target=targets[targetIndex].position;
            if(new Vector2(axle.x-target.x,axle.z-target.z).magnitude > .03f)
            { Cancel("Stopped: target not reached");return; }
            var name=targets[targetIndex].name;bool repeat=circuit;int next=(targetIndex+1)%targets.Length;
            Cancel("Reached " + name);if(repeat)pendingNext=next;return;
        }
        if (route == null || !drive.routeDriving) return;
        if ((targets[targetIndex].position-plannedTarget).sqrMagnitude > .0001f)
        { int index=targetIndex;bool repeat=circuit;StartTarget(index,repeat);return; }
        double budget = Mathf.Min(.35f, speed * Time.fixedDeltaTime);
        Vector3 position = drive.body.position; Quaternion rotation = drive.body.rotation;
        while (budget > 1e-8 && distance < route.Length - 1e-8)
        {
            double offset=0; ForkliftAxisRoute.Segment segment=null;
            foreach(var s in route.Segments) { if (distance < offset + s.Length - 1e-8) { segment=s; break; } offset+=s.Length; }
            if (segment == null) { distance=route.Length; break; }
            double step=System.Math.Min(.04, System.Math.Min(budget, offset+segment.Length-distance));
            var p=route.Sample(distance+step); var nextRotation=Quaternion.Euler(0,(float)(p.Heading*Mathf.Rad2Deg),0);
            var nextPosition=new Vector3((float)p.X, position.y + (nextRotation * drive.frontAxleLocal).y, (float)p.Z) - nextRotation * drive.frontAxleLocal;
            if(!drive.ApplyRouteStep(position,rotation,nextPosition,nextRotation,(float)step,(float)segment.Curvature)) { Cancel("Blocked by obstacle"); return; }
            position=nextPosition;rotation=nextRotation;distance+=step;budget-=step;
        }
        if(distance >= route.Length - 1e-8) pendingArrival = true;
    }

    void DrawRoute()
    {
        var shader=Shader.Find("Universal Render Pipeline/Unlit"); if(!shader)return;
        foreach(var segment in route.Segments)
        {
            if(segment.Length<.001)continue;
            var material=new Material(shader){hideFlags=HideFlags.DontSave};material.SetColor("_BaseColor",colors[(int)segment.Kind]);lineMaterials.Add(material);
            var line=new GameObject("Route_"+segment.Kind);line.transform.SetParent(transform,false);
            var renderer=line.AddComponent<LineRenderer>();renderer.useWorldSpace=true;renderer.widthMultiplier=.09f;
            renderer.sharedMaterial=material;renderer.startColor=renderer.endColor=Color.white;
            int count=Mathf.Max(2,Mathf.CeilToInt((float)segment.Length/.15f)+1);renderer.positionCount=count;
            for(int i=0;i<count;i++){var p=segment.Sample(segment.Length*i/(count-1));renderer.SetPosition(i,new Vector3((float)p.X,.06f,(float)p.Z));}
            lines.Add(line);
        }
    }

    void OnGUI()
    {
        GUI.Box(new Rect(12,120,385,100),"Axis route: purple align / cyan X / orange turn / green Z");
        for(int i=0;i<3;i++)if(GUI.Button(new Rect(24+i*65,150,55,25),((char)('A'+i)).ToString()))StartTarget(i);
        if(GUI.Button(new Rect(220,150,130,25),"A → B → C"))StartTarget(0,true);
        GUI.Label(new Rect(24,184,350,25),status);
    }

    void OnDisable() { if (drive) drive.routeDriving=false; }
    void OnDestroy() { foreach(var material in lineMaterials)if(material)Destroy(material);lineMaterials.Clear(); }
}

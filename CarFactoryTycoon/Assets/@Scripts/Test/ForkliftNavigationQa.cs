#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>Bounded edit-mode physics probe in an additive offset scene; never saves the original scene.</summary>
public static class ForkliftNavigationQa
{
    sealed class Truck
    {
        public GameObject root,visual; public Transform fork,cargo; public ForkliftFootprint footprint;
        public ForkliftNavigationFollower follower; public int id; public float maxStep,maxSteer;
    }
    static GameObject New(Scene s,string name,Vector3 position)
    {var o=new GameObject(name);SceneManager.MoveGameObjectToScene(o,s);o.transform.position=position;return o;}
    static GameObject Box(Scene s,string name,Vector3 position,Vector3 size,bool trigger=false)
    {var o=GameObject.CreatePrimitive(PrimitiveType.Cube);SceneManager.MoveGameObjectToScene(o,s);o.name=name;o.transform.position=position;o.transform.localScale=size;o.GetComponent<Collider>().isTrigger=trigger;return o;}
    static Truck MakeTruck(Scene s,Vector3 p,float yaw,bool cargo,Collider ground,ForkliftTrafficCoordinator traffic)
    {
        var root=New(s,"NavQA_Truck",p);root.transform.rotation=Quaternion.Euler(0,yaw,0);
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/@Resource/Prefabs/Vehicles/Forklift_Optimized.prefab");
        var v=(GameObject)PrefabUtility.InstantiatePrefab(prefab,s);v.transform.SetParent(root.transform,false);
        var fork=Array.Find(v.GetComponentsInChildren<Transform>(true),x=>x.name=="tripo_part_5");
        Transform carried=null;
        if(cargo){var cp=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/@Resource/Prefabs/Vehicles/Car_A_V7_Production.prefab");var car=(GameObject)PrefabUtility.InstantiatePrefab(cp,s);car.transform.SetParent(root.transform,false);car.transform.localPosition=new Vector3(0,1.2f,2.2f);car.transform.localRotation=Quaternion.identity;carried=car.transform;}
        Physics.SyncTransforms();var fp=ForkliftFootprint.Capture(root.transform,fork,carried,null,new[]{ground});
        // Explicit body/fork/cargo physical proxies for the opposing fleet; the owner excludes its own children.
        foreach (var bounds in fp.LocalBoxes)
        {
            var child = New(s, "FootprintProxy", Vector3.zero);
            child.transform.SetParent(root.transform, false);
            var collider = child.AddComponent<BoxCollider>();
            collider.center = bounds.center;
            collider.size = Vector3.Max(bounds.size, Vector3.one * .01f);
        }
        var truck=new Truck{root=root,visual=v,fork=fork,cargo=carried,footprint=fp,id=root.GetInstanceID()};traffic.Register(truck.id,root.transform,carried,fp);return truck;
    }
    static Transform Node(Scene s,Transform parent,Vector3 p,float yaw,string name)
    {var t=New(s,name,p).transform;t.SetParent(parent,true);t.rotation=Quaternion.Euler(0,yaw,0);return t;}
    static ForkliftLaneNetwork Network(Scene s,Vector3 origin,Collider floor,ForkliftTrafficCoordinator traffic,Vector3[] p,float[] yaw,int[,] links,int[] corridors,Collider region)
    {
        var root=New(s,"NavQA_Network",origin);var n=root.AddComponent<ForkliftLaneNetwork>();n.floors=new[]{floor};n.maxConnectorDistance=.5f;n.nodes=new ForkliftLaneNetwork.Node[p.Length];
        for(int i=0;i<p.Length;i++)n.nodes[i]=new ForkliftLaneNetwork.Node{pose=Node(s,root.transform,origin+p[i],yaw[i],"Node_"+i),yieldBay=true};
        n.links=new ForkliftLaneNetwork.Link[links.GetLength(0)];for(int i=0;i<n.links.Length;i++)n.links[i]=new ForkliftLaneNetwork.Link{from=links[i,0],to=links[i,1],corridorId=corridors==null?0:corridors[i]};
        if(region)n.corridors=new[]{new ForkliftLaneNetwork.Corridor{id=1,volume=region}};return n;
    }
    static bool Plan(Truck t,ForkliftLaneNetwork net,ForkliftTrafficCoordinator traffic,Vector3 goal,float yaw)
    {
        var route=ForkliftNavigationRuntime.Plan(net,traffic,t.id,t.root.transform,Vector3.zero,t.footprint,goal,Quaternion.Euler(0,yaw,0),false,t.cargo?3.2f:1.8f);
        if(route==null)return false;
        t.follower=new ForkliftNavigationFollower(t.root.transform,Vector3.zero,t.footprint,traffic,net,t.id,0,route,(position,rotation,reverse)=>{
            var prior=t.root.transform.position;var before=t.root.transform.rotation;float delta=Vector3.Distance(prior,position);float turn=Vector3.SignedAngle(before*Vector3.forward,rotation*Vector3.forward,Vector3.up)*Mathf.Deg2Rad;
            t.maxStep=Mathf.Max(t.maxStep,delta);if(delta>.00001f)t.maxSteer=Mathf.Max(t.maxSteer,Mathf.Abs((float)ForkliftDriveMath.RearWheelDegreesForCurvature(turn/delta,1.83)));
            t.root.transform.SetPositionAndRotation(position,rotation);
        });return true;
    }
    static string Avoid(Scene s,Vector3 offset,bool loaded)
    {
        var ground=Box(s,"Floor",offset+new Vector3(0,-.1f,0),new Vector3(100,.2f,100));ground.AddComponent<ForkliftDrivableFloor>();
        var obstacle=Box(s,"Pillar",offset+new Vector3(0,1,12),new Vector3(3,2,3));
        var traffic=New(s,"Traffic",offset).AddComponent<ForkliftTrafficCoordinator>();var truck=MakeTruck(s,offset,0,loaded,ground.GetComponent<Collider>(),traffic);
        var points=new[]{Vector3.zero,new Vector3(0,0,25),new Vector3(-11,0,7),new Vector3(-11,0,19)};var yaw=new[]{0f,0f,0f,0f};
        var links=new[,]{{0,1},{0,2},{2,3},{3,1}};var net=Network(s,offset,ground.GetComponent<Collider>(),traffic,points,yaw,links,null,null);
        Physics.SyncTransforms();string block;bool direct=truck.footprint.ClearMotion(offset,Quaternion.identity,offset+new Vector3(0,0,25),Quaternion.identity,out block);
        bool planned=Plan(truck,net,traffic,offset+new Vector3(0,0,25),0);int ticks=0;float maxDistance=0;var state=ForkliftNavigationFollower.Result.Waiting;
        if(planned)while(ticks++<2500){state=truck.follower.Step(.02f,3);maxDistance=Mathf.Max(maxDistance,Mathf.Abs(truck.root.transform.position.x-offset.x));if(state==ForkliftNavigationFollower.Result.Arrived)break;}
        return (loaded?"loaded":"empty")+" directBlocked="+(!direct)+" reason="+block+" planned="+planned+" state="+state+" ticks="+ticks+" maxOffset="+maxDistance.ToString("F2")+" goalError="+Vector3.Distance(truck.root.transform.position,offset+new Vector3(0,0,25)).ToString("F3")+" boxes="+truck.footprint.LocalBoxes.Count+" blocker="+(planned?truck.follower.Blocker:"plan failed");
    }
    static string Passing(Scene s,Vector3 offset)
    {
        var ground=Box(s,"Floor",offset+new Vector3(0,-.1f,0),new Vector3(120,.2f,120));ground.AddComponent<ForkliftDrivableFloor>();
        // Include the curved exit approaches, not just the narrow straight, so a waiting
        // vehicle cannot reserve the lane while the first vehicle is still turning out.
        var region=Box(s,"NarrowCorridor",offset+new Vector3(0,2,0),new Vector3(30,4,20),true);region.AddComponent<ForkliftNonBlockingSensor>();
        var traffic=New(s,"Traffic",offset).AddComponent<ForkliftTrafficCoordinator>();
        var a=MakeTruck(s,offset+new Vector3(-20,0,-8),90,false,ground.GetComponent<Collider>(),traffic);
        var b=MakeTruck(s,offset+new Vector3(20,0,8),270,false,ground.GetComponent<Collider>(),traffic);
        var points=new[]{new Vector3(-20,0,-8),new Vector3(-12,0,0),new Vector3(12,0,0),new Vector3(20,0,-8),new Vector3(20,0,8),new Vector3(12,0,0),new Vector3(-12,0,0),new Vector3(-20,0,8)};
        var yaw=new[]{90f,90f,90f,90f,270f,270f,270f,270f};var links=new[,]{{0,1},{1,2},{2,3},{4,5},{5,6},{6,7}};var ids=new[]{1,1,1,1,1,1};
        var net=Network(s,offset,ground.GetComponent<Collider>(),traffic,points,yaw,links,ids,region.GetComponent<Collider>());Physics.SyncTransforms();
        bool pa=Plan(a,net,traffic,offset+points[3],90),pb=Plan(b,net,traffic,offset+points[7],270);int ticks=0,waitA=0,waitB=0,overlaps=0;
        var sa=ForkliftNavigationFollower.Result.Waiting;var sb=sa;
        if(pa&&pb)while(ticks++<4000){sa=a.follower.Step(.02f,3);sb=b.follower.Step(.02f,3);if(sa==ForkliftNavigationFollower.Result.Waiting)waitA++;if(sb==ForkliftNavigationFollower.Result.Waiting)waitB++;if(!traffic.ClearOfFleet(a.id,a.footprint,a.root.transform.position,a.root.transform.rotation))overlaps++;if(sa==ForkliftNavigationFollower.Result.Arrived&&sb==ForkliftNavigationFollower.Result.Arrived)break;}
        return "passing plan="+pa+","+pb+" state="+sa+","+sb+" wait="+waitA+","+waitB+" overlaps="+overlaps+" ticks="+ticks+" blockers="+(pa?a.follower.Blocker:"planA")+"/"+(pb?b.follower.Blocker:"planB")+" A="+(a.root.transform.position-offset)+" yaw="+a.root.transform.eulerAngles.y+" B="+(b.root.transform.position-offset)+" yaw="+b.root.transform.eulerAngles.y;
    }
    static string WidePassing(Scene s,Vector3 offset)
    {
        var ground=Box(s,"Floor",offset+new Vector3(0,-.1f,0),new Vector3(120,.2f,120));ground.AddComponent<ForkliftDrivableFloor>();
        Box(s,"AisleWallLeft",offset+new Vector3(-4.58f,2,0),new Vector3(.2f,4,16));
        Box(s,"AisleWallRight",offset+new Vector3(4.58f,2,0),new Vector3(.2f,4,16));
        var traffic=New(s,"Traffic",offset).AddComponent<ForkliftTrafficCoordinator>();
        var a=MakeTruck(s,offset+new Vector3(0,0,-22),0,true,ground.GetComponent<Collider>(),traffic);
        var b=MakeTruck(s,offset+new Vector3(0,0,22),180,false,ground.GetComponent<Collider>(),traffic);
        var points=new[]{new Vector3(0,0,-22),new Vector3(2.3f,0,-11),new Vector3(2.3f,0,11),new Vector3(0,0,22),new Vector3(0,0,22),new Vector3(-2.3f,0,11),new Vector3(-2.3f,0,-11),new Vector3(0,0,-22)};
        var yaw=new[]{0f,0f,0f,0f,180f,180f,180f,180f};var links=new[,]{{0,1},{1,2},{2,3},{4,5},{5,6},{6,7}};
        var net=Network(s,offset,ground.GetComponent<Collider>(),traffic,points,yaw,links,null,null);Physics.SyncTransforms();
        bool pa=Plan(a,net,traffic,offset+points[3],0),pb=Plan(b,net,traffic,offset+points[7],180);int ticks=0,waitA=0,waitB=0,overlaps=0;float minAx=99,maxBx=-99;
        var sa=ForkliftNavigationFollower.Result.Waiting;var sb=sa;
        if(pa&&pb)while(ticks++<4000){sa=a.follower.Step(.02f,3);sb=b.follower.Step(.02f,3);if(sa==ForkliftNavigationFollower.Result.Waiting)waitA++;if(sb==ForkliftNavigationFollower.Result.Waiting)waitB++;if(!traffic.ClearOfFleet(a.id,a.footprint,a.root.transform.position,a.root.transform.rotation))overlaps++;var ap=a.root.transform.position-offset;var bp=b.root.transform.position-offset;if(Mathf.Abs(ap.z)<5)minAx=Mathf.Min(minAx,ap.x);if(Mathf.Abs(bp.z)<5)maxBx=Mathf.Max(maxBx,bp.x);if(sa==ForkliftNavigationFollower.Result.Arrived&&sb==ForkliftNavigationFollower.Result.Arrived)break;}
        return "wide plan="+pa+","+pb+" state="+sa+","+sb+" rightLanes="+minAx.ToString("F2")+","+maxBx.ToString("F2")+" wait="+waitA+","+waitB+" overlaps="+overlaps+" ticks="+ticks+" blockers="+(pa?a.follower.Blocker:"planA")+"/"+(pb?b.follower.Blocker:"planB")+" A="+(a.root.transform.position-offset)+" B="+(b.root.transform.position-offset);
    }
    public static string Run()
    {
        var original=SceneManager.GetActiveScene();var s=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
        try {var a=Avoid(s,new Vector3(10000,0,10000),false);var b=Avoid(s,new Vector3(10200,0,10000),true);var c=Passing(s,new Vector3(10400,0,10000));var d=WidePassing(s,new Vector3(10600,0,10000));return a+"\n"+b+"\n"+c+"\n"+d+"\noriginalDirty="+original.isDirty;}
        finally {EditorSceneManager.CloseScene(s,true);SceneManager.SetActiveScene(original);}
    }

    public static string RunPlanningBudget()
    {
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            VerifySharedFrameBudget();
            VerifyBudgetedRoute(scene, new Vector3(10800, 0, 10000), false);
            VerifyBudgetedRoute(scene, new Vector3(11000, 0, 10000), true);
            return "PASS shared planning budget, empty and loaded route parity, cancellation/retry, moved barrier and reservation, and surveyed egress mask.";
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
            SceneManager.SetActiveScene(original);
        }
    }

    static void VerifySharedFrameBudget()
    {
        var budget = new ForkliftNavigationRuntime.PlanningBudget();
        int total = 0;
        for (int request = 0; request < 4; request++)
        {
            if (!budget.CanStart(10)) continue;
            int steps = 1;
            while (budget.CanContinue(steps, 0)) steps++;
            budget.Record(steps, 0);
            total += steps;
        }
        Require(total == ForkliftNavigationRuntime.PlanningBudget.FrameSteps, "Budget was not shared across requests");
        Require(!budget.CanStart(10) && budget.CanStart(11), "Budget was renewed within the same rendered frame");
        budget.Record(1, System.Diagnostics.Stopwatch.Frequency);
        Require(!budget.CanStart(11) && budget.CanStart(12), "Shared elapsed time did not constrain further work");
    }

    static void VerifyBudgetedRoute(Scene scene, Vector3 origin, bool loaded)
    {
        var ground = Box(scene, "Floor", origin + new Vector3(0, -.1f, 40), new Vector3(100, .2f, 185));
        ground.AddComponent<ForkliftDrivableFloor>();
        var floor = ground.GetComponent<Collider>();
        var traffic = New(scene, "Planning budget traffic", origin).AddComponent<ForkliftTrafficCoordinator>();
        var truck = MakeTruck(scene, origin, 0, loaded, floor, traffic);
        var peer = MakeTruck(scene, origin + new Vector3(25, 0, 0), 0, false, floor, traffic);
        var points = new[] { Vector3.zero, Vector3.forward * 80f };
        var net = Network(scene, origin, floor, traffic, points, new[] { 0f, 0f }, new[,] { { 0, 1 } }, null, null);
        net.links[0].shortestOnly = true;
        var barrier = Box(scene, "Moved QA barrier", origin + new Vector3(15, 1, 66), new Vector3(5, 3, 1));
        var zone = Box(scene, "Moved QA operation", origin + new Vector3(15, 1, 66), new Vector3(6, 3, 4), true);
        zone.AddComponent<ForkliftNonBlockingSensor>();
        var region = zone.GetComponent<Collider>();
        const int bit = ForkliftTrafficCoordinator.Production;
        traffic.ConfigureOperationVolume(bit, region);
        Physics.SyncTransforms();
        var goal = origin + points[1];
        float radius = loaded ? 3.2f : 1.8f;
        var body = truck.root.transform;
        // Both cases use the same measured footprint and route definitions as runtime.
        var sync = ForkliftNavigationRuntime.Plan(net, traffic, truck.id, body, Vector3.zero, truck.footprint,
            goal, Quaternion.identity, false, radius);
        Require(sync != null && sync.Count > 0, "QA baseline straight route is blocked");

        int frame = 20000;
        ForkliftNavigationRuntime.PlanningRequest Begin(bool operations = false) =>
            new(request => ForkliftNavigationRuntime.PlanSteps(request, net, traffic, truck.id, body, Vector3.zero,
                goal, Quaternion.identity, false, radius, enforceOperations: operations))
            { Footprint = truck.footprint };
        void Drain(ForkliftNavigationRuntime.PlanningRequest request)
        {
            for (int count = 0; count < 10000; count++)
                if (request.AdvanceBudgeted(++frame)) return;
            throw new InvalidOperationException("Planning failed to finish within the QA bound");
        }

        var navigation = new ForkliftRigNavigation(body, truck.fork, Vector3.zero, truck.fork.localPosition,
            () => truck.cargo, () => null, () => false, () => body.position.y, (_, _, _) => { }, net, traffic, 0, null);
        using (var cancelled = navigation.BeginReachability(goal, false, Vector3.forward))
        {
            bool finished = cancelled.AdvanceBudgeted(++frame);
            Require(!finished && cancelled.Path == null,
                $"Long rig route finished in its initial slice: slices={cancelled.Slice}, legs={cancelled.Path?.Count}, failure={cancelled.Failure}");
            navigation.CancelDrive();
            Drain(cancelled);
            Require(cancelled.Path == null && !cancelled.IsCurrent, "Cancelled request published a path");
        }

        using (var moved = Begin())
        {
            Require(!moved.AdvanceBudgeted(++frame), "Long route did not yield: " + moved.Failure);
            barrier.transform.position = origin + new Vector3(0, 1, 66);
            Physics.SyncTransforms();
            Drain(moved);
            Require(moved.Path == null && moved.Failure?.Contains(barrier.name) == true,
                "Planner missed moved barrier: " + moved.Failure);
        }
        barrier.transform.position = origin + new Vector3(15, 1, 66);
        Physics.SyncTransforms();

        using (var reserved = Begin(operations: true))
        {
            Require(!reserved.AdvanceBudgeted(++frame), "Reserved route did not yield: " + reserved.Failure);
            zone.transform.position = origin + new Vector3(0, 1, 66);
            Physics.SyncTransforms();
            Require(traffic.TryAcquireOperation(peer.id, bit), "QA peer could not reserve operation");
            Drain(reserved);
            Require(reserved.Path == null && reserved.Failure?.Contains("Reserved traffic area") == true,
                "Planner missed operation reservation acquired between slices: " + reserved.Failure);
        }

        using var egress = navigation.PrepareAisleEgress(goal, Vector3.forward);
        Drain(egress);
        Require(egress.Path != null && egress.RequiredMask == bit,
            $"Surveyed exit did not find the current operation mask: mask={egress.RequiredMask}, failure={egress.Failure}");
        Require(egress.Path.Count == sync.Count, "Budgeted route changed the selected legs");
        for (int i = 0; i < sync.Count; i++)
            Require(egress.Path[i].Geometry.HasSameGeometry(sync[i].Geometry), "Budgeted route changed the swept geometry");

        // A blocker entering already verified space still goes through the live follower.
        zone.transform.position = origin + Vector3.up;
        Physics.SyncTransforms();
        int moves = 0;
        var follower = new ForkliftNavigationFollower(body, Vector3.zero, egress.Footprint, traffic,
            net, truck.id, 0, egress.Path, (_, _, _) => moves++, enforceOperations: true);
        for (int i = 0; i < 5; i++) follower.Step(.02f, 3.2f);
        Require(moves == 0 && follower.State == ForkliftNavigationFollower.Result.Waiting,
            "Follower moved through a reservation that entered the verified route");
        zone.transform.position = origin + new Vector3(15, 1, 66);
        barrier.transform.position = origin + Vector3.up;
        Physics.SyncTransforms();
        for (int i = 0; i < 5; i++) follower.Step(.02f, 3.2f);
        Require(moves == 0 && follower.State == ForkliftNavigationFollower.Result.Waiting,
            "Follower moved through a barrier that entered the verified route");
        barrier.transform.position = origin + new Vector3(15, 1, 66);
        Physics.SyncTransforms();
        follower.Step(.02f, 3.2f);
        Require(moves > 0, "Follower did not resume after the live route cleared");
    }

    static void Require(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException(reason);
    }
}
#endif

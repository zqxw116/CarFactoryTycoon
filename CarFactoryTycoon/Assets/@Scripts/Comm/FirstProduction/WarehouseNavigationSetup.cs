using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds scene-editable lane metadata from explicit, physically surveyed poses.
/// Does not open/save scenes, configure rigs, create floors or alter colliders.
/// </summary>
public static class WarehouseNavigationSetup
{
    public struct PoseSpec
    {
        public string name;
        public Vector3 position;
        public float yaw;
        public bool yieldBay;
    }
    public struct LinkSpec
    {
        public int from, to;
        public bool reverse;
        public bool shortestOnly;
        public int corridorId;
        public MonoBehaviour gate;
    }
    /// <summary>Provisional map for the surveyed warehouse, to be collision-tested before use.</summary>
    public static ForkliftLaneNetwork BuildWarehouseDraft(GameObject root, Collider[] floors,
        MonoBehaviour gate705, MonoBehaviour gate85, MonoBehaviour gate93, float floorY, bool v46 = false, float rejectRoadX = 25.15f)
    {
        var gates = new[] { gate705, gate85, gate93 };
        foreach (var gate in gates)
            if (!gate || !(gate is IForkliftOpenableGate)) throw new ArgumentException("All three gate adapters required");
        float[] xs = {70.5f, 85f, 93f};
        // One exclusive forecourt spans all three openings and their swept merge area.
        // Exact bounds must be checked against max body+payload and exit turns in QA.
        var traffic=root.GetComponent<ForkliftTrafficCoordinator>();
        if(!traffic)throw new ArgumentException("Warehouse operation coordinator required");
        void OperationVolume(int bit,string name,float minX,float maxX,float minZ,float maxZ)
        {
            var go=new GameObject(name);go.transform.SetParent(root.transform,false);
            go.transform.position=new Vector3((minX+maxX)*.5f,floorY+3.8f,(minZ+maxZ)*.5f);
            var box=go.AddComponent<BoxCollider>();box.size=new Vector3(maxX-minX,9f,maxZ-minZ);box.isTrigger=true;
            go.AddComponent<ForkliftNonBlockingSensor>();traffic.ConfigureOperationVolume(bit,box);
        }
        if (v46)
        {
            OperationVolume(ForkliftTrafficCoordinator.ServiceALaneEast,"Operation_A_East",78.85f,96.8f,6f,17.2f);
            OperationVolume(ForkliftTrafficCoordinator.ServiceALaneWest,"Operation_A_West",78.85f,96.8f,17.2f,23.95f);
            OperationVolume(ForkliftTrafficCoordinator.ServiceBLaneEast,"Operation_B_East",78.85f,96.8f,23.95f,33f);
            OperationVolume(ForkliftTrafficCoordinator.ServiceBLaneWest,"Operation_B_West",78.85f,96.8f,33f,40.5f);
        }
        else
        {
        OperationVolume(ForkliftTrafficCoordinator.ServiceALaneEast,"Operation_A_East",80f,92f,12.5f,19.3f);
        OperationVolume(ForkliftTrafficCoordinator.ServiceALaneWest,"Operation_A_West",80f,92f,19.3f,26.1f);
        OperationVolume(ForkliftTrafficCoordinator.ServiceBLaneEast,"Operation_B_East",80f,92f,26.2f,33.35f);
        OperationVolume(ForkliftTrafficCoordinator.ServiceBLaneWest,"Operation_B_West",80f,92f,33.35f,40.5f);
        }
        OperationVolume(ForkliftTrafficCoordinator.NorthHub,"Operation_North",65f,110f,40.5f,56.5f);
        OperationVolume(ForkliftTrafficCoordinator.WestSpine,"Operation_WestSpine",72f,v46 ? 78.85f : 80f,10f,40.5f);
        if (!v46) OperationVolume(ForkliftTrafficCoordinator.EastSpine,"Operation_EastSpine",92f,98f,10f,40.5f);
        OperationVolume(ForkliftTrafficCoordinator.WestYard,"Operation_WestYard",40f,90f,56.5f,105f);
        OperationVolume(ForkliftTrafficCoordinator.EastYard,"Operation_EastYard",90f,115f,56.5f,105f);
        OperationVolume(ForkliftTrafficCoordinator.VehicleDoor,"Operation_VehicleDoor",67f,74f,47f,64f);
        OperationVolume(ForkliftTrafficCoordinator.InboundDoor,"Operation_InboundDoor",82f,88f,47f,64f);
        OperationVolume(ForkliftTrafficCoordinator.OutboundDoor,"Operation_OutboundDoor",90f,96f,47f,64f);
        OperationVolume(ForkliftTrafficCoordinator.Production,"Operation_Production",20f,v46 ? 72f : 73f,-25f,40f);
        var corridors=Array.Empty<ForkliftLaneNetwork.Corridor>();
        var poses = new List<PoseSpec>(); var edges = new List<LinkSpec>();
        // Each point carries two allowed headings. Candidate links are never assumed clear:
        // the existing planner sweeps the full shape against real geometry before routing.
        int Pair(string name, float x, float z, float h0, float h1, bool bay = false)
        {
            int index = poses.Count;
            poses.Add(new PoseSpec { name=name+"_0", position=new Vector3(x,floorY,z), yaw=h0, yieldBay=bay });
            poses.Add(new PoseSpec { name=name+"_1", position=new Vector3(x,floorY,z), yaw=h1, yieldBay=bay });
            return index;
        }
        void Connect(int a, int b)
        {
            for (int i=0;i<2;i++) for(int j=0;j<2;j++)
            {
                edges.Add(new LinkSpec { from=a+i,to=b+j });
                edges.Add(new LinkSpec { from=b+j,to=a+i });
            }
        }
        var inside = new int[3]; var outside = new int[3]; var outerStage = new int[3];
        for (int i=0;i<3;i++)
        {
            inside[i]=Pair("Gate"+i+"_Inside",xs[i],47f,0f,180f);
            outside[i]=Pair("Gate"+i+"_Outside",xs[i],61f,0f,180f);
            // Separate staging outside the corridor from the near-door target, which
            // may already overlap the reservation volume with its forward load.
            outerStage[i]=Pair("Gate"+i+"_OuterStage",xs[i],64f,0f,180f,true);
            edges.Add(new LinkSpec {from=outside[i],to=outerStage[i],corridorId=1});
            edges.Add(new LinkSpec {from=outerStage[i]+1,to=outside[i]+1,corridorId=1});
            edges.Add(new LinkSpec {from=inside[i],to=outside[i],corridorId=1,gate=gates[i]});
            edges.Add(new LinkSpec {from=outside[i]+1,to=inside[i]+1,corridorId=1,gate=gates[i]});
        }
        // Vacate the shared forecourt before waiting for a job or selecting a slot.
        // These two candidate bays must be verified against the fully loaded footprint.
        int insideClearWest=Pair("InsideClear_West",77f,38f,180f,0f,true);
        int insideClearEast=Pair("InsideClear_East",94f,39f,180f,0f,true);
        Connect(inside[0],insideClearWest);Connect(inside[1],insideClearWest);
        Connect(inside[1],insideClearEast);Connect(inside[2],insideClearEast);
        if (v46)
        {
            Connect(inside[2], insideClearWest);
            var northEast = Pair("V46 North transfer east", 89.6f, 44.4f, 270f, 90f);
            var northMiddle = Pair("V46 North transfer center", 82.0f, 44.4f, 270f, 90f);
            var northWest = Pair("V46 North transfer west", 77.0f, 44.4f, 180f, 0f);
            Connect(inside[1], northMiddle);
            Connect(inside[2], northEast);
            Connect(northEast, northMiddle);
            Connect(northMiddle, northWest);
            Connect(northWest, insideClearWest);
        }
        int oldRackFirst = poses.Count;
        // Wide rack aisles: heading-relative right offsets around z=19.5 and 32.65.
        int a0=Pair("Aisle1_West_Eastbound",77f,17.5f,90f,270f,true);
        int a1=Pair("Aisle1_East_Eastbound",94f,17.5f,90f,270f,true);
        int a2=Pair("Aisle1_West_Westbound",77f,21.5f,90f,270f,true);
        int a3=Pair("Aisle1_East_Westbound",94f,21.5f,90f,270f,true);
        int b0=Pair("Aisle2_West_Eastbound",77f,30.65f,90f,270f,true);
        int b1=Pair("Aisle2_East_Eastbound",94f,30.65f,90f,270f,true);
        int b2=Pair("Aisle2_West_Westbound",77f,34.65f,90f,270f,true);
        int b3=Pair("Aisle2_East_Westbound",94f,34.65f,90f,270f,true);
        // Slot groups span the lane; intermediate poses keep the 8m connector
        // bound while retaining one-way travel on the appropriate side.
        int Mid(string name,float x,float z,float yaw)
        { int i=poses.Count;poses.Add(new PoseSpec{name=name,position=new Vector3(x,floorY,z),yaw=yaw});return i; }
        int aE83=Mid("Aisle1_East_83",83f,17.5f,90f),aE87=Mid("Aisle1_East_87",87f,17.5f,90f),aE88=Mid("Aisle1_East_88",88f,17.5f,90f);
        int aW89=Mid("Aisle1_West_89",89f,21.5f,270f),aW88=Mid("Aisle1_West_88",88f,21.5f,270f),aW83=Mid("Aisle1_West_83",83f,21.5f,270f);
        int bE83=Mid("Aisle2_East_83",83f,30.65f,90f),bE88=Mid("Aisle2_East_88",88f,30.65f,90f);
        int bW88=Mid("Aisle2_West_88",88f,34.65f,270f),bW83=Mid("Aisle2_West_83",83f,34.65f,270f);
        // Surveyed eastern lower-aisle bypass, plus a northbound retreat turn.
        int eastLowerBypass=Mid("East_Lower_Bypass",94f,26f,180f);
        int eastRetreatTurn=Mid("East_Retreat_Turn",94f,48f,180f);
        edges.Add(new LinkSpec{from=insideClearEast,to=eastLowerBypass});
        edges.Add(new LinkSpec{from=eastLowerBypass,to=aW88});
        edges.Add(new LinkSpec{from=eastRetreatTurn,to=inside[2]});
        edges.Add(new LinkSpec{from=a0,to=aE83});edges.Add(new LinkSpec{from=aE83,to=aE87});edges.Add(new LinkSpec{from=aE87,to=aE88});edges.Add(new LinkSpec{from=aE88,to=a1});
        edges.Add(new LinkSpec{from=a3+1,to=aW89});edges.Add(new LinkSpec{from=aW89,to=aW88});edges.Add(new LinkSpec{from=aW88,to=aW83});edges.Add(new LinkSpec{from=aW83,to=a2+1});
        // This exact E88→W88 bounded-curvature transition was validated by a
        // full loaded-footprint sweep; keep its physical clearance check active.
        edges.Add(new LinkSpec{from=aE88,to=aW88});
        // Loaded full-footprint E87→W89 transition measured clear; x88→x89 hits wall.
        edges.Add(new LinkSpec{from=aE87,to=aW89});
        edges.Add(new LinkSpec{from=b0,to=bE83});edges.Add(new LinkSpec{from=bE83,to=bE88});edges.Add(new LinkSpec{from=bE88,to=b1});
        edges.Add(new LinkSpec{from=b3+1,to=bW88});edges.Add(new LinkSpec{from=bW88,to=bW83});edges.Add(new LinkSpec{from=bW83,to=b2+1});
        // Surveyed empty upper-aisle departure to the north-facing west clear.
        edges.Add(new LinkSpec{from=bW83,to=insideClearWest+1});
        // Direct exits let a cleared truck leave without re-entering the forecourt.
        // These candidate legs still require the planner's full body/fork/load sweep.
        int clearWestExit=Pair("InsideClear_West_Exit",77f,30.65f,180f,0f,false);
        int clearEastExit=Pair("InsideClear_East_Exit",94f,30.65f,180f,0f,false);
        edges.Add(new LinkSpec{from=insideClearWest,to=clearWestExit});
        edges.Add(new LinkSpec{from=clearWestExit+1,to=insideClearWest+1});
        // Empty-truck R1.8 full sweep measured clear from the westbound mid-lane
        // pose to the northbound west spine; cargo variants still test their sweep.
        edges.Add(new LinkSpec{from=aW83,to=clearWestExit+1});
        edges.Add(new LinkSpec{from=insideClearEast,to=clearEastExit});
        edges.Add(new LinkSpec{from=clearEastExit+1,to=insideClearEast+1});
        // Southbound west spine and its reverse, distinct eastbound entry and
        // westbound exit: never create opposite-heading edges at one lane node.
        int southWestSpine=Pair("WestSpine_South",77f,21.5f,180f,0f,true);
        edges.Add(new LinkSpec{from=clearWestExit,to=southWestSpine});
        edges.Add(new LinkSpec{from=southWestSpine+1,to=clearWestExit+1});
        // The loaded sweep from the south spine to these intermediate eastbound
        // poses was measured clear; the former x=94 endpoint meets the east wall.
        edges.Add(new LinkSpec{from=southWestSpine,to=aE83});
        edges.Add(new LinkSpec{from=southWestSpine,to=aE88});
        edges.Add(new LinkSpec{from=clearWestExit,to=b1});
        edges.Add(new LinkSpec{from=b3+1,to=clearWestExit});

        edges.Add(new LinkSpec{from=a3+1,to=southWestSpine});
        // East side retains distinct right-hand lane endpoints.
        Connect(clearEastExit,b0);Connect(clearEastExit,b2);
        Connect(a1,a3);Connect(b1,b3);Connect(a3,b1);Connect(b2,inside[1]);Connect(b3,inside[2]);
        Connect(inside[0],inside[1]);Connect(inside[1],inside[2]);
        int oldRackEnd = poses.Count;
        if (v46)
        {
            const float spineX = 75.7f;
            // All six rack faces are served from four cross-aisles; the east wall
            // does not leave a rear-steer turning pocket beyond the second column.
            float[] crossAisles = { 7.42f, 18.675f, 29.225f, 39.65f };
            int next = insideClearWest;
            for (int i = crossAisles.Length - 1; i >= 0; i--)
            {
                float z = crossAisles[i];
                var spine = Pair("V46 Spine " + i, spineX, z, 180f, 0f, true);
                Connect(next, spine); // The transfer bay is north of every shelf aisle.
                next = spine;
                var row = Pair("V46 West entry " + i, 80f, z, 90f, 270f);
                Connect(spine, row);
                for (int j = 0; j < 3; j++)
                {
                    var cross = Pair("V46 Rack lane " + i + "-" + j, 84.6f + j * 4.65f, z, 90f, 270f);
                    Connect(row, cross);
                    row = cross;
                }
                // Reversing the last straight avoids a U-turn against the outer wall.
                var eastTurn = Pair("V46 Aisle turn " + i, 86.9f, z, 0f, 180f);
                Connect(spine, eastTurn);
                Connect(eastTurn, row);
            }
        }
        // Production transport uses the existing x=76.2 outside road and variable
        // approach rows. These are candidate staging poses, not obstacle exemptions.
        int southRoad=Pair("ProductionRoad_South",76.2f,-19.8f,0f,180f,true);
        int road0=Pair("ProductionRoad_Minus10",76.2f,-10f,0f,180f,true);
        int road1=Pair("ProductionRoad_5",76.2f,5f,0f,180f,true);
        int road2=Pair("ProductionRoad_20",76.2f,20f,0f,180f,true);
        int road3=Pair("ProductionRoad_35",76.2f,35f,0f,180f,true);
        int prod0=Pair("ProductionApproach_Minus10",50f,-10f,90f,270f,true);
        int prod1=Pair("ProductionApproach_5",50f,5f,90f,270f,true);
        int prod2=Pair("ProductionApproach_20",50f,20f,90f,270f,true);
        int prod3=Pair("ProductionApproach_35",50f,35f,90f,270f,true);
        Connect(southRoad,road0);Connect(road0,road1);Connect(road1,road2);Connect(road2,road3);
        Connect(road3,inside[0]);
        Connect(road0,prod0);Connect(road1,prod1);Connect(road2,prod2);Connect(road3,prod3);
        if (v46)
        {
            var westReturn = Pair("V46 Reject west return", rejectRoadX, -16.8f, 0f, 180f);
            var rejectStage = Pair("V46 Reject pickup stage", 42.3f, -16.8f, 0f, 180f);
            var stagedBend = Pair("V46 Reject west turn", 34.7f, -16.8f, 90f, 270f);
            Connect(westReturn, stagedBend);
            Connect(stagedBend, rejectStage);
            var last = westReturn;
            foreach (float z in new[] {-8f, 2f, 12f, 22f, 32f, 40f, 44.55f})
            {
                var lane = Pair("V46 West logistics " + z, rejectRoadX, z, 0f, 180f);
                Connect(last, lane);
                last = lane;
            }
            foreach (float x in new[] {34f, 44f, 54f, 64f})
            {
                var lane = Pair("V46 North logistics " + x, x, 44.55f, 90f, 270f);
                Connect(last, lane);
                last = lane;
            }
            Connect(last, inside[0]);
        }
        // The x=54 and x=104 outside routes go around the z=70 finite screening walls.
        // West yard: distinct directed travel spines and an admission hold.
        int Single(string name,float x,float z,float heading,bool bay=false)
        {
            int index=poses.Count;
            poses.Add(new PoseSpec{name=name,position=new Vector3(x,floorY,z),yaw=heading,yieldBay=bay});
            return index;
        }
        void Link(int from,int to,int corridor=0,bool shortestOnly=false) { edges.Add(new LinkSpec{from=from,to=to,corridorId=corridor,shortestOnly=shortestOnly}); }
        int in76=Pair("Yard_Inbound_76",76f,76f,90f,270f,true);
        int in82=Pair("Yard_Inbound_88",76f,88f,90f,270f,true);
        int vehicleBay=Pair("VehicleDelivery_Bay",45f,90f,0f,180f,true);
        int westNorth61=Single("West_North_61",56f,61f,0f);
        int westNorth76=Single("West_North_76",56f,76f,0f);
        int westNorth82=Single("West_North_82",56f,82f,0f);
        int westSouth82=Single("West_South_82",52f,82f,180f);
        int westSouth76=Single("West_South_76",52f,76f,180f);
        int westHold=Single("West_South_SafeHold",52f,70f,180f,true);
        // Hidden→southbound→hold→door is one-way; reverse trips use northbound.
        Link(in76+1,westHold);Link(in82+1,westSouth76);
        Link(vehicleBay,westSouth82);Link(vehicleBay+1,westSouth82);
        Link(westSouth82,westSouth76);Link(westSouth76,westHold);
        Link(westHold,outerStage[0],1,true);
        if (v46)
        {
            // Direct south-facing approach from the open v46 service yard.
            Link(westHold, outerStage[0] + 1, 1, true);
            Link(westSouth76, outside[0] + 1, 1, true);
            Link(westSouth76, outerStage[1] + 1, 1, true);
            Link(in76 + 1, outerStage[1] + 1, 1, true);
            Link(outside[1], in76 + 1, 1, true);
            Link(outside[0], westNorth76, 1, true);
        }
        // Existing outer-stage candidate remains for non-vehicle gates; this
        // direct vehicle-gate exit is enabled only after its physical sweep QA.
        Link(outside[0],westNorth61,1,true);
        Link(outerStage[0],westNorth61,1,true);Link(westNorth61,westNorth76);Link(westNorth76,westNorth82);
        Link(westNorth76,in76+1);Link(westNorth82,in82+1);Link(westNorth76,vehicleBay);
        // East yard is a pair of one-way lanes, relative right for each direction.
        int north61=Single("East_North_61",106f,61f,0f);
        int north76=Single("East_North_76",106f,76f,0f);
        int north82=Single("East_North_82",106f,82f,0f);
        int south61=Single("East_South_61",102f,61f,180f);
        int south76=Single("East_South_76",102f,76f,180f);
        int south82=Single("East_South_82",102f,82f,180f);
        int south88=Single("East_South_88",102f,88f,180f);
        int hidden76=Single("Outbound_Bay_76",110f,76f,0f,true);
        int hidden82=Single("Outbound_Bay_88",110f,88f,0f,true);
        Link(north61,north76);Link(north76,north82);
        Link(south88,south82);Link(south82,south76);Link(south76,south61);
        Link(outerStage[2],north61);Link(outerStage[2]+1,north61);
        Link(south61,outerStage[2]);Link(south61,outerStage[2]+1);
        Link(north61,hidden76);Link(north82,hidden82);
        Link(hidden76,south76);Link(hidden82,south88);
        if (v46)
        {
            Link(hidden76, outerStage[2] + 1, 1, true);
            Link(outside[2], hidden76, 1, true);
        }

        Connect(outerStage[0],outerStage[1]);
        Connect(outerStage[1],outerStage[2]);
        // Warehouse no longer uses the former single global corridor. Gate metadata remains.
        for(int i=0;i<edges.Count;i++){var edge=edges[i];edge.corridorId=0;edges[i]=edge;}
        var network=Build(root,floors,corridors,poses.ToArray(),edges.ToArray(),8f);

        // Disable the placeholder opposite yaw and label valid directional nodes.
        void MarkLane(int pair,bool eastbound)
        {
            int valid=pair+(eastbound?0:1),invalid=pair+(eastbound?1:0);
            network.nodes[valid].laneDirectionX=eastbound?1:-1;
            network.nodes[invalid].disabled=true;
        }
        MarkLane(a0,true);MarkLane(a1,true);MarkLane(a2,false);MarkLane(a3,false);
        MarkLane(b0,true);MarkLane(b1,true);MarkLane(b2,false);MarkLane(b3,false);
        network.nodes[aE83].laneDirectionX=network.nodes[aE87].laneDirectionX=network.nodes[aE88].laneDirectionX=1;
        network.nodes[aW83].laneDirectionX=network.nodes[aW88].laneDirectionX=network.nodes[aW89].laneDirectionX=-1;
        network.nodes[bE83].laneDirectionX=network.nodes[bE88].laneDirectionX=1;
        network.nodes[bW83].laneDirectionX=network.nodes[bW88].laneDirectionX=-1;
        if (v46)
            for (int i = oldRackFirst; i < oldRackEnd; i++) network.nodes[i].disabled = true;
        // Entry and exit lane transitions must go through their authored links.
        foreach(int node in new[]{westNorth61,westNorth76,westNorth82,westSouth82,westSouth76,westHold})
            network.nodes[node].blockVirtual=true;
        foreach(int node in new[]{in76,in76+1,in82,in82+1,vehicleBay,vehicleBay+1})
            network.nodes[node].requireAnchor=true;
        network.goalAnchors=new[] {
            new ForkliftLaneNetwork.GoalAnchor {position=new Vector3(76f,floorY,76f),allowedNodes=new[]{in76+1}},
            new ForkliftLaneNetwork.GoalAnchor {position=new Vector3(76f,floorY,88f),allowedNodes=new[]{in82+1}},
            new ForkliftLaneNetwork.GoalAnchor {position=new Vector3(70.5f,floorY,61f),allowedNodes=new[]{outside[0],outside[0]+1}},
            new ForkliftLaneNetwork.GoalAnchor {position=new Vector3(85f,floorY,61f),allowedNodes=new[]{outside[1],outside[1]+1}},
            new ForkliftLaneNetwork.GoalAnchor {position=new Vector3(93f,floorY,61f),allowedNodes=new[]{outside[2],outside[2]+1}},
            new ForkliftLaneNetwork.GoalAnchor {position=new Vector3(77f,floorY,38f),allowedNodes=new[]{insideClearWest,insideClearWest+1}},
            new ForkliftLaneNetwork.GoalAnchor {position=new Vector3(94f,floorY,39f),allowedNodes=new[]{insideClearEast,insideClearEast+1}},
            new ForkliftLaneNetwork.GoalAnchor {position=new Vector3(45f,floorY,90f),allowedNodes=new[]{vehicleBay,vehicleBay+1}},
            new ForkliftLaneNetwork.GoalAnchor {position=new Vector3(110f,floorY,76f),allowedNodes=new[]{hidden76}},
            new ForkliftLaneNetwork.GoalAnchor {position=new Vector3(110f,floorY,88f),allowedNodes=new[]{hidden82}}
        };
        return network;
    }
    public static ForkliftLaneNetwork Build(GameObject root, Collider[] floors,
        ForkliftLaneNetwork.Corridor[] corridors, PoseSpec[] poses, LinkSpec[] edges,
        float maxConnectorDistance = 8f)
    {
        if (!root || floors == null || floors.Length == 0 || poses == null || poses.Length == 0 || edges == null)
            throw new ArgumentException("Explicit root, drivable floors, poses and links required");
        foreach (var floor in floors)
            if (!floor || !floor.GetComponent<ForkliftDrivableFloor>())
                throw new ArgumentException("Every floor needs the exact drivable floor marker");
        var ids = new HashSet<int>();
        foreach (var c in corridors ?? Array.Empty<ForkliftLaneNetwork.Corridor>())
            if (c == null || c.id <= 0 || !ids.Add(c.id) || !c.volume || !c.volume.isTrigger || !c.volume.GetComponent<ForkliftNonBlockingSensor>())
                throw new ArgumentException("Corridors need unique ids and explicitly marked trigger volumes");
        foreach (var e in edges)
        {
            if (e.from < 0 || e.from >= poses.Length || e.to < 0 || e.to >= poses.Length || e.from == e.to)
                throw new ArgumentException("Invalid edge indices");
            if (e.corridorId != 0 && !ids.Contains(e.corridorId)) throw new ArgumentException("Missing corridor volume");
            if (e.gate && !(e.gate is IForkliftOpenableGate)) throw new ArgumentException("Gate must implement IForkliftOpenableGate");
        }
        if (root.GetComponent<ForkliftLaneNetwork>()) throw new InvalidOperationException("Use a fresh network root; do not overwrite existing data");
        var network = root.AddComponent<ForkliftLaneNetwork>();
        network.floors = floors;
        network.corridors = corridors ?? Array.Empty<ForkliftLaneNetwork.Corridor>();
        network.maxConnectorDistance = Mathf.Max(.1f, maxConnectorDistance);
        network.nodes = new ForkliftLaneNetwork.Node[poses.Length];
        for (int i = 0; i < poses.Length; i++)
        {
            var marker = new GameObject(string.IsNullOrEmpty(poses[i].name) ? "Lane_" + i : poses[i].name);
            marker.transform.SetParent(root.transform, false);
            marker.transform.SetPositionAndRotation(poses[i].position, Quaternion.Euler(0, poses[i].yaw, 0));
            network.nodes[i] = new ForkliftLaneNetwork.Node { pose = marker.transform, yieldBay = poses[i].yieldBay };
        }
        network.links = new ForkliftLaneNetwork.Link[edges.Length];
        for (int i = 0; i < edges.Length; i++)
            network.links[i] = new ForkliftLaneNetwork.Link { from = edges[i].from, to = edges[i].to,
                reverse = edges[i].reverse, shortestOnly = edges[i].shortestOnly, corridorId = edges[i].corridorId, openableGate = edges[i].gate };
        return network;
    }
}




















using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
using UnityEngine.Rendering;
using UnityEngine.Splines;
using Unity.Mathematics;

/// <summary>Installs the Blender v46 environment and binds its independent moving parts on the main scene.</summary>
public static class FactoryV46SceneSetup
{
    const string ScenePath = "Assets/Car_Factory/DemoScene/Car_Factory 3.unity";
    const string Source = "Assets/@Resource/Models/Factory/Factory_V46_Art";
    const string LegacySource = "Assets/@Resource/Models/Factory/Factory_V29_Art/Materials";
    const float RackRailHalfSeparation = .155f;
    const string MainSlab = "FloorSlabAndAprons_002_Floor";
    const string MainSlabCollision = Source + "/Factory_V46_MainSlabCollision.asset";

    public static void Refine()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play before refining the v46 scene.");
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var owner = UnityEngine.Object.FindFirstObjectByType<FactoryV46Production>();
        if (!owner) throw new InvalidOperationException("The v46 layout has not been installed.");
        var art = owner.GetComponent<FactoryInteriorArt>();
        WireInput(owner);
        WireHanger(owner);
        KeepIntermediateScanner(art);
        bool retired = RetireLegacyRackCollision(art);
        bool supports = RaiseRackLoadSupports(art);
        LowerUpperRackContacts(art);
        AddFuelNavigation(art, owner, retired || supports);
        Validate(art, owner, art.building.progression);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + ScenePath);
        Debug.Log("V46_CONTROLS_SAVED " + ScenePath);
    }

    [MenuItem("Tools/CarFactory/Apply v46 production layout")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play before applying the v46 production layout.");
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!Application.isBatchMode)
                throw new InvalidOperationException("Open Car_Factory 3 before applying the v46 production layout.");
            scene = EditorSceneManager.OpenScene(ScenePath);
        }
        var art = UnityEngine.Object.FindFirstObjectByType<FactoryInteriorArt>(FindObjectsInactive.Include);
        if (!art) throw new InvalidOperationException("The scene is missing its existing factory art.");
        if (art.TryGetComponent<FactoryV46Production>(out _))
            throw new InvalidOperationException("The v46 layout already exists in this scene.");
        var progression = art.building.progression;
        var services = progression.GetComponent<PrototypeServicesInteraction>();
        var spawner = UnityEngine.Object.FindFirstObjectByType<CarSpawner>(FindObjectsInactive.Include);
        if (!spawner || !services || !services.fuel || !services.fuelPost)
            throw new InvalidOperationException("Shipment, input and fueling controllers are required.");
        var manifest = JObject.Parse(File.ReadAllText(Source + "/Factory_V46_Unity_Layout.json"));
        var sourceMaterials = JObject.Parse(File.ReadAllText(Source + "/Factory_V46_URP_Materials.json"));
        var modelEntries = (JArray)manifest["fbx"];
        var models = new Dictionary<string, GameObject>();
        foreach (var entry in modelEntries)
        {
            string file = (string)entry["file"];
            if (file.Contains("StockReference")) continue;
            models.Add(file, ImportModel(file, sourceMaterials));
        }
        string overheadFile = "Factory_V46_2F_Static.fbx";
        models.Add(overheadFile, ImportModel(overheadFile, sourceMaterials));
        var origin = V(manifest["registration"]["unity_origin"]);

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Install v46 production layout");
        int undo = Undo.GetCurrentGroup();
        try
        {
            Undo.RecordObject(art, "Update factory version");
            Undo.RecordObject(art.gameObject, "Update factory version");
            Undo.RecordObject(art.building, "Update dispatch");
            art.name = "Factory Interior v46";
            var owner = Undo.AddComponent<FactoryV46Production>(art.gameObject);
            var installed = Group(art.transform, "V46 layout");
            var liftMotions = Group(installed, "Infeed and dolly return");
            var geometry = Group(installed, "Environment geometry");
            var finishing = Group(installed, "Final inspection and dispatch");
            var anchors = Group(installed, "Production anchors");
            owner.finishing = finishing.gameObject;

            var roles = new Dictionary<string, Transform>();
            foreach (var model in models)
            {
                var root = (GameObject)PrefabUtility.InstantiatePrefab(model.Value, geometry);
                Undo.RegisterCreatedObjectUndo(root, "Install v46 mesh groups");
                Align(root.transform, origin, model.Key);
                // Roles are detached to scene groups with their imported world pivots and axes.
                // Unpack the authored asset hierarchy once so components and moving groups can differ.
                PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                var entry = modelEntries.FirstOrDefault(e => (string)e["file"] == model.Key);
                if (entry == null) continue;
                foreach (var role in (JObject)entry["nodes"])
                {
                    var node = root.GetComponentsInChildren<Transform>(true).Single(t => t.name == role.Key);
                    if (Vector3.Distance(node.position, V(role.Value["pivot_unity_m"])) > .015f)
                        throw new InvalidOperationException("v46 model pivot mismatch " + role.Key + " actual " + node.position);
                    roles.Add(role.Key, node);
                }
            }

            void Move(Transform t, Transform parent) => Undo.SetTransformParent(t, parent, "Organize v46 authored roles");
            Transform Anchor(string key, Vector3 direction)
            {
                return Point(anchors, key, V(manifest["station_anchors"][key]["unity_m"]), direction);
            }

            owner.entry = Anchor("Return01", Vector3.left);
            owner.wheelTest = Anchor("Wheel02", Vector3.left);
            owner.dollyRise = Anchor("Receiver03", Vector3.left);
            owner.waterTest = Anchor("Water04", Vector3.left);
            owner.scanner = Anchor("Fastener05", Vector3.right);
            owner.reject = Anchor("RejectWait", Vector3.right);
            owner.discharge = Anchor("Return07", Vector3.right);
            owner.fuelStop = Anchor("Fuel06", Vector3.back);
            owner.feedLanding = Anchor("NorthDrop", Vector3.left);
            owner.sideStart = Anchor("SideSupply", Vector3.left);
            owner.sideTop = Point(anchors, "Dolly upper transfer", owner.sideStart.position + Vector3.up * 8.16933f, Vector3.left);
            owner.feedTop = Point(anchors, "Upper body transfer", owner.feedLanding.position + Vector3.up * 8.16933f, Vector3.left);
            owner.feedStart = Point(anchors, "2F vendor body intake", new Vector3(9.4f, owner.feedTop.position.y, 45.8f), Vector3.right);
            owner.feedBend = Point(anchors, "2F loaded outbound curve", new Vector3(63.2f, owner.feedTop.position.y, 45.8f), Vector3.right);
            owner.feedReturn = Point(anchors, "2F loaded return straight", new Vector3(63.2f, owner.feedTop.position.y, 35f), Vector3.left);
            owner.loadingTable = roles["NorthDrop_RollDeck"];
            owner.sideLift = roles["SideSupply04_RollDeck"];
            owner.hanger = Group(liftMotions, "Loaded body hanger");
            owner.hanger.position = roles["NorthHanger_Bogie"].position;
            foreach (string key in new[] { "NorthHanger_Bogie", "NorthHanger_LeftJaw_Closed", "NorthHanger_RightJaw_Closed" })
                Move(roles[key], owner.hanger);
            roles["NorthHanger_LeftJaw_Open"].gameObject.SetActive(false);
            roles["NorthHanger_RightJaw_Open"].gameObject.SetActive(false);
            foreach (var role in roles)
            {
                if (role.Key.StartsWith("NorthDrop") || role.Key.StartsWith("SideSupply"))
                    Move(role.Value, liftMotions);
                if (role.Key.StartsWith("Return01") || role.Key.StartsWith("Receiver03") ||
                    role.Key.StartsWith("Return07") || role.Key.StartsWith("Wheel02") ||
                    role.Key.StartsWith("TestHanger") || role.Key.StartsWith("Water04") ||
                    role.Key.StartsWith("Fastener05") || role.Key.StartsWith("Fuel06"))
                    Move(role.Value, finishing);
            }

            owner.entryCarrier = roles["Return01_Table"];
            owner.riseCarrier = roles["Receiver03_Table"];
            owner.dischargeTable = roles["Return07_Table"];
            owner.dischargeCover = roles["Return07_NearHingedShutter"];
            owner.dischargeFarCover = roles["Return07_FarHingedShutter"];
            owner.entryNearCover = roles["Return01_NearHingedShutter"];
            owner.entryFarCover = roles["Return01_FarHingedShutter"];
            owner.riseNearCover = roles["Receiver03_NearHingedShutter"];
            owner.riseFarCover = roles["Receiver03_FarHingedShutter"];
            owner.sideNearCover = roles["SideSupply04_NearHingedShutter"];
            owner.sideFarCover = roles["SideSupply04_FarHingedShutter"];
            owner.testHanger = roles["TestHanger_Travel"];
            owner.testHangerNearJaw = roles["TestHanger_NearJaw"];
            owner.testHangerFarJaw = roles["TestHanger_FarJaw"];
            owner.chassisSupport = roles["Wheel02_CenterPads"];
            owner.returnRollers = Point(anchors, "Covered dolly return terminal", new Vector3(55.6f, -1.17f, -10f), Vector3.right);
            owner.dollyPlate = roles["Dolly_Plate"];
            owner.dollyRaised = roles["Dolly_SquareRaised"];
            owner.dollyFlush = roles["Dolly_SquareFlush"];
            foreach (var template in new[] { owner.dollyPlate, owner.dollyRaised, owner.dollyFlush })
                template.gameObject.SetActive(false);

            var track = Undo.AddComponent<SplineContainer>(Group(anchors, "Final test spline").gameObject);
            owner.testTrack = track;
            var controls = new List<Vector3> { owner.entry.position, owner.wheelTest.position, owner.dollyRise.position };
            var samples = (JArray)manifest["source_path_samples"]["receiver_through_tests"];
            for (int i = 4; i < samples.Count; i += 4)
            {
                var point = V(samples[i]["unity_m"]);
                if ((point - controls[controls.Count - 1]).sqrMagnitude > .05f) controls.Add(point);
            }
            if ((controls[controls.Count - 1] - owner.reject.position).sqrMagnitude > .035f) controls.Add(owner.reject.position);
            controls.Add(owner.discharge.position);
            var rail = new Spline(controls.Count);
            foreach (var point in controls)
                rail.Add(new BezierKnot(track.transform.InverseTransformPoint(point)), TangentMode.AutoSmooth);
            track.Spline = rail;
            owner.fuelRoad = ((JArray)manifest["source_path_samples"]["four_wheel_dispatch"])
                .Where((item, i) => i > 0 && i % 3 == 0 && V(item["unity_m"]).z > owner.fuelStop.position.z + .25f)
                .Select(item => V(item["unity_m"])).ToArray();

            var floor = roles["FloorSlabAndAprons"];
            var yardSurfaces = roles["ReceivingYardSurfaces"].GetComponentsInChildren<MeshFilter>()
                .Where(m => m.name.Contains("Flush_warehouse_receiving_apron") || m.name.Contains("Compacted_ground"));
            owner.floors = floor.GetComponentsInChildren<MeshFilter>().Concat(yardSurfaces)
                .Select(AddFloorCollider).Cast<Collider>().ToArray();
            Undo.RecordObject(art.building.floorCollider, "Disable overlapping placeholder floor collision");
            art.building.floorCollider.enabled = false;
            var legacy = art.transform.Find("Blender environment");
            var collisions = art.transform.Find("Facility collision");
            var legacyObjects = legacy.GetComponentsInChildren<Transform>(true);
            var oldShell = new[] { "Factory_V29_Walls", "Factory_V29_Roof", "Factory_V29_CeilingServices",
                "Factory_V29_ExteriorYard", "Factory_V29_Utilities", "Factory_Clerestory_North93" };
            foreach (var old in legacyObjects.Where(t => t.name == "Factory_V29_Floor" || oldShell.Contains(t.name) ||
                t.name.StartsWith("Factory_V29_InfeedStatic") || t.name.StartsWith("Factory_V29_OutfeedStatic") ||
                t.name.StartsWith("WarehouseRack_") && t.name.EndsWith("detail levels")))
                SetActive(old.gameObject, false);
            foreach (Transform item in collisions)
                if (item.name.StartsWith("WarehouseRack_") || item.name.EndsWith(" wall") ||
                    item.name.StartsWith("Dispatch wall") || item.name.StartsWith("Receiving wall") ||
                    item.name == "Dispatch threshold")
                    SetActive(item.gameObject, false);
            foreach (var t in legacyObjects)
                if ((t.name.StartsWith("Dock_Shutter.") || t.name == "Tile_WarehouseProps_088" ||
                    t.name == "Tile_WarehouseProps_093" || t.name == "Tile_WarehouseProps_090") && t.GetComponent<Renderer>())
                    SetActive(t.gameObject, false);
            var enclosing = roles.Where(pair => pair.Key.EndsWith("WallShell")).Select(pair => pair.Value).ToArray();
            foreach (var wall in enclosing)
                foreach (var mesh in wall.GetComponentsInChildren<MeshFilter>()) AddMeshCollider(mesh);
            art.cutaway = enclosing.Concat(roles.Where(pair => pair.Key.StartsWith("Roof") || pair.Key.EndsWith("WallGlazing"))
                .Select(pair => pair.Value)).SelectMany(t => t.GetComponentsInChildren<Renderer>()).ToArray();
            foreach (var renderer in roles["RoofSkinAndUndersides"].GetComponentsInChildren<Renderer>())
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            InstallReceiving(owner, roles);
            foreach (var previous in new[] { art.waterBooth, art.driveFrame, art.driveDeck, art.scanner })
                if (previous) SetActive(previous, false);

            var legacyRack = art.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "WarehouseRackLayout");
            if (legacyRack != null) SetActive(legacyRack.gameObject, false);
            foreach (var mesh in art.GetComponentsInChildren<MeshFilter>(true))
                if (mesh.transform.IsChildOf(legacy) && mesh.name.StartsWith("UW rack 0")) SetActive(mesh.gameObject, false);

            var oldMarkings = legacyObjects.SingleOrDefault(o => o.name == "Factory_V29_FloorMarkings");
            if (oldMarkings != null)
                foreach (var r in oldMarkings.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.name.StartsWith("Forklift lane edge 05") || r.name.StartsWith("Forklift lane edge 06") ||
                        r.name.StartsWith("Painted_Outfeed_Route")) SetActive(r.gameObject, false);
            // The main conveyor remains driven and clipped by production progression.
            foreach (Transform child in roles["StaticConveyorFlight"])
                if (child.name.Contains("MainConveyor_From_Unity")) child.gameObject.SetActive(false);
            Move(roles["StaticConveyorFlight"], finishing);
            SetActive(roles["StaticConveyorFlight"].gameObject, true);
            var entranceConnector = roles["StaticConveyorFlight"].GetComponentsInChildren<MeshFilter>(true)
                .FirstOrDefault(m => m.name.Contains("Roller_transition_between_ground"));
            if (entranceConnector) Move(entranceConnector.transform, liftMotions);

            art.waterBooth = roles["Water04_Booth"].gameObject;
            art.driveFrame = roles["Wheel02_Fixed"].gameObject;
            var driveDeck = Group(finishing, "Split wheel test belts");
            Move(roles["Wheel02_LeftBelt"], driveDeck);
            Move(roles["Wheel02_RightBelt"], driveDeck);
            art.driveDeck = driveDeck.gameObject;
            art.scanner = roles["Fastener05_Scan"].gameObject;

            InstallRacks(manifest, geometry, roles);
            InstallFuel(services, owner, roles);
            InstallDoor(art, V(manifest["station_anchors"]["ExitDoor"]["unity_m"]), roles, collisions);
            Undo.RecordObject(spawner.transform, "Use v46 ground landing for spawn progress");
            spawner.transform.position = owner.feedLanding.position;
            WireInput(owner);
            WireHanger(owner);
            KeepIntermediateScanner(art);
            AddFuelNavigation(art, owner, RetireLegacyRackCollision(art));

            foreach (var r in art.cutaway) if (r) r.forceRenderingOff = false;
            owner.hanger.gameObject.SetActive(false);
            Validate(art, owner, progression);

            EditorUtility.SetDirty(art);
            EditorUtility.SetDirty(owner);
            EditorUtility.SetDirty(art.building);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + ScenePath);
            AssetDatabase.SaveAssets();
            Undo.CollapseUndoOperations(undo);
            Debug.Log("V46_SCENE_SAVED " + ScenePath);
        }
        catch
        {
            Undo.RevertAllDownToGroup(undo);
            throw;
        }
    }

    static MeshCollider AddMeshCollider(MeshFilter mesh)
    {
        var collider = Undo.AddComponent<MeshCollider>(mesh.gameObject);
        collider.sharedMesh = mesh.sharedMesh;
        return collider;
    }

    [MenuItem("Tools/CarFactory/Repair v46 main slab collision")]
    public static void RepairFloorCollision()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play before repairing floor collision.");
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath)
            scene = EditorSceneManager.OpenScene(ScenePath);
        var owner = UnityEngine.Object.FindFirstObjectByType<FactoryV46Production>();
        if (!owner) throw new InvalidOperationException("The v46 layout has not been installed.");
        var slab = owner.floors.OfType<MeshCollider>().Single(collider => collider.name == MainSlab);
        Undo.RecordObject(slab, "Repair v46 slab collision winding");
        slab.sharedMesh = GetMainSlabCollision(slab.GetComponent<MeshFilter>());
        Physics.SyncTransforms();

        // Main floor, existing correct patch, and an opening under the infeed.
        CheckSlabSurface(slab, 49.5f, 38.5f);
        CheckSlabSurface(slab, 54.11f, 36.446f);
        CheckSlabSurface(slab, 70.5f, 35f);
        if (slab.Raycast(new Ray(new Vector3(57.5f, 1.2f, 35.5f), Vector3.down), out _, 3f))
            throw new InvalidOperationException("The corrected slab obstructs the infeed opening.");

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + ScenePath);
        Debug.Log("V46_SLAB_CORRECTED existing hole and original render mesh preserved");
    }

    static void CheckSlabSurface(MeshCollider slab, float x, float z)
    {
        if (!slab.Raycast(new Ray(new Vector3(x, 1.2f, z), Vector3.down), out var hit, 3f)
            || Mathf.Abs(hit.point.y + .41f) > .015f || hit.normal.y < .99f)
            throw new InvalidOperationException($"Wrong v46 slab support at ({x}, {z})");
        Debug.Log($"V46_SLAB_SUPPORT x={x:F3} z={z:F3} y={hit.point.y:F3} normalY={hit.normal.y:F3}");
    }

    static MeshCollider AddFloorCollider(MeshFilter source)
    {
        var collider = AddMeshCollider(source);
        if (source.name == MainSlab) collider.sharedMesh = GetMainSlabCollision(source);
        return collider;
    }

    static Mesh GetMainSlabCollision(MeshFilter source)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(MainSlabCollision);
        if (existing) return existing;

        // The solid slab shell was exported inward, together with several already correct
        // horizontal patches. Correct only collision indices and preserve every vertex and opening.
        using var data = MeshUtility.AcquireReadOnlyMeshData(source.sharedMesh);
        var meshData = data[0];
        using var vertices = new NativeArray<Vector3>(meshData.vertexCount, Allocator.Temp);
        meshData.GetVertices(vertices);
        var world = new Vector3[vertices.Length];
        float bottom = float.PositiveInfinity, top = float.NegativeInfinity;
        for (int i = 0; i < vertices.Length; i++)
        {
            world[i] = source.transform.TransformPoint(vertices[i]);
            bottom = Mathf.Min(bottom, world[i].y);
            top = Mathf.Max(top, world[i].y);
        }
        if (Mathf.Abs(top + .41f) > .015f || Mathf.Abs(bottom + .85f) > .015f)
            throw new InvalidOperationException($"Unexpected v46 main slab extents {bottom:F3}..{top:F3}m");

        var triangles = new List<int>();
        int flipped = 0, preserved = 0;
        for (int part = 0; part < meshData.subMeshCount; part++)
        {
            var section = meshData.GetSubMesh(part);
            if (section.topology != MeshTopology.Triangles)
                throw new InvalidOperationException("The v46 main slab has non-triangle geometry.");
            using var indices = new NativeArray<int>(section.indexCount, Allocator.Temp);
            meshData.GetIndices(indices, part, true);
            for (int i = 0; i < indices.Length; i += 3)
            {
                int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                var p = world[a]; var q = world[b]; var r = world[c];
                float normalY = Vector3.Cross(q - p, r - p).y;
                bool onTop = Mathf.Abs(p.y - top) < .001f && Mathf.Abs(q.y - top) < .001f && Mathf.Abs(r.y - top) < .001f;
                bool onBottom = Mathf.Abs(p.y - bottom) < .001f && Mathf.Abs(q.y - bottom) < .001f && Mathf.Abs(r.y - bottom) < .001f;
                bool correct = onTop && normalY > 0f || onBottom && normalY < 0f;
                triangles.Add(a);
                triangles.Add(correct ? b : c);
                triangles.Add(correct ? c : b);
                if (correct) preserved++;
                else flipped++;
            }
        }
        if (flipped == 0 || preserved == 0)
            throw new InvalidOperationException("Expected both the inverted main shell and correct v46 cap patches.");
        var collision = new Mesh { name = "Factory_V46_MainSlabCollision", indexFormat = source.sharedMesh.indexFormat };
        collision.SetVertices(vertices);
        collision.SetTriangles(triangles, 0);
        AssetDatabase.CreateAsset(collision, MainSlabCollision);
        AssetDatabase.SaveAssets();
        Debug.Log($"V46_SLAB_MESH vertices={vertices.Length} triangles={triangles.Count / 3} flipped={flipped} preserved={preserved}");
        return collision;
    }

    static void WireHanger(FactoryV46Production owner)
    {
        var all = owner.GetComponentsInChildren<Transform>(true);
        Transform Find(string name) => all.Single(t => t.name == name);
        owner.northLeftJaw = Find("NorthHanger_LeftJaw_Closed");
        owner.northRightJaw = Find("NorthHanger_RightJaw_Closed");
        owner.northLeftOpen = Find("NorthHanger_LeftJaw_Open");
        owner.northRightOpen = Find("NorthHanger_RightJaw_Open");
        Undo.SetTransformParent(owner.northLeftOpen, owner.hanger, "Keep empty hanger jaw aligned");
        Undo.SetTransformParent(owner.northRightOpen, owner.hanger, "Keep empty hanger jaw aligned");
        float corner = 62.36f;
        owner.feedStart.position = new Vector3(9.2f, owner.feedStart.position.y, 45.8f);
        owner.feedBend.position = new Vector3(corner, owner.feedBend.position.y, 45.8f);
        owner.feedReturn.position = new Vector3(corner, owner.feedReturn.position.y, 35f);
        var leaves = new[] {owner.entryNearCover, owner.entryFarCover, owner.riseNearCover, owner.riseFarCover,
            owner.sideNearCover, owner.sideFarCover, owner.dischargeCover, owner.dischargeFarCover};
        foreach (var leaf in leaves)
            foreach (var surface in leaf.GetComponentsInChildren<MeshFilter>(true))
                if (!surface.GetComponent<Collider>()) AddMeshCollider(surface);
    }

    static void WireInput(FactoryV46Production owner)
    {
        var line = UnityEngine.Object.FindFirstObjectByType<PrototypeLineController>(FindObjectsInactive.Include);
        if (!line || !(line.infeedConsole is BoxCollider input))
            throw new InvalidOperationException("Missing physical infeed hammer console.");
        if (line.supplyTunnel && line.supplyTunnel.name == "V46 infeed request console") return;
        var parent = Group(owner.loadingTable.parent, "V46 infeed request console");
        var target = owner.feedLanding.position + new Vector3(3.2f, 0f, -2.65f);
        var center = input.transform.TransformPoint(input.center);
        var delta = new Vector3(target.x - center.x, 0f, target.z - center.z);
        var console = UnityEngine.Object.Instantiate(input.gameObject, parent).transform;
        Undo.RegisterCreatedObjectUndo(console.gameObject, "Relocate the existing hammer console");
        console.SetPositionAndRotation(input.transform.position + delta, input.transform.rotation);
        console.localScale = input.transform.lossyScale;
        console.gameObject.SetActive(true);
        if (line.queueLabel)
        {
            Undo.SetTransformParent(line.queueLabel.transform, parent, "Move active queue display");
            line.queueLabel.transform.position = target + Vector3.up * 1.95f;
        }
        if (line.supplyTunnel) SetActive(line.supplyTunnel.gameObject, false);
        Undo.RecordObject(line, "Bind hammer control to the v46 lift");
        line.infeedConsole = console.GetComponent<BoxCollider>();
        line.supplyTunnel = parent;
        EditorUtility.SetDirty(line);
    }

    static void KeepIntermediateScanner(FactoryInteriorArt art)
    {
        if (art.intermediateScanner) return;
        var scanner = art.transform.Find("Blender environment").GetComponentsInChildren<Transform>(true)
            .FirstOrDefault(t => t.name == "Factory_V29_InspectionScan");
        if (!scanner) throw new InvalidOperationException("Missing the existing intermediate scanner model.");
        Undo.RecordObject(art, "Retain scanner registration for intermediate output");
        art.intermediateScanner = scanner.gameObject;
        EditorUtility.SetDirty(art);
    }

    static bool RetireLegacyRackCollision(FactoryInteriorArt art)
    {
        int disabled = 0;
        foreach (var collider in art.GetComponentsInChildren<Collider>(true))
        {
            if (!collider.enabled || !collider.gameObject.activeInHierarchy) continue;
            if (!collider.name.StartsWith("UW rack ", StringComparison.Ordinal) &&
                !collider.name.StartsWith("Warehouse_SupportRail_", StringComparison.Ordinal)) continue;
            Undo.RecordObject(collider, "Retire the v29 rack collision");
            collider.enabled = false;
            disabled++;
        }
        Debug.Log("V46_RETIRED_RACK_COLLIDERS count=" + disabled);
        return disabled != 0;
    }

    static bool RaiseRackLoadSupports(FactoryInteriorArt art)
    {
        bool changed = false;
        foreach (var slot in art.GetComponentsInChildren<FactoryV46RackSlot>())
        {
            var support = slot.transform.Find("Pallet contact rail left");
            if (!support || (support.localScale.y > .2f &&
                Mathf.Abs(Mathf.Abs(support.localPosition.x) - RackRailHalfSeparation) < .001f)) continue;
            if (support.localScale.y <= .2f)
            {
                Undo.RecordObject(slot.transform, "Allow clearance between pallet and shelf");
                slot.transform.position += Vector3.up * .23f;
            }
            foreach (Transform rail in slot.transform)
            {
                Undo.RecordObject(rail, "Raise physical pallet support");
                rail.localPosition = new Vector3(Mathf.Sign(rail.localPosition.x) * RackRailHalfSeparation, -.115f, rail.localPosition.z);
                rail.localScale = new Vector3(rail.localScale.x, .23f, rail.localScale.z);
            }
            changed = true;
        }
        return changed;
    }

    const float ThirdRackContactHeight = 3.23f;
    const float ThirdRackFloorHeight = 2.959f;

    static void LowerUpperRackContacts(FactoryInteriorArt art)
    {
        // The fourth tier's front beam runs 0.41 m below its authored deck datum.
        // Give a loaded carton and the pickup lift clearance under that beam.
        foreach (var slot in art.GetComponentsInChildren<FactoryV46RackSlot>())
        {
            var position = slot.transform.position;
            if (Mathf.Abs(position.y - 3.33f) > .005f) continue;
            Undo.RecordObject(slot.transform, "Align third rack tier with the beam aperture");
            position.y = ThirdRackContactHeight;
            slot.transform.position = position;
            float height = ThirdRackContactHeight - ThirdRackFloorHeight;
            foreach (Transform rail in slot.transform)
            {
                Undo.RecordObject(rail, "Seat third-tier load rail on the shelf");
                var center = rail.localPosition;
                center.y = -height * .5f;
                rail.localPosition = center;
                var size = rail.localScale;
                size.y = height;
                rail.localScale = size;
            }
        }
    }

    static void AddFuelNavigation(FactoryInteriorArt art, FactoryV46Production owner, bool rebake)
    {
        var fuel = art.building.progression.GetComponent<PrototypeServicesInteraction>().fuel;
        // The attendant is local to the 06 pump. Both ends of their short walking
        // cycle must be on the same surface because NavMover follows ground corners.
        var apronHome = owner.fuelStop.position + new Vector3(-3.45f, .085f, 1.25f);
        Undo.RecordObject(fuel.homePoint, "Keep fuel attendant on the 06 apron");
        fuel.homePoint.position = apronHome;
        if (fuel.attendant)
        {
            Undo.RecordObject(fuel.attendant, "Move fuel attendant to the 06 apron");
            fuel.attendant.position = apronHome;
        }
        var oldApron = art.transform.Find("V46 fueling apron navigation");
        if (oldApron) SetActive(oldApron.gameObject, false);
        var mesh = UnityEngine.Object.FindFirstObjectByType<NavMeshSurface>();
        if (!mesh) throw new InvalidOperationException("Main factory pedestrian navigation is missing.");
        string pathName = Source + "/Factory_V46_WorkerNavMesh.asset";
        if (!rebake && mesh.navMeshData && AssetDatabase.GetAssetPath(mesh.navMeshData) == pathName) return;
        Undo.RecordObject(mesh, "Bake one contiguous worker navigation surface");
        mesh.collectObjects = CollectObjects.Volume;
        mesh.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        mesh.center = mesh.transform.InverseTransformPoint(new Vector3(57f, 1.45f, 12f));
        mesh.size = new Vector3(81f, 6f, 85f);
        mesh.BuildNavMesh();
        var baked = mesh.navMeshData;
        if (!baked) throw new InvalidOperationException("Could not bake the v46 factory walkable surfaces.");
        baked.name = Path.GetFileNameWithoutExtension(pathName);
        var previous = AssetDatabase.LoadAssetAtPath<NavMeshData>(pathName);
        mesh.RemoveData();
        if (previous)
        {
            EditorUtility.CopySerialized(baked, previous);
            UnityEngine.Object.DestroyImmediate(baked);
            baked = previous;
        }
        else AssetDatabase.CreateAsset(baked, pathName);
        mesh.navMeshData = baked;
        mesh.AddData();
        EditorUtility.SetDirty(mesh);
        var dock = owner.fuelStop.TransformPoint(new Vector3(fuel.workerSideDistance, 0f, fuel.carPortLocal.z));
        var path = new NavMeshPath();
        bool connected = NavMesh.SamplePosition(apronHome, out var from, .45f, NavMesh.AllAreas) &&
            NavMesh.SamplePosition(dock, out var to, .45f, NavMesh.AllAreas) &&
            NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) &&
            path.status == NavMeshPathStatus.PathComplete;
        Debug.Log($"V46_WORKER_NAVMESH connectedFuel={connected}, {pathName}");
    }

    static void InstallReceiving(FactoryV46Production owner, Dictionary<string, Transform> roles)
    {
        var inbound = roles["NorthReceivingDoor01_Leaf"];
        var outbound = roles["NorthReceivingDoor02_Leaf"];
        var vehicle = UnityEngine.Object.Instantiate(inbound.gameObject, inbound.parent).transform;
        Undo.RegisterCreatedObjectUndo(vehicle.gameObject, "Fit center transfer shutter");
        vehicle.name = "Vehicle transfer gate leaf";
        vehicle.position = new Vector3(70.5f, inbound.position.y, roles["NorthCenterGateFixed"].position.z);
        owner.receivingLeaves = new[] { vehicle, inbound, outbound };
        foreach (var leaf in owner.receivingLeaves)
        {
            var renderers = leaf.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            var box = Undo.AddComponent<BoxCollider>(leaf.gameObject);
            box.center = leaf.InverseTransformPoint(bounds.center);
            var size = leaf.InverseTransformVector(bounds.size);
            box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        }
    }

    static void InstallRacks(JObject manifest, Transform location, Dictionary<string, Transform> roles)
    {
        var slots = Group(location, "Warehouse stock contact points");
        var bottomMaterial = AssetDatabase.LoadAssetAtPath<Material>(LegacySource + "/Factory_Machine_Sage_0dc9ab.mat");
        int groupIndex = 0;
        foreach (var group in (JArray)manifest["rack_groups"])
        {
            string role = "RackGroup_" + (groupIndex / 2 + 1) + "_" + (groupIndex % 2 + 1);
            groupIndex++;
            var rack = roles[role];
            foreach (var frame in rack.GetComponentsInChildren<MeshFilter>()) AddMeshCollider(frame);
            var slotRoot = Group(slots, role + " storage");
            int count = 0;
            foreach (var bay in (JArray)group["bays"])
            foreach (var item in (JArray)bay["pallet_slots"])
            {
                if ((int)item["row_level"] > 3) continue;
                Vector3 center = V(item["unity_m"]) + Vector3.up * .23f;
                bool top = (int)item["row_level"] == 3;
                if (top) center.y = ThirdRackContactHeight;
                float supportHeight = top ? ThirdRackContactHeight - ThirdRackFloorHeight : .23f;
                var marker = Point(slotRoot, "Storage " + (++count).ToString("00"), center, V(item["approach_direction_unity"]));
                Undo.AddComponent<FactoryV46RackSlot>(marker.gameObject).approach = V(item["approach_unity_m"]);
                // Keep a narrow clear gap for blades between the two load contact rails.
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Undo.RegisterCreatedObjectUndo(rail, "Create rack contact rail");
                    rail.name = sign < 0 ? "Pallet contact rail left" : "Pallet contact rail right";
                    rail.transform.SetParent(marker, false);
                    rail.transform.localPosition = new Vector3(sign * RackRailHalfSeparation, -supportHeight * .5f, 0f);
                    rail.transform.localScale = new Vector3(.045f, supportHeight, .78f);
                    if (bottomMaterial) rail.GetComponent<MeshRenderer>().sharedMaterial = bottomMaterial;
                }
            }
        }
    }

    static void InstallFuel(PrototypeServicesInteraction services, FactoryV46Production owner, Dictionary<string, Transform> roles)
    {
        var fuel = services.fuel;
        if (!fuel.nozzleDock || !fuel.nozzle || !fuel.homePoint)
            throw new InvalidOperationException("The existing fuel rig needs its nozzle, dock and work position.");
        Undo.RecordObject(fuel.transform, "Move fuel to ground bay");
        Undo.RecordObject(fuel, "Bind ground fuel handoff");
        Undo.RecordObject(services.fuelPost, "Move fuel staffing post");
        var authoredNozzle = roles["Fuel06_Nozzle"];
        // Preserve the existing worker/arm/hose offsets and align the dock to the commissioned pump.
        Vector3 delta = authoredNozzle.position - fuel.nozzleDock.position;
        fuel.transform.position += delta;
        if (!services.fuelPost.IsChildOf(fuel.transform)) services.fuelPost.position += delta;
        if (fuel.useAuthoredWorkPoint) fuel.authoredWorkPoint += delta;
        var serialized = new SerializedObject(fuel);
        serialized.FindProperty("useLiftHandoff").boolValue = true;
        serialized.ApplyModifiedProperties();
        foreach (var fixture in fuel.GetComponentsInChildren<Transform>(true))
            if (fixture.name == "RetiredFuelVisuals") SetActive(fixture.gameObject, false);
        Undo.SetTransformParent(authoredNozzle, fuel.nozzle, "Fit v46 nozzle mesh to playable grip");
        foreach (var renderer in fuel.nozzle.GetComponents<MeshRenderer>())
        {
            Undo.RecordObject(renderer, "Display v46 nozzle");
            renderer.enabled = false;
        }
    }

    static void InstallDoor(FactoryInteriorArt art, Vector3 at, Dictionary<string, Transform> roles, Transform collisions)
    {
        if (art.dispatchDoor) SetActive(art.dispatchDoor.gameObject, false);
        var door = Point(art.transform, "V46 dispatch door", at, Vector3.forward);
        var curtain = roles["ExitDoor_Rollup"];
        var fixedParts = roles["ExitDoor_Fixed"];
        Undo.SetTransformParent(fixedParts, door, "Move authored door surround");
        var leaf = Group(door, "Dispatch shutter leaf");
        leaf.localPosition = Vector3.up * 2.51f;
        Undo.SetTransformParent(curtain, leaf, "Bind authored door curtain");
        var box = Undo.AddComponent<BoxCollider>(leaf.gameObject);
        box.size = new Vector3(7.26f, 5.02f, .18f);
        var shutter = Undo.AddComponent<FactoryDispatchShutter>(door.gameObject);
        shutter.leaf = leaf;
        shutter.closedCenter = leaf.localPosition;
        shutter.lift = 5.02f;
        art.dispatchDoor = art.building.authoredDispatchDoor = door;
        foreach (var t in new[] { collisions.Find("Dispatch wall left"), collisions.Find("Dispatch wall right") })
        {
            if (!t || !t.TryGetComponent<BoxCollider>(out var wall)) continue;
            Undo.RecordObject(wall, "Fit v46 dispatch width");
            Undo.RecordObject(wall.transform, "Align v46 dispatch collision");
            var b = wall.bounds;
            var centerX = b.center.x < at.x ? (b.min.x + at.x - 3.63f) * .5f : (b.max.x + at.x + 3.63f) * .5f;
            var ext = b.center.x < at.x ? Mathf.Abs(centerX - b.min.x) : Mathf.Abs(b.max.x - centerX);
            wall.transform.position = new Vector3(centerX, b.center.y, at.z);
            wall.size = new Vector3(ext * 2f, wall.size.y, wall.size.z);
        }
    }

    static void Validate(FactoryInteriorArt art, FactoryV46Production owner, ProductionProgression progression)
    {
        if (progression.processes.Length == 0 || owner.GetComponent<FactoryInteriorArt>() != art)
            throw new InvalidOperationException("The existing assembly progression and the v46 environment are required.");
        if (art.GetComponentsInChildren<FactoryV46RackSlot>(true).Length != 144 || owner.floors.Length < 2)
            throw new InvalidOperationException("v46 floor or rack colliders missing.");
        owner.ConfigureInfeed(progression.mainSpline);
        Vector3 incoming = progression.mainSpline.EvaluatePosition(owner.IncomingProgress);
        Vector3 outgoing = progression.mainSpline.EvaluatePosition(owner.DeliveryProgress);
        if (Vector3.Distance(incoming, owner.feedLanding.position) > .09f ||
            Vector3.Distance(outgoing, owner.entry.position) > .09f)
            throw new InvalidOperationException($"The v46 lift poses do not join the unchanged assembly spline. " +
                $"Infeed {incoming} vs {owner.feedLanding.position}, test {outgoing} vs {owner.entry.position}.");
        if (owner.IncomingProgress >= progression.processes[0].gateProgress ||
            owner.DeliveryProgress <= progression.processes[progression.processes.Length - 1].gateProgress)
            throw new InvalidOperationException("A v46 transfer would skip an assembly process.");
        var renders = owner.transform.Find("V46 layout").GetComponentsInChildren<MeshRenderer>(true);
        var materials = renders.SelectMany(r => r.sharedMaterials).Distinct().ToArray();
        int missing = materials.Count(m => !m || m.shader == null || m.shader.name == "Hidden/InternalErrorShader");
        if (missing > 0) throw new InvalidOperationException($"Missing v46 renderer materials: {missing}");
        Debug.Log($"V46_RENDER_QA meshes={renders.Length}, boundMaterials={materials.Length}, missing={missing}");
        Debug.Log($"V46_STRUCTURAL_QA playableProcesses={progression.processes.Length}, rack=144, infeedError={Vector3.Distance(incoming, owner.feedLanding.position):F4}, " +
            $"testEntryError={Vector3.Distance(outgoing, owner.entry.position):F4}, testMeters={owner.testTrack.CalculateLength():F2}");
    }

    const string FloorMaterialKey = "photoconcretepolyhaven";

    public static void RestorePreviewMaterials()
    {
        RestoreEnvironmentMaps(new HashSet<string>
        {
            "storageperforatedblueupright",
            "v36warmneutralraisedcrownwallsteel",
            FloorMaterialKey
        });
    }

    [MenuItem("Tools/CarFactory/Restore v46 environment texture maps")]
    public static void RestoreEnvironmentMaterials()
    {
        RestoreEnvironmentMaps(null);
    }

    static void RestoreEnvironmentMaps(HashSet<string> preview)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play before restoring v46 material maps.");
        var definitions = JObject.Parse(File.ReadAllText(Source + "/Factory_V46_URP_Materials.json"));
        var assets = AssetDatabase.FindAssets("t:Material", new[] { Source + "/Materials" })
            .Select(guid => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(mat => mat && (preview == null || preview.Contains(Key(mat.name)))).ToArray();
        if (preview != null && assets.Length != preview.Count)
            throw new InvalidOperationException("Could not find all three v46 preview material assets.");

        var missing = new SortedSet<string>();
        var changed = assets.Where(mat => RestoreBoundMaps(mat, definitions, missing)).ToArray();
        foreach (var material in changed)
        {
            AssetDatabase.SaveAssetIfDirty(material);
            Debug.Log("V46_MAP_UPDATED " + AssetDatabase.GetAssetPath(material));
        }
        foreach (var item in missing) Debug.Log("V46_MAP_NO_DIRECT_SOURCE " + item);
        int secondPass = assets.Count(mat => RestoreBoundMaps(mat, definitions, missing));
        Debug.Log($"V46_MAP_QA materials={assets.Length} changed={changed.Length} secondPass={secondPass} missing={missing.Count}");
        if (secondPass != 0)
            throw new InvalidOperationException("V46 texture restore was not idempotent.");
    }

    static bool RestoreBoundMaps(Material material, JObject definitions, ISet<string> missing)
    {
        if (!material || !material.shader || material.shader.name != "Universal Render Pipeline/Lit") return false;
        string key = Key(material.name);
        var definition = ((JObject)definitions["materials"]).Properties()
            .FirstOrDefault(property => Key(property.Name) == key)?.Value;
        if (definition == null) return false;

        var images = definitions["images"];
        bool baseRestored = RestoreTextureSlot(material, definition, images, "Base Color", "_BaseMap", missing);
        var opacitySource = TextureSource(definition["inputs"]?["Alpha"], images);
        bool guardRestored = false;
        if (!material.GetTexture("_BaseMap") && key == "finegalvanizedwirebinaryopacity")
        {
            if (!string.IsNullOrEmpty(opacitySource) && File.Exists(opacitySource))
            {
                material.SetTexture("_BaseMap", PackGuardOpacity(opacitySource));
                guardRestored = true;
            }
            else missing?.Add(material.name + " / opacity");
        }
        if (guardRestored || baseRestored && !string.IsNullOrEmpty(opacitySource) &&
            opacitySource == TextureSource(definition["inputs"]?["Base Color"], images))
        {
            material.SetFloat("_AlphaClip", 1f);
            material.EnableKeyword("_ALPHATEST_ON");
            if (material.GetFloat("_Surface") == 0f && material.renderQueue == (int)RenderQueue.Geometry)
            {
                material.renderQueue = (int)RenderQueue.AlphaTest;
                material.SetOverrideTag("RenderType", "TransparentCutout");
            }
        }
        bool changed = baseRestored || guardRestored;
        changed |= RestoreTextureSlot(material, definition, images, "Normal", "_BumpMap", missing);
        var roughness = definition["inputs"]?["Roughness"];
        if (roughness != null && !material.GetTexture("_MetallicGlossMap"))
        {
            if (key == FloorMaterialKey &&
                (int)material.GetFloat("_SmoothnessTextureChannel") == 0)
            {
                var source = TextureSource(roughness, images);
                if (!string.IsNullOrEmpty(source) && File.Exists(source))
                {
                    material.SetTexture("_MetallicGlossMap", PackFloorSmoothness(source, material.GetFloat("_Metallic")));
                    material.EnableKeyword("_METALLICSPECGLOSSMAP");
                    changed = true;
                }
                else missing?.Add(material.name + " / roughness");
            }
            // Procedural-only roughness remains represented by the current scalar.
        }
        if (changed) EditorUtility.SetDirty(material);
        return changed;
    }

    static string TextureSource(JToken input, JToken images)
    {
        if (!(input?["images"] is JArray sources) || sources.Count != 1) return null;
        var image = (string)sources[0]["image"];
        var name = (string)images[image]?["path"];
        return string.IsNullOrEmpty(name) ? null : Source + "/Textures/" + Path.GetFileName(name);
    }

    static bool RestoreTextureSlot(Material material, JToken definition, JToken images,
        string inputName, string shaderSlot, ISet<string> missing)
    {
        var input = definition["inputs"]?[inputName];
        if (input == null || material.GetTexture(shaderSlot)) return false;
        string path = TextureSource(input, images);
        if (string.IsNullOrEmpty(path) || !(AssetImporter.GetAtPath(path) is TextureImporter importer))
        {
            missing?.Add(material.name + " / " + inputName +
                (string.IsNullOrEmpty(path) ? " (no exported image)" : " (" + Path.GetFileName(path) + ")"));
            return false;
        }

        bool normal = inputName == "Normal";
        if (normal && (importer.textureType != TextureImporterType.NormalMap ||
            importer.convertToNormalmap || importer.flipGreenChannel))
        {
            // The Blender exports use positive green for the tangent-space Y axis.
            importer.textureType = TextureImporterType.NormalMap;
            importer.convertToNormalmap = false;
            importer.flipGreenChannel = false;
            importer.SaveAndReimport();
        }
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (!texture)
        {
            missing?.Add(material.name + " / " + inputName +
                (string.IsNullOrEmpty(path) ? " (no exported image)" : " (" + Path.GetFileName(path) + ")"));
            return false;
        }
        material.SetTexture(shaderSlot, texture);
        if (normal)
        {
            material.SetFloat("_BumpScale", (float?)definition["normal_strength"] ?? 1f);
            material.EnableKeyword("_NORMALMAP");
            Debug.Log($"V46_NORMAL_BOUND {material.name} map={texture.name} greenFlip={importer.flipGreenChannel} strength={material.GetFloat("_BumpScale"):F2}");
        }
        return true;
    }

    static Texture2D PackGuardOpacity(string source)
    {
        const string path = Source + "/Textures/Factory_Guard_URP_Opacity.png";
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing) return existing;
        var decoded = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
        try
        {
            if (!ImageConversion.LoadImage(decoded, File.ReadAllBytes(source)))
                throw new InvalidOperationException("Cannot decode guard opacity: " + source);
            var pixels = decoded.GetPixels32();
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, pixels[i].a);
            decoded.SetPixels32(pixels);
            decoded.Apply();
            File.WriteAllBytes(path, decoded.EncodeToPNG());
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(decoded);
        }
        return ImportPackedTexture(path);
    }

    static Texture2D PackFloorSmoothness(string source, float metallic)
    {
        byte metal = (byte)Mathf.RoundToInt(Mathf.Clamp01(metallic) * 255f);
        string path = Source + "/Textures/Concrete_Floor_URP_MetallicSmoothness_" + metal + ".png";
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing) return existing;

        var decoded = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
        try
        {
            if (!ImageConversion.LoadImage(decoded, File.ReadAllBytes(source)))
                throw new InvalidOperationException("Cannot decode floor roughness: " + source);
            var pixels = decoded.GetPixels32();
            int min = 255, max = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                var pixel = pixels[i];
                float roughness = (.2126f * pixel.r + .7152f * pixel.g + .0722f * pixel.b) / 255f;
                // Photo_Concrete_PolyHaven / Map Range uses clamped linear .25–.65.
                byte smoothness = (byte)Mathf.RoundToInt((1f - Mathf.Lerp(.25f, .65f, roughness)) * 255f);
                min = Mathf.Min(min, smoothness);
                max = Mathf.Max(max, smoothness);
                pixels[i] = new Color32(metal, 0, 0, smoothness);
            }
            decoded.SetPixels32(pixels);
            decoded.Apply();
            File.WriteAllBytes(path, decoded.EncodeToPNG());
            Debug.Log($"V46_SMOOTHNESS_PACK R={metal} A={min}..{max} size={decoded.width}x{decoded.height}");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(decoded);
        }
        return ImportPackedTexture(path);
    }

    static Texture2D ImportPackedTexture(string path)
    {
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.sRGBTexture = false;
        importer.alphaIsTransparency = false;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static GameObject ImportModel(string file, JObject definitions)
    {
        string path = Source + "/" + file;
        var importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (!importer) throw new InvalidOperationException("Missing v46 FBX " + path);
        bool changed = importer.importAnimation || !importer.preserveHierarchy || importer.addCollider;
        importer.importAnimation = false;
        importer.preserveHierarchy = true;
        importer.addCollider = false;
        if (changed) importer.SaveAndReimport();
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var legacy = AssetDatabase.FindAssets("t:Material", new[] { LegacySource })
            .Select(id => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(id))).ToArray();
        var external = importer.GetExternalObjectMap();
        foreach (var bound in external.Values.OfType<Material>().Distinct())
            if (AssetDatabase.GetAssetPath(bound).StartsWith(Source + "/Materials/", StringComparison.Ordinal))
                RestoreBoundMaps(bound, definitions, null);
        string folder = Source + "/Materials";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(Source, "Materials");
        foreach (var mat in model.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Distinct())
        {
            if (!mat) continue;
            var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), mat.name);
            if (external.ContainsKey(id)) continue;
            string key = Key(mat.name);
            var replacement = legacy.FirstOrDefault(material => Key(material.name).StartsWith("factory" + key, StringComparison.Ordinal));
            var source = (JObject)definitions["materials"];
            var authored = source.Properties().FirstOrDefault(item => Key(item.Name) == key)?.Value;
            if (authored != null) replacement = null;
            bool created = false;
            if (!replacement)
            {
                string target = folder + "/" + Regex.Replace(mat.name, "[^a-zA-Z0-9_.-]", "_") + ".mat";
                replacement = AssetDatabase.LoadAssetAtPath<Material>(target);
                if (!replacement)
                {
                    replacement = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = mat.name, color = mat.color };
                    replacement.SetFloat("_Smoothness", .26f);
                    if (mat.mainTexture) replacement.mainTexture = mat.mainTexture;
                    AssetDatabase.CreateAsset(replacement, target);
                    created = true;
                }
            }
            if (authored != null)
            {
                if (created) ApplyMaterial(replacement, authored);
                RestoreBoundMaps(replacement, definitions, null);
            }
            importer.AddRemap(id, replacement);
            changed = true;
        }
        if (changed) importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    static void ApplyMaterial(Material material, JToken definition)
    {
        Color ReadColor(JToken value) => new Color((float)value[0], (float)value[1], (float)value[2], (float)value[3]);
        var c = ReadColor(definition["base_rgba_linear"]).gamma;
        c.a = (float)definition["alpha"];
        float transmission = (float)definition["transmission"];
        bool blend = c.a < .98f || transmission > .05f;
        bool cutout = definition["inputs"]?["Alpha"]?["images"]?.HasValues == true ||
            material.name.Contains("cutout", StringComparison.OrdinalIgnoreCase);
        if (transmission > .05f) c.a *= 1f - transmission * .72f;
        material.SetColor("_BaseColor", c);
        material.SetFloat("_Metallic", (float)definition["metallic"]);
        material.SetFloat("_Smoothness", (float)definition["smoothness"]);
        material.SetFloat("_Surface", blend ? 1f : 0f);
        material.SetFloat("_AlphaClip", cutout ? 1f : 0f);
        material.SetFloat("_Cutoff", .44f);
        material.SetFloat("_ZWrite", blend ? 0f : 1f);
        material.SetFloat("_SrcBlend", (float)(blend ? BlendMode.SrcAlpha : BlendMode.One));
        material.SetFloat("_DstBlend", (float)(blend ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
        if (blend) material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        if (cutout) material.EnableKeyword("_ALPHATEST_ON");
        if (cutout || blend) material.SetFloat("_Cull", 0f);
        material.renderQueue = blend ? 3000 : cutout ? 2450 : 2000;
        material.SetOverrideTag("RenderType", blend ? "Transparent" : cutout ? "TransparentCutout" : "Opaque");
        material.SetShaderPassEnabled("ShadowCaster", !blend);
        material.enableInstancing = true;
        float glow = (float)definition["emission_strength"];
        if (glow > 0f)
        {
            material.SetColor("_EmissionColor", ReadColor(definition["emission_rgba_linear"]) * glow);
            material.EnableKeyword("_EMISSION");
        }

        EditorUtility.SetDirty(material);
    }

    static string Key(string value) => Regex.Replace(value, "[^a-zA-Z0-9]", "").ToLowerInvariant();

    static void Align(Transform root, Vector3 origin, string file)
    {
        var all = root.GetComponentsInChildren<Transform>(true);
        Transform Marker(string name) => all.SingleOrDefault(t => t.name == name);
        var pos = Marker("Origin");
        if (!pos)
        {
            // The earlier 2F static bundle shares the source axis convention.
            if (!file.Contains("2F_Static")) throw new InvalidOperationException("No metric marker in " + file);
            root.SetPositionAndRotation(origin, Quaternion.Euler(0, 180f, 0));
            return;
        }
        var src = new[] { pos.position, Marker("MetricX").position, Marker("MetricY").position, Marker("MetricZ").position };
        var dst = new[] { origin, origin + Vector3.right, origin + Vector3.forward, origin + Vector3.up };
        Matrix4x4 Basis(Vector3[] p)
        {
            Matrix4x4 m = Matrix4x4.identity;
            for (int i = 0; i < 3; i++) m.SetColumn(i, p[i + 1] - p[0]);
            m.SetColumn(3, new Vector4(p[0].x, p[0].y, p[0].z, 1f));
            return m;
        }
        var align = Basis(dst) * Basis(src).inverse;
        var local = align * root.localToWorldMatrix;
        root.SetPositionAndRotation(local.GetColumn(3), Quaternion.LookRotation(local.GetColumn(2), local.GetColumn(1)));
        for (int i = 0; i < dst.Length; i++)
        {
            Vector3 actual = all.Single(t => t.name == new[] { "Origin", "MetricX", "MetricY", "MetricZ" }[i]).position;
            if (Vector3.Distance(actual, dst[i]) > .012f)
                throw new InvalidOperationException("v46 metric registration failed for " + file + ", marker " + i);
        }
    }

    static Transform Point(Transform parent, string name, Vector3 position, Vector3 forward)
    {
        var result = Group(parent, name);
        result.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
        return result;
    }

    static Transform Group(Transform parent, string name)
    {
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Create v46 scene group");
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    static void SetActive(GameObject go, bool value)
    {
        Undo.RecordObject(go, "Switch environment version");
        go.SetActive(value);
    }

    static Vector3 V(JToken source) => new Vector3((float)source[0], (float)source[1], (float)source[2]);
}


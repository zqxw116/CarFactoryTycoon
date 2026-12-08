#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Copies production visuals into the calibrated authoring scene without writing either donor.</summary>
public static class ProcessAuthoringV46SceneSetup
{
    const string Donor = "Assets/Car_Factory/DemoScene/Factory_Simulation_Blender_V46.unity";
    const string DollyAsset = "Assets/@Resource/Prefabs/Vehicles/ProcessAuthoringV46Dolly.prefab";
    const string MeshAsset = "Assets/@Resource/Models/Factory/ProcessAuthoringV46Geometry.asset";
    const string Vehicle = "SM_A_10K";
    const float Floor = -.41f;
    const float WorkingHalfWidth = 5f;

    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required.");
        string target = ProcessAuthoringSceneSetup.ScenePath;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(target)) return;
        var active = SceneManager.GetActiveScene();
        var donor = SceneManager.GetSceneByPath(Donor);
        bool openedDonor = !donor.isLoaded;
        Scene candidate = default;
        bool createdScene = false;
        bool createdGeometry = false;
        bool createdDolly = false;
        try
        {
            if (openedDonor) donor = EditorSceneManager.OpenScene(Donor, OpenSceneMode.Additive);
            if (!AssetDatabase.CopyAsset(ProcessAuthoringSceneSetup.LegacyScenePath, target))
                throw new InvalidOperationException("The saved authoring scaffold is required.");
            createdScene = true;
            candidate = EditorSceneManager.OpenScene(target, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(candidate);
            BuildGeometry(donor, candidate, ref createdGeometry, ref createdDolly);
            if (!EditorSceneManager.SaveScene(candidate))
                throw new InvalidOperationException("The V46 workbench could not be saved.");
        }
        catch
        {
            if (candidate.isLoaded) EditorSceneManager.CloseScene(candidate, true);
            if (createdScene) AssetDatabase.DeleteAsset(target);
            if (createdGeometry) AssetDatabase.DeleteAsset(MeshAsset);
            if (createdDolly) AssetDatabase.DeleteAsset(DollyAsset);
            throw;
        }
        finally
        {
            if (active.isLoaded) SceneManager.SetActiveScene(active);
            if (candidate.isLoaded) EditorSceneManager.CloseScene(candidate, true);
            if (openedDonor && donor.isLoaded) EditorSceneManager.CloseScene(donor, true);
        }
    }

    static void BuildGeometry(Scene donor, Scene workbench, ref bool createdGeometry, ref bool createdDolly)
    {
        var preview = InScene<ProcessAuthoringPreview>(workbench);
        var p = preview.progression;
        var source = InScene<ProductionProgression>(donor);
        var production = InScene<FactoryV46Production>(donor);
        var factory = donor.GetRootGameObjects().Single(go => go.name == "Blender Factory").transform;
        var assembly = Required(factory, "Factory_V46_Source_Assembly/Factory_V46_Source_Assembly");
        var donorVisuals = factory.GetComponentsInChildren<MeshRenderer>(true);
        var belt = donorVisuals.Single(r => r.name == "StaticConveyorFlight_002_MainConveyor_From_Unity");
        var floor = donorVisuals.Single(r => r.name == "FloorSlabAndAprons_002_Floor");
        var fixtures = Required(assembly, "SourceFixtureRows").GetComponentsInChildren<MeshRenderer>();
        var markings = Required(assembly, "SourceFloorMarkings").GetComponentsInChildren<MeshRenderer>()
            .Concat(donorVisuals.Where(renderer => renderer.name.StartsWith("UpdatedTrafficMarkings_",StringComparison.Ordinal)))
            .ToArray();
        var cellAssets = ProcessAuthoringStationCells.LoadOrBuild(Required(factory, "Assembly safety guards/Station 35 safety bar"));
        var previousGuards = preview.transform.Find("ProcessGuardWalkway");
        if (previousGuards) Object.DestroyImmediate(previousGuards.gameObject);
        if (p.conveyor)
        {
            Object.DestroyImmediate(p.conveyor.gameObject);
            p.conveyor = null;
        }
        foreach (var root in workbench.GetRootGameObjects().Where(go=>go.name == "PreviewFloor"))
        {
            foreach (var renderer in root.GetComponentsInChildren<Renderer>()) renderer.enabled = false;
            var slab = root.GetComponent<BoxCollider>();
            if (slab)
            {
                var position = root.transform.position;
                position.y += Floor - slab.bounds.max.y;
                root.transform.position = position;
            }
        }

        preview.factoryDollyVisual = DollyPrefab(production, ref createdDolly);
        int vehicle = p.authoringProfile.vehicles.FindIndex(model => model.id == Vehicle);
        if (vehicle < 0 || p.authoringProfile.vehicles[vehicle].prefab != source.authoringProfile.FindVehicle(Vehicle)?.prefab)
            throw new InvalidOperationException("The signed Model A V7 asset cannot be matched to production.");
        preview.selectedVehicle = vehicle;
        ProcessAuthoringVehicles.Sync(preview, p.authoringProfile);
        WheelProcessMigration.ExpandScene(p,preview);
        if (p.processes.Length != 26) throw new InvalidOperationException("Expected 26 separate authoring processes.");

        var rigs = source.processes.SelectMany(entry => entry.robots).ToDictionary(robot => robot.targetPartType);
        var donorFrames = SourceFrames(source);
        int rightDoor = Array.FindIndex(p.processes, entry => entry.parts.Contains(PartType.FrontDoor_Right_35));
        if (rightDoor < 0) throw new InvalidOperationException("Missing right-door calibration.");
        var centre = ProcessAuthoringLayout.Frame(p,p.processes[rightDoor]);
        float length = Mathf.Max(18f,p.mainSpline.CalculateLength());
        var ground = Child(preview.transform, "V46 line and floor", centre);
        var sourceCentre = donorFrames[PartType.FrontDoor_Right_35];
        var strip = new Bounds(new Vector3(0,0,0),new Vector3(WorkingHalfWidth*2,6f,length));
        var fixtureWindow = new Bounds(new Vector3(0,1f,0),new Vector3(WorkingHalfWidth*2,4.5f,5.5f));
        AddClip(ground, "Production belt", new[] {belt}, sourceCentre, strip, ref createdGeometry, true);
        AddClip(ground, "Production slab", new[] {floor}, sourceCentre, strip, ref createdGeometry, true);
        AddClip(ground, "Production rail guides",
            new[] {fixtures.Single(renderer=>renderer.name == "SourceFixtureRows_Tile001")},
            sourceCentre, strip, ref createdGeometry, true);
        for (int i = 0; i < p.processes.Length; i++)
        {
            var entry = p.processes[i];
            var part = entry.parts.Single();
            var frame = ProcessAuthoringLayout.Frame(p,entry);
            var hardware = Child(preview.processRoots[i].transform, "V46 production equipment", frame);
            var donorFrame = donorFrames[part];
            AddClip(hardware, "Traffic markings", markings, donorFrame, strip, ref createdGeometry);
            ShareNearbyFixtures(hardware, fixtures.Skip(1), donorFrame, fixtureWindow);
            foreach (var robot in entry.robots) PreserveProductionMount(robot, rigs[robot.targetPartType]);
            ProcessAuthoringStationCells.RebuildProcess(p, entry, hardware, cellAssets);
            if (entry.Platform != null)
            {
                // Preserve the named editable hardware reference as a datum.
                foreach (var renderer in entry.Platform.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
                foreach (var collider in entry.Platform.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            }
        }
        ApplyFuelVisuals(donor,workbench);
        SelectInitial(preview, rightDoor, vehicle);
        AssetDatabase.SaveAssetIfDirty(AssetDatabase.LoadMainAssetAtPath(MeshAsset));
        EditorUtility.SetDirty(p);
        EditorUtility.SetDirty(preview);
        EditorSceneManager.MarkSceneDirty(workbench);
    }

    static Dictionary<PartType,Pose> SourceFrames(ProductionProgression source)
    {
        var frames = new Dictionary<PartType,Pose>();
        for (int i = 0; i < source.processes.Length; i++)
        {
            var entry = source.processes[i];
            for (var part = 0; part < entry.parts.Length; part++)
            {
                float at = entry.gateProgress;
                if (entry.parts.Length == 4 && i > 0 && i + 1 < source.processes.Length)
                    at = Mathf.Lerp(source.processes[i-1].gateProgress,source.processes[i+1].gateProgress,(part+1f)/5f);
                frames.Add(entry.parts[part],ProcessAuthoringLayout.FrameAt(source.mainSpline,at));
            }
        }
        return frames;
    }

    static void PreserveProductionMount(StationController destination, StationController source)
    {
        var mount = destination.robotArm.transform;
        var sourceMount = source.robotArm.transform;
        var station = new SerializedObject(source);
        var trim = station.FindProperty("blenderScenarioMountTrim").vector3Value;
        mount.SetLocalPositionAndRotation(sourceMount.localPosition + sourceMount.parent.InverseTransformVector(trim),
            sourceMount.localRotation);
    }

    static GameObject DollyPrefab(FactoryV46Production source, ref bool wasCreated)
    {
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(DollyAsset);
        if (existing) return existing;
        var root = new GameObject("V46 production dolly");
        try
        {
            foreach (Transform role in new[] {source.dollyPlate, source.dollyRaised})
            {
                var child = Object.Instantiate(role,root.transform,false);
                child.name = role == source.dollyPlate ? "Dolly_Plate" : "Dolly_SquareRaised";
                child.SetLocalPositionAndRotation(Vector3.zero,role.rotation);
                child.localScale = role.lossyScale;
                foreach (var collider in child.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                child.gameObject.SetActive(true);
            }
            var output = PrefabUtility.SaveAsPrefabAsset(root,DollyAsset);
            if (!output) throw new InvalidOperationException("Cannot publish the workbench dolly.");
            wasCreated = true;
            return output;
        }
        finally { Object.DestroyImmediate(root); }
    }

    public static void BindDolly(CarController car, GameObject prefab)
    {
        var dolly = car.GetComponentInChildren<CarDolly>(true);
        if (!dolly) throw new InvalidOperationException("Model A V7 has no moving dolly root.");
        Transform carrier = dolly.transform.Find(prefab.name);
        foreach (var renderer in dolly.GetComponentsInChildren<Renderer>(true))
            if (!carrier || !renderer.transform.IsChildOf(carrier)) renderer.enabled = false;
        if (!carrier)
        {
            carrier = ((GameObject)PrefabUtility.InstantiatePrefab(prefab,dolly.transform)).transform;
            carrier.SetPositionAndRotation(car.transform.position, car.transform.rotation);
            carrier.localScale = new Vector3(1f/dolly.transform.lossyScale.x,1f/dolly.transform.lossyScale.y,1f/dolly.transform.lossyScale.z);
        }
        var data = new SerializedObject(dolly);
        data.FindProperty("authoredSaddle").objectReferenceValue = Required(carrier, "Dolly_SquareRaised");
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    static void ShareNearbyFixtures(Transform room, IEnumerable<MeshRenderer> renderers, Pose frame, Bounds window)
    {
        var inverse = Quaternion.Inverse(frame.rotation);
        var nearby = renderers.Where(r => r.enabled &&
            window.Contains(inverse*(r.bounds.ClosestPoint(frame.position)-frame.position)));
        foreach (var source in nearby)
        {
            var filter = source.GetComponent<MeshFilter>();
            if (!filter || !filter.sharedMesh) continue;
            var go = new GameObject(source.name);
            go.transform.SetParent(room,false);
            go.transform.SetLocalPositionAndRotation(inverse*(source.transform.position-frame.position),inverse*source.transform.rotation);
            go.transform.localScale = source.transform.lossyScale;
            go.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = source.sharedMaterials;
        }
    }

    public static void ApplyFuelVisuals(Scene donor, Scene workbench)
    {
        var target = InScene<ProcessAuthoringPreview>(workbench).fuelStation;
        if (!target) return;
        var source = InScene<FuelStation>(donor);
        var factory = donor.GetRootGameObjects().Single(go => go.name == "Blender Factory").transform;
        if (target.nozzleDock.Find("Fuel06_Pump") || target.nozzle.Find("Fuel06_Nozzle")) return;
        var pump = factory.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Fuel06_Pump");
        var inverse = Quaternion.Inverse(source.nozzleDock.rotation);
        foreach (var plate in target.nozzle.GetComponentsInChildren<MeshRenderer>(true)) plate.enabled = false;
        var oldPump = target.transform.Find("Pump");
        if (oldPump)
            foreach (var plate in oldPump.GetComponentsInChildren<MeshRenderer>(true)) plate.enabled = false;
        CopyFuelVisual(pump, target.nozzleDock, source.nozzleDock.position, inverse);
        var nozzle = source.nozzle.GetComponentsInChildren<Transform>(true)
            .Single(t => t.name == "Fuel06_Nozzle" && t.GetComponentsInChildren<MeshRenderer>(true).Length > 0);
        CopyFuelVisual(nozzle,target.nozzle,source.nozzle.position,Quaternion.Inverse(source.nozzle.rotation));
    }

    static void CopyFuelVisual(Transform donor, Transform target, Vector3 origin, Quaternion inverse)
    {
        var clone = Object.Instantiate(donor,target,false);
        clone.name = donor.name;
        clone.SetLocalPositionAndRotation(inverse*(donor.position-origin),inverse*donor.rotation);
        var size = target.lossyScale;
        clone.localScale = new Vector3(donor.lossyScale.x/size.x,donor.lossyScale.y/size.y,donor.lossyScale.z/size.z);
        foreach (var collider in clone.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
    }

    static void SelectInitial(ProcessAuthoringPreview preview, int process, int vehicle)
    {
        preview.selectedProcess = process;
        preview.selectedVehicle = vehicle;
        preview.robotMode = true;
        for (int i = 0; i < preview.processRoots.Length; i++)
        {
            preview.processRoots[i].SetActive(i == process);
            var entry = preview.progression.processes[i];
            if (entry.humanRoot) entry.humanRoot.SetActive(false);
            Required(preview.processRoots[i].transform,"RobotArms").gameObject.SetActive(i == process);
        }
        if (preview.fuelStation) preview.fuelStation.gameObject.SetActive(false);
        var data = Object.Instantiate(preview.progression.authoringProfile);
        try
        {
            WheelProcessMigration.ExpandProfile(data);
            ProcessAuthoringLayout.Apply(preview.progression,data);
            preview.IdleAtStationWithProfile(data);
        }
        finally { Object.DestroyImmediate(data); }
    }

    static void AddClip(Transform folder, string name, IEnumerable<MeshRenderer> sources, Pose frame, Bounds box,
        ref bool madeAsset, bool required = false)
    {
        var clip = ProcessAuthoringV46MeshClip.Create(sources,frame,box,out var materials);
        if (!clip)
        {
            if (required) throw new InvalidOperationException("The production source yielded no " + name);
            return;
        }
        clip.name = folder.parent.name + " " + name;
        if (!AssetDatabase.LoadMainAssetAtPath(MeshAsset))
        {
            AssetDatabase.CreateAsset(clip,MeshAsset);
            madeAsset = true;
        }
        else AssetDatabase.AddObjectToAsset(clip,MeshAsset);
        EditorUtility.SetDirty(clip);
        var rendered = new GameObject(name);
        rendered.transform.SetParent(folder,false);
        rendered.AddComponent<MeshFilter>().sharedMesh = clip;
        rendered.AddComponent<MeshRenderer>().sharedMaterials = materials;
    }

    static T InScene<T>(Scene scene) where T : Component =>
        scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<T>(true)).Single();

    static Transform Required(Transform parent, string name) =>
        parent.Find(name) ?? throw new InvalidOperationException("Missing source object " + name);

    static Transform Child(Transform parent, string name, Pose frame)
    {
        var node = new GameObject(name).transform;
        node.SetParent(parent,false);
        node.SetPositionAndRotation(frame.position,frame.rotation);
        return node;
    }
}
#endif

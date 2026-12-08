#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Bakes the workbench cell from the same production assets installed in the playable factory.</summary>
public static class ProcessAuthoringStationCells
{
    const string Folder = "Assets/Resources/FactoryStation";
    const string RobotPrefab = "Assets/@Resource/Models/Robots/Robot_6000_R3/RobotArm_6000_R3.prefab";
    const string Tripo = "Factory_V46_Simulation/StationControl_Tripo";
    const string Kenney = "Assets/ThirdParty/Kenney/FactoryKit/";
    const float InnerEdge = 1.64f;
    const float RearEdge = 5.02f;
    const float BarHalf = .59f;

    public static FactoryStationAssets LoadOrBuild(Transform sourceBar)
    {
        string path = Folder + "/ProductionAssets.asset";
        var assets = AssetDatabase.LoadAssetAtPath<FactoryStationAssets>(path);
        if (assets && assets.arm && assets.console && assets.safetyBar && assets.armPedestal) return assets;
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Resources", "FactoryStation");
        var arm = AssetDatabase.LoadAssetAtPath<GameObject>(RobotPrefab);
        if (!arm || !arm.TryGetComponent<RoboticArmIK>(out var sourceArm) || sourceArm.joints.Length != 4 || !sourceArm.endEffector)
            throw new InvalidOperationException("The canonical R3 prefab has no complete arm chain.");
        var console = BuildConsole();
        var bar = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/StationSafetyBar.prefab");
        if (!bar)
        {
            var copy = Object.Instantiate(sourceBar.gameObject);
            try
            {
                copy.name = "Station safety bar";
                copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                copy.transform.localScale = Vector3.one;
                bar = PrefabUtility.SaveAsPrefabAsset(copy, Folder + "/StationSafetyBar.prefab");
            }
            finally { Object.DestroyImmediate(copy); }
        }
        bool created = !assets;
        if (created) assets = ScriptableObject.CreateInstance<FactoryStationAssets>();
        assets.arm = sourceArm;
        assets.console = console;
        assets.safetyBar = bar;
        assets.armPedestal = BuildPedestal();
        if (created) AssetDatabase.CreateAsset(assets, path);
        EditorUtility.SetDirty(assets);
        AssetDatabase.SaveAssetIfDirty(assets);
        return assets;
    }

    static GameObject BuildPedestal()
    {
        string path = Folder + "/StationArmPedestal.prefab";
        var previous = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (previous) return previous;
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Kenney + "Models/piston-square.fbx");
        var material = AssetDatabase.LoadAssetAtPath<Material>(Kenney + "Materials/KenneyColormap_URP.mat");
        if (!source || !material) throw new InvalidOperationException("The main factory pedestal source is missing.");
        var mount = (GameObject)PrefabUtility.InstantiatePrefab(source);
        try
        {
            mount.name = FactoryStationCells.PedestalName;
            mount.transform.localScale = new Vector3(.90f,.555f,.90f);
            mount.GetComponentInChildren<MeshRenderer>().sharedMaterial = material;
            return PrefabUtility.SaveAsPrefabAsset(mount, path);
        }
        finally { Object.DestroyImmediate(mount); }
    }

    static GameObject BuildConsole()
    {
        string path = Folder + "/StationControl.prefab";
        var previous = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (previous) return previous;
        var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/@Resource/Models/Factory/" + Tripo + ".fbx");
        var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/@Resource/Materials/" + Tripo + ".mat");
        if (!source || !material) throw new InvalidOperationException("The production console source is missing.");
        var console = new GameObject("Station control console");
        try
        {
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(source, console.transform);
            visual.name = "Production HMI and cabinet";
            var renderer = visual.GetComponentsInChildren<MeshRenderer>(true).Single();
            renderer.sharedMaterial = material;
            var bounds = renderer.bounds;
            visual.transform.localPosition = new Vector3(-bounds.center.x,-bounds.min.y,-bounds.center.z);
            var hit = console.AddComponent<BoxCollider>();
            hit.center = Vector3.up * (bounds.size.y * .5f);
            hit.size = bounds.size;
            return PrefabUtility.SaveAsPrefabAsset(console, path);
        }
        finally { Object.DestroyImmediate(console); }
    }

    public static void RebuildProcess(ProductionProgression progression, ProductionProgression.ProcessEntry entry,
        Transform hardware, FactoryStationAssets assets)
    {
        var frame = ProcessAuthoringLayout.Frame(progression, entry);
        foreach (var station in entry.robots)
        {
            var old = station.robotArm;
            var currentAsset = PrefabUtility.GetCorrespondingObjectFromSource(old.gameObject);
            if (currentAsset != assets.arm.gameObject)
            {
                var replacement = (GameObject)PrefabUtility.InstantiatePrefab(assets.arm.gameObject, old.transform.parent);
                if (!FactoryStationCells.BindArm(station, replacement.GetComponent<RoboticArmIK>()))
                {
                    Object.DestroyImmediate(replacement);
                    throw new InvalidOperationException("Unexpected arm mount scale for " + station.targetPartType);
                }
                Object.DestroyImmediate(old.gameObject);
                EditorUtility.SetDirty(station);
            }
            FactoryStationCells.PlaceMount(station, frame);
            var mounting = station.robotArm.transform.Find(FactoryStationCells.PedestalName);
            if (!mounting)
            {
                var support = (GameObject)PrefabUtility.InstantiatePrefab(assets.armPedestal, station.robotArm.transform);
                support.transform.localScale /= FactoryStationCells.ArmWorldScale;
                FactoryStationCells.SeatPedestal(station, support, frame);
            }
        }
        foreach (var child in hardware.Cast<Transform>().ToArray())
            if (child.name.StartsWith("SourceStationControls_", StringComparison.Ordinal) ||
                child.name.EndsWith(" safety bar", StringComparison.Ordinal) || child.name == FactoryStationCells.GuideGroup)
                Object.DestroyImmediate(child.gameObject);
        var record = ProcessAuthoringLayout.Record(progression, entry);
        FactoryStationCells.InstallControl(entry, record, frame, assets.console);
        AddGuides(entry, frame, hardware, assets.safetyBar, FactoryStationCells.WorkSide(entry, record, frame));
    }

    static void AddGuides(ProductionProgression.ProcessEntry entry, Pose frame, Transform stage, GameObject prefab, int side)
    {
        var guides = new GameObject(FactoryStationCells.GuideGroup).transform;
        guides.SetParent(stage, false);
        // The belt stays on the open side of the protected working bay.
        float front = 2.65f, back = -2.65f;
        var inverse = Quaternion.Inverse(frame.rotation);
        var stocks = entry.humanStation ? entry.humanStation.partStacks : entry.wheel ? entry.wheel.humanPartStacks : null;
        if (stocks != null)
            foreach (var stock in stocks)
            {
                if (!stock) continue;
                float along = (inverse * (stock.transform.position - frame.position)).z;
                front = Mathf.Max(front, along + 1.02f);
                back = Mathf.Min(back, along - 1.02f);
            }

        void Place(string label, float lateral, float along, float yaw)
        {
            var rail = (GameObject)PrefabUtility.InstantiatePrefab(prefab, guides);
            rail.name = label;
            rail.transform.SetLocalPositionAndRotation(
                new Vector3(side * lateral, FactoryStationCells.FloorOffset, along), Quaternion.Euler(0f, yaw, 0f));
        }

        Place("Line side · approach", InnerEdge, front - BarHalf, 90f);
        Place("Line side · departure", InnerEdge, back + BarHalf, 90f);
        Place("Aisle side · approach", RearEdge, front - BarHalf, 90f);
        Place("Aisle side · departure", RearEdge, back + BarHalf, 90f);
        Place("Aisle side · centre", RearEdge, side * 1.18f, 90f);
        Place("Approach end · line", InnerEdge + BarHalf, front, 0f);
        Place("Approach end · aisle", RearEdge - BarHalf, front, 0f);
        Place("Departure end · line", InnerEdge + BarHalf, back, 0f);
        Place("Departure end · aisle", RearEdge - BarHalf, back, 0f);
    }

    public static int UpgradeSavedWorkbench(Scene workbench, Scene donor)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || workbench.path != ProcessAuthoringSceneSetup.ScenePath)
            throw new InvalidOperationException("Use the saved V46 workbench in Edit Mode.");
        var assets = LoadOrBuild(donor.GetRootGameObjects().Single(go => go.name == "Blender Factory")
            .transform.Find("Assembly safety guards/Station 35 safety bar"));
        var preview = workbench.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<ProcessAuthoringPreview>(true)).Single();
        for (int i = 0; i < preview.progression.processes.Length; i++)
            RebuildProcess(preview.progression, preview.progression.processes[i],
                preview.processRoots[i].transform.Find("V46 production equipment"), assets);
        EditorSceneManager.MarkSceneDirty(workbench);
        return preview.progression.processes.Length;
    }
}
#endif

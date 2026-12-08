using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Build the game vehicle in metre coordinates from the assembled Blender export.</summary>
public static class SedanProductionSetup
{
    const string Review = "Assets/@Resource/Models/Vehicles/SedanRealistic/Assembly/Sedan_Assembly_Review.prefab";
    const string Production = "Assets/@Resource/Prefabs/Vehicles/Car_Sedan_Production.prefab";
    const string Profile = "Assets/@Resource/Data/ProcessAuthoringProfile.asset";
    const string VehicleId = "SedanRealistic";

    [MenuItem("Tools/CarFactory/Vehicles/Build Production Sedan")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Build the production sedan in Edit Mode.");
        var art = AssetDatabase.LoadAssetAtPath<GameObject>(Review);
        var origin = Resources.Load<GameObject>("Prefabs/CarModel_Origin");
        var profile = AssetDatabase.LoadAssetAtPath<ProcessAuthoringProfile>(Profile);
        if (art == null || origin == null || profile == null)
            throw new InvalidOperationException("Production sedan source assets are missing.");

        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = new GameObject("Car_Sedan_Production");
            SceneManager.MoveGameObjectToScene(root, scene);
            root.layer = origin.layer;
            root.AddComponent<CarController>().authoringVehicleId = VehicleId;
            var fixedDetails = Child("FactoryFittedParts", root.transform);
            var referenceParts = origin.GetComponentsInChildren<AssemblyPart>(true).ToDictionary(p => p.myType);
            var renderers = art.GetComponentsInChildren<MeshRenderer>(true);
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);

            var dolly = Object.Instantiate(origin.transform.Find("Dolly").gameObject, root.transform, false);
            dolly.name = "Dolly";
            var deck = dolly.transform.Find("Deck");
            var deckBounds = CombinedBounds(deck.GetComponentsInChildren<MeshRenderer>());
            float tyreTop = deckBounds.max.y;
            float deckLength = bounds.size.z + .12f;
            dolly.transform.localScale = new Vector3(1f, 1f, deckLength / deckBounds.size.z);
            deck.localScale = new Vector3(Mathf.Max(deck.localScale.x, bounds.size.x * .94f), deck.localScale.y, deck.localScale.z);
            dolly.transform.localPosition = new Vector3(0f, dolly.transform.localPosition.y, bounds.center.z);

            var mount = Vector3.up * (tyreTop - bounds.min.y);
            var parts = art.GetComponentsInChildren<AssemblyPart>(true);
            if (parts.Length != referenceParts.Count - 1 || parts.Select(p => p.myType).Distinct().Count() != parts.Length)
                throw new InvalidOperationException("The production vehicle needs one mesh group per assembly process.");
            var targets = new Dictionary<AssemblyPart, Transform>();
            foreach (var source in parts)
            {
                // A mirror can be parented to a door in Blender. Assembly stations need independent roots.
                var group = renderers.Where(r => r.GetComponentInParent<AssemblyPart>(true) == source).ToArray();
                if (group.Length == 0) throw new InvalidOperationException(source.name + " has no vehicle mesh.");
                var center = CombinedBounds(group).center + mount;
                var target = CreatePart(referenceParts[source.myType], root.transform, center);
                targets.Add(source, target.transform);
            }
            var frame = CreatePart(referenceParts[PartType.Frame_1], root.transform, Vector3.zero);
            var washTargets = new List<Renderer>();
            foreach (var source in renderers)
            {
                var owner = source.GetComponentInParent<AssemblyPart>(true);
                bool exterior = owner == null && Array.Exists(source.sharedMaterials, m => m != null &&
                    (m.name == "Car_Sedan_Realistic_Paint" || m.name == "Silver pearl clearcoat"));
                var holder = owner != null ? targets[owner] : exterior ? frame.transform : fixedDetails;
                var mesh = Child(source.name, holder);
                mesh.SetPositionAndRotation(source.transform.position + mount, source.transform.rotation);
                // All target roots are unit scale. Reflected passenger-side mesh instances retain handedness.
                mesh.localScale = source.transform.lossyScale;
                mesh.gameObject.layer = 9;
                mesh.gameObject.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
                var copy = mesh.gameObject.AddComponent<MeshRenderer>();
                EditorUtility.CopySerialized(source, copy);
                if (exterior) washTargets.Add(copy);
            }
            if (washTargets.Count == 0) throw new InvalidOperationException("No exterior paint targets.");
            root.AddComponent<VehicleWashSurface>().exterior = washTargets.ToArray();

            var trigger = root.AddComponent<BoxCollider>();
            var footprint = CombinedBounds(root.GetComponentsInChildren<MeshRenderer>(true));
            trigger.center = footprint.center;
            trigger.size = footprint.size + new Vector3(.08f, .10f, .10f);
            trigger.isTrigger = true;
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, Production);
            if (prefab == null) throw new InvalidOperationException("Could not save production sedan.");
            var entry = profile.FindVehicle(VehicleId);
            if (entry == null)
            {
                entry = new ProcessVehicleProfile { id = VehicleId, displayName = "현실형 세단" };
                profile.vehicles.Add(entry);
                entry.overrideFuelPort = true;
                entry.fuelPort = new Vector3(bounds.max.x - .14f, mount.y + .78f, -1.24f);
            }
            entry.prefab = prefab;
            entry.useAssemblyStock = true;
            profile.defaultVehicleId = VehicleId;
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    static Transform Child(string name, Transform parent)
    {
        var child = new GameObject(name).transform;
        child.SetParent(parent, false);
        return child;
    }

    static AssemblyPart CreatePart(AssemblyPart basis, Transform root, Vector3 center)
    {
        var target = Child(basis.myType.ToString(), root);
        target.localPosition = center;
        target.gameObject.layer = 9;
        var part = target.gameObject.AddComponent<AssemblyPart>();
        part.myType = basis.myType;
        part.myGroup = basis.myGroup;
        part.requiredWork = basis.requiredWork;
        part.currentWork = part.requiredWork;
        part.assembledPos = center;
        // AddComponent runs the component's editor Reset callback and places the detached part at zero.
        target.localPosition = center;
        target.gameObject.SetActive(true);
        return part;
    }

    static Bounds CombinedBounds(MeshRenderer[] group)
    {
        var bounds = group[0].bounds;
        for (int i = 1; i < group.Length; i++) bounds.Encapsulate(group[i].bounds);
        return bounds;
    }
}

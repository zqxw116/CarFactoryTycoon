using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Refreshes revision-owned inspection meshes while keeping runtime owners and their references.</summary>
public static class FactoryBlenderInspectionSourceUpdate
{
    const string ScenePath = "Assets/Car_Factory/DemoScene/Factory_Simulation_Blender_V46.unity";
    const string Art = "Assets/@Resource/Models/Factory/Factory_V46_BlenderSource";
    const string Machinery = "Factory_V46_Source_Machinery.fbx";
    static readonly string[] ExistingRoles = {
        "Return01_Table", "Return01_Fixed", "Return01_NearHingedShutter", "Return01_FarHingedShutter",
        "Wheel02_Fixed", "TestHanger_Gantry", "TestHanger_NearJaw", "TestHanger_FarJaw",
        "NorthHanger_LeftJaw_Closed", "NorthHanger_RightJaw_Closed", "NorthHanger_LeftJaw_Open",
        "NorthHanger_RightJaw_Open", "NorthHanger_Bogie", "Water04_Booth",
        "TestHanger_Travel", "Fastener05_Scan", "ExitDoor_Fixed", "Receiver03_Table"
    };
    static readonly string[] NewRoles = {"Return01_SlidingFixed","Water04_SprayWest","Water04_SprayEast","Receiver03_SlidingFixed"};
    static readonly string[] NewPivots = {
        "TestHanger_NearJaw", "TestHanger_FarJaw", "NorthHanger_LeftJaw_Closed",
        "NorthHanger_RightJaw_Closed", "NorthHanger_LeftJaw_Open", "NorthHanger_RightJaw_Open"
    };

    [MenuItem("Tools/CarFactory/V46 Simulation/Refresh inspection source meshes")]
    static void RefreshFromMenu() => Debug.Log(Apply());

    public static string Apply()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath || scene.isDirty)
            throw new InvalidOperationException("Open the saved Blender-source simulation in Edit Mode.");
        var artRoot = scene.GetRootGameObjects().Single(o => o.name == "Blender Factory").transform;
        var manifest = JObject.Parse(File.ReadAllText(Art + "/Factory_V46_Source_Layout.json"));
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/" + Machinery);
        if (!asset) throw new InvalidOperationException("Inspection Machinery FBX did not import.");
        var definitions = (JObject)manifest["fbx"].Single(item => (string)item["file"] == Machinery)["nodes"];
        var source = asset.GetComponentsInChildren<Transform>(true);
        var targets = artRoot.GetComponentsInChildren<Transform>(true);
        var referenceRole = FindUnique(targets,"Return01_Fixed");
        var moduleParent = referenceRole.parent;
        var stages = ExistingRoles.Concat(NewRoles.Where(name=>definitions[name]!=null)).Select(name => (
            Name: name,
            Incoming: FindUnique(source,name),
            Existing: targets.SingleOrDefault(t => t.name == name),
            Definition: definitions[name] ?? throw new InvalidOperationException("Missing role manifest: " + name)
        )).ToArray();
        if (stages.Any(s => ExistingRoles.Contains(s.Name) && !s.Existing))
            throw new InvalidOperationException("An existing inspection role was not found.");

        int changed = 0;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Refresh Blender inspection source meshes");
        try
        {
            foreach (var stage in stages)
            {
                bool made = !stage.Existing;
                var owner = stage.Existing;
                if (made)
                {
                    var go = new GameObject(stage.Name);
                    Undo.RegisterCreatedObjectUndo(go,"Add Blender inspection role");
                    owner = go.transform;
                    owner.SetParent(moduleParent,false);
                    owner.localRotation = referenceRole.localRotation;
                    owner.localScale = referenceRole.localScale;
                }
                if (stage.Name.EndsWith("HingedShutter", StringComparison.Ordinal))
                    continue; // The travel binder owns those mesh renderers and their contacts.
                if (made || NewPivots.Contains(stage.Name))
                {
                    Undo.RecordObject(owner,"Restore authored mechanism hinge");
                    owner.position = Vector(stage.Definition["pivot_unity_m"]);
                }
                var wanted = stage.Incoming.GetComponentsInChildren<MeshFilter>(true);
                var present = DirectMeshes(owner);
                var goodNames = wanted.Select(f => f.name).ToHashSet(StringComparer.Ordinal);
                foreach (var obsolete in present.Where(f => !goodNames.Contains(f.name) && Removable(stage.Name,f.name)))
                {
                    if (obsolete.transform.childCount != 0 ||
                        obsolete.GetComponents<Component>().Any(c => c && c is not Transform && c is not MeshFilter && c is not MeshRenderer))
                        throw new InvalidOperationException("A deleted authoring mesh still owns gameplay components: " + obsolete.name);
                    Undo.DestroyObjectImmediate(obsolete.gameObject);
                }
                present = DirectMeshes(owner);
                foreach (var input in wanted)
                {
                    var prior = present.SingleOrDefault(f => f.name == input.name);
                    var t = prior ? prior.transform : AddMesh(input.name,owner);
                    var renderer = t.GetComponent<MeshRenderer>();
                    var filter = t.GetComponent<MeshFilter>();
                    Undo.RecordObjects(new Object[] {t,renderer,filter},"Update Blender inspection mesh");
                    t.localPosition = input.transform.localPosition;
                    t.localRotation = input.transform.localRotation;
                    t.localScale = input.transform.localScale;
                    filter.sharedMesh = input.sharedMesh;
                    renderer.sharedMaterials = input.GetComponent<MeshRenderer>().sharedMaterials;
                    foreach (var collider in t.GetComponents<MeshCollider>())
                    {
                        Undo.RecordObject(collider,"Update corresponding inspection mesh collider");
                        collider.sharedMesh = input.sharedMesh;
                    }
                    changed++;
                }
                if (made || NewPivots.Contains(stage.Name))
                {
                    var bounds = owner.GetComponentsInChildren<MeshFilter>(true).Select(ActualBounds).ToArray();
                    if (bounds.Length == 0) throw new InvalidOperationException("Empty revised role: " + stage.Name);
                    var union = bounds[0];
                    foreach (var b in bounds.Skip(1)) union.Encapsulate(b);
                    var entries = ((JArray)stage.Definition["meshes"]).Select(x => x["bounds_unity_m"]).ToArray();
                    if (entries.Any())
                    {
                        var expected = new Bounds(Vector(entries[0][0]),Vector3.zero);
                        foreach (var b in entries) { expected.Encapsulate(Vector(b[0])); expected.Encapsulate(Vector(b[1])); }
                        if (Vector3.Distance(expected.min,union.min) > .012f || Vector3.Distance(expected.max,union.max) > .012f)
                            throw new InvalidOperationException($"{stage.Name} expected {expected.min:F3}..{expected.max:F3}, got {union.min:F3}..{union.max:F3}.");
                    }
                }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Inspection source scene could not save.");
            Undo.CollapseUndoOperations(group);
            return $"{changed} Blender meshes refreshed in {scene.path}";
        }
        catch
        {
            Undo.RevertAllDownToGroup(group);
            throw;
        }
    }

    static Transform AddMesh(string name,Transform owner)
    {
        var go = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
        Undo.RegisterCreatedObjectUndo(go,"Add Blender inspection mesh");
        go.transform.SetParent(owner,false);
        return go.transform;
    }

    static Transform FindUnique(Transform[] set,string name) =>
        set.Single(t => t && t.name == name);

    static MeshFilter[] DirectMeshes(Transform role) =>
        role.GetComponentsInChildren<MeshFilter>(true).Where(f=>f.transform.parent==role).ToArray();

    static bool Removable(string role,string leaf) =>
        (role=="Water04_Booth" && leaf.StartsWith("Water04_Booth_",StringComparison.Ordinal)) ||
        leaf.Contains("_Design_Sign",StringComparison.Ordinal) ||
        leaf.Contains("_Design_Label",StringComparison.Ordinal) ||
        ((role=="TestHanger_NearJaw" || role=="TestHanger_FarJaw") &&
            leaf.Contains("_Chassis_shoes_and_guided_jaw",StringComparison.Ordinal));

    static Bounds ActualBounds(MeshFilter filter)
    {
        using var mesh = MeshUtility.AcquireReadOnlyMeshData(filter.sharedMesh);
        var source = mesh[0];
        using var verts = new NativeArray<Vector3>(source.vertexCount, Allocator.Temp);
        source.GetVertices(verts);
        var matrix = filter.transform.localToWorldMatrix;
        var bounds = new Bounds(matrix.MultiplyPoint3x4(verts[0]), Vector3.zero);
        foreach (var v in verts) bounds.Encapsulate(matrix.MultiplyPoint3x4(v));
        return bounds;
    }

    static Vector3 Vector(JToken v) => new Vector3((float)v[0],(float)v[1],(float)v[2]);
}

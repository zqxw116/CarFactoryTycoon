using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Rebinds the existing well, carrier, and trolley visuals without moving their runtime anchors.</summary>
public static class FactoryBlenderCarrierFinishUpdate
{
    const string Machinery = FactoryBlenderSourceMaterials.Source + "/Factory_V46_Source_Machinery.fbx";
    static readonly string[] RoleNames =
    {
        "Return01_Fixed", "Return01_Table", "Receiver03_Fixed", "Receiver03_Table",
        "Return07_Fixed", "Return07_Table", "Dolly_Plate", "Dolly_SquareRaised",
        "Dolly_SquareFlush", "NorthHanger_Bogie", "TestHanger_Travel", "TestHanger_Gantry"
    };

    [MenuItem("Tools/CarFactory/V46 Simulation/Refresh dolly and return-shaft finishes")]
    static void FromMenu() => Debug.Log(Apply());

    public static string Apply()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != FactoryBlenderV46SceneSetup.TargetPath || scene.isDirty ||
            EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            throw new InvalidOperationException("Open the saved Blender-source simulation in Edit Mode.");

        var sourceAsset = AssetDatabase.LoadAssetAtPath<GameObject>(Machinery);
        if (!sourceAsset)
            throw new InvalidOperationException("The authored machinery FBX is missing.");
        var sourceRoles = sourceAsset.GetComponentsInChildren<Transform>(true).ToLookup(t => t.name);
        var factory = scene.GetRootGameObjects().Single(root => root.name == "Blender Factory");
        var sceneRoles = factory.GetComponentsInChildren<Transform>(true).ToLookup(t => t.name);
        var manifest = JObject.Parse(File.ReadAllText(FactoryBlenderSourceMaterials.Source+"/Factory_V46_Source_Layout.json"));
        var machinery = ((JArray)manifest["fbx"]).Single(f=>(string)f["file"]=="Factory_V46_Source_Machinery.fbx")["nodes"];
        var linkage = new[]{"TestHanger_GuideTruck","TestHanger_LiftLink"}.Select(name=>(
            incoming:sourceRoles[name].Single(), installed:sceneRoles[name].SingleOrDefault(),
            pivot:Vector(machinery[name]["pivot_unity_m"]))).ToArray();
        var travel = sceneRoles["TestHanger_Travel"].Single();

        var changed = RoleNames.SelectMany(role =>
        {
            var original = sourceRoles[role].Single();
            var installed = sceneRoles[role].Single();
            var byName = DirectMeshFilters(installed).ToLookup(f => f.name);
            var incoming = DirectMeshFilters(original);
            if (incoming.Length == 0)
                throw new InvalidOperationException("No source mesh for " + role);
            return incoming.Select(filter =>
            {
                if (!filter.sharedMesh)
                    throw new InvalidOperationException("Missing source mesh on " + filter.name);
                var target = byName[filter.name].Single();
                var renderer = target.GetComponent<MeshRenderer>();
                var materials = filter.GetComponent<MeshRenderer>().sharedMaterials;
                if (!renderer || materials.Length != filter.sharedMesh.subMeshCount || materials.Any(mat => !mat))
                    throw new InvalidOperationException("Invalid source material slots on " + filter.name);
                return (target, renderer, mesh: filter.sharedMesh, materials);
            });
        }).ToArray();

        Undo.IncrementCurrentGroup();
        var undo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Refresh Blender carrier and return-shaft finishes");
        try
        {
            foreach (var record in changed)
            {
                Undo.RecordObjects(new Object[] {record.target, record.renderer}, "Apply carrier source visuals");
                record.target.sharedMesh = record.mesh;
                record.renderer.sharedMaterials = record.materials;
            }
            foreach (var piece in linkage)
            {
                var part = piece.installed;
                if (!part)
                {
                    var go = Object.Instantiate(piece.incoming.gameObject,travel,false);
                    go.name = piece.incoming.name;
                    Undo.RegisterCreatedObjectUndo(go,"Install separate rail linkage");
                    part=go.transform;
                }
                else if (part.parent != travel)
                    Undo.SetTransformParent(part,travel,"Attach linkage to inspection trolley");
                Undo.RecordObject(part,"Align rail linkage pivot");
                part.localRotation = Quaternion.identity;
                part.localScale = Vector3.one;
                part.position = piece.pivot;
                var arriving = DirectMeshFilters(piece.incoming).Single();
                var active = DirectMeshFilters(part).Single();
                var render = active.GetComponent<MeshRenderer>();
                Undo.RecordObjects(new Object[]{active,render},"Update rail linkage visual");
                active.sharedMesh = arriving.sharedMesh;
                render.sharedMaterials = arriving.GetComponent<MeshRenderer>().sharedMaterials;
                if (part.name=="TestHanger_LiftLink" && Mathf.Abs(render.bounds.size.y-.66f)>.002f)
                    throw new InvalidOperationException("Incorrect scale on the authored telescoping link.");
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Could not save the Blender-source simulation.");
            Undo.CollapseUndoOperations(undo);
            return $"{changed.Length} meshes refreshed across {RoleNames.Length} installed roles with two separated rail linkage parts";
        }
        catch
        {
            Undo.RevertAllDownToGroup(undo);
            throw;
        }
    }

    static MeshFilter[] DirectMeshFilters(Transform role)
        => role.GetComponentsInChildren<MeshFilter>(true).Where(mesh => mesh.transform.parent == role).ToArray();

    static Vector3 Vector(JToken point) => new Vector3((float)point[0],(float)point[1],(float)point[2]);
}

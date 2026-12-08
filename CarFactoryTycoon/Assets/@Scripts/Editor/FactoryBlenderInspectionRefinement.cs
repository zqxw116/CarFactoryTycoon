using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class FactoryBlenderInspectionRefinement
{
    const string Machinery = FactoryBlenderSourceMaterials.Source + "/Factory_V46_Source_Machinery.fbx";
    const string Environment = FactoryBlenderSourceMaterials.Source + "/Factory_V46_Source_Environment.fbx";
    static readonly string[] Roles =
    {
        "TestHanger_Gantry", "TestHanger_Travel", "TestHanger_GuideTruck", "TestHanger_FarJaw",
        "TestHanger_NearJaw", "TestHanger_LiftLink", "Wheel02_CenterPads", "Wheel02_Fixed", "Return01_Fixed",
        "NorthHanger_Bogie", "NorthHanger_LeftJaw_Closed", "NorthHanger_RightJaw_Closed",
        "NorthHanger_LeftJaw_Open", "NorthHanger_RightJaw_Open", "SourceUpperEquipment", "SourceLighting"
    };

    [MenuItem("Tools/CarFactory/V46 Simulation/Refresh hanger, wheel bench and inspection guards")]
    static void FromMenu() => Debug.Log(Apply());

    public static string Apply()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != FactoryBlenderV46SceneSetup.TargetPath || scene.isDirty ||
            EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            throw new InvalidOperationException("Open the saved Blender-source simulation in Edit Mode.");

        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Machinery);
        var environment = AssetDatabase.LoadAssetAtPath<GameObject>(Environment);
        if (!model || !environment)
            throw new InvalidOperationException("The inspected Machinery and Environment source FBXs are required.");
        var manifest = JObject.Parse(File.ReadAllText(FactoryBlenderSourceMaterials.Source + "/Factory_V46_Source_Layout.json"));
        var guardRows = (JArray)manifest["inspection_guard_instances"];
        var factory = scene.GetRootGameObjects().Single(root => root.name == "Blender Factory").transform;
        var sceneRoles = factory.GetComponentsInChildren<Transform>(true).ToLookup(t => t.name);
        var sourceRoles = model.GetComponentsInChildren<Transform>(true)
            .Concat(environment.GetComponentsInChildren<Transform>(true).Where(t =>
                t.name=="SourceUpperEquipment" || t.name=="SourceLighting"))
            .ToLookup(t => t.name);
        var template = factory.Find("Assembly safety guards/Station 68 safety bar");
        if (!template || template.GetComponentsInChildren<MeshFilter>(true).Length != 1 ||
            template.GetComponentsInChildren<BoxCollider>(true).Length != 1 || guardRows == null || guardRows.Count != 14)
            throw new InvalidOperationException("The shared Station 68 mesh and primitive collider are required.");

        var updates = Roles.Select(name =>
        {
            var installed = sceneRoles[name].Single();
            var before = DirectMeshes(installed);
            var incoming = DirectMeshes(sourceRoles[name].Single());
            if(name=="SourceLighting")
            {
                before=before.Where(t=>t.name=="SourceLighting_Tile033").ToArray();
                incoming=incoming.Where(t=>t.name=="SourceLighting_Tile033").ToArray();
                if(before.Length!=1||incoming.Length!=1)
                    throw new InvalidOperationException("The adjusted north suspension rail tile is missing.");
            }
            var obsolete = before.Where(f => !incoming.Any(src => src.name == f.name)).ToArray();
            foreach (var old in obsolete)
            {
                if ((!IsLegacyGuide(name,old.name) && !(name=="TestHanger_LiftLink" &&
                    old.name.EndsWith("_Telescoping_lift_link",StringComparison.Ordinal))) || old.transform.childCount != 0 ||
                    old.GetComponents<Component>().Any(c => c && c is not Transform && c is not Renderer &&
                        c is not MeshFilter && c is not Collider))
                    throw new InvalidOperationException("Unexpected obsolete visual under " + name + ": " + old.name);
            }
            var revised = incoming.Select(src =>
            {
                var target = before.SingleOrDefault(f => f.name == src.name);
                if (!target && !IsSlidePart(name,src.name))
                    throw new InvalidOperationException("Unexpected new inspection visual: " + src.name);
                var mats = src.GetComponent<MeshRenderer>().sharedMaterials;
                if (target && !target.GetComponent<MeshRenderer>() || !src.sharedMesh ||
                    mats.Length != src.sharedMesh.subMeshCount || mats.Any(m => !m))
                    throw new InvalidOperationException("Invalid inspection materials on " + src.name);
                return (target,src,mats);
            }).ToArray();
            return (installed,obsolete,revised);
        }).ToArray();

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Refresh v46 inspection mechanisms and guards");
        try
        {
            foreach (var (installed,obsolete,revised) in updates)
            {
                foreach (var old in obsolete)
                    Undo.DestroyObjectImmediate(old.gameObject);
                foreach (var (target,src,mats) in revised)
                {
                    var bound=target;
                    if(!bound)
                    {
                        var node=new GameObject(src.name,typeof(MeshFilter),typeof(MeshRenderer));
                        Undo.RegisterCreatedObjectUndo(node,"Install hanger slide hardware");
                        node.transform.SetParent(installed,false);
                        node.transform.localPosition=src.transform.localPosition;
                        node.transform.localRotation=src.transform.localRotation;
                        node.transform.localScale=src.transform.localScale;
                        bound=node.GetComponent<MeshFilter>();
                    }
                    var renderer=bound.GetComponent<MeshRenderer>();
                    Undo.RecordObjects(new Object[] {bound, renderer}, "Rebind inspection visual");
                    bound.sharedMesh = src.sharedMesh;
                    renderer.sharedMaterials = mats;
                }
            }
            var production=scene.GetRootGameObjects().Select(r=>r.GetComponent<FactoryV46Production>()).Single(p=>p);
            FactoryV46BlenderMotionSetup.BindSharedHangerJaws(production);
            var root = factory.Find("Inspection safety bars");
            if (!root)
            {
                var parent = new GameObject("Inspection safety bars");
                Undo.RegisterCreatedObjectUndo(parent,"Group inspection guards");
                root = parent.transform;
                root.SetParent(factory,false);
            }
            foreach (var row in guardRows)
            {
                string name = (string)row["name"];
                var bar = root.Find(name);
                if (!bar)
                {
                    var instance = Object.Instantiate(template.gameObject,root,false);
                    instance.name = name;
                    Undo.RegisterCreatedObjectUndo(instance,"Reuse Station 68 guard");
                    bar=instance.transform;
                }
                Undo.RecordObject(bar,"Align inspection safety bar");
                var position = row["unity_position"];
                bar.SetPositionAndRotation(new Vector3((float)position[0],(float)position[1],(float)position[2]),Quaternion.identity);
            }
            var prototype=template.GetComponentInChildren<MeshFilter>(true).sharedMesh;
            var meshFilters=root.GetComponentsInChildren<MeshFilter>(true);
            var colliders=root.GetComponentsInChildren<BoxCollider>(true);
            if (meshFilters.Length!=guardRows.Count || meshFilters.Any(x=>x.sharedMesh!=prototype) ||
                colliders.Length!=guardRows.Count || colliders.Any(x=>!x.enabled || x.isTrigger))
                throw new InvalidOperationException("Unexpected inspection guard renderer or contact shape.");

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Couldn't save the revised Blender simulation.");
            Undo.CollapseUndoOperations(group);
            return $"Bound {updates.Sum(u=>u.revised.Length)} existing meshes, removed {updates.Sum(u=>u.obsolete.Length)} old guides, reused {guardRows.Count} shared guard instances";
        }
        catch
        {
            Undo.RevertAllDownToGroup(group);
            throw;
        }
    }

    static MeshFilter[] DirectMeshes(Transform owner)
        => owner.GetComponentsInChildren<MeshFilter>(true).Where(f=>f.transform.parent==owner).ToArray();

    static bool IsSlidePart(string role,string name)
        => role=="TestHanger_LiftLink" && name.StartsWith("TestHanger_LiftLink_Test_lift_",StringComparison.Ordinal) ||
           role=="NorthHanger_Bogie" && (name.StartsWith("NorthHanger_Bogie_North_lift_",StringComparison.Ordinal) ||
               name=="NorthHanger_Bogie_North_slide_guides");

    static bool IsLegacyGuide(string role,string name)
        => (role=="Wheel02_Fixed" && (name.Contains("_DriveGuard_Post") || name.Contains("_DriveGuard_Rail"))) ||
           (role=="Return01_Fixed" && (name.Contains("Compact_discharge_side_guard") || name.Contains("Return01_near_outboard_gua")));
}

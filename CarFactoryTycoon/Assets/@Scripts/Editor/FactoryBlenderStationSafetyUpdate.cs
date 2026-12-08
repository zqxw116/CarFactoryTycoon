using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class FactoryBlenderStationSafetyUpdate
{
    const string ScenePath = "Assets/Car_Factory/DemoScene/Factory_Simulation_Blender_V46.unity";
    const string Folder = "Assets/@Resource/Models/Factory/Factory_V46_BlenderSource";
    const string RootName = "Assembly safety guards";
    static readonly string[] Markers = {"Origin","MetricX","MetricY","MetricZ"};

    [MenuItem("Tools/CarFactory/V46 Simulation/Refresh shared station safety guards")]
    static void RefreshFromMenu() => Debug.Log(Apply());

    public static string Apply()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Open the saved Blender-source simulation in Edit Mode.");
        var manifest = JObject.Parse(File.ReadAllText(Folder + "/Factory_V46_Source_Layout.json"));
        var entries = (JArray)manifest["station_guard_instances"];
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/" + (string)manifest["station_guard_asset"]["file"]);
        if (!asset || entries == null || entries.Count == 0)
            throw new InvalidOperationException("Shared station guard source is missing.");
        var all = asset.GetComponentsInChildren<Transform>(true);
        var sourceFrame = Basis(Markers.Select(n=>all.Single(t=>t.name==n).position).ToArray());
        var worldFrame = Basis(new [] {Vector3.zero,Vector3.right,Vector3.forward,Vector3.up});
        var source = asset.GetComponentsInChildren<MeshFilter>(true).Single();
        var sourceRenderer = source.GetComponent<MeshRenderer>();
        var relative = worldFrame * sourceFrame.inverse * source.transform.localToWorldMatrix;
        if (!sourceRenderer || !source.sharedMesh || sourceRenderer.sharedMaterials.Length != 1)
            throw new InvalidOperationException("The guard should use one authored mesh and one material.");
        var factory = scene.GetRootGameObjects().Single(o=>o.name=="Blender Factory").transform;
        Undo.IncrementCurrentGroup();
        int undo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Publish shared station guards");
        try
        {
            var root = factory.Find(RootName);
            if (!root) root = Add(RootName,factory);
            foreach (var entry in entries)
            {
                string label = $"Station {(int)entry["station"]:00} safety bar";
                var guard = root.Find(label);
                if (!guard) guard = Add(label,root);
                var tangent = Vector(entry["unity_tangent"]);
                var front = Vector3.Cross(tangent,Vector3.up);
                Undo.RecordObject(guard,"Set station guard contact alignment");
                guard.SetPositionAndRotation(Vector(entry["unity_position"]),Quaternion.LookRotation(front,Vector3.up));
                var visual = guard.Find("Source mesh");
                if (!visual) visual = Add("Source mesh",guard);
                var filter = visual.GetComponent<MeshFilter>();
                if (!filter) filter = Undo.AddComponent<MeshFilter>(visual.gameObject);
                var renderer = visual.GetComponent<MeshRenderer>();
                if (!renderer) renderer = Undo.AddComponent<MeshRenderer>(visual.gameObject);
                var contact = guard.GetComponent<BoxCollider>();
                if (!contact) contact = Undo.AddComponent<BoxCollider>(guard.gameObject);
                Undo.RecordObjects(new Object[] {visual,filter,renderer,contact},"Bind one guard mesh and contact proxy");
                visual.localPosition = relative.GetColumn(3);
                visual.localRotation = Quaternion.LookRotation(relative.GetColumn(2),relative.GetColumn(1));
                visual.localScale = new Vector3(relative.GetColumn(0).magnitude,relative.GetColumn(1).magnitude,relative.GetColumn(2).magnitude);
                filter.sharedMesh = source.sharedMesh;
                renderer.sharedMaterials = sourceRenderer.sharedMaterials;
                contact.center = new Vector3(0f,.372f,0f);
                contact.size = new Vector3(1.18f,.744f,.12f);
                if (renderer.bounds.size.y < .70f || renderer.bounds.size.y > .81f ||
                    Mathf.Abs(renderer.bounds.min.y - guard.position.y) > .012f)
                    throw new InvalidOperationException("Incorrect source units at " + label);
            }
            if (root.childCount != entries.Count || root.GetComponentsInChildren<MeshFilter>().Any(f=>f.sharedMesh!=source.sharedMesh))
                throw new InvalidOperationException("Unexpected existing station guard instance or duplicate mesh.");
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Could not save the simulation guards.");
            Undo.CollapseUndoOperations(undo);
            return $"{entries.Count} station guards · one shared mesh and material · {entries.Count} primitive colliders";
        }
        catch
        {
            Undo.RevertAllDownToGroup(undo);
            throw;
        }
    }

    static Matrix4x4 Basis(Vector3[] points)
    {
        var result = Matrix4x4.identity;
        for(int axis=0;axis<3;axis++)result.SetColumn(axis,points[axis+1]-points[0]);
        result.SetColumn(3,points[0]);
        result.m33 = 1f;
        return result;
    }

    static Transform Add(string name,Transform parent)
    {
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go,"Add shared station safety guard");
        go.transform.SetParent(parent,false);
        return go.transform;
    }

    static Vector3 Vector(JToken value) => new Vector3((float)value[0],(float)value[1],(float)value[2]);
}

using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class FactoryReturn07Setup
{
    const string Model = "Assets/@Resource/Models/Factory/Factory_V46_Simulation/Return07/Return07_SlidingShutter.fbx";
    const string Textures = "Assets/@Resource/Textures/Factory_V46_Simulation/Return07/Return07_Slats_";
    const string Materials = "Assets/@Resource/Materials/Factory_V46_Simulation/Return07";
    const string ApplyCommand = "Tools/CarFactory/V46 Simulation/Apply Return07 Shutter";
    const float Pitch = .108f, TileLength = 1.80f;

    [MenuItem(ApplyCommand,true)]
    static bool Available() => !EditorApplication.isPlayingOrWillChangePlaymode &&
        SceneManager.GetActiveScene().name == "Factory_Simulation_V46";

    [MenuItem(ApplyCommand)]
    static void ApplyFromMenu() => Debug.Log(Apply());

    static Texture2D Texture(string suffix, TextureImporterType type, bool srgb)
    {
        string path = Textures + suffix + ".png";
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (!importer) throw new InvalidOperationException(path + " is missing.");
        if (importer.textureType != type || importer.sRGBTexture != srgb ||
            importer.textureCompression != TextureImporterCompression.CompressedHQ || importer.anisoLevel != 8 ||
            importer.wrapMode != TextureWrapMode.Repeat)
        {
            importer.textureType = type;
            importer.sRGBTexture = srgb;
            importer.alphaIsTransparency = false;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.anisoLevel = 8;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material GetMaterial(string name)
    {
        string path = Materials + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat) return mat;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) throw new InvalidOperationException("URP Lit is missing.");
        mat = new Material(shader);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    static Material Rim(string name, Color color, float metal, float smooth)
    {
        var mat = GetMaterial(name);
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Metallic", metal);
        mat.SetFloat("_Smoothness", smooth);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssetIfDirty(mat);
        return mat;
    }

    static Mesh AssetMesh(string name)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
        if (!model) throw new InvalidOperationException("Return07 authored FBX missing.");
        return model.GetComponentsInChildren<MeshFilter>(true).Single(f => f.name == name).sharedMesh;
    }

    static void VerifyAxes(Mesh mesh, float x, float y, float z)
    {
        if (Vector3.Distance(mesh.bounds.size, new Vector3(x,y,z)) > .018f || mesh.bounds.center.sqrMagnitude > .0001f)
            throw new InvalidOperationException($"{mesh.name}: expected meter units with Y up and centroid pivot. Imported {mesh.bounds}");
    }

    static T Add<T>(GameObject target) where T : Component =>
        target.TryGetComponent<T>(out var existing) ? existing : Undo.AddComponent<T>(target);

    static void Guide(Transform parent, string name, Mesh mesh, Material material, Vector3 p, Quaternion heading)
    {
        var child = parent.Find(name);
        if (!child)
        {
            var go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "Install Return07 cassette");
            child = go.transform;
            child.SetParent(parent, false);
        }
        Undo.RecordObject(child, "Fit Return07 cassette");
        child.SetPositionAndRotation(p, heading);
        child.localScale = Vector3.one;
        var scale = child.lossyScale;
        child.localScale = new Vector3(1f/scale.x, 1f/scale.y, 1f/scale.z);
        var f = Add<MeshFilter>(child.gameObject);
        var r = Add<MeshRenderer>(child.gameObject);
        Undo.RecordObjects(new UnityEngine.Object[] { f, r }, "Set Return07 guide geometry");
        f.sharedMesh = mesh;
        r.sharedMaterial = material;
    }

    static void BindCurtain(SerializedProperty property, Transform root, Vector3 inward,
        Mesh mesh, Material surface, Mesh cap, Material capMaterial, Mesh guide, Material guideMaterial,
        float width, string side)
    {
        var old = root.GetComponentsInChildren<MeshRenderer>(true).Single(r => r.name.EndsWith(side + "_flush_shutter", StringComparison.Ordinal));
        float top = old.bounds.max.y;
        var facing = Quaternion.LookRotation(inward, Vector3.up);
        var edge = root.position;
        edge.y = top;
        var closed = edge + inward * (width * .5f) - Vector3.up * mesh.bounds.extents.y;
        var originalFilter = old.GetComponent<MeshFilter>();
        if (!originalFilter) throw new InvalidOperationException(side + " leaf missing its MeshFilter.");
        Undo.RecordObjects(new UnityEngine.Object[] { old.transform, old, originalFilter }, "Fit Return07 slatted curtain");
        old.transform.SetPositionAndRotation(closed, facing);
        var localScale = old.transform.localScale;
        var worldScale = old.transform.lossyScale;
        old.transform.localScale = new Vector3(localScale.x / worldScale.x,
            localScale.y / worldScale.y, localScale.z / worldScale.z * width / mesh.bounds.size.z);
        originalFilter.sharedMesh = mesh;
        old.sharedMaterials = new[] { surface };
        old.enabled = true;
        if (old.TryGetComponent<MeshCollider>(out var hinged)) Undo.DestroyObjectImmediate(hinged);
        var collider = Add<BoxCollider>(old.gameObject);
        Undo.RecordObject(collider, "Fit Return07 moving floor collision");
        // A 1 mm overlap at the meeting edges keeps the floor query continuous.
        collider.center = mesh.bounds.center + Vector3.forward * .0005f;
        collider.size = mesh.bounds.size + Vector3.forward * .001f;
        collider.enabled = true;

        property.FindPropertyRelative("mesh").objectReferenceValue = old;
        property.FindPropertyRelative("contact").objectReferenceValue = collider;
        property.FindPropertyRelative("closedPosition").vector3Value = old.transform.localPosition;
        property.FindPropertyRelative("closedScale").vector3Value = old.transform.localScale;
        property.FindPropertyRelative("slideToGuide").vector3Value = root.InverseTransformVector(-inward * (width * .5f));
        Guide(root, "Return07 " + side + " cassette cap", cap, capMaterial,
            edge - inward * (cap.bounds.extents.z) + Vector3.up * .001f, facing);
        Guide(root, "Return07 " + side + " guide lip", guide, guideMaterial,
            edge - inward * (guide.bounds.extents.z) + Vector3.up * .003f, facing);
    }

    public static string Apply()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.name != "Factory_Simulation_V46")
            throw new InvalidOperationException("The saved dedicated v46 simulation must be the active Edit Mode scene.");
        var production = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<FactoryV46Production>(true)).Single();
        var near = production.dischargeCover;
        var far = production.dischargeFarCover;
        Vector3 span = Vector3.ProjectOnPlane(far.position - near.position, Vector3.up);
        float width = span.magnitude * .5f;
        if (Mathf.Abs(width - 1.272f) > .01f)
            throw new InvalidOperationException("The Return07 aperture no longer matches the shutter asset.");

        var leafMesh = AssetMesh("Return07_SlattedLeaf");
        var capMesh = AssetMesh("Return07_CassetteCap");
        var guideMesh = AssetMesh("Return07_CassetteGuide");
        VerifyAxes(leafMesh, 4.922f, .032f, 1.272f);
        VerifyAxes(capMesh, 4.946f, .014f, .115f);
        VerifyAxes(guideMesh, 4.936f, .010f, .019f);
        var leaf = GetMaterial("Return07 Slatted Zinc");
        leaf.SetColor("_BaseColor", Color.white);
        leaf.SetTexture("_BaseMap", Texture("BaseColor", TextureImporterType.Default, true));
        leaf.SetTextureScale("_BaseMap", new Vector2(leafMesh.bounds.size.x / TileLength, width / Pitch));
        leaf.SetTexture("_BumpMap", Texture("Normal", TextureImporterType.NormalMap, false));
        leaf.SetTexture("_MetallicGlossMap", Texture("MetallicSmoothness", TextureImporterType.Default, false));
        leaf.SetFloat("_BumpScale", 1.2f);
        leaf.SetFloat("_Smoothness", 1f);
        leaf.SetFloat("_Metallic", 1f);
        leaf.SetFloat("_SmoothnessTextureChannel", 0f);
        leaf.EnableKeyword("_NORMALMAP");
        leaf.EnableKeyword("_METALLICSPECGLOSSMAP");
        EditorUtility.SetDirty(leaf);
        AssetDatabase.SaveAssetIfDirty(leaf);
        var cap = Rim("Return07 Cassette Cap", new Color(.32f,.35f,.39f), .73f, .62f);
        var guide = Rim("Return07 Guide Lip", new Color(.13f,.15f,.18f), .46f, .41f);

        int transaction = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Fit Return07 lateral shutters");
        var shutter = Add<FactoryReturn07Shutter>(production.gameObject);
        var data = new SerializedObject(shutter);
        data.FindProperty("lengthRepeats").floatValue = leafMesh.bounds.size.x / TileLength;
        data.FindProperty("slatRepeats").floatValue = width / Pitch;
        BindCurtain(data.FindProperty("near"), near, span.normalized, leafMesh, leaf, capMesh, cap, guideMesh, guide, width, "Near");
        BindCurtain(data.FindProperty("far"), far, -span.normalized, leafMesh, leaf, capMesh, cap, guideMesh, guide, width, "Far");
        var table = production.dischargeTable;
        var tableField = data.FindProperty("table");
        var loadedField = data.FindProperty("loadedTableLocal");
        var loaded = tableField.objectReferenceValue == table ? loadedField.vector3Value : table.localPosition;
        var liftParent = table.parent;
        var loadedWorld = liftParent.TransformPoint(loaded);
        float loadedTop = table.GetComponentsInChildren<MeshRenderer>().Max(r => r.bounds.max.y)
            + loadedWorld.y - table.position.y;
        float floor = near.GetComponentsInChildren<BoxCollider>().Single().bounds.max.y;
        float retract = Mathf.Max(0f, loadedTop - (floor - leafMesh.bounds.size.y - .012f));
        var parked = liftParent.InverseTransformPoint(loadedWorld - Vector3.up * retract);
        tableField.objectReferenceValue = table;
        loadedField.vector3Value = loaded;
        data.FindProperty("parkedTableLocal").vector3Value = parked;
        Undo.RecordObject(table, "Park the unloaded Return07 table under the shutter");
        table.localPosition = parked;
        data.ApplyModifiedProperties();
        var owner = new SerializedObject(production);
        owner.FindProperty("return07Shutter").objectReferenceValue = shutter;
        owner.ApplyModifiedProperties();
        Undo.CollapseUndoOperations(transaction);
        return $"Return07 applied. Two shutter leaves {leafMesh.bounds.size}, panel travel {width:F3}m and table park offset {retract:F3}m.";
    }
}

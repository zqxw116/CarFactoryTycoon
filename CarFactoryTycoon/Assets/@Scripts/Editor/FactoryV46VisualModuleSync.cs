#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FactoryV46VisualModuleSync
{
    const string ScenePath = "Assets/Car_Factory/DemoScene/Factory_Simulation_V46.unity";
    const string PackageRoot = "Assets/@Resource/Models/Factory/Factory_V46_Simulation/BlenderModules/";
    const string Published = "Assets/@Resource/Models/Factory/Factory_V46_Art/Factory_V46_LiftsAndDolly.fbx";
    const string CoverId = "factory.v46.return01.opaque-cover";
    const string CoverNode = "Return01_Fixed_001_01_Opaque_cover_behind_powered_roller_pick";
    const string CoverObject = "01 Opaque cover behind powered roller pickup";
    const string CoverSceneId = "GlobalObjectId_V1-2-0fcfe63dc4d9af94081a6606b1645709-722604893082857200-0";
    const string PublishedFingerprint = "4c6dc86c818fd32c5d5f5e99fad4cda1d66cc55fc275b4875b8184309bc8efb3";

#pragma warning disable CS0649 // Fields are populated by JsonUtility.
    [Serializable]
    sealed class Package
    {
        public int schema, frame, triangles;
        public string moduleId, revision, sourceScene, sourceObject, node, fbxFile, fbxSha256, fingerprint;
        public string[] materialSlots;
        public float[] sourceMatrix;
        public bool verificationProbe;
    }
#pragma warning restore CS0649

    [MenuItem("Car Factory/Simulation/Preview selected Blender visual module")]
    static void PreviewSelection() => ShowSelection(false);

    [MenuItem("Car Factory/Simulation/Apply selected Blender visual module")]
    static void ApplySelection() => ShowSelection(true);

    static void ShowSelection(bool apply)
    {
        try
        {
            var manifest = Selection.activeObject as TextAsset;
            if (!manifest) throw new InvalidOperationException("Select the exported JSON manifest in the Project window.");
            var review = UpdateModule(manifest, false);
            if (apply && review.StartsWith("Ready", StringComparison.Ordinal) &&
                EditorUtility.DisplayDialog("Update v46 visual module", review + "\n\nSwitch the mesh reference in the current scene?", "Apply mesh", "Back"))
                review = UpdateModule(manifest, true);
            Debug.Log(review);
        }
        catch (Exception error)
        {
            EditorUtility.DisplayDialog("Cannot update the v46 module", error.Message, "Close");
        }
    }

    internal static string UpdateModule(TextAsset manifest, bool apply, bool allowVerificationProbe = false)
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath || PrefabStageUtility.GetCurrentPrefabStage() != null)
            throw new InvalidOperationException("Open the dedicated v46 simulation scene in Edit Mode.");

        var manifestPath = AssetDatabase.GetAssetPath(manifest);
        if (!manifestPath.StartsWith(PackageRoot, StringComparison.Ordinal) || !manifestPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Keep the exported manifest and FBX together in the simulation BlenderModules folder.");

        var package = JsonUtility.FromJson<Package>(manifest.text);
        ValidatePackage(package, manifestPath, allowVerificationProbe);
        var folder = Path.GetDirectoryName(manifestPath).Replace('\\', '/');
        var fbxPath = folder + "/" + package.fbxFile;
        using (var data = File.OpenRead(fbxPath))
        using (var sha = SHA256.Create())
        {
            var hash = BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "");
            if (!string.Equals(hash, package.fbxSha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The FBX bytes do not match the selected export manifest.");
        }

        if (!GlobalObjectId.TryParse(CoverSceneId, out var id) ||
            !(GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id) is GameObject target) || target.scene != scene)
            throw new InvalidOperationException("The registered simulation fixture could not be located by its stable scene ID.");
        var binding = target.GetComponent<MeshFilter>();
        var renderer = target.GetComponent<MeshRenderer>();
        if (!binding || !renderer || !binding.sharedMesh || target.GetComponentsInChildren<Collider>(true).Length != 0)
            throw new InvalidOperationException("The registered piece must remain a visual-only fixture.");
        if (scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MeshCollider>(true))
            .Any(collider => collider.sharedMesh == binding.sharedMesh))
            throw new InvalidOperationException("This mesh now serves a scene collider and requires a coordinated physics update.");

        var published = FindModelMesh(Published);
        var donor = FindModelMesh(fbxPath);
        ValidateGeometry(package, published, donor, renderer.sharedMaterials.Length);
        var currentPath = AssetDatabase.GetAssetPath(binding.sharedMesh);
        var installed = currentPath == Published && binding.sharedMesh == published.sharedMesh;
        if (!installed && (!currentPath.StartsWith(PackageRoot, StringComparison.Ordinal) || binding.sharedMesh.name != donor.sharedMesh.name))
            throw new InvalidOperationException("The fixture has a manually assigned mesh. Its override was preserved.");

        var fingerprint = installed ? PublishedFingerprint : ReadInstalledFingerprint(currentPath);
        if (binding.sharedMesh == donor.sharedMesh || fingerprint == package.fingerprint)
            return $"Unchanged {CoverId} ({package.revision}).";

        var summary = $"{CoverId} / {package.revision}\n{Triangles(binding.sharedMesh)} → {package.triangles} triangles; existing transform, materials and references stay in place.";
        if (!apply) return "Ready to update " + summary;
        Undo.RecordObject(binding, "Update the v46 Return01 cover mesh");
        binding.sharedMesh = donor.sharedMesh;
        PrefabUtility.RecordPrefabInstancePropertyModifications(binding);
        EditorUtility.SetDirty(binding);
        EditorSceneManager.MarkSceneDirty(scene);
        return "Updated " + summary;
    }

    static void ValidatePackage(Package package, string manifestPath, bool allowProbe)
    {
        if (package == null || package.schema != 1 || package.moduleId != CoverId || package.node != CoverNode ||
            package.sourceObject != CoverObject || package.sourceScene != "Factory Warehouse v29" || package.frame != 1)
            throw new InvalidOperationException("The manifest does not identify a registered v46 module.");
        if (package.verificationProbe && !allowProbe)
            throw new InvalidOperationException("Temporary verification data cannot be applied through the production menu.");
        if (!Regex.IsMatch(package.revision ?? "", @"^[a-zA-Z0-9][a-zA-Z0-9._-]{0,51}$") ||
            package.fbxFile != $"Return01_OpaqueCover_{package.revision}.fbx" ||
            Path.GetFileNameWithoutExtension(manifestPath) != Path.GetFileNameWithoutExtension(package.fbxFile) ||
            !Regex.IsMatch(package.fingerprint ?? "", "^[0-9a-f]{64}$") ||
            !Regex.IsMatch(package.fbxSha256 ?? "", "^[0-9a-f]{64}$"))
            throw new InvalidOperationException("The manifest file, revision, or hash is invalid.");
        var pivot = new[] { 1f, 0f, 0f, 13.4699993f, 0f, 1f, 0f, 9f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 1f };
        if (package.sourceMatrix == null || package.sourceMatrix.Length != 16 ||
            package.sourceMatrix.Where((value, index) => float.IsNaN(value) || Mathf.Abs(value - pivot[index]) > .0001f).Any())
            throw new InvalidOperationException("The Blender object pivot or scale changed; plan a separate layout update.");
    }

    static MeshFilter FindModelMesh(string path)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!model) throw new InvalidOperationException("Unity could not import the FBX at " + path);
        return model.GetComponentsInChildren<MeshFilter>(true).Single(node => node.name == CoverNode && node.sharedMesh);
    }

    static void ValidateGeometry(Package package, MeshFilter original, MeshFilter replacement, int materialCount)
    {
        var source = original.sharedMesh;
        var donor = replacement.sharedMesh;
        if (package.triangles != Triangles(donor) || source.subMeshCount != donor.subMeshCount || donor.subMeshCount != materialCount ||
            Vector3.Distance(original.transform.lossyScale, replacement.transform.lossyScale) > .002f ||
            Vector3.Distance(original.transform.position, replacement.transform.position) > .002f ||
            Quaternion.Angle(original.transform.rotation, replacement.transform.rotation) > .08f)
            throw new InvalidOperationException("Unity import units, axes, or mesh/material slots differ from the registered module.");
        var assigned = replacement.GetComponent<MeshRenderer>().sharedMaterials.Select(material => Key(material.name));
        if (package.materialSlots == null || !assigned.SequenceEqual(package.materialSlots.Select(Key)))
            throw new InvalidOperationException("FBX material slot names or order changed; adjust materials explicitly.");
        var before = source.bounds;
        var after = donor.bounds;
        if (Vector3.Distance(before.center, after.center) > .008f || Vector3.Distance(before.extents, after.extents) > .008f)
            throw new InvalidOperationException("The geometry exceeds this fixture’s static visual envelope. Inspect the shaft before updating.");
    }

    static string ReadInstalledFingerprint(string fbxPath)
    {
        var previous = AssetDatabase.LoadAssetAtPath<TextAsset>(Path.ChangeExtension(fbxPath, "json"));
        if (!previous) throw new InvalidOperationException("The installed mesh has no recognized package manifest. Its override was preserved.");
        var info = JsonUtility.FromJson<Package>(previous.text);
        if (info == null || info.moduleId != CoverId || info.fbxFile != Path.GetFileName(fbxPath))
            throw new InvalidOperationException("The installed package identity does not match this module.");
        return info.fingerprint;
    }

    static string Key(string name) => Regex.Replace(name, "[^a-zA-Z0-9]", "").ToLowerInvariant();

    static long Triangles(Mesh mesh) => Enumerable.Range(0, mesh.subMeshCount).Sum(slot => (long)mesh.GetIndexCount(slot) / 3);
}
#endif

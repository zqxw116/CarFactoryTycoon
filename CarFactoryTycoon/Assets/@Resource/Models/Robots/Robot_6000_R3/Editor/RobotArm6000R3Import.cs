using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

internal static class RobotArm6000R3Import
{
    private const string FbxFile = "RobotArm_6000_R3_B.fbx";
    private const string Menu = "Tools/Car Factory/Prepare selected RobotArm R3 FBX";

    [Serializable]
    private class Manifest { public Entry[] materials; }

    [Serializable]
    private class Entry
    {
        public string id;
        public string baseMap;
        public string metallicSmoothnessMap;
        public string normalMap;
        public float[] baseColorFactor;
        public float metallic;
        public float smoothness;
    }

    [MenuItem(Menu, true)]
    private static bool CanPrepare()
    {
        return Path.GetFileName(AssetDatabase.GetAssetPath(Selection.activeObject)) == FbxFile;
    }

    [MenuItem(Menu)]
    private static void Prepare()
    {
        string fbx = AssetDatabase.GetAssetPath(Selection.activeObject);
        string directory = Path.GetDirectoryName(fbx).Replace(Path.DirectorySeparatorChar, '/');
        var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(directory + "/materials.json"));
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader || manifest?.materials == null)
            throw new InvalidOperationException("The robot package requires its materials.json and URP/Lit.");

        string materialDirectory = directory + "/Materials";
        if (!AssetDatabase.IsValidFolder(materialDirectory))
            AssetDatabase.CreateFolder(directory, "Materials");

        var remap = new Dictionary<string, Material>();
        foreach (Entry entry in manifest.materials)
        {
            Color color = new Color(entry.baseColorFactor[0], entry.baseColorFactor[1],
                entry.baseColorFactor[2], entry.baseColorFactor[3]);
            var albedo = ImportTexture(directory, entry.baseMap, false, true);
            var metallicSmoothness = ImportTexture(directory, entry.metallicSmoothnessMap, false, false);
            var normal = ImportTexture(directory, entry.normalMap, true, false);
            string materialPath = materialDirectory + "/" + entry.id + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!material)
            {
                material = new Material(shader) { name = entry.id };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.shader = shader;
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", entry.metallic);
            material.SetFloat("_Smoothness", entry.smoothness);
            material.SetFloat("_SmoothnessTextureChannel", 0f);
            material.SetFloat("_BumpScale", 1f);
            material.SetTexture("_BaseMap", albedo);
            material.SetTexture("_MetallicGlossMap", metallicSmoothness);
            material.SetTexture("_BumpMap", normal);
            Keyword(material, "_METALLICSPECGLOSSMAP", metallicSmoothness);
            Keyword(material, "_NORMALMAP", normal);
            material.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            EditorUtility.SetDirty(material);
            remap.Add(entry.id, material);
        }
        AssetDatabase.SaveAssets();

        var importer = AssetImporter.GetAtPath(fbx) as ModelImporter;
        if (!importer) throw new InvalidOperationException("Select the R3 FBX in the Project window.");
        importer.globalScale = 1f;
        importer.useFileScale = true;
        importer.preserveHierarchy = true;
        importer.importAnimation = false;
        importer.importNormals = ModelImporterNormals.Import;
        importer.importTangents = ModelImporterTangents.Import;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
        foreach (var pair in remap)
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), pair.Key), pair.Value);
        importer.SaveAndReimport();

        var root = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        if (!root) throw new InvalidOperationException("The robot FBX did not import.");
        var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
        int mapped = 0;
        int total = 0;
        foreach (var renderer in renderers)
        foreach (var material in renderer.sharedMaterials)
        {
            total++;
            if (material && remap.TryGetValue(material.name, out var mappedMaterial) && mappedMaterial == material)
                mapped++;
        }
        if (renderers.Length != 11 || mapped != total)
            throw new InvalidOperationException("Robot R3 import check found " + renderers.Length
                + " meshes and " + mapped + "/" + total + " mapped slots. Inspect the imported asset.");
        Debug.Log("Robot R3 staged, 11 mesh renderers and " + mapped + " mapped slots. " + fbx, root);
    }

    private static Texture2D ImportTexture(string directory, string file, bool normal, bool srgb)
    {
        if (string.IsNullOrEmpty(file)) return null;
        string path = directory + "/" + file;
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (!importer) throw new FileNotFoundException("Robot texture is missing", path);
        importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        importer.sRGBTexture = srgb;
        importer.alphaSource = normal || srgb ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
        importer.alphaIsTransparency = false;
        importer.convertToNormalmap = false;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.maxTextureSize = 2048;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.mipmapEnabled = true;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static void Keyword(Material material, string keyword, bool value)
    {
        if (value) material.EnableKeyword(keyword);
        else material.DisableKeyword(keyword);
    }
}


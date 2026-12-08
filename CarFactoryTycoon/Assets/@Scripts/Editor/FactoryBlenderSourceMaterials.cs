using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

internal static class FactoryBlenderSourceMaterials
{
    public const string Source = "Assets/@Resource/Models/Factory/Factory_V46_BlenderSource";
    const string Manifest = "/Factory_V46_Source_Materials.json";

    [MenuItem("Tools/CarFactory/V46 Simulation/Refresh Blender-source materials")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Import source materials in Edit Mode.");

        var definitions = (JArray)JObject.Parse(File.ReadAllText(Source + Manifest))["materials"];
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) throw new InvalidOperationException("URP Lit is required by the factory source artwork.");
        if (!AssetDatabase.IsValidFolder(Source + "/Materials"))
            AssetDatabase.CreateFolder(Source, "Materials");

        var materials = definitions.ToDictionary(item => (string)item["id"],
            item => PrepareMaterial(item, shader), StringComparer.Ordinal);
        foreach (var file in Directory.GetFiles(Source, "Factory_V46_Source_*.fbx").OrderBy(path => path))
        {
            string path = file.Replace('\\', '/');
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            bool changed = importer.importAnimation || importer.addCollider || !importer.preserveHierarchy;
            importer.importAnimation = false;
            importer.addCollider = false;
            importer.preserveHierarchy = true;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var current = importer.GetExternalObjectMap();
            var usedKeys = model.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials)
                .Where(mat => mat && materials.ContainsKey(mat.name)).Select(mat => mat.name).Distinct();
            foreach (string key in usedKeys)
            {
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), key);
                if (current.TryGetValue(id, out var bound) && bound == materials[key]) continue;
                importer.AddRemap(id, materials[key]);
                changed = true;
            }
            if (changed) importer.SaveAndReimport();
        }
        AssetDatabase.SaveAssets();
    }

    static Material PrepareMaterial(JToken definition, Shader shader)
    {
        string key = (string)definition["id"];
        string path = Source + "/Materials/" + key + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(shader) { name = key, enableInstancing = true };
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        var color = ColorValue(definition["baseColor"]).gamma;
        float transmission = Float(definition, "transmission");
        color.a = Float(definition, "alpha") * (1f - transmission * .72f);
        bool clip = !string.IsNullOrWhiteSpace((string)definition["alphaMap"]);
        bool blend = color.a < .98f && !clip;
        string colorPath = (string)definition["colorMap"];
        string alphaPath = (string)definition["alphaMap"];
        var albedo = Texture(clip && !string.IsNullOrEmpty(alphaPath) && string.IsNullOrEmpty(colorPath) ? alphaPath : colorPath, false);
        if (albedo)
        {
            color.r = color.g = color.b = 1f;
            material.SetTexture("_BaseMap", albedo);
        }
        var repeat = definition["uvRepeat"] as JArray;
        if (repeat != null && repeat.Count == 2)
            material.SetTextureScale("_BaseMap", new Vector2((float)repeat[0],(float)repeat[1]));
        var normal = Texture((string)definition["normalMap"], true);
        material.SetTexture("_BumpMap", normal);
        material.SetFloat("_BumpScale", Float(definition, "normalScale"));
        Keyword(material, "_NORMALMAP", normal);
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", Float(definition, "metallic"));
        var surface = Texture((string)definition["unitySurfaceMap"], false, false);
        material.SetTexture("_MetallicGlossMap", surface);
        material.SetFloat("_Smoothness", surface ? 1f : Float(definition, "smoothness"));
        Keyword(material, "_METALLICSPECGLOSSMAP", surface);
        material.SetFloat("_SmoothnessTextureChannel", 0f);
        material.SetFloat("_Surface", blend ? 1f : 0f);
        material.SetFloat("_AlphaClip", clip ? 1f : 0f);
        material.SetFloat("_Cutoff", .44f);
        material.SetFloat("_ZWrite", blend ? 0f : 1f);
        material.SetFloat("_SrcBlend", (float)(blend ? BlendMode.SrcAlpha : BlendMode.One));
        material.SetFloat("_DstBlend", (float)(blend ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
        material.SetFloat("_Cull", (float)(clip || blend ? CullMode.Off : CullMode.Back));
        Keyword(material, "_SURFACE_TYPE_TRANSPARENT", blend);
        Keyword(material, "_ALPHATEST_ON", clip);
        material.renderQueue = blend ? 3000 : clip ? 2450 : 2000;
        material.SetOverrideTag("RenderType", blend ? "Transparent" : clip ? "TransparentCutout" : "Opaque");
        material.SetShaderPassEnabled("ShadowCaster", !blend);
        float emission = Float(definition, "emissionStrength");
        var glow = Texture((string)definition["emissionMap"], false);
        material.SetTexture("_EmissionMap", glow);
        material.SetColor("_EmissionColor", glow ? Color.white * emission : ColorValue(definition["emission"]) * emission);
        Keyword(material, "_EMISSION", emission > 0f);
        EditorUtility.SetDirty(material);
        return material;
    }

    static Texture2D Texture(string relative, bool normal, bool srgb = true)
    {
        if (string.IsNullOrEmpty(relative)) return null;
        string path = Source + "/" + relative;
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (!importer) throw new FileNotFoundException("Missing Blender factory texture", path);
        var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (importer.textureType != type || importer.sRGBTexture != (srgb && !normal))
        {
            importer.textureType = type;
            importer.sRGBTexture = srgb && !normal;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Color ColorValue(JToken values) =>
        new Color((float)values[0], (float)values[1], (float)values[2], (float)values[3]);

    static float Float(JToken record, string key) => (float)record[key];

    static void Keyword(Material material, string name, bool enabled)
    {
        if (enabled) material.EnableKeyword(name);
        else material.DisableKeyword(name);
    }
}

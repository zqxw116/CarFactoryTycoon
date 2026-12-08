using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

internal static class ModelSetupImportUtility
{
    private const int TEXTURE_MAX_SIZE = 2048;

    internal static bool ConfigureTexture(string path, bool isNormal)
    {
        if (AssetImporter.GetAtPath(path) is not TextureImporter ti) return false;

        bool changed = false;
        var wantedType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (ti.textureType != wantedType) { ti.textureType = wantedType; changed = true; }
        if (!isNormal && !ti.sRGBTexture) { ti.sRGBTexture = true; changed = true; }
        if (ti.maxTextureSize != TEXTURE_MAX_SIZE) { ti.maxTextureSize = TEXTURE_MAX_SIZE; changed = true; }
        if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; changed = true; }
        if (ti.textureCompression != TextureImporterCompression.Compressed) { ti.textureCompression = TextureImporterCompression.Compressed; changed = true; }
        if (ti.alphaSource != TextureImporterAlphaSource.None && !isNormal) { ti.alphaSource = TextureImporterAlphaSource.None; changed = true; }

        if (changed) ti.SaveAndReimport();
        return true;
    }

    internal static Material CreateOrUpdateMaterial(string path, Texture2D baseColor)
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) return null;

        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(lit) { name = Path.GetFileNameWithoutExtension(path) };
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (mat.shader != lit)
        {
            mat.shader = lit;
        }

        mat.SetTexture("_BaseMap", baseColor);
        mat.SetTexture("_MainTex", baseColor);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetColor("_Color", Color.white);
        mat.SetFloat("_WorkflowMode", 1f); // Metallic
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", 0f);
        mat.SetTexture("_MetallicGlossMap", null);
        mat.SetTexture("_BumpMap", null);   // 노멀맵은 지금 연결하지 않는다 (ART_DIRECTION: 알베도만)
        mat.DisableKeyword("_NORMALMAP");
        mat.DisableKeyword("_METALLICSPECGLOSSMAP");
        mat.SetFloat("_Surface", 0f);       // Opaque
        mat.enableInstancing = true;

        EditorUtility.SetDirty(mat);
        return mat;
    }

    internal static void ConfigureModelImporter(ModelImporter mi, ModelImporterAnimationType animationType)
    {
        // Model
        mi.useFileScale = true;              // FBX cm → m (fileScale 0.01)
        mi.importBlendShapes = false;
        mi.importVisibility = false;
        mi.importCameras = false;
        mi.importLights = false;
        mi.meshCompression = ModelImporterMeshCompression.Off;
        mi.isReadable = false;
        mi.importNormals = ModelImporterNormals.Import;

        // Rig
        mi.animationType = animationType;
        if (animationType == ModelImporterAnimationType.Human)
        {
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.optimizeGameObjects = false;  // IK·손 뼈 Transform을 코드에서 찾을 수 있게 유지
        }

        // Animation
        mi.importAnimation = false;

        // Materials: 임베드 재질·텍스처를 만들지 않는다. 재질은 프리팹 렌더러에 지정.
        mi.materialImportMode = ModelImporterMaterialImportMode.None;
        foreach (var kv in mi.GetExternalObjectMap().Where(kv => kv.Key.type == typeof(Material)).ToList())
            mi.RemoveRemap(kv.Key);

        mi.SaveAndReimport();
    }

    internal static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}

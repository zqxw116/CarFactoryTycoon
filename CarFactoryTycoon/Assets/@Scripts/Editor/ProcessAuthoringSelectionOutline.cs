#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

public sealed partial class ProcessAuthoringWindow
{
    sealed partial class GameEditing
    {
        const string OutlineShaderPath = "Assets/@Scripts/Editor/ProcessAuthoringSelectionOutline.shader";
        static readonly int OutlineWorldToClip = Shader.PropertyToID("_AuthoringWorldToClip");
        Image outlineImage;
        Material outlineMaterial;
        RenderTexture outlineMask, outlineEdge;
        CommandBuffer outlineCommands;
        Rect outlineCameraRect;

        void InstallSelectionOutline()
        {
            outlineImage = new Image
            {
                name = "authoring-selection-outline",
                pickingMode = PickingMode.Ignore,
                scaleMode = ScaleMode.StretchToFill,
                tintColor = SelectionColor
            };
            outlineImage.style.position = Position.Absolute;
            viewport.Add(outlineImage);
            RenderPipelineManager.beginCameraRendering += RenderSelectionOutline;
        }

        void DisposeSelectionOutline()
        {
            RenderPipelineManager.beginCameraRendering -= RenderSelectionOutline;
            outlineImage.RemoveFromHierarchy();
            ReleaseOutlineTargets();
            outlineCommands?.Release();
            DestroyImmediate(outlineMaterial);
        }

        void RenderSelectionOutline(ScriptableRenderContext _, Camera camera)
        {
            if (camera != Camera || camera.cameraType != CameraType.Game) return;
            var item = selected;
            if (!Attached || !ShowPlacement || !MatchingPreview || !item?.target ||
                camera.pixelWidth <= 0 || camera.pixelHeight <= 0)
            {
                outlineImage.image = null;
                return;
            }

            bool drewMesh = false;
            foreach (var (binding, renderer) in renderers)
            {
                if (binding != item || !IsVisibleRenderer(camera, renderer) ||
                    renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                var mesh = renderer is SkinnedMeshRenderer skinned ? skinned.sharedMesh :
                    renderer.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                if (!mesh || mesh.subMeshCount == 0) continue;
                if (!drewMesh)
                {
                    if (!PrepareOutline(camera)) return;
                    drewMesh = true;
                }
                for (int i = 0; i < mesh.subMeshCount; i++)
                    outlineCommands.DrawRenderer(renderer, outlineMaterial, i, 0);
            }

            if (!drewMesh)
            {
                outlineImage.image = null;
                return;
            }

            outlineCommands.Blit(outlineMask, outlineEdge, outlineMaterial, 1);
            Graphics.ExecuteCommandBuffer(outlineCommands);
            outlineImage.image = outlineEdge;
        }

        bool PrepareOutline(Camera camera)
        {
            if (!outlineMaterial)
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(OutlineShaderPath);
                if (!shader || !shader.isSupported) return false;
                outlineMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                outlineCommands = new CommandBuffer { name = "Process authoring selection outline" };
            }

            int width = camera.pixelWidth, height = camera.pixelHeight;
            if (!outlineMask || outlineMask.width != width || outlineMask.height != height ||
                !outlineMask.IsCreated() || !outlineEdge.IsCreated())
            {
                ReleaseOutlineTargets();
                outlineMask = NewOutlineTarget(width, height, RenderTextureFormat.R8, FilterMode.Point, "Selection mask");
                outlineEdge = NewOutlineTarget(width, height, RenderTextureFormat.ARGB32, FilterMode.Bilinear, "Selection edges");
                if (!outlineMask.Create() || !outlineEdge.Create())
                {
                    ReleaseOutlineTargets();
                    return false;
                }
            }

            var rect = camera.rect;
            if (outlineCameraRect != rect)
            {
                outlineCameraRect = rect;
                outlineImage.style.left = Length.Percent(rect.xMin * 100);
                outlineImage.style.top = Length.Percent((1 - rect.yMax) * 100);
                outlineImage.style.width = Length.Percent(rect.width * 100);
                outlineImage.style.height = Length.Percent(rect.height * 100);
            }

            // The mask uses the same camera projection as the selected geometry, in texture space.
            outlineMaterial.SetMatrix(OutlineWorldToClip,
                GL.GetGPUProjectionMatrix(camera.projectionMatrix, true) * camera.worldToCameraMatrix);
            outlineCommands.Clear();
            outlineCommands.SetRenderTarget(outlineMask);
            outlineCommands.SetViewport(new Rect(0, 0, width, height));
            outlineCommands.ClearRenderTarget(false, true, Color.clear);
            return true;
        }

        static RenderTexture NewOutlineTarget(int width, int height, RenderTextureFormat format,
            FilterMode filter, string name) => new(width, height, 0, format, RenderTextureReadWrite.Linear)
        {
            name = name,
            hideFlags = HideFlags.HideAndDontSave,
            filterMode = filter,
            wrapMode = TextureWrapMode.Clamp
        };

        void ReleaseOutlineTargets()
        {
            outlineImage.image = null;
            DestroyImmediate(outlineMask);
            DestroyImmediate(outlineEdge);
            outlineMask = null;
            outlineEdge = null;
        }
    }
}
#endif

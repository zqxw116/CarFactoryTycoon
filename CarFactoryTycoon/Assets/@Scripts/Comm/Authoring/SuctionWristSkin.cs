using UnityEngine;

/// <summary>Uses the Blender-authored skin on the existing silver R3 flange.</summary>
internal static class SuctionWristSkin
{
    const string MeshResource = "Robots/RobotArm_R3_SuctionFlange";

    public static void Bind(Transform housing, Transform flange)
    {
        var original = flange.GetComponent<MeshRenderer>();
        var filter = flange.GetComponent<MeshFilter>();
        if (!original || !original.enabled || !filter || !filter.sharedMesh ||
            filter.sharedMesh.name != "tripo_part_11") return;

        var template = Resources.Load<Mesh>(MeshResource);
        if (!template || template.vertexCount != filter.sharedMesh.vertexCount)
        {
            Debug.LogWarning("R3 suction flange skin is missing or does not match the source mesh.", flange);
            return;
        }

        // Unity replaces a MeshRenderer when a SkinnedMeshRenderer is added to the same object.
        var materials = original.sharedMaterials;
        var castShadows = original.shadowCastingMode;
        bool receiveShadows = original.receiveShadows;
        var lightProbes = original.lightProbeUsage;
        var reflectionProbes = original.reflectionProbeUsage;
        var probeAnchor = original.probeAnchor;
        uint layers = original.renderingLayerMask;

        var renderer = flange.gameObject.AddComponent<SkinnedMeshRenderer>();
        renderer.enabled = false;
        renderer.bones = new[] { housing, flange };
        renderer.rootBone = flange;
        renderer.quality = SkinQuality.Bone2;
        renderer.sharedMesh = template;
        renderer.sharedMaterials = materials;
        renderer.shadowCastingMode = castShadows;
        renderer.receiveShadows = receiveShadows;
        renderer.lightProbeUsage = lightProbes;
        renderer.reflectionProbeUsage = reflectionProbes;
        renderer.probeAnchor = probeAnchor;
        renderer.renderingLayerMask = layers;

        // The rest bounds alone exclude the parts of the ring exposed at full extension.
        Bounds bounds = template.bounds;
        bounds.Expand(.32f);
        renderer.localBounds = bounds;
        renderer.enabled = true;
    }
}
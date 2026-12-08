#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Run only after a save-as-copy backup of the user's open, dirty scene.
internal static class WarehouseRackLayoutSetup
{
    [MenuItem("Tools/CarFactory/Apply Warehouse Rack Layout")]
    static void Apply()
    {
        var art=Object.FindFirstObjectByType<FactoryInteriorArt>();
        if(!art){Debug.LogError("FactoryInteriorArt missing");return;}
        if(art.GetComponent<WarehouseRackLayout>()){WarehouseRackLayout.InstallSupports(art.transform);EditorSceneManager.MarkSceneDirty(art.gameObject.scene);Debug.Log("Warehouse layout already applied; supports checked");return;}
        bool hadVisuals=art.GetComponent<WarehouseRackVisuals>();
        var visuals=WarehouseRackVisuals.Install(art.transform);
        if(!visuals){Debug.LogError("Rack visual derivatives unavailable");return;}
        var layout=WarehouseRackLayout.Install(art.transform);
        if(!layout){if(!hadVisuals)Object.DestroyImmediate(visuals);Debug.LogError("Rack layout failed; source visuals restored");return;}
        WarehouseRackLayout.InstallSupports(art.transform);
        EditorSceneManager.MarkSceneDirty(art.gameObject.scene);
        Debug.Log("Warehouse rack layout applied to current scene; not saved.");
    }
}
#endif


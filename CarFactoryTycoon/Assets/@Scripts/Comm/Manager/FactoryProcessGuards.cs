using UnityEngine;

/// <summary>Shared, baked guard geometry and solid panels for the factory and workbench.</summary>
public static class FactoryProcessGuards
{
    const string RootName = "ProcessGuardWalkway";

    static void RenameGuardChildren(Transform root) { foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == "철망 충돌") t.name = "GuardCollider"; }
    static Transform Instance(Transform parent, string resource)
    {
        var existing = parent.Find(RootName) ?? parent.Find("공정 철망 · 보행 통로");
        if (existing != null) { existing.name = RootName; RenameGuardChildren(existing); return existing; }
        var prefab = Resources.Load<GameObject>(resource);
        if (prefab == null) return null;
        var root = Object.Instantiate(prefab, parent, false).transform;
        root.name = RootName;
        RenameGuardChildren(root);
        // Generated presentation is rebuilt from the shared asset when a scene opens.
        if (!Application.isPlaying) root.gameObject.hideFlags = HideFlags.DontSaveInEditor;
        return root;
    }

    public static void Install(FactoryInteriorArt art)
    {
        if (art == null || art.rows == null || FirstProductionLoop.IsBlenderScenario(art.gameObject.scene.name)) return;
        var root = Instance(art.transform, "FactoryGuards/Main");
        if (root == null) return;
        root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        root.localScale = Vector3.one;
        foreach (var sourceRow in art.rows)
        {
            if (sourceRow == null) continue;
            var row = root.Find(sourceRow.name);
            if (row == null) continue;
            row.gameObject.SetActive(sourceRow.activeSelf);
            foreach (var renderer in sourceRow.GetComponentsInChildren<MeshRenderer>(true))
                if (row.Find(renderer.name) != null) renderer.forceRenderingOff = true;
        }
    }

    public static void OpenDeliveryBay(FactoryInteriorArt art, Vector3 position)
    {
        if (art == null) return;
        Install(art);
        var root = art.transform.Find(RootName);
        if (root == null) return;
        var exit = root.GetComponent<FactoryGuardExit>();
        if (exit == null) exit = root.gameObject.AddComponent<FactoryGuardExit>();
        exit.Open(position);
    }

    public static void CloseDeliveryBay(FactoryInteriorArt art)
    {
        if (art == null) return;
        var root = art.transform.Find(RootName);
        if (root != null) root.GetComponent<FactoryGuardExit>()?.Close();
    }

    public static void Restore(FactoryInteriorArt art)
    {
        if (art.rows == null) return;
        foreach (var row in art.rows)
            if (row != null) foreach (var renderer in row.GetComponentsInChildren<MeshRenderer>(true))
                renderer.forceRenderingOff = false;
    }

    public static void ShowPreview(ProcessAuthoringPreview preview)
    {
        if (preview == null || preview.progression == null || preview.UsesV46Models) return;
        var root = Instance(preview.transform, "FactoryGuards/Preview");
        if (root == null) return;
        bool process = preview.selectedProcess < preview.progression.processes.Length;
        string selected = process ? preview.progression.processes[preview.selectedProcess].authoringId : "";
        foreach (Transform child in root) child.gameObject.SetActive(child.name == selected);
        if (!process) return;
        var frame = ProcessAuthoringLayout.Frame(preview.progression, preview.progression.processes[preview.selectedProcess]);
        root.SetPositionAndRotation(frame.position, frame.rotation);
    }
}


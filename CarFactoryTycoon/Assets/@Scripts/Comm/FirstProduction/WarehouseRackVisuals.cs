using System.Collections.Generic;
using UnityEngine;

// Replaces only approved visual meshes while running; originals remain assets and are restored.
public sealed class WarehouseRackVisuals : MonoBehaviour
{
    static readonly string[] Names = { "Tile_WarehouseProps_010", "Tile_WarehouseProps_012", "Tile_WarehouseProps_013", "Tile_WarehouseProps_015", "Tile_WarehouseProps_016", "Tile_WarehouseProps_019", "Tile_WarehouseProps_021" };
    [SerializeField] List<MeshFilter> sources = new List<MeshFilter>();
    [SerializeField] List<Mesh> originals = new List<Mesh>();
    public static WarehouseRackVisuals Install(Transform art)
    {
        if (!art) return null;
        var existing=art.GetComponent<WarehouseRackVisuals>();if(existing)return existing;
        var found = new Dictionary<string, MeshFilter>();
        foreach (var f in art.GetComponentsInChildren<MeshFilter>(false))
            foreach (string name in Names)
                if (f.name == name)
                {
                    if (found.ContainsKey(name)) { Debug.LogError("Duplicate rack visual: " + name); return null; }
                    found.Add(name, f);
                }
        var derived = new Mesh[Names.Length];
        for (int i=0;i<Names.Length;i++)
        {
            if (!found.ContainsKey(Names[i])) { Debug.LogError("Missing rack visual: " + Names[i]); return null; }
            derived[i] = Resources.Load<Mesh>("FactoryWarehouse/DerivedRackVisuals/" + Names[i] + "_RackCleared");
            if (!derived[i]) { Debug.LogError("Missing rack derivative: " + Names[i]); return null; }
        }
        var runtime = art.gameObject.AddComponent<WarehouseRackVisuals>();
        for (int i=0;i<Names.Length;i++)
        {
            var f=found[Names[i]]; runtime.sources.Add(f); runtime.originals.Add(f.sharedMesh); f.sharedMesh=derived[i];
        }
        return runtime;
    }
    void OnDestroy()
    {
        for (int i=0;i<sources.Count;i++) if (sources[i]) sources[i].sharedMesh=originals[i];
    }
}

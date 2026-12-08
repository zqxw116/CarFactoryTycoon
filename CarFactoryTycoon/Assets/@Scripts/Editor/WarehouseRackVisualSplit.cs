#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Generates separate read-only visual derivatives; imported FBX and open scene are untouched.
// Do not run until authored slot alignment is reviewed in a separate test scene.
internal static class WarehouseRackVisualSplit
{
    const string Folder = "Assets/Resources/FactoryWarehouse/DerivedRackVisuals";
    static readonly HashSet<string> Sources = new HashSet<string> {
        "Tile_WarehouseProps_010", "Tile_WarehouseProps_012", "Tile_WarehouseProps_013",
        "Tile_WarehouseProps_015", "Tile_WarehouseProps_016", "Tile_WarehouseProps_019",
        "Tile_WarehouseProps_021"
    };
    static bool Inside(Vector3 p, Vector3 slot)
    {
        return Mathf.Abs(p.x-slot.x) <= .66f && Mathf.Abs(p.z-slot.z) <= .85f &&
               p.y >= slot.y-.025f && p.y <= slot.y+.76f;
    }
    [MenuItem("Tools/CarFactory/Generate Warehouse Rack Visual Derivatives")]
    static void Build()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources/FactoryWarehouse"))
            AssetDatabase.CreateFolder("Assets/Resources", "FactoryWarehouse");
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/Resources/FactoryWarehouse", "DerivedRackVisuals");
        var slotPoints = new List<Vector3>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            string n=r.name; int p=n.IndexOf(" | pallet ", System.StringComparison.Ordinal);
            if (p<0 || !n.StartsWith("UW rack 0", System.StringComparison.Ordinal)) continue;
            p += " | pallet ".Length;
            if (n.Length < p+2 || !int.TryParse(n.Substring(p,2),out int row) || row<1 || row>3) continue;
            var b=r.bounds; slotPoints.Add(new Vector3(b.center.x,b.max.y,b.center.z));
        }
        if (slotPoints.Count != 48) { Debug.LogError("Expected 48 distinct rack slots, got " + slotPoints.Count); return; }
        int totalRemoved=0;
        foreach (var filter in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!Sources.Contains(filter.name) || !filter.sharedMesh) continue;
            var original=filter.sharedMesh;
            var positions=original.vertices;
            var result=Object.Instantiate(original);
            int removed=0;
            for (int sub=0;sub<original.subMeshCount;sub++)
            {
                var indices=original.GetTriangles(sub); var keep=new List<int>(indices.Length);
                for (int i=0;i<indices.Length;i+=3)
                {
                    var a=filter.transform.TransformPoint(positions[indices[i]]);
                    var b=filter.transform.TransformPoint(positions[indices[i+1]]);
                    var c=filter.transform.TransformPoint(positions[indices[i+2]]);
                    bool remove=false;
                    foreach (var point in slotPoints)
                        if (Inside(a,point) && Inside(b,point) && Inside(c,point)) { remove=true; break; }
                    if (remove) removed++; else { keep.Add(indices[i]); keep.Add(indices[i+1]); keep.Add(indices[i+2]); }
                }
                result.SetTriangles(keep,sub,false);
            }
            result.RecalculateBounds();
            string path=Folder+"/"+filter.name+"_RackCleared.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path)) { Debug.LogError("Derivative already exists; preserved: "+path); Object.DestroyImmediate(result); continue; }
            result.name=filter.name+"_RackCleared"; AssetDatabase.CreateAsset(result,path);
            Debug.Log(filter.name+": retained derivative, removed " + removed + " triangles"); totalRemoved+=removed;
        }
        
        Debug.Log("Rack derivative candidates generated, source unchanged; removed total triangles="+totalRemoved+". Review before use.");
    }
}
#endif

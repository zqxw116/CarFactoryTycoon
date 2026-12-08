#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Workspace-only draft. Invoke by reflection after the current Play session ends;
// do not save the scene or install this file without independent review.
internal static class FactoryHierarchyOrganizationDraft
{
    const string SceneName="Car_Factory 3";
    const string ManifestDirectory=@"C:\Users\sky\Documents\ChatGPT\CarFactoryTycon 2\whole_scene_hierarchy_audit_20261118";
    [Serializable] sealed class MoveRecord
    {
        public string objectId,oldName,newName,oldParentId,oldParentPath,newParentPath;
        public int sibling;
        public Vector3 localPosition,localScale;
        public Quaternion localRotation;
        public float[] world;
    }
    [Serializable] sealed class Manifest
    {
        public string scenePath,createdUtc,organizerRootId;
        public bool wasDirty;
        public string[] sceneRoots;
        public List<MoveRecord> moves=new List<MoveRecord>();
    }
    sealed class Move { public Transform item;public string newName;public string group; }
    sealed class RenderState { public Renderer renderer;public bool enabled; }
    sealed class ColliderState { public Collider collider;public bool enabled; }
    sealed class LodState { public LODGroup group;public string signature; }
    static string PathOf(Transform t)
    { if(!t)return "<scene root>";var a=new List<string>();while(t){a.Add(t.name);t=t.parent;}a.Reverse();return string.Join("/",a); }
    static Transform Unique(Scene scene,string name)
    {
        var found=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).Where(t=>t.name==name).ToArray();
        if(found.Length!=1)throw new InvalidOperationException(name+": expected exactly one; got "+found.Length);
        return found[0];
    }
    static string Id(UnityEngine.Object o)=>o?GlobalObjectId.GetGlobalObjectIdSlow(o).ToString():"";
    static float[] Matrix(Matrix4x4 m){var a=new float[16];for(int i=0;i<16;i++)a[i]=m[i];return a;}
    static bool Same(Matrix4x4 a,float[] b){for(int i=0;i<16;i++)if(Mathf.Abs(a[i]-b[i])>.0001f)return false;return true;}
    static string LodSignature(LODGroup group)
    {
        return string.Join("|",group.GetLODs().Select(l=>l.screenRelativeTransitionHeight.ToString("R")+":"+
            string.Join(",",l.renderers.Select(r=>r?r.GetInstanceID().ToString():"null"))));
    }
    static List<Move> Prepare(Scene scene,out Transform art,out Transform geometry)
    {
        if(!scene.IsValid() || scene.name!=SceneName)throw new InvalidOperationException("Wrong active scene");
        art=Unique(scene,"Factory Interior v29");geometry=art.Find("Blender environment");
        if(!geometry || !geometry.Find("Factory_V29_WarehouseProps") || !art.Find("Facility collision"))
            throw new InvalidOperationException("Protected legacy paths are missing");
        if(art.Find("FactoryEnvironment"))throw new InvalidOperationException("FactoryEnvironment already exists; inspect before proceeding");
        var moves=new List<Move>();
        Action<string,string,string> add=(oldName,newName,group)=>
        {
            var t=Unique(scene,oldName);
            if(PrefabUtility.IsPartOfPrefabInstance(t) && !PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject))
                throw new InvalidOperationException("Cannot safely reparent an inner prefab child: "+PathOf(t));
            moves.Add(new Move{item=t,newName=newName,group=group});
        };
        add("WarehouseDoor_WallCut_Draft_Scene","OutboundDoor93_WallTrim","Architecture/Doors");
        add("WarehouseWindows_FourPane_Draft_Scene","FourPaneWindows","Architecture/Windows");
        add("CeilingServices_105_Derived","CeilingServices_105","BuildingServices/Ventilation");
        // The actual labels are already children of rack02/04; this root is import lineage.
        add("WarehouseRackLabels_Draft_Scene","RackLabels_SourceContainer","Warehouse/Labels");
        for(int i=1;i<=4;i++)
        {
            string n="WarehouseRack_0"+i+" detail levels";var t=Unique(scene,n);
            if(t.parent!=geometry)throw new InvalidOperationException("Unexpected rack parent: "+PathOf(t));
            add(n,n,"Warehouse/Racks");
        }
        if(moves.Select(m=>m.item.GetInstanceID()).Distinct().Count()!=moves.Count)throw new InvalidOperationException("Duplicate move");
        return moves;
    }
    internal static string DryRun()
    {
        var scene=SceneManager.GetActiveScene();var moves=Prepare(scene,out var art,out var geometry);
        return "READ ONLY; scene dirty="+scene.isDirty+"\n"+string.Join("\n",moves.Select(m=>
            PathOf(m.item)+" => "+PathOf(art)+"/FactoryEnvironment/"+m.group+"/"+m.newName))+
            "\nProtected unchanged: art/Blender environment/Factory_V29_WarehouseProps; art/Facility collision; gameplay scene roots.";
    }
    static Transform Make(Transform parent,string name)
    {
        var go=new GameObject(name);Undo.RegisterCreatedObjectUndo(go,"Organize factory hierarchy");
        Undo.SetTransformParent(go.transform,parent,"Organize factory hierarchy");
        go.transform.localPosition=Vector3.zero;go.transform.localRotation=Quaternion.identity;go.transform.localScale=Vector3.one;
        return go.transform;
    }
    internal static string Apply()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Edit mode required; Play is active or changing");
        var scene=SceneManager.GetActiveScene();var moves=Prepare(scene,out var art,out var geometry);
        var renders=moves.SelectMany(m=>m.item.GetComponentsInChildren<Renderer>(true)).Distinct().Select(r=>new RenderState{renderer=r,enabled=r.enabled}).ToArray();
        var colliders=moves.SelectMany(m=>m.item.GetComponentsInChildren<Collider>(true)).Distinct().Select(c=>new ColliderState{collider=c,enabled=c.enabled}).ToArray();
        var lods=moves.SelectMany(m=>m.item.GetComponentsInChildren<LODGroup>(true)).Distinct().Select(g=>new LodState{group=g,signature=LodSignature(g)}).ToArray();
        var manifest=new Manifest{scenePath=scene.path,wasDirty=scene.isDirty,createdUtc=DateTime.UtcNow.ToString("O"),sceneRoots=scene.GetRootGameObjects().Select(g=>g.name).ToArray()};
        foreach(var m in moves)
        {
            var t=m.item;manifest.moves.Add(new MoveRecord{objectId=Id(t),oldName=t.name,newName=m.newName,oldParentId=Id(t.parent),oldParentPath=PathOf(t.parent),
                newParentPath=PathOf(art)+"/FactoryEnvironment/"+m.group,sibling=t.GetSiblingIndex(),localPosition=t.localPosition,localRotation=t.localRotation,localScale=t.localScale,world=Matrix(t.localToWorldMatrix)});
        }
        if(manifest.moves.Any(x=>string.IsNullOrEmpty(x.objectId)))throw new InvalidOperationException("Stable original IDs required");
        Directory.CreateDirectory(ManifestDirectory);
        string file=Path.Combine(ManifestDirectory,"hierarchy_rollback_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+".json");
        File.WriteAllText(file,JsonUtility.ToJson(manifest,true)); // pre-mutation record
        Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Organize factory hierarchy");
        try
        {
            var top=Make(art,"FactoryEnvironment");
            var architecture=Make(top,"Architecture");var doors=Make(architecture,"Doors");var windows=Make(architecture,"Windows");
            var warehouse=Make(top,"Warehouse");var racks=Make(warehouse,"Racks");var labels=Make(warehouse,"Labels");
            var services=Make(top,"BuildingServices");var ventilation=Make(services,"Ventilation");
            var parents=new Dictionary<string,Transform>{{"Architecture/Doors",doors},{"Architecture/Windows",windows},{"Warehouse/Racks",racks},{"Warehouse/Labels",labels},{"BuildingServices/Ventilation",ventilation}};
            for(int i=0;i<moves.Count;i++)
            {
                var m=moves[i];Undo.SetTransformParent(m.item,parents[m.group],"Organize factory hierarchy");
                Undo.RecordObject(m.item.gameObject,"Rename derived wrapper");m.item.name=m.newName;
                if(!Same(m.item.localToWorldMatrix,manifest.moves[i].world))throw new InvalidOperationException("World transform changed: "+m.newName);
            }
            if(art.Find("Blender environment")!=geometry || !geometry.Find("Factory_V29_WarehouseProps") || !art.Find("Facility collision"))throw new InvalidOperationException("Protected path changed");
            if(renders.Any(x=>!x.renderer || x.renderer.enabled!=x.enabled) || colliders.Any(x=>!x.collider || x.collider.enabled!=x.enabled) || lods.Any(x=>!x.group || LodSignature(x.group)!=x.signature))throw new InvalidOperationException("Renderer, collider or LOD changed");
            manifest.organizerRootId=Id(top);File.WriteAllText(file,JsonUtility.ToJson(manifest,true));
            Undo.CollapseUndoOperations(undo);
            return "Hierarchy reorganized without saving. Rollback manifest: "+file;
        }
        catch { Undo.RevertAllDownToGroup(undo);throw; }
    }
}
#endif

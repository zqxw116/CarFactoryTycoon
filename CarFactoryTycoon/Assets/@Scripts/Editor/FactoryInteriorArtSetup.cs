using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Install the registered Blender environment into the production scene in edit mode.</summary>
public static class FactoryInteriorArtSetup
{
    const string Folder = "Assets/@Resource/Models/Factory/Factory_V29_Art";
    const string Manifest = Folder + "/export_manifest.json";
    const string ArtRoot = "Factory Interior v29";
    static readonly Vector3 Origin = new Vector3(57f, -.41f, 12.5f);
    static Vector3 Vec(JToken a) => new Vector3((float)a[0], (float)a[1], (float)a[2]);
    static Vector3 ToWorld(Vector3 p) => Origin + new Vector3(p.x, p.z, p.y);
    static string AssetPath(JToken value)
    {
        string path = (string)value;
        if (string.IsNullOrEmpty(path)) return null;
        return path.StartsWith("Assets/", StringComparison.Ordinal) ? path : Folder + "/" + path;
    }

    static Color LinearColor(JToken a)
    {
        return new Color((float)a[0], (float)a[1], (float)a[2], a.Count() > 3 ? (float)a[3] : 1f);
    }

    static Dictionary<string,Material> Materials(JArray entries)
    {
        string target = Folder + "/Materials";
        if (!AssetDatabase.IsValidFolder(target)) AssetDatabase.CreateFolder(Folder,"Materials");
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) throw new InvalidOperationException("URP Lit shader missing.");
        var result = new Dictionary<string,Material>();
        foreach (var entry in entries)
        {
            string id = (string)entry["id"];
            string file = target + "/" + id + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(file);
            if (m == null) { m = new Material(shader) { name = id }; AssetDatabase.CreateAsset(m,file); }
            m.shader = shader;
            var color = LinearColor(entry["baseColor"]).gamma;
            color.a = (float?)entry["alpha"] ?? color.a;
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", (float?)entry["metallic"] ?? 0);
            m.SetFloat("_Smoothness", (float?)entry["smoothness"] ?? .45f);
            ApplyMap(m,entry,"baseMap","_BaseMap",null,true,false);
            ApplyMap(m,entry,"normalMap","_BumpMap","_NORMALMAP",false,true);
            ApplyMap(m,entry,"metallicGlossMap","_MetallicGlossMap","_METALLICSPECGLOSSMAP",false,false);
            ApplyMap(m,entry,"occlusionMap","_OcclusionMap","_OCCLUSIONMAP",false,false);
            m.SetFloat("_BumpScale",(float?)entry["normalScale"] ?? 1f);
            var e = entry["emission"] == null ? Color.black : LinearColor(entry["emission"]);
            float strength = (float?)entry["emissionStrength"] ?? 0;
            if (strength > 0 && e.maxColorComponent > 0)
            {
                m.SetColor("_EmissionColor", e * strength);
                m.EnableKeyword("_EMISSION");
            }
            else m.DisableKeyword("_EMISSION");
            bool transparent = (string)entry["surface"] == "transparent";
            bool cutout = (string)entry["surface"] == "cutout";
            m.SetFloat("_Surface",transparent?1:0);
            m.SetFloat("_AlphaClip",cutout?1:0);
            m.SetFloat("_Cull",(bool?)entry["doubleSided"] == true ? 0 : 2);
            m.SetFloat("_SrcBlend",(float)(transparent ? BlendMode.SrcAlpha : BlendMode.One));
            m.SetFloat("_DstBlend",(float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            m.SetFloat("_ZWrite",transparent ? 0 : 1);
            if(transparent)m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");else m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if(cutout)m.EnableKeyword("_ALPHATEST_ON");else m.DisableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType",transparent?"Transparent":cutout?"TransparentCutout":"Opaque");
            m.renderQueue=transparent?3000:cutout?2450:2000;
            m.SetShaderPassEnabled("ShadowCaster",!transparent);
            m.enableInstancing=true;
            EditorUtility.SetDirty(m);
            result.Add(id,m);
        }
        AssetDatabase.SaveAssets();
        return result;
    }

    static void ApplyMap(Material material,JToken entry,string field,string property,string keyword,bool srgb,bool normal)
    {
        string path = AssetPath(entry[field]);
        Texture2D image = null;
        if(path != null)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if(imp == null) throw new InvalidOperationException("Missing " + field + ": " + path);
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            bool largeSurface=path.IndexOf("concrete",StringComparison.OrdinalIgnoreCase)>=0 || path.IndexOf("atlas",StringComparison.OrdinalIgnoreCase)>=0;
            int limit=largeSurface?2048:1024;
            if(imp.textureType != type || imp.sRGBTexture != srgb || imp.maxTextureSize!=limit || !imp.mipmapEnabled)
            {
                imp.textureType=type;
                imp.sRGBTexture=srgb;
                imp.maxTextureSize=limit;
                imp.mipmapEnabled=true;
                imp.SaveAndReimport();
            }
            image=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        material.SetTexture(property,image);
        if(keyword != null){if(image != null)material.EnableKeyword(keyword);else material.DisableKeyword(keyword);}
    }

    static GameObject Model(string path, Dictionary<string,Material> materials)
    {
        var importer=AssetImporter.GetAtPath(path) as ModelImporter;
        if(importer==null)throw new InvalidOperationException("Missing FBX: "+path);
        var original=AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if(original==null)throw new InvalidOperationException("Missing imported model: "+path);
        var mapped=importer.GetExternalObjectMap();
        bool dirty=importer.addCollider || importer.importAnimation || !importer.preserveHierarchy;
        importer.addCollider=false;
        importer.importAnimation=false;
        importer.preserveHierarchy=true;
        var aliases=new Dictionary<string,Material>(materials);
        foreach(var entry in materials.Where(e=>e.Key.Length>63))
        {
            // Blender's FBX importer fits long data-block names into 63 ASCII bytes.
            // Round-tripping the optimized mesh therefore rewrites its material slot ID.
            using(var sha=SHA1.Create())
            {
                string digest=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(entry.Key))).Replace("-","").ToLowerInvariant();
                string shortened=entry.Key.Substring(0,55)+"_"+digest.Substring(0,7);
                aliases.Add(shortened,entry.Value);
            }
        }
        var slotNames=original.GetComponentsInChildren<Renderer>(true).SelectMany(r=>r.sharedMaterials)
            .Where(m=>m!=null).Select(m=>m.name).Distinct();
        foreach(var name in slotNames)
        {
            if(!aliases.TryGetValue(name,out var m)) throw new InvalidOperationException(path+" uses unmapped FBX material "+name);
            // A previously remapped external asset reports its canonical asset name;
            // Unity's original source slot can have the round-trip short form.
            if(mapped.Any(pair=>pair.Key.type==typeof(Material) && aliases.TryGetValue(pair.Key.name,out var resolved)
                && resolved==m && pair.Value==m)) continue;
            var id=new AssetImporter.SourceAssetIdentifier(typeof(Material),name);
            if(mapped.TryGetValue(id,out var previous) && previous==m)continue;
            importer.AddRemap(id,m);dirty=true;
        }
        if(dirty)importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    static Transform Group(Transform parent,string name)
    {
        var result=new GameObject(name).transform;
        result.SetParent(parent,false);
        return result;
    }

    static void Register(Transform art, GameObject sample, JArray markers)
    {
        var nodes=sample.GetComponentsInChildren<Transform>(true);
        var source=new List<Vector3>();var world=new List<Vector3>();
        foreach(var marker in markers)
        {
            var node=nodes.FirstOrDefault(t=>t.name==(string)marker["name"]);
            if(node==null)continue;
            source.Add(node.position);
            world.Add(ToWorld(Vec(marker["blender"])));
            if(source.Count==4)break;
        }
        if(source.Count<4) throw new InvalidOperationException("Missing origin and metric XYZ registration markers in "+sample.name);
        Matrix4x4 Basis(List<Vector3> a)
        {
            var b=Matrix4x4.identity;
            for(int i=0;i<3;i++)b.SetColumn(i,a[i+1]-a[0]);
            b.SetColumn(3,new Vector4(a[0].x,a[0].y,a[0].z,1));
            return b;
        }
        var align=Basis(world)*Basis(source).inverse;
        Vector3 x=align.GetColumn(0), y=align.GetColumn(1), z=align.GetColumn(2);
        art.SetPositionAndRotation(align.GetColumn(3),Quaternion.LookRotation(z,y));
        art.localScale=new Vector3(Mathf.Sign(align.determinant)*x.magnitude,y.magnitude,z.magnitude);
        for(int i=0;i<source.Count;i++)
            if(Vector3.Distance(art.TransformPoint(source[i]),world[i])>.01f)throw new InvalidOperationException("Registration failed at "+i);
    }

    [MenuItem("Tools/CarFactory/Blender 공장 환경 적용")]
    public static void ApplyMenu() => Debug.Log(Apply());

    public static string Apply()
    {
        var scene=SceneManager.GetActiveScene();
        if(EditorApplication.isPlayingOrWillChangePlaymode || scene.path!="Assets/Car_Factory/DemoScene/Car_Factory 3.unity")
            throw new InvalidOperationException("Open Car_Factory 3 in Edit Mode.");
        var manifest=JObject.Parse(File.ReadAllText(Manifest));
        var mats=Materials((JArray)manifest["materials"]);
        var prefabs=new Dictionary<string,GameObject>();
        foreach(var g in manifest["groups"])
        {
            string path=AssetPath(g["assetPath"]);
            string key=Path.GetFileNameWithoutExtension(path).Replace("Factory_V29_","");
            prefabs.Add(key,Model(path,mats));
        }
        var building=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<FactoryExpansion>(true)).Single();
        var prior=scene.GetRootGameObjects().SingleOrDefault(g=>g.name==ArtRoot);
        Undo.IncrementCurrentGroup();
        int undo=Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Install factory interior art");
        try
        {
            if(prior!=null)Undo.DestroyObjectImmediate(prior);
            var root=new GameObject(ArtRoot);
            Undo.RegisterCreatedObjectUndo(root,"Install factory interior art");
            var art=root.AddComponent<FactoryInteriorArt>();art.building=building;
            var geometry=Group(root.transform,"Blender environment");
            var byName=new Dictionary<string,GameObject>();
            foreach(var pair in prefabs)
            {
                // Completed cars drive out under their own power.
                if(pair.Key == "OutfeedMoving") continue;
                var go=(GameObject)PrefabUtility.InstantiatePrefab(pair.Value,geometry);
                byName.Add(pair.Key,go);
            }
            Register(geometry,byName["Walls"],(JArray)manifest["markers"]);
            foreach (var low in byName.Where(p => p.Key.EndsWith("_LOD1",StringComparison.Ordinal)))
            {
                string key=low.Key.Substring(0,low.Key.Length-5);
                var near=byName[key];
                var rack=Group(geometry,key+" detail levels");
                near.transform.SetParent(rack,true);
                low.Value.transform.SetParent(rack,true);
                var lod=rack.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[]{new LOD(.22f,near.GetComponentsInChildren<Renderer>(true)),
                    new LOD(.002f,low.Value.GetComponentsInChildren<Renderer>(true))});
                lod.RecalculateBounds();
            }
            var nav=geometry.gameObject.AddComponent<NavMeshModifier>();nav.ignoreFromBuild=true;
            art.rows=Enumerable.Range(1,4).Select(i=>byName["CellFixtures_Lane"+i.ToString("00")]).ToArray();
            art.waterBooth=byName["InspectionWater"];art.driveFrame=byName["InspectionDriveStatic"];
            art.driveDeck=byName["InspectionDriveMoving"];art.scanner=byName["InspectionScan"];
            art.cutaway=new[]{"Walls","Roof","CeilingServices"}.SelectMany(n=>byName[n].GetComponentsInChildren<Renderer>(true)).ToArray();
            foreach(var r in byName["Roof"].GetComponentsInChildren<Renderer>())r.shadowCastingMode=ShadowCastingMode.Off;
            FinishInterior(art);
            // The Blender floor is the exterior slab as well. Keep the progression-owned
            // collider and its changing mesh, with a single visible concrete surface.
            var floorRenderer=building.floor.GetComponent<MeshRenderer>();
            Undo.RecordObject(floorRenderer,"Use authored concrete floor");
            floorRenderer.enabled=true;
            floorRenderer.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
            SetupPhysics(root.transform,manifest,art);
            InstallDispatchShutter(art);
            AlignServicePoints(art);
            Undo.RecordObject(building,"Register dispatch door");
            building.authoredDispatchDoor=art.dispatchDoor;
            EditorUtility.SetDirty(building);
            DisableReplacedScenery(scene);
            EditorUtility.SetDirty(art);
            EditorSceneManager.MarkSceneDirty(scene);
            Undo.CollapseUndoOperations(undo);
            return $"{byName.Count} registered factory models, {mats.Count} URP materials, {art.cutaway.Length} cutaway renderers. Scene ready to save.";
        }
        catch { Undo.RevertAllDownToGroup(undo);throw; }
    }

    // Meshes are registered to the gameplay spline. Move the local service points using
    // the installed fixtures as anchors without rebuilding the art or the authored poses.
    public static void AlignServicePoints(FactoryInteriorArt art)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || art == null || art.building == null)
            throw new InvalidOperationException("Service layout requires the installed factory in Edit mode.");
        var services = art.building.progression.GetComponent<PrototypeServicesInteraction>();
        var line = art.gameObject.scene.GetRootGameObjects()
            .SelectMany(o => o.GetComponentsInChildren<PrototypeLineController>(true)).Single();
        var geometry = art.transform.Find("Blender environment");
        var rack = art.transform.Find("Facility collision/WarehouseRack_01").GetComponent<BoxCollider>().bounds;
        var counter = geometry.Find("Factory_V29_WarehouseProps").GetComponentsInChildren<Renderer>(true)
            .Single(r => r.name == "Tile_WarehouseProps_102").bounds;
        var pieces = geometry.Find("Factory_V29_InfeedStatic").GetComponentsInChildren<MeshRenderer>(true)
            .Where(r => r.name.StartsWith("Infeed_Request_Console", StringComparison.Ordinal) ||
                        r.name == "Tile_InfeedStatic_020").ToArray();
        var body = pieces.Single(r => r.name == "Infeed_Request_Console.001");
        var tunnel = line.supplyTunnel.GetComponent<BoxCollider>().bounds;
        var target = new Vector3(tunnel.min.x + 1.05f, body.bounds.center.y, tunnel.min.z - body.bounds.extents.z);
        var shift = target - body.bounds.center;
        if (shift.sqrMagnitude > .000001f)
            foreach (var r in pieces) Move(r.transform, r.transform.position + shift);

        var hit = body.GetComponent<BoxCollider>();
        if (hit == null) hit = Undo.AddComponent<BoxCollider>(body.gameObject);
        var mesh = body.GetComponent<MeshFilter>().sharedMesh.bounds;
        Undo.RecordObject(hit, "Align infeed console contact");
        hit.center = mesh.center;
        hit.size = mesh.size;
        hit.isTrigger = true;
        PrefabUtility.RecordPrefabInstancePropertyModifications(hit);
        Undo.RecordObject(line, "Connect infeed console");
        line.infeedConsole = hit;
        EditorUtility.SetDirty(line);

        var desk = services.warehousePost;
        Move(desk, new Vector3(counter.center.x, desk.position.y, counter.min.z - .2f));
        var load = services.supply.warehouseLoadPoint;
        Move(load, new Vector3(rack.min.x + .85f, load.position.y, rack.min.z - 1.8f));
        EditorSceneManager.MarkSceneDirty(art.gameObject.scene);
    }

    static void Move(Transform target, Vector3 position)
    {
        if ((target.position - position).sqrMagnitude < .000001f) return;
        Undo.RecordObject(target, "Align factory service point");
        target.position = position;
        PrefabUtility.RecordPrefabInstancePropertyModifications(target);
    }

    static void DisableReplacedScenery(Scene scene)
    {
        var decor=scene.GetRootGameObjects().Single(t=>t.name=="Decor").transform;
        foreach(var name in new[]{"WarehouseBuilding","Warehouse","Machines","Outbound","Inbound","Safety"})
        {
            var group=decor.Find(name);
            if(group==null)continue;
            Undo.RecordObject(group.gameObject,"Replace legacy visual scenery");
            group.gameObject.SetActive(false);
        }
        // Keep the old mouse target available to InputManager without a 6 m invisible
        // solid box across the newly open warehouse loading point.
        var warehouse=scene.GetRootGameObjects().Single(g=>g.name=="GameObjectGroup").transform.Find("Warehouse");
        if(warehouse!=null && warehouse.TryGetComponent<BoxCollider>(out var target))
        {
            Undo.RecordObject(target,"Keep warehouse input volume walkable");
            target.isTrigger=true;
        }
    }

    [MenuItem("Tools/CarFactory/공장 천장과 조명 적용")]
    public static void FinishInteriorMenu() => Debug.Log(FinishInterior());

    public static string FinishInterior()
    {
        var scene=SceneManager.GetActiveScene();
        if(EditorApplication.isPlayingOrWillChangePlaymode || scene.path!="Assets/Car_Factory/DemoScene/Car_Factory 3.unity")
            throw new InvalidOperationException("Open Car_Factory 3 in Edit Mode.");
        var art=scene.GetRootGameObjects().Single(o=>o.name==ArtRoot).GetComponent<FactoryInteriorArt>();
        FinishInterior(art);
        EditorSceneManager.MarkSceneDirty(scene);
        return "Four insulated roof spans, two original clerestory strips, two shadowless daylight fills.";
    }

    static void FinishInterior(FactoryInteriorArt art)
    {
        var group=art.transform.Find("Roof lining and workshop lighting");
        if(group!=null)
        {
            var old=group;
            art.cutaway=art.cutaway.Where(r=>r!=null && !r.transform.IsChildOf(old)).ToArray();
            Undo.DestroyObjectImmediate(group.gameObject);
        }
        group=Group(art.transform,"Roof lining and workshop lighting");
        Undo.RegisterCreatedObjectUndo(group.gameObject,"Finish factory interior");
        var ignore=group.gameObject.AddComponent<NavMeshModifier>();
        ignore.ignoreFromBuild=true;
        var material=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/Materials/Factory_Wall_Cream_8c287f.mat");
        if(material==null) throw new InvalidOperationException("Missing v29 metal roof material.");
        var renderers=new List<Renderer>(art.cutaway);
        // The Blender overview toggles off the cladding collection. The source truss
        // crowns carry 1.5 m glazed strips at Blender X -8.75 and +30.25.
        void Panel(float left,float right,float leftHeight,float rightHeight)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name="Insulated roof lining";
            var t=go.transform;t.SetParent(group,false);
            t.position=ToWorld(new Vector3((left+right)*.5f,-.5f,(leftHeight+rightHeight)*.5f));
            float width=right-left, rise=rightHeight-leftHeight;
            t.rotation=Quaternion.AngleAxis(Mathf.Atan2(rise,width)*Mathf.Rad2Deg,Vector3.forward);
            t.localScale=new Vector3(Mathf.Sqrt(width*width+rise*rise),.15f,82f);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=material;
            r.shadowCastingMode=ShadowCastingMode.Off;renderers.Add(r);
        }
        Panel(-38f,-9.50f,14.30f,16.16f);
        Panel(-8.00f,16.5f,16.16f,14.30f);
        Panel(16.5f,29.50f,14.30f,16.16f);
        Panel(31.00f,40f,16.16f,14.30f);
        Undo.RecordObject(art,"Connect roof cutaway");
        art.cutaway=renderers.ToArray();
        RenderSettings.ambientMode=AmbientMode.Trilight;
        RenderSettings.ambientSkyColor=new Color(.76f,.80f,.84f);
        RenderSettings.ambientEquatorColor=new Color(.63f,.64f,.65f);
        RenderSettings.ambientGroundColor=new Color(.40f,.39f,.37f);
        void Fill(string name,Vector3 angles,float intensity,Color color)
        {
            var t=Group(group,name);
            var light=t.gameObject.AddComponent<Light>();light.type=LightType.Directional;
            light.color=color;light.intensity=intensity;light.shadows=LightShadows.None;
            t.rotation=Quaternion.Euler(angles);
        }
        Fill("Diffuse high bay fill",new Vector3(48,135,0),.64f,new Color(.91f,.95f,1f));
        Fill("Reflected shop floor fill",new Vector3(-28,305,0),.39f,new Color(1f,.96f,.90f));
        EditorUtility.SetDirty(art);
    }

    // The outfeed FBX contains its guides and winding drum. Fit the matching Blender
    // dock shutter and ribs between those guides; both duplicate mesh references only.
    public static FactoryDispatchShutter InstallDispatchShutter(FactoryInteriorArt art)
    {
        Transform door = art.dispatchDoor;
        if (door.TryGetComponent<FactoryDispatchShutter>(out var existing)) return existing;

        var shutter = FactoryDispatchShutter.Install(art);
        if (shutter == null) throw new InvalidOperationException("Missing v29 dispatch guide or shutter meshes.");
        Undo.RegisterCreatedObjectUndo(shutter.leaf.gameObject, "Install dispatch shutter");
        Undo.RegisterCreatedObjectUndo(shutter, "Install dispatch shutter");
        EditorUtility.SetDirty(shutter);
        return shutter;
    }

    static void SetupPhysics(Transform root,JObject manifest,FactoryInteriorArt art)
    {
        var collision=Group(root,"Facility collision");
        foreach(var entry in manifest["footprints"])
        {
            if(((string)entry["groupId"]).EndsWith("_LOD1",StringComparison.Ordinal))continue;
            Vector3 p=ToWorld(Vec(entry["centerBlender"])), size=Vec(entry["sizeBlender"]);
            var item=Group(collision,(string)entry["id"]);
            item.position=p;
            var box=item.gameObject.AddComponent<BoxCollider>();
            box.size=new Vector3(size.x,size.z,size.y);
            var obstacle=item.gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape=NavMeshObstacleShape.Box;obstacle.size=box.size;obstacle.carving=true;
        }
        // Existing expansion walls govern the playable footprint. At full production the
        // original boundary opens onto the longer route to the actual Blender dispatch door.
        art.dispatchDoor=Group(root,"Dispatch door");
        art.dispatchDoor.position=ToWorld(new Vector3(0,-41.3f,0));
        var connection=Group(collision,"Dispatch threshold");
        float from=art.building.finalMinZ, to=art.dispatchDoor.position.z-6f;
        connection.position=new Vector3(art.dispatchDoor.position.x,Origin.y-.10f,(from+to)*.5f);
        connection.gameObject.AddComponent<BoxCollider>().size=new Vector3(5.5f,.2f,from-to);
        // Outer walls follow v29's as-built shell; openings are clear between the guides.
        void Shell(string name, float x0, float x1, float y0, float y1)
        {
            var piece=Group(collision,name);
            piece.position=ToWorld(new Vector3((x0+x1)*.5f,(y0+y1)*.5f,3f));
            piece.gameObject.AddComponent<BoxCollider>().size=new Vector3(x1-x0,6f,y1-y0);
        }
        Shell("West wall",-38.14f,-37.86f,-41.5f,40.5f);
        Shell("East wall",39.86f,40.14f,-41.5f,40.5f);
        Shell("Dispatch wall left",-38f,-4.1f,-41.64f,-41.36f);
        Shell("Dispatch wall right",4.1f,40f,-41.64f,-41.36f);
        Shell("Receiving wall left",-38f,10.4f,40.36f,40.64f);
        Shell("Receiving wall right",16.6f,40f,40.36f,40.64f);
    }
}

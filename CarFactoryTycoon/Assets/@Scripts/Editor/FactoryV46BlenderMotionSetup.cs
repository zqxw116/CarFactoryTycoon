using System;
using System.Linq;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;

/// <summary>Connects the continued Blender model roles to the existing simulation actuators.</summary>
public static class FactoryV46BlenderMotionSetup
{
    [MenuItem("Tools/CarFactory/V46 Simulation/Bind Blender motion roles")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            throw new InvalidOperationException("The Blender simulation must be in Edit Mode.");
        var scene=SceneManager.GetActiveScene();
        if (scene.path!=FactoryBlenderV46SceneSetup.TargetPath || scene.isDirty)
            throw new InvalidOperationException("Open the saved Blender simulation before binding motion roles.");
        Bind(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Motion binding could not save the new scene.");
    }

    internal static void Bind(Scene scene)
    {
        var owner=scene.GetRootGameObjects().Select(root=>root.GetComponent<FactoryV46Production>()).Single(o=>o);
        var parts=owner.GetComponentsInChildren<Transform>(true);
        if (!parts.Any(t=>t.name=="Return01_SlidingFixed"))
            throw new InvalidOperationException("Import the Blender Return01 guides and source motion roles first.");
        ValidatePivot(owner.testHangerNearJaw,new Vector3(57.4f,2.26f,.331f));
        ValidatePivot(owner.testHangerFarJaw,new Vector3(57.4f,2.26f,-2.331f));
        owner.testHangerNearJaw.SetParent(owner.testHanger,true);
        owner.testHangerFarJaw.SetParent(owner.testHanger,true);
        BindSharedHangerJaws(owner);
        owner.northLeftOpen.gameObject.SetActive(false);
        owner.northRightOpen.gameObject.SetActive(false);

        BindShutterSafety(owner);
        BindRobotDocks(scene);
    }

    internal static void BindSharedHangerJaws(FactoryV46Production owner)
    {
        BindSide(owner.testHangerNearJaw, owner.northLeftJaw, owner.northLeftOpen, 36.331f);
        BindSide(owner.testHangerFarJaw, owner.northRightJaw, owner.northRightOpen, 33.669f);

        void BindSide(Transform canonical, Transform closed, Transform open, float z)
        {
            var source = canonical.GetComponentsInChildren<MeshFilter>(true).Single();
            var material = source.GetComponent<MeshRenderer>().sharedMaterials;
            if (!source.sharedMesh || material.Length != source.sharedMesh.subMeshCount)
                throw new InvalidOperationException("The matched hanger jaw source is incomplete.");

            foreach (var upper in new[] {closed, open})
            {
                var visual = upper.GetComponentsInChildren<MeshFilter>(true).Single();
                if (!visual.sharedMesh || visual.sharedMesh.vertexCount != source.sharedMesh.vertexCount ||
                    visual.sharedMesh.subMeshCount != source.sharedMesh.subMeshCount ||
                    (visual.sharedMesh.bounds.size-source.sharedMesh.bounds.size).sqrMagnitude>1e-10f)
                    throw new InvalidOperationException("The published north hanger differs from its common jaw source.");
                var renderer = visual.GetComponent<MeshRenderer>();
                Undo.RecordObjects(new UnityEngine.Object[] {upper, visual, renderer}, "Bind shared hanger jaw");
                // Closed grip uses the same chassis-relative datum on both levels.
                float opening = upper==open ? Mathf.Sign(z-35f)*.42f : 0f;
                upper.position = new Vector3(57f,10.42933f,z+opening);
                visual.sharedMesh = source.sharedMesh;
                renderer.sharedMaterials = material;
            }
        }
    }

    const string MachineryPath =
        "Assets/@Resource/Models/Factory/Factory_V46_BlenderSource/Factory_V46_Source_Machinery.fbx";
    const string EnvironmentPath =
        "Assets/@Resource/Models/Factory/Factory_V46_BlenderSource/Factory_V46_Source_Environment.fbx";

    [MenuItem("Tools/CarFactory/V46 Simulation/Refresh shutter safety covers")]
    public static void ApplyShutterSafety()
    {
        var scene=SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
            scene.path!=FactoryBlenderV46SceneSetup.TargetPath || scene.isDirty)
            throw new InvalidOperationException("Open the saved Blender simulation in Edit Mode before refreshing shutters.");
        var owner=scene.GetRootGameObjects().Select(root=>root.GetComponent<FactoryV46Production>()).Single(o=>o);
        BindShutterSafety(owner);
        RefreshNorthSlab(owner,scene);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Shutter bindings could not save the Blender simulation.");
    }

    static void BindShutterSafety(FactoryV46Production owner)
    {
        var source=AssetDatabase.LoadAssetAtPath<GameObject>(MachineryPath);
        if (!source) throw new InvalidOperationException("The revised Blender machinery FBX is missing.");
        var roles=source.GetComponentsInChildren<Transform>(true).ToLookup(t=>t.name);
        var runtime=owner.GetComponentsInChildren<Transform>(true).ToLookup(t=>t.name);
        if (runtime["Receiver03_SlidingFixed"].Count()!=1)
            throw new InvalidOperationException("Import the authored Receiver03 shutter side guides first.");

        InstallSideGuides(runtime,roles);
        var production=new SerializedObject(owner);
        var discharge=(FactoryReturn07Shutter)production.FindProperty("return07Shutter").objectReferenceValue;
        if (!discharge || !discharge.IsBound)
            throw new InvalidOperationException("The existing Return07 table interlock is missing.");
        PairAssembly("Return 07 Shutters",owner.dischargeCover,owner.dischargeFarCover);
        var loaded=discharge.LoadedTablePosition;
        var parked=discharge.ParkedTablePosition;
        BindPair(discharge,"Return07",owner.dischargeCover,owner.dischargeFarCover,owner.dischargeTable,loaded,parked,roles);
        production.FindProperty("return01Shutter").objectReferenceValue=
            BindLiftPair("Return01","Return 01 Shutters",owner.entryNearCover,owner.entryFarCover,owner.entryCarrier,owner.entry.position.y,-1.62f,roles);
        production.FindProperty("receiver03Shutter").objectReferenceValue=
            BindLiftPair("Receiver03","Receiver 03 Shutters",owner.riseNearCover,owner.riseFarCover,owner.riseCarrier,
                owner.dollyRise.position.y,owner.dollyRise.position.y-.77f,roles);
        production.FindProperty("sideSupplyShutter").objectReferenceValue=
            BindLiftPair("SideSupply04","Side Supply 04 Shutters",owner.sideNearCover,owner.sideFarCover,owner.sideLift,
                owner.sideStart.position.y,owner.sideStart.position.y-.77f,roles);
        // The production carrier is a pooled runtime copy of these source parts.
        owner.dollyPlate.gameObject.SetActive(false);
        owner.dollyRaised.gameObject.SetActive(false);
        owner.dollyFlush.gameObject.SetActive(false);
        production.ApplyModifiedPropertiesWithoutUndo();
    }

    static void PairAssembly(string name,Transform near,Transform far)
    {
        if (near.parent && near.parent==far.parent && near.parent.name==name) return;
        if (!near.parent || near.parent!=far.parent)
            throw new InvalidOperationException("Expected two sibling source shutter pivots for "+name);
        var group=new GameObject(name).transform;
        group.SetParent(near.parent,false);
        near.SetParent(group,true);
        far.SetParent(group,true);
    }

    static void InstallSideGuides(ILookup<string,Transform> runtime,ILookup<string,Transform> roles)
    {
        const string role="SideSupply04_SlidingFixed";
        if (runtime[role].Any()) return;
        var source=roles[role].Single();
        // These are sibling source roles with the same calibrated FBX coordinate frame.
        var reference=runtime["Receiver03_SlidingFixed"].Single();
        var group=new GameObject(role).transform;
        group.SetParent(reference.parent,false);
        group.localPosition=source.localPosition;
        group.localRotation=reference.localRotation;
        group.localScale=reference.localScale;
        group.position=new Vector3(57f,-.41f,39.9f);
        foreach (var f in source.GetComponentsInChildren<MeshFilter>(true))
        {
            var copy=new GameObject(f.name,typeof(MeshFilter),typeof(MeshRenderer));
            copy.transform.SetParent(group,false);
            copy.transform.localPosition=f.transform.localPosition;
            copy.transform.localRotation=f.transform.localRotation;
            copy.transform.localScale=f.transform.localScale;
            copy.GetComponent<MeshFilter>().sharedMesh=f.sharedMesh;
            copy.GetComponent<MeshRenderer>().sharedMaterials=f.GetComponent<MeshRenderer>().sharedMaterials;
        }
    }

    static void RefreshNorthSlab(FactoryV46Production owner,Scene scene)
    {
        foreach (var obsolete in owner.GetComponentsInChildren<Transform>(true).Where(t=>
            t.name=="NorthDrop_IndexedTurntable" || t.name=="NorthDrop_FixedBelowFloor").ToArray())
        {
            if (obsolete.GetComponentsInChildren<Component>(true).Any(c=>
                c && c is not Transform && c is not MeshFilter && c is not MeshRenderer))
                throw new InvalidOperationException("Retired north carriage geometry still owns gameplay components: "+obsolete.name);
            UnityEngine.Object.DestroyImmediate(obsolete.gameObject);
        }

        var floor=owner.floors.OfType<MeshCollider>().Single(c=>c.name=="FloorSlabAndAprons_002_Floor");
        var surface=floor.GetComponent<MeshFilter>();
        var slabSource=AssetDatabase.LoadAssetAtPath<GameObject>(EnvironmentPath).GetComponentsInChildren<MeshFilter>(true)
            .Single(m=>m.name==surface.name && m.transform.parent.name=="FloorSlabAndAprons");
        RebindVisual(surface,slabSource);
        var machinery=AssetDatabase.LoadAssetAtPath<GameObject>(MachineryPath);
        var shaft=owner.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="SideSupply04_Fixed");
        var shaftSource=machinery.GetComponentsInChildren<Transform>(true).Single(t=>t.name==shaft.name);
        var shaftMeshes=shaftSource.GetComponentsInChildren<MeshFilter>(true).ToDictionary(f=>f.name);
        foreach (var liner in shaft.GetComponentsInChildren<MeshFilter>(true))
            RebindVisual(liner,shaftMeshes[liner.name]);
        var deckSource=machinery.GetComponentsInChildren<Transform>(true).Single(t=>t.name==owner.loadingTable.name);
        var deckMeshes=deckSource.GetComponentsInChildren<MeshFilter>(true).ToDictionary(f=>f.name);
        foreach (var deck in owner.loadingTable.GetComponentsInChildren<MeshFilter>(true))
            RebindVisual(deck,deckMeshes[deck.name]);
        var collision=FactoryBlenderV46SceneSetup.CorrectFloorWinding(surface);
        floor.sharedMesh=null;
        floor.sharedMesh=collision;
        Physics.SyncTransforms();
        bool Supports(float x,float z,float y) => floor.Raycast(
            new Ray(new Vector3(x,1.2f,z),Vector3.down),out var hit,3f) && Mathf.Abs(hit.point.y-y)<.012f;
        if (!Supports(57f,35f,-.72f) || !Supports(54.42f,35f,-.53f) ||
            !Supports(54.1f,35f,-.41f) || !Supports(59.9f,35f,-.41f) ||
            floor.Raycast(new Ray(new Vector3(57f,1.2f,39.9f),Vector3.down),out _,3f))
            throw new InvalidOperationException("Expected the recessed main lift, supported rim and independent open side shaft.");
        var expansion=scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<FactoryExpansion>(true)).Single();
        if (expansion.floor != surface || expansion.floorCollider)
            throw new InvalidOperationException("The dedicated Blender slab must keep its independent corrected contact mesh.");
        expansion.finishedFloor=surface.sharedMesh;
        var navigation=scene.GetRootGameObjects().SelectMany(t=>t.GetComponentsInChildren<NavMeshSurface>(true)).Single();
        FactoryBlenderV46SceneSetup.BakeWorkerNavigation(navigation);
    }

    static void RebindVisual(MeshFilter target,MeshFilter source)
    {
        target.sharedMesh=source.sharedMesh;
        target.GetComponent<MeshRenderer>().sharedMaterials=source.GetComponent<MeshRenderer>().sharedMaterials;
    }

    static FactoryReturn07Shutter BindLiftPair(string station,string groupName,Transform near,Transform far,Transform table,
        float loadedY,float parkedY,ILookup<string,Transform> roles)
    {
        PairAssembly(groupName,near,far);
        var shutter=near.GetComponent<FactoryReturn07Shutter>();
        if (!shutter) shutter=near.gameObject.AddComponent<FactoryReturn07Shutter>();
        var loaded=table.position;
        loaded.y=loadedY;
        var parked=loaded;
        parked.y=parkedY;
        BindPair(shutter,station,near,far,table,loaded,parked,roles);
        return shutter;
    }

    static void BindPair(FactoryReturn07Shutter shutter,string station,Transform near,Transform far,Transform table,
        Vector3 loaded,Vector3 parked,ILookup<string,Transform> roles)
    {
        var setup=new SerializedObject(shutter);
        BindCurtain(setup,"near",station,near,roles[station+"_NearHingedShutter"].Single(),Vector3.back);
        BindCurtain(setup,"far",station,far,roles[station+"_FarHingedShutter"].Single(),Vector3.forward);
        // The saved textures already contain the physical slat repeats and both
        // halves of the marking. The material block clips this UV with each leaf.
        setup.FindProperty("lengthRepeats").floatValue=1f;
        setup.FindProperty("slatRepeats").floatValue=1f;
        setup.FindProperty("table").objectReferenceValue=table;
        setup.FindProperty("loadedTableLocal").vector3Value=table.parent.InverseTransformPoint(loaded);
        setup.FindProperty("parkedTableLocal").vector3Value=table.parent.InverseTransformPoint(parked);
        setup.ApplyModifiedPropertiesWithoutUndo();
        table.position=parked;
        if (!shutter.IsBound) throw new InvalidOperationException(station+" paired curtain contacts or lift table are missing.");
        shutter.SetOpening(0f);
    }

    // Contact samples from the authored A V7/R3 fastening review. Match against
    // the current spline and real part hierarchy before serializing any dock.
    static readonly Dictionary<PartType,Vector3> validatedRobotContacts = new()
    {
        {PartType.Engine_22,new Vector3(41.54f,.913f,35.139f)},
        {PartType.FrontDoor_Left_34,new Vector3(49.510f,.925f,27.006f)},
        {PartType.Wheel_FrontLeft_43,new Vector3(43.995f,.381f,15.986f)},
        {PartType.FrontLight_Left_63,new Vector3(36.720f,.897f,8.669f)},
        {PartType.BehindLight_LeftBig_66,new Vector3(42.968f,1.044f,8.744f)},
        {PartType.BehindLight_LeftSmall_67,new Vector3(49.516f,.635f,8.765f)},
        {PartType.BehindLight_RightSmall_68,new Vector3(52.454f,.587f,7.235f)},
        {PartType.Bumper2_69,new Vector3(57.15f,.848f,8.000f)}
    };

    static void BindRobotDocks(Scene scene)
    {
        var progression=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<ProductionProgression>(true)).Single();
        var profile=progression.authoringProfile;
        var car=profile.FindVehicle(profile.defaultVehicleId).prefab;
        var spline=progression.mainSpline;
        var robots=progression.processes.SelectMany(entry=>entry.robots??Array.Empty<StationController>()).Where(r=>r).Distinct().ToArray();
        foreach (var reference in validatedRobotContacts)
        {
            var part=car.GetComponentsInChildren<AssemblyPart>(true).Single(p=>p.myType==reference.Key);
            var robot=robots.Single(r=>r.targetPartType==reference.Key);
            var grip=ProcessPartGrip.Find(progression,part.myType,profile.defaultVehicleId);
            var local=ProcessPartGrip.RobotLocal(grip,ProcessPartGrip.SourceScale(progression,part.myType),part.transform.lossyScale);
            var fitted=ProcessPartGrip.Contact(part.AttachmentWorldPosition,part.AttachmentWorldRotation,part.transform.lossyScale,local);
            var relative=Vector3.Scale(car.transform.InverseTransformPoint(fitted),car.transform.lossyScale);
            Vector3 Contact(float t)
            {
                spline.Evaluate(t,out var pos,out var forward,out var up);
                return (Vector3)pos+Quaternion.LookRotation(forward,up)*relative;
            }
            float nearest=0f,error=float.PositiveInfinity;
            const int samples=2048;
            for (int sample=1;sample<samples;sample++)
            {
                float t=sample/(float)samples;
                float distance=(Contact(t)-reference.Value).sqrMagnitude;
                if (distance>=error) continue;
                nearest=t; error=distance;
            }
            float left=Mathf.Max(0f,nearest-1f/samples),right=Mathf.Min(1f,nearest+1f/samples);
            for (int i=0;i<18;i++)
            {
                float a=Mathf.Lerp(left,right,1f/3f), b=Mathf.Lerp(left,right,2f/3f);
                if ((Contact(a)-reference.Value).sqrMagnitude<(Contact(b)-reference.Value).sqrMagnitude) right=b;
                else left=a;
            }
            nearest=(left+right)*.5f;
            var point=Contact(nearest);
            if (!robot.robotArm.TryGetReach(out var origin,out float radius) || Vector3.Distance(point,reference.Value)>.13f)
                throw new InvalidOperationException($"The calibrated contact for {part.myType} is outside the current spline: {point:F3} vs {reference.Value:F3}.");
            var serialized=new SerializedObject(robot);
            serialized.FindProperty("blenderScenarioDockProgress").floatValue=nearest;
            // Engine follows the dashboard stop. Move its fitted rig, not the
            // worker's dock or the stock slot, into range of that next stopping point.
            serialized.FindProperty("blenderScenarioMountTrim").vector3Value=
                part.myType==PartType.Engine_22 ? new Vector3(0f,0f,-.40f) : Vector3.zero;
            // Actual press-plate triangles were 20.84 mm from the staged engine.
            // This target is in ready-slot axes and does not alter the fitted car pose.
            serialized.FindProperty("blenderScenarioPickupTrim").vector3Value=
                part.myType==PartType.Engine_22 ? new Vector3(-.021f,-.011f,0f) : Vector3.zero;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            // WheelProcessMigration and the vehicle profile reposition rigs in Play.
            Debug.Log($"Blender robot dock {part.myType}: {nearest:F7}, contact {point:F3}, pre-migration reach {Vector3.Distance(point,origin):F3}/{radius:F3}m",robot);
        }
    }

    static void ValidatePivot(Transform part,Vector3 position)
    {
        if (!part || Vector3.Distance(part.position,position)>.035f)
            throw new InvalidOperationException($"Blender jaw pivot does not match {position:F3}: {part?.name} at {part?.position}");
    }

    static void BindCurtain(SerializedObject target,string side,string station,Transform root,Transform source,Vector3 forward)
    {
        var renderer=root.GetComponentsInChildren<MeshRenderer>(true).Single();
        var filter=renderer.GetComponent<MeshFilter>();
        var input=source.GetComponentsInChildren<MeshFilter>(true).Single();
        var material=input.GetComponent<MeshRenderer>().sharedMaterial;
        if (!material || material.GetTexture("_BaseMap")==null || material.GetTexture("_BumpMap")==null ||
            material.GetTextureScale("_BaseMap")!=Vector2.one)
            throw new InvalidOperationException(station+" "+side+" is missing its normalized safety finish.");

        // Convert from the canonical FBX, including when this leaf already has
        // a separately serialized travel mesh from an earlier binding.
        var authored=root.localToWorldMatrix*source.worldToLocalMatrix*input.transform.localToWorldMatrix;
        var sourceBounds=input.sharedMesh.bounds;
        var worldCenter=authored.MultiplyPoint3x4(sourceBounds.center);
        var rotation=Quaternion.LookRotation(forward,Vector3.up);
        var toTravel=Matrix4x4.TRS(worldCenter,rotation,Vector3.one).inverse*authored;
        filter.sharedMesh=FactoryBlenderV46SceneSetup.ShutterTravelMesh(input.sharedMesh,toTravel,side,station);
        renderer.sharedMaterials=input.GetComponent<MeshRenderer>().sharedMaterials;
        var leaf=filter.transform;
        leaf.SetPositionAndRotation(worldCenter,rotation);
        leaf.localScale=Vector3.one;
        var global=leaf.lossyScale;
        leaf.localScale=new Vector3(1f/global.x,1f/global.y,1f/global.z);
        foreach (var collider in leaf.GetComponents<MeshCollider>()) UnityEngine.Object.DestroyImmediate(collider);
        var contact=leaf.GetComponent<BoxCollider>();
        if (!contact) contact=leaf.gameObject.AddComponent<BoxCollider>();
        var shape=filter.sharedMesh.bounds;
        contact.center=shape.center;
        contact.size=shape.size;
        var properties=target.FindProperty(side);
        properties.FindPropertyRelative("mesh").objectReferenceValue=renderer;
        properties.FindPropertyRelative("contact").objectReferenceValue=contact;
        properties.FindPropertyRelative("closedPosition").vector3Value=leaf.localPosition;
        properties.FindPropertyRelative("closedScale").vector3Value=leaf.localScale;
        var fullTravel = station == "SideSupply04";
        properties.FindPropertyRelative("clipAtGuide").boolValue=fullTravel;
        var stroke = fullTravel ? shape.size.z : shape.extents.z;
        properties.FindPropertyRelative("slideToGuide").vector3Value=leaf.parent.InverseTransformVector(-forward*stroke);
    }
}

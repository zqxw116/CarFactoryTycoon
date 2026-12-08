using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Unity.Collections;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;
using Unity.Splines.Examples;
using UObject = UnityEngine.Object;

public static class FactoryBlenderV46SceneSetup
{
    public const string TargetPath = "Assets/Car_Factory/DemoScene/Factory_Simulation_Blender_V46.unity";
    const string DonorPath = "Assets/Car_Factory/DemoScene/Factory_Simulation_V46.unity";
    public const string ArtPath = "Assets/@Resource/Models/Factory/Factory_V46_BlenderSource";
    const string Menu = "Tools/CarFactory/V46 Simulation/Create Blender-source scene";

    [MenuItem(Menu)]
    static void BuildNew() => Debug.Log(Build());

    public static string Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            throw new InvalidOperationException("Use Unity Edit Mode.");
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty)
                throw new InvalidOperationException("Keep the open scene draft before creating the factory scene.");
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TargetPath))
            throw new InvalidOperationException("The Blender-source simulation already exists.");
        var manifest = JObject.Parse(File.ReadAllText(ArtPath + "/Factory_V46_Source_Layout.json"));
        typeof(FactoryBlenderV46SceneSetup).Assembly.GetType("FactoryBlenderSourceMaterials")?
            .GetMethod("Apply",Type.EmptyTypes)?.Invoke(null,null);
        var donor = SceneManager.GetSceneByPath(DonorPath);
        bool openedDonor = !donor.IsValid() || !donor.isLoaded;
        if (openedDonor) donor = EditorSceneManager.OpenScene(DonorPath, OpenSceneMode.Additive);
        SceneManager.SetActiveScene(donor);
        var rendering = new EnvironmentSettings();
        var target = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        target.name = "Factory_Simulation_Blender_V46";
        SceneManager.SetActiveScene(target);
        try
        {
            var install = new Installation(donor, target, manifest);
            install.ImportArt();
            rendering.Apply();
            install.InstallRuntime();
            FactoryV46BlenderMotionSetup.Bind(target);
            EditorSceneManager.CloseScene(donor, true);
            install.BakeNavigation();
            EditorSceneManager.MarkSceneDirty(target);
            string result = install.Verify();
            if (!EditorSceneManager.SaveScene(target, TargetPath)) throw new InvalidOperationException("New Blender-source scene was not saved.");
            var reopened = EditorSceneManager.OpenScene(TargetPath, OpenSceneMode.Single);
            return result + $" reopened={reopened.path} clean={!reopened.isDirty}";
        }
        catch
        {
            if (!SceneManager.GetSceneByPath(DonorPath).isLoaded && SceneManager.sceneCount == 1)
                EditorSceneManager.OpenScene(DonorPath, OpenSceneMode.Additive);
            if (target.IsValid() && target.isLoaded) EditorSceneManager.CloseScene(target, true);
            if (openedDonor && donor.IsValid() && donor.isLoaded) EditorSceneManager.CloseScene(donor, true);
            throw;
        }
    }

    sealed class Installation
    {
        readonly Scene donor, target;
        readonly JObject source;
        readonly Dictionary<UObject,UObject> twins = new();
        readonly Dictionary<string, Transform> roles = new(StringComparer.Ordinal);
        readonly List<Component> copied = new();
        readonly List<string> dropped = new();
        Transform artwork, installation, facilities, mechanisms;
        FactoryInteriorArt priorArt, art;
        FactoryV46Production previous, production;
        ProductionProgression progression;
        NavMeshSurface navigation;
        MeshFilter mainFloor;
        int importedRenderers;

        public Installation(Scene from, Scene into, JObject source)
        {
            donor = from;
            target = into;
            this.source = source;
        }

        Transform Root(string name) => donor.GetRootGameObjects().Single(g => g.name == name).transform;
        Transform Role(string name) => roles.TryGetValue(name,out var role) ? role :
            throw new InvalidOperationException("Missing Blender role " + name);
        static Transform Group(Transform parent,string label)
        {
            var group = new GameObject(label).transform;
            if (parent) group.SetParent(parent,false);
            return group;
        }

        public void ImportArt()
        {
            artwork = Group(null,"Blender Factory");
            var origin = Vector(source["registration"]["unity_origin"]);
            foreach (var file in source["fbx"])
            {
                string name = (string)file["file"];
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ArtPath + "/" + name);
                if (!asset) throw new InvalidOperationException("Missing Blender model " + name);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset,artwork);
                Align(instance.transform, origin);
                var groups = instance.GetComponentsInChildren<Transform>(true).ToLookup(t => t.name);
                foreach (var item in (JObject)file["nodes"])
                {
                    var real = groups[item.Key].Single();
                    var pivot = item.Value["pivot_unity_m"];
                    if (pivot != null && Vector3.Distance(real.position,Vector(pivot)) > .02f)
                        throw new InvalidOperationException($"{name}/{item.Key}: source pivot {real.position:F3} differs from {Vector(pivot):F3}");
                    roles.Add(item.Key, real);
                }
                importedRenderers += instance.GetComponentsInChildren<MeshRenderer>(true).Length;
                if (name.Contains("Machinery"))
                    PrefabUtility.UnpackPrefabInstance(instance,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            }
            if (roles.Count < 40 || importedRenderers < 200)
                throw new InvalidOperationException("Incomplete Blender export.");
        }

        public void InstallRuntime()
        {
            installation = Group(null,"Production systems");
            installation.gameObject.SetActive(false);
            mechanisms = Group(artwork,"Production mechanisms");
            facilities = Group(artwork,"Facility collision");
            priorArt = Root("Factory Interior v46").GetComponent<FactoryInteriorArt>();
            previous = priorArt.GetComponent<FactoryV46Production>();
            var old = Root("ProductionProgression").GetComponent<ProductionProgression>();
            progression = Shell(old.transform, installation, false).GetComponent<ProductionProgression>();
            art = (FactoryInteriorArt)CopyComponent(priorArt, artwork.gameObject);
            production = (FactoryV46Production)CopyComponent(previous, artwork.gameObject);
            twins[priorArt.transform] = artwork;
            twins[priorArt.gameObject] = artwork.gameObject;

            // Core behaviour and the three real player/vehicle controls only.
            foreach (string root in new[] {"InitManager","InputManager","CarSpawner","CameraController","Main Camera",
                "Directional Light","Navigation","SupplyManager","SupplyWorker_01","WorkerGaugeCanvas","FactoryPlayer","Vehicle Environment Reflection","Vehicle Rendering Tone"})
                CopyTree(Root(root), installation);
            CopyTree(Root("DepartureStation"), installation, keep: KeepNoRenderers);
            navigation = ((Transform)twins[Root("Navigation")]).GetComponent<NavMeshSurface>();
            navigation.RemoveData();
            navigation.navMeshData = null;

            var spline = Root("MainSpline");
            var line = Shell(spline,installation,false);
            DiscardComponents(line.gameObject, c => c is Renderer || c is MeshFilter || c is CreateSplineMesh);
            twins[Root("KenneyConveyor").gameObject] = null;
            twins[Root("KenneyConveyor")] = null;
            var operationalActors = Group(installation,"Actors and stock");
            var group = Shell(Root("GameObjectGroup"), operationalActors, false);
            CopyTree(Root("GameObjectGroup").Find("WorkerGroup"),group);
            CopyTree(Root("GameObjectGroup").Find("Warehouse"),group,keep: KeepNoRenderers);
            foreach (var record in old.processes)
            {
                if (record.humanStation)
                    CopyTree(record.humanStation.transform, Ancestors(record.humanStation.transform.parent, installation), keep: IsWorkerRenderer);
                if (record.robots != null) foreach (var robot in record.robots)
                    if (robot) CopyTree(robot.transform,Ancestors(robot.transform.parent, installation));
                if (record.wheel)
                    CopyTree(record.wheel.transform,Ancestors(record.wheel.transform.parent,installation),keep: IsWorkerRenderer);
            }
            CopyTree(Root("PrototypePartStacks"),operationalActors, keep: KeepNoRenderers, removePreviewStock: true);
            var stations = new[] {"LineSpeedLever","FactoryHiringPosts","PrototypeSupplyDesk","PrototypeFuelDesk"};
            foreach (var key in stations) CopyTree(old.transform.Find(key),progression.transform,keep: KeepNoRenderers);
            var oldLine = old.GetComponent<PrototypeLineController>();
            if (oldLine.supplyTunnel)
                CopyTree(oldLine.supplyTunnel.transform,mechanisms,keep: KeepNoRenderers);
            CopyTree(Root("FuelStation"),installation, keep:r => r is LineRenderer || IsWorkerRenderer(r) ||
                IsUnder(r.transform,"AutomaticFuelArm"));
            // Keep the interaction volumes, independent of the visible guard geometry from Blender.
            var safety = Group(installation,"Player safety volumes");
            foreach (Transform child in Root("PrototypeSafety"))
                if (child.name == "Reject")
                    CopyTree(child,safety,keep:KeepNoRenderers);

            BindArt();
            PatchReferences();
            var expansion = progression.GetComponent<FactoryExpansion>();
            expansion.progression = progression;
            expansion.floor = mainFloor;
            expansion.finishedFloor = mainFloor.sharedMesh;
            expansion.floorCollider = null;
            expansion.walls = Array.Empty<Transform>();
            expansion.wallCaps = Array.Empty<Transform>();
            expansion.props = Array.Empty<FactoryExpansion.Prop>();
            expansion.futureArea = null;
            expansion.authoredDispatchDoor = art.dispatchDoor;
            art.building = expansion;
            art.rows = Array.Empty<GameObject>();
            var services = progression.GetComponent<PrototypeServicesInteraction>();
            if (!services || !services.fuel || !services.supply)
                throw new InvalidOperationException("Missing warehouse/fuel runtime services.");
            BindFuel(services.fuel);
            production.ConfigureInfeed(progression.mainSpline, progression.authoringProfile);
            var infeed = (Vector3)progression.mainSpline.EvaluatePosition(production.IncomingProgress);
            var outfeed = (Vector3)progression.mainSpline.EvaluatePosition(production.DeliveryProgress);
            if (Vector3.Distance(infeed,production.feedLanding.position) > .09f ||
                Vector3.Distance(outfeed,production.entry.position) > .09f)
                throw new InvalidOperationException($"{infeed} / {outfeed}: functional spline does not meet source lifts.");
            installation.gameObject.SetActive(true);
            Debug.Log("BLENDER_V46_OPTIONAL_DONOR_REFS " + string.Join("\n",dropped.Distinct()));
        }

        void BindArt()
        {
            // Transfer pivots, stock-contact points and machine colliders, never the
            // donor building, static surfaces or signs. Both worlds share a measured origin.
            var anchorRoot = previous.transform.Find("V46 layout/Production anchors");
            if (!anchorRoot) throw new InvalidOperationException("Production metric anchors are missing.");
            CopyTree(anchorRoot, mechanisms, keep:KeepNoRenderers);
            var oldFinish = previous.finishing.transform;
            var finish = Group(mechanisms,"Final inspection and dispatch");
            Register(oldFinish,finish);
            foreach (var role in roles)
            {
                var old = previous.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == role.Key);
                if (old) Register(old,role.Value);
            }
            var firstReturnTable = Role("Return01_Table");
            firstReturnTable.position = new Vector3(firstReturnTable.position.x,-1.62f,firstReturnTable.position.z);
            foreach (string key in new[] {"feedStart","feedBend","feedReturn","feedTop","feedLanding","sideStart","sideTop",
                "entry","wheelTest","dollyRise","waterTest","scanner","reject","discharge","fuelStop","returnRollers","testTrack"})
                EnsureHandle(previous,key);
            var hang = Shell(previous.hanger,mechanisms,false);
            foreach (string key in new[] {"NorthHanger_Bogie","NorthHanger_LeftJaw_Closed","NorthHanger_RightJaw_Closed",
                "NorthHanger_LeftJaw_Open","NorthHanger_RightJaw_Open"})
                Role(key).SetParent(hang,true);
            hang.gameObject.SetActive(false);

            var belt = Group(finish,"Split wheel test belts");
            Role("Wheel02_LeftBelt").SetParent(belt,true);
            Role("Wheel02_RightBelt").SetParent(belt,true);
            if (priorArt.driveDeck) Register(priorArt.driveDeck.transform,belt);
            art.waterBooth = Role("Water04_Booth").gameObject;
            art.driveFrame = Role("Wheel02_Fixed").gameObject;
            art.driveDeck = belt.gameObject;
            art.scanner = Role("Fastener05_Scan").gameObject;
            art.intermediateScanner = null;
            art.cutaway = roles.Where(kv => kv.Key == "SourceRoofAndSteel" || kv.Key == "SourceWalls" ||
                    kv.Key.EndsWith("WallShell") || kv.Key.EndsWith("WallGlazing"))
                .SelectMany(kv => kv.Value.GetComponentsInChildren<Renderer>(true)).Distinct().ToArray();

            foreach (var key in new[] {"Forklift_Supply","Forklift_Dock"})
                CopyTree(priorArt.transform.Find("Facility collision/" + key),facilities,keep:KeepNoRenderers);
            var trucks = Group(artwork,"Fitted logistics actors");
            var oldTransforms = priorArt.GetComponentsInChildren<Transform>(true);
            foreach (var prefix in new[] {"Forklift_drive.","Receiving_Forklift_parked."})
            {
                var truck = oldTransforms.Single(t => t.name.StartsWith(prefix,StringComparison.Ordinal));
                CopyTree(truck,trucks);
            }
            var stock = oldTransforms.Single(t => t.name == "Warehouse stock contact points");
            CopyTree(stock,facilities,keep:r => r.GetComponentInParent<FactoryV46RackSlot>(true));
            foreach (var rack in roles.Where(p => p.Key.StartsWith("RackGroup_",StringComparison.Ordinal)))
                foreach (var filter in rack.Value.GetComponentsInChildren<MeshFilter>()) MeshContact(filter);

            foreach (var wall in roles.Where(p => p.Key.EndsWith("WallShell",StringComparison.Ordinal)))
                foreach (var filter in wall.Value.GetComponentsInChildren<MeshFilter>()) MeshContact(filter);
            var floors = new List<Collider>();
            var sourceFloors = Role("FloorSlabAndAprons").GetComponentsInChildren<MeshFilter>().ToArray();
            foreach (var floor in sourceFloors)
            {
                var collider = MeshContact(floor);
                floor.gameObject.AddComponent<ForkliftDrivableFloor>();
                floors.Add(collider);
                if (floor.name.EndsWith("_002_Floor",StringComparison.Ordinal))
                {
                    mainFloor = floor;
                    collider.sharedMesh = CorrectFloorWinding(floor);
                }
            }
            if (!mainFloor) throw new InvalidOperationException("Source slab is missing.");
            if (roles.TryGetValue("ReceivingYardSurfaces",out var yard))
                {
                    foreach (var id in new[]{5,6,7,8,9,10,11,12,13,24,26})
                    {
                        var filter = yard.GetComponentsInChildren<MeshFilter>().Single(mesh=>mesh.name=="ReceivingYardSurfaces_Tile"+id.ToString("000"));
                        floors.Add(MeshContact(filter));
                        filter.gameObject.AddComponent<ForkliftDrivableFloor>();
                    }
                }
            production.floors = floors.ToArray();
            var oldFloors = previous.floors;
            foreach (var collider in oldFloors)
            {
                if (!collider) continue;
                var match = floors.FirstOrDefault(c => c.name == collider.name);
                if (match) twins[collider] = match;
            }

            // The old lift covers are retained as source art roles, with real walk contact.
            foreach (string role in new[] {"Return01_NearHingedShutter","Return01_FarHingedShutter",
                "Receiver03_NearHingedShutter","Receiver03_FarHingedShutter",
                "SideSupply04_NearHingedShutter","SideSupply04_FarHingedShutter"})
                foreach (var filter in Role(role).GetComponentsInChildren<MeshFilter>()) MeshContact(filter);

            BindDispatch();
            BindReceiving();
            BindReturn07();
        }

        void BindDispatch()
        {
            var original = priorArt.dispatchDoor;
            var door = Shell(original, artwork, false);
            var leaf = Shell(original.Find("Dispatch shutter leaf"),door,false);
            Role("ExitDoor_Rollup").SetParent(leaf,true);
            Role("ExitDoor_Fixed").SetParent(door,true);
            art.dispatchDoor = door;
        }

        void BindReceiving()
        {
            var inbound = Role("NorthReceivingDoor01_Leaf");
            var outbound = Role("NorthReceivingDoor02_Leaf");
            Transform center;
            if (!roles.TryGetValue("NorthCenterGateLeaf",out center))
            {
                center = UObject.Instantiate(inbound.gameObject,inbound.parent,true).transform;
                center.name = "Vehicle transfer gate leaf";
                center.position = new Vector3(previous.receivingLeaves[0].position.x, inbound.position.y,Role("NorthCenterGateFixed").position.z);
            }
            production.receivingLeaves = new[] {center,inbound,outbound};
            for (int i = 0; i < production.receivingLeaves.Length; i++)
            {
                var leaf = production.receivingLeaves[i];
                Register(previous.receivingLeaves[i],leaf);
                var b = leaf.GetComponentsInChildren<Renderer>().Aggregate(new Bounds(),(bounds,r) =>
                {
                    if (bounds.size == Vector3.zero) return r.bounds;
                    bounds.Encapsulate(r.bounds); return bounds;
                });
                var contact = leaf.gameObject.AddComponent<BoxCollider>();
                contact.center = leaf.InverseTransformPoint(b.center);
                var size = leaf.InverseTransformVector(b.size);
                contact.size = new Vector3(Mathf.Abs(size.x),Mathf.Abs(size.y),Mathf.Abs(size.z));
            }
        }

        void BindReturn07()
        {
            var original = previous.GetComponent<FactoryReturn07Shutter>();
            if (!original || !original.IsBound) throw new InvalidOperationException("Donor shutter interlock is not configured.");
            var shutter = (FactoryReturn07Shutter)CopyComponent(original,artwork.gameObject);
            var result = new SerializedObject(shutter);
            var rolesBySide = new[] {Role("Return07_NearHingedShutter"),Role("Return07_FarHingedShutter")};
            for (int i = 0; i < 2; i++)
            {
                string side = i==0 ? "near" : "far";
                var parent = rolesBySide[i];
                var mesh = parent.GetComponentsInChildren<MeshRenderer>(true).Single();
                var filter = mesh.GetComponent<MeshFilter>();
                // Keep the source face geometry and material. Center and orient the
                // local travel frame so the actuator can contract its width on Z.
                var bounds = mesh.bounds;
                Matrix4x4 toWorld = mesh.transform.localToWorldMatrix;
                var orientation = Quaternion.LookRotation(i==0 ? Vector3.back : Vector3.forward,Vector3.up);
                var toTravel = Matrix4x4.TRS(bounds.center,orientation,Vector3.one).inverse * toWorld;
                filter.sharedMesh = ShutterTravelMesh(filter.sharedMesh,toTravel,side);
                mesh.transform.SetPositionAndRotation(bounds.center,orientation);
                mesh.transform.localScale = Vector3.one;
                var s = mesh.transform.lossyScale;
                mesh.transform.localScale = new Vector3(1/s.x,1/s.y,1/s.z);
                var collider = mesh.gameObject.AddComponent<BoxCollider>();
                collider.center = filter.sharedMesh.bounds.center;
                collider.size = filter.sharedMesh.bounds.size;
                var p = result.FindProperty(side);
                p.FindPropertyRelative("mesh").objectReferenceValue = mesh;
                p.FindPropertyRelative("contact").objectReferenceValue = collider;
                p.FindPropertyRelative("closedPosition").vector3Value = mesh.transform.localPosition;
                p.FindPropertyRelative("closedScale").vector3Value = mesh.transform.localScale;
                p.FindPropertyRelative("slideToGuide").vector3Value = mesh.transform.parent.InverseTransformVector(-mesh.transform.forward * bounds.extents.z);
            }
            var table = Role("Return07_Table");
            var loaded = original.LoadedTablePosition;
            var parked = original.ParkedTablePosition;
            result.FindProperty("table").objectReferenceValue = table;
            result.FindProperty("loadedTableLocal").vector3Value = table.parent.InverseTransformPoint(loaded);
            result.FindProperty("parkedTableLocal").vector3Value = table.parent.InverseTransformPoint(parked);
            result.ApplyModifiedPropertiesWithoutUndo();
            table.position = parked;
        }

        void BindFuel(FuelStation fuel)
        {
            var authored = Role("Fuel06_Nozzle");
            Vector3 offset = authored.position - fuel.nozzleDock.position;
            if (offset.sqrMagnitude > .25f)
                throw new InvalidOperationException("The fuel rig is outside its authored Blender bay.");
            fuel.transform.position += offset;
            if (fuel.useAuthoredWorkPoint) fuel.authoredWorkPoint += offset;
            authored.SetParent(fuel.nozzle,true);
        }

        void EnsureHandle(FactoryV46Production old, string name)
        {
            var p = new SerializedObject(old).FindProperty(name);
            var value = p.objectReferenceValue;
            if (!value || twins.ContainsKey(value)) return;
            Transform t = value as Transform ?? (value as Component)?.transform;
            if (t != null) CopyTree(t,mechanisms,keep:KeepNoRenderers);
        }

        Transform Ancestors(Transform sourceTransform, Transform destination)
        {
            if (!sourceTransform) return destination;
            if (twins.TryGetValue(sourceTransform,out var existing) && existing is Transform tr) return tr;
            return Shell(sourceTransform,Ancestors(sourceTransform.parent,destination),false);
        }

        Transform Shell(Transform from, Transform destination, bool includeAll)
        {
            if (!from) throw new InvalidOperationException("Missing donor shell.");
            if (twins.TryGetValue(from,out var other) && other is Transform t) return t;
            var result = Group(destination,from.name);
            result.SetPositionAndRotation(from.position,from.rotation);
            result.localScale = from.lossyScale;
            result.gameObject.layer = from.gameObject.layer;
            result.gameObject.SetActive(from.gameObject.activeSelf);
            Register(from,result);
            foreach (var component in from.GetComponents<Component>())
                if (component && !(component is Transform) &&
                    (includeAll || !(component is Renderer || component is MeshFilter || component is CreateSplineMesh)))
                    CopyComponent(component,result.gameObject);
            return result;
        }

        Component CopyComponent(Component origin,GameObject destination)
        {
            var instance = destination.GetComponent(origin.GetType());
            if (!instance) instance = destination.AddComponent(origin.GetType());
            EditorUtility.CopySerialized(origin,instance);
            twins[origin] = instance;
            copied.Add(instance);
            return instance;
        }

        Transform CopyTree(Transform from, Transform destination, Func<Renderer,bool> keep = null, bool removePreviewStock = false)
        {
            if (!from) throw new InvalidOperationException("Missing allowlisted functional donor node.");
            if (twins.TryGetValue(from,out var other) && other is Transform t) return t;
            var result = UObject.Instantiate(from.gameObject, destination, true).transform;
            result.name = from.name;
            void Map(Transform a,Transform b)
            {
                Register(a,b);
                var original = a.GetComponents<Component>();
                var copiedComponents = b.GetComponents<Component>();
                if (original.Length != copiedComponents.Length || a.childCount != b.childCount)
                    throw new InvalidOperationException("Actor instance differs from source: " + a.name);
                for (int i = 0; i < original.Length; i++)
                {
                    if (!original[i] || !copiedComponents[i]) continue;
                    twins[original[i]] = copiedComponents[i];
                    copied.Add(copiedComponents[i]);
                }
                for (int i = 0; i < a.childCount; i++) Map(a.GetChild(i),b.GetChild(i));
            }
            Map(from,result);
            if (removePreviewStock)
                foreach (var stack in result.GetComponentsInChildren<PartStack>(true))
                    for (int i=stack.transform.childCount-1;i>=0;i--)
                    {
                        var item = stack.transform.GetChild(i);
                        if (item.name.StartsWith("Stack_",StringComparison.Ordinal))
                            UObject.DestroyImmediate(item.gameObject);
                    }
            if (keep != null)
                foreach (var renderer in result.GetComponentsInChildren<Renderer>(true))
                    if (!keep(renderer))
                    {
                        foreach (var text in new[] { renderer.GetComponent("TextMeshPro"), renderer.GetComponent<TextMesh>() })
                            if (text) UObject.DestroyImmediate(text);
                        if (renderer) UObject.DestroyImmediate(renderer);
                    }
            return result;
        }

        static bool KeepNoRenderers(Renderer _) => false;
        static bool IsWorkerRenderer(Renderer renderer) => renderer.GetComponentInParent<Worker>(true) != null ||
            IsUnder(renderer.transform,"FuelAttendant");
        static bool IsUnder(Transform child,string name)
        {
            for (var t=child;t;t=t.parent) if (t.name==name) return true;
            return false;
        }

        void Register(Transform a,Transform b)
        {
            twins[a] = b;
            twins[a.gameObject] = b.gameObject;
        }

        static void DiscardComponents(GameObject go,Predicate<Component> filter)
        {
            foreach (var component in go.GetComponents<Component>())
                if (component && filter(component)) UObject.DestroyImmediate(component);
        }

        void PatchReferences()
        {
            foreach (var component in copied.Distinct())
            {
                if (!component || component is Transform || component is Renderer || component is MeshFilter) continue;
                var serialized = new SerializedObject(component);
                var p = serialized.GetIterator();
                while (p.Next(true))
                {
                    if (p.propertyType != SerializedPropertyType.ObjectReference) continue;
                    var current = p.objectReferenceValue;
                    if (!current) continue;
                    if (twins.TryGetValue(current,out var mapped))
                    {
                        if (current != mapped) p.objectReferenceValue = mapped;
                        continue;
                    }
                    var game = current as GameObject ?? (current as Component)?.gameObject;
                    if (!game || game.scene != donor) continue;
                    dropped.Add(component.GetType().Name + "." + p.propertyPath + " = " + game.name);
                    p.objectReferenceValue = null;
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        public void BakeNavigation() => BakeWorkerNavigation(navigation);

        public string Verify()
        {
            if (SceneManager.GetActiveScene() != target) throw new InvalidOperationException("New scene is not active.");
            var surfaces=production.floors.Where(c=>c).ToArray();
            Physics.SyncTransforms();
            bool Support(float x,float z) => surfaces.Any(c=>c.Raycast(
                new Ray(new Vector3(x,1.2f,z),Vector3.down),out var hit,3) && Mathf.Abs(hit.point.y+.41f)<.014f);
            bool pan=surfaces.Any(c=>c.Raycast(new Ray(new Vector3(57.5f,1.2f,35.5f),Vector3.down),
                out var hit,3) && Mathf.Abs(hit.point.y+.72f)<.014f);
            if (!Support(49.5f,38.5f) || !Support(54.11f,36.446f) || !Support(70.5f,35f) || !pan || Support(57.5f,39.9f))
                throw new InvalidOperationException("Blender slab support or side supply shaft does not match the source.");
            var stock = artwork.GetComponentsInChildren<FactoryV46RackSlot>(true).Length;
            if (stock != 144 || !production.GetComponent<FactoryReturn07Shutter>().IsBound)
                throw new InvalidOperationException("Return07 or 144 physical stock contacts missing.");
            int ready = progression.processes.Count(p=>p.workers != null && p.workers.Any(w=>w) &&
                (p.humanStation || p.wheel));
            if (ready != progression.processes.Length)
                throw new InvalidOperationException($"Production stations incomplete {ready}/{progression.processes.Length}.");
            if (!progression.GetComponent<PrototypeServicesInteraction>().supply.CanHire ||
                progression.processes.Any(p => p.robots != null && p.robots.Any(r=>r && !r.robotArm)))
                throw new InvalidOperationException("Missing supply-worker template or fitted robot arm.");
            if (artwork.Find("Blender environment") || artwork.Find("ProcessGuardWalkway"))
                throw new InvalidOperationException("Old environment was accidentally transferred.");
            return $"BLENDER_V46_CREATED emptyOrigin=True sourceFBX={source["fbx"].Count()} roles={roles.Count} " +
                $"importedRenderers={importedRenderers} docks={ready} racks={stock} sourceFloor={surfaces.Length}";
        }
    }

    static MeshCollider MeshContact(MeshFilter filter)
    {
        var c = filter.GetComponent<MeshCollider>();
        if (!c) c = filter.gameObject.AddComponent<MeshCollider>();
        c.sharedMesh=filter.sharedMesh;
        return c;
    }

    internal static Mesh ShutterTravelMesh(Mesh source,Matrix4x4 transform,string side,string mechanism="Return07")
    {
        using var array = MeshUtility.AcquireReadOnlyMeshData(source);
        var data = array[0];
        using var verts = new NativeArray<Vector3>(data.vertexCount,Allocator.Temp);
        using var normals = new NativeArray<Vector3>(data.vertexCount,Allocator.Temp);
        using var uv = new NativeArray<Vector2>(data.vertexCount,Allocator.Temp);
        data.GetVertices(verts);
        data.GetNormals(normals);
        data.GetUVs(0,uv);
        var normalTransform = transform.inverse.transpose;
        var vertices = verts.ToArray();
        var directions = normals.ToArray();
        for (int i=0;i<verts.Length;i++)
        {
            vertices[i]=transform.MultiplyPoint3x4(verts[i]);
            directions[i]=normalTransform.MultiplyVector(normals[i]).normalized;
        }
        string path=ArtPath+"/BlenderSource"+mechanism+"_"+side+".asset";
        var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        var output=saved ? saved : new Mesh();
        // Rebuild the live vertex buffer too. Copying only serialized data can retain
        // a prior UV stream on renderers already using this travel asset.
        output.Clear(false);
        output.name="Blender source " + mechanism + " " + side + " travel mesh";
        output.subMeshCount=data.subMeshCount;
        output.vertices = vertices;
        output.normals = directions;
        output.uv=uv.ToArray();
        for (int sub=0;sub<data.subMeshCount;sub++)
        {
            using var indices = new NativeArray<int>(data.GetSubMesh(sub).indexCount,Allocator.Temp);
            data.GetIndices(indices,sub,true);
            var triangles = indices.ToArray();
            if (transform.determinant<0)
                for (int i=0;i<triangles.Length;i+=3)
                {
                    (triangles[i+1],triangles[i+2]) = (triangles[i+2],triangles[i+1]);
                }
            output.SetTriangles(triangles,sub);
        }
        output.RecalculateTangents();
        output.RecalculateBounds();
        output.UploadMeshData(false);
        if (saved)
        {
            EditorUtility.SetDirty(output);
            AssetDatabase.SaveAssetIfDirty(output);
        }
        else AssetDatabase.CreateAsset(output,path);
        return output;
    }

    internal static void BakeWorkerNavigation(NavMeshSurface navigation)
    {
        navigation.collectObjects = CollectObjects.Volume;
        navigation.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        navigation.center = navigation.transform.InverseTransformPoint(new Vector3(57f,1.45f,12f));
        navigation.size = new Vector3(81f,6f,85f);
        navigation.BuildNavMesh();
        if (!navigation.navMeshData) throw new InvalidOperationException("Source-based worker navmesh could not be built.");
        string file = ArtPath + "/Factory_Blender_V46_WorkerNavMesh.asset";
        var baked = navigation.navMeshData;
        baked.name = "Factory Blender V46 Worker NavMesh";
        var owned = AssetDatabase.LoadAssetAtPath<NavMeshData>(file);
        if (owned)
        {
            navigation.RemoveData();
            EditorUtility.CopySerialized(baked, owned);
            navigation.navMeshData = owned;
            navigation.AddData();
            AssetDatabase.SaveAssetIfDirty(owned);
        }
        else AssetDatabase.CreateAsset(baked,file);
    }

    internal static Mesh CorrectFloorWinding(MeshFilter source)
    {
        using var array = MeshUtility.AcquireReadOnlyMeshData(source.sharedMesh);
        var data = array[0];
        using var verts = new NativeArray<Vector3>(data.vertexCount,Allocator.Temp);
        data.GetVertices(verts);
        var world = verts.ToArray().Select(source.transform.TransformPoint).ToArray();
        float top = world.Max(v=>v.y), bottom=world.Min(v=>v.y);
        var all = new List<int>();
        for (int sub=0;sub<data.subMeshCount;sub++)
        {
            using var indices = new NativeArray<int>(data.GetSubMesh(sub).indexCount,Allocator.Temp);
            data.GetIndices(indices,sub,true);
            for (int i=0;i<indices.Length;i+=3)
            {
                int a=indices[i], b=indices[i+1], c=indices[i+2];
                var p=world[a]; var q=world[b];var r=world[c];
                float ny = Vector3.Cross(q-p,r-p).y;
                bool At(float y) => Mathf.Abs(p.y-y)<.001f && Mathf.Abs(q.y-y)<.001f && Mathf.Abs(r.y-y)<.001f;
                bool flip = At(top) && ny<0 || At(bottom) && ny>0;
                all.Add(a); all.Add(flip?c:b); all.Add(flip?b:c);
            }
        }
        var collision = new Mesh {name="Blender source slab collision",indexFormat=source.sharedMesh.indexFormat};
        collision.SetVertices(verts);
        collision.SetTriangles(all,0);
        return SaveSourceMesh(collision,ArtPath+"/BlenderSourceSlabCollision.asset");
    }

    static Mesh SaveSourceMesh(Mesh mesh,string path)
    {
        var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (saved)
        {
            EditorUtility.CopySerialized(mesh,saved);
            UObject.DestroyImmediate(mesh);
            EditorUtility.SetDirty(saved);
            AssetDatabase.SaveAssetIfDirty(saved);
            return saved;
        }
        AssetDatabase.CreateAsset(mesh,path);
        return mesh;
    }

    static Vector3 Vector(JToken p) => new Vector3((float)p[0],(float)p[1],(float)p[2]);
    static void Align(Transform root,Vector3 origin)
    {
        string[] names = {"Origin","MetricX","MetricY","MetricZ"};
        var all = root.GetComponentsInChildren<Transform>(true);
        var marker = names.Select(key=>all.Single(t=>t.name==key)).ToArray();
        var wanted = new[]{origin,origin+Vector3.right,origin+Vector3.forward,origin+Vector3.up};
        Matrix4x4 Basis(Vector3[] points)
        {
            var transform = Matrix4x4.identity;
            for(int i=0;i<3;i++) transform.SetColumn(i,points[i+1]-points[0]);
            transform.SetColumn(3,new Vector4(points[0].x,points[0].y,points[0].z,1f));
            return transform;
        }
        var pose = Basis(wanted)*Basis(marker.Select(m=>m.position).ToArray()).inverse*root.localToWorldMatrix;
        root.SetPositionAndRotation(pose.GetColumn(3),Quaternion.LookRotation(pose.GetColumn(2),pose.GetColumn(1)));
        for(int i=0;i<4;i++)
            if(Vector3.Distance(marker[i].position,wanted[i])>.012f)
                throw new InvalidOperationException("Invalid centimeter/metre conversion for " + root.name);
    }

    sealed class EnvironmentSettings
    {
        readonly Material skybox = RenderSettings.skybox;
        readonly AmbientMode mode = RenderSettings.ambientMode;
        readonly Color ambient=RenderSettings.ambientLight, sky=RenderSettings.ambientSkyColor,
            equator=RenderSettings.ambientEquatorColor, ground=RenderSettings.ambientGroundColor, fogColor=RenderSettings.fogColor;
        readonly float intensity=RenderSettings.ambientIntensity, reflection=RenderSettings.reflectionIntensity, density=RenderSettings.fogDensity;
        readonly bool fog=RenderSettings.fog;
        public void Apply()
        {
            RenderSettings.skybox=skybox;
            RenderSettings.ambientMode=mode;
            RenderSettings.ambientLight=ambient;
            RenderSettings.ambientSkyColor=sky;
            RenderSettings.ambientEquatorColor=equator;
            RenderSettings.ambientGroundColor=ground;
            RenderSettings.ambientIntensity=intensity;
            RenderSettings.reflectionIntensity=reflection;
            RenderSettings.fog=fog;
            RenderSettings.fogColor=fogColor;
            RenderSettings.fogDensity=density;
        }
    }
}

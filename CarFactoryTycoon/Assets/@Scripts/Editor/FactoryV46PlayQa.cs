using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

[InitializeOnLoad]
public static class FactoryV46PlayQa
{
    const string Tag = "CarFactory.V46Qa.";
    const string Main = "CarFactoryTycoon.FactoryGrowth.v1";
    const string Qa = Main + ".QA";
    const string Scene = "Assets/Car_Factory/DemoScene/Car_Factory 3.unity";
    static double timeout;

    static FactoryV46PlayQa()
    {
        if (!SessionState.GetBool(Tag + "Active", false)) return;
        EditorApplication.playModeStateChanged += OnState;
        EditorApplication.update += Watchdog;
        timeout = EditorApplication.timeSinceStartup + 420;
    }

    public static void Run()
    {
        if (!Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("v46 QA requires Edit-mode batch.");
        if (Environment.GetCommandLineArgs().Contains("-v46RestoreEnvironmentFirst"))
            FactoryV46SceneSetup.RestoreEnvironmentMaterials();
        EditorSceneManager.OpenScene(Scene);
        var v46 = UnityEngine.Object.FindFirstObjectByType<FactoryV46Production>();
        Need(v46 && v46.receivingLeaves.Length == 3, "Main scene reopened with three v46 receiving roles");
        var services = UnityEngine.Object.FindFirstObjectByType<PrototypeServicesInteraction>(FindObjectsInactive.Include);
        Need(services && services.progression, "Existing progression and service controllers reopened");
        bool natural = Environment.GetCommandLineArgs().Contains("-v46NaturalAssembly");
        bool full = natural || Environment.GetCommandLineArgs().Contains("-v46Full");
        SessionState.SetBool(Tag + "Full", full);
        SessionState.SetBool(Tag + "Active", true);
        SessionState.SetBool(Tag + "QAExists", PlayerPrefs.HasKey(Qa));
        SessionState.SetString(Tag + "QARaw", PlayerPrefs.GetString(Qa, ""));
        SessionState.SetBool(Tag + "MainExists", PlayerPrefs.HasKey(Main));
        SessionState.SetString(Tag + "MainRaw", PlayerPrefs.GetString(Main, ""));
        SessionState.SetBool("FirstProduction.RuntimeQa", true);
        string record = "";
        if (full)
        {
            var processes = services.progression.processes;
            string[] hired = natural ? processes.Select(p => p.authoringId).ToArray() : Array.Empty<string>();
            string staff = Newtonsoft.Json.JsonConvert.SerializeObject(hired);
            record = "{\"version\":1,\"openCount\":" + processes.Length +
                ",\"lastOpenId\":\"" + processes[processes.Length - 1].authoringId +
                "\",\"staffed\":" + staff + ",\"robots\":[],\"balance\":" + (natural ? 100000 : 1000) +
                ",\"supplyStaff\":" + (natural ? 1 : 0) + ",\"fuelHired\":true,\"fuelAutomated\":" +
                (Environment.GetCommandLineArgs().Contains("-v46ManualFuel") ? "false" : "true") + "}";
        }
        SessionState.SetString("FirstProduction.RuntimeQaRecord", record);
        EditorApplication.playModeStateChanged += OnState;
        EditorApplication.update += Watchdog;
        timeout = EditorApplication.timeSinceStartup + 420;
        EditorApplication.EnterPlaymode();
    }

    static void OnState(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            var loop = FirstProductionLoop.Current;
            if (!loop) { End(false, "FirstProductionLoop did not initialize"); return; }
            loop.StartCoroutine(Guard(Check(loop)));
        }
        if (state != PlayModeStateChange.EnteredEditMode) return;
        var sameMain = SessionState.GetBool(Tag + "MainExists", false) == PlayerPrefs.HasKey(Main) &&
            SessionState.GetString(Tag + "MainRaw", "") == PlayerPrefs.GetString(Main, "");
        var sameQa = SessionState.GetBool(Tag + "QAExists", false) == PlayerPrefs.HasKey(Qa) &&
            SessionState.GetString(Tag + "QARaw", "") == PlayerPrefs.GetString(Qa, "");
        Debug.Log($"V46_QA_SAVE mainUnchanged={sameMain} qaUnchanged={sameQa}");
        SessionState.SetBool("FirstProduction.RuntimeQa", false);
        SessionState.EraseString("FirstProduction.RuntimeQaRecord");
        SessionState.SetBool(Tag + "Active", false);
        SessionState.EraseString(Tag + "QARaw");
        SessionState.EraseString(Tag + "MainRaw");
        EditorApplication.Exit(SessionState.GetBool(Tag + "Pass", false) && sameMain && sameQa ? 0 : 1);
    }

    static void Watchdog()
    {
        if (EditorApplication.timeSinceStartup > timeout && EditorApplication.isPlaying)
            End(false, "wall-clock timeout");
    }

    static void End(bool pass, string message)
    {
        SessionState.SetBool(Tag + "Pass", pass);
        Debug.Log("V46_QA_RESULT pass=" + pass + " " + message);
        var clock = UnityEngine.Object.FindFirstObjectByType<TimeScaleUI>();
        if (clock) clock.SetScale(1f);
        else Time.timeScale = 1f;
        EditorApplication.ExitPlaymode();
    }

    static IEnumerator Guard(IEnumerator items)
    {
        var stack = new Stack<IEnumerator>();
        stack.Push(items);
        while (stack.Count > 0)
        {
            object value = null;
            bool more;
            try
            {
                more = stack.Peek().MoveNext();
                if (more) value = stack.Peek().Current;
            }
            catch (Exception ex)
            {
                var fuel = UnityEngine.Object.FindFirstObjectByType<FuelStation>();
                var diagnostic = fuel && fuel.attendantMover ? fuel.CurrentState + " " + fuel.attendantMover.DiagnosticState : "";
                var truck = GameObject.Find("Forklift_VehicleDelivery");
                var forklifts = UnityEngine.Object.FindFirstObjectByType<FactoryForkliftTransport>();
                End(false, ex + " " + diagnostic + (truck && forklifts ?
                    " Truck " + truck.transform.position + " " + forklifts.TransportStatus : ""));
                yield break;
            }
            if (!more) { stack.Pop(); continue; }
            if (value is IEnumerator nested) { stack.Push(nested); continue; }
            yield return value;
        }
        End(true, "completed scene checks");
    }

    static IEnumerator Check(FirstProductionLoop loop)
    {
        yield return null;
        var v46 = UnityEngine.Object.FindFirstObjectByType<FactoryV46Production>();
        var traffic = UnityEngine.Object.FindFirstObjectByType<ForkliftTrafficCoordinator>();
        var forklifts = UnityEngine.Object.FindFirstObjectByType<FactoryForkliftTransport>();
        bool full = SessionState.GetBool(Tag + "Full", false);
        var rigs = new[] {"Forklift_Inbound_01", "Forklift_Outbound_01", "Forklift_VehicleDelivery"};
        Need(v46 && traffic && forklifts && rigs.All(n => GameObject.Find(n)) &&
            !GameObject.Find("Forklift_Inbound_02") && !GameObject.Find("Forklift_Outbound_02"),
            "Exactly three persistent truck roles bootstrapped");
        int expected = full ? loop.progression.processes.Length : 1;
        Need(loop.OpenedProcesses == expected, $"Only the isolated QA opening state loaded ({loop.OpenedProcesses}/{expected}, " +
            $"inMemory={SessionState.GetBool("FirstProduction.RuntimeQa", false)})");
        if (Environment.GetCommandLineArgs().Contains("-v46NaturalAssembly"))
        {
            yield return CheckNaturalAssembly(loop);
            yield break;
        }
        // Use the normal game control so fixed ticks track the selected play speed.
        var clock = UnityEngine.Object.FindFirstObjectByType<TimeScaleUI>();
        if (clock) clock.SetScale(3f);
        else Time.timeScale = 3f;
        if (Environment.GetCommandLineArgs().Contains("-v46VehicleOnly"))
        {
            var fleet = GameObject.Find("Warehouse_Background_Fleet");
            var background = fleet.GetComponents<MonoBehaviour>().Single(component => component.GetType().Name == "WarehouseFleet");
            background.StopAllCoroutines();
            Debug.Log("V46_QA_FIXTURE Warehouse box scheduling paused for vehicle-route isolation");
        }
        if (Environment.GetCommandLineArgs().Contains("-v46TargetSouthernSlot"))
        {
            yield return CheckTargetSouthernSlot();
            yield break;
        }
        if (Environment.GetCommandLineArgs().Contains("-v46WarehouseOnly"))
        {
            yield return CheckWarehouse(forklifts);
            yield break;
        }
        if (full) Need(loop.spawner.RequestVehicle(), "Normal input accepted");
        yield return Until(() => loop.LatestCar != null, 12f, "waiting for v46 infeed spawn");
        var car = loop.LatestCar;
        Need(v46.InfeedBusy && car.transform.position.y > 7f && car.Dolly.IsDetached, "Body entered on the high hanger with detached dolly");
        yield return CheckInfeedMotion(v46);
        Need(car.targetSpline == loop.progression.mainSpline && !car.Dolly.IsDetached &&
            Mathf.Abs(car.transform.position.y) < .15f && car.pathProgress >= v46.IncomingProgress,
            "Dolly reunited with body on the calibrated assembly spline");
        if (Environment.GetCommandLineArgs().Contains("-v46InfeedOnly")) yield break;
        if (!full)
        {
            var line = PrototypeLineController.Current;
            Need(line && line.infeedConsole && line.infeedConsole.gameObject.activeInHierarchy &&
                Mathf.Abs(line.infeedConsole.bounds.center.x - v46.feedLanding.position.x) < 4f,
                "Existing manual console relocated to the v46 lift");
            var contact = line.infeedConsole.bounds.center;
            var actor = loop.player;
            actor.Teleport(new Vector3(contact.x, -.38f, line.infeedConsole.bounds.min.z - 1f));
            actor.RotateView(new Vector2(-actor.ViewYaw, 0f));
            actor.transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();
            int requests = loop.spawner.TotalManualRequestsAccepted;
            Need(line.TryHammerContact(contact + Vector3.back * .1f, contact, .17f) &&
                loop.spawner.TotalManualRequestsAccepted == requests + 1, "New console accepted physical hammer contact");
            float washStop = loop.WashProgress;
            yield return Until(() => car.pathProgress >= washStop - .001f, 18f, "first wash gate missed");
            Need(loop.Blocks(car) && car.pathProgress <= washStop + .001f && car.CanRepair,
                "First vehicle stops at existing wash gate before the dashboard");
        }
        int wallet = EconomyManager.Instance.currentMoney;
        int successes = loop.SuccessfulDeliveries;
        var contract = car.GetComponent<ProductionContract>();
        if (Environment.GetCommandLineArgs().Contains("-v46RejectOnly"))
        {
            // Runtime demand gives both warehouse roles work during the reject transfer.
            for (int i = 0; i < 10; i++) forklifts.TryTakeSupplyLoad();
            car.SetProgress(v46.DeliveryProgress - .001f);
            car.moveSpeed = 2.2f;
            yield return CheckReject(loop, forklifts);
            yield break;
        }
        car.GetComponent<VehicleWashSurface>().CompleteForAdmin();
        foreach (var part in car.GetComponentsInChildren<AssemblyPart>(true))
            if (contract.Requires(part.myType))
            {
                part.SetActive(true);
                part.SetAssembled();
            }

        if (full)
        {
            Need(contract.Validate(out _), "Prepared completion fixture has all contract-required parts");
            car.SetProgress(v46.DeliveryProgress - .001f);
        }
        car.moveSpeed = 2.2f;
        if (full)
            yield return CheckDischargeMotion(loop, v46, car, successes);
        else
            yield return Until(() => loop.SuccessfulDeliveries > successes, 155f,
                "waiting for on-line payout (transport status: " + forklifts.TransportStatus + ")");
        Need(EconomyManager.Instance.currentMoney - wallet == contract.payout, "Exactly one contract payout applied");
        if (!full) yield break;
        var fuel = UnityEngine.Object.FindFirstObjectByType<FuelStation>();
        Need(fuel && fuel.CompletedFuelCount == 1, "Complete car fueled after ground lift, before dispatch");
        yield return Until(() => !car.gameObject.activeInHierarchy, 18f, "waiting for finished vehicle to clear the shutter");
        if (Environment.GetCommandLineArgs().Contains("-v46CompletedOnly"))
        {
            Need(!car.gameObject.activeInHierarchy, "Completed body cleared the v46 shutter and returned to pool");
            yield break;
        }
        Need(loop.spawner.RequestVehicle(), "Rejected-vehicle input accepted after completed departure");
        yield return Until(() => loop.AcceptedVehicles == 2 && !v46.InfeedBusy, 40f, "waiting for second hanger delivery");
        car = loop.LatestCar;
        car.SetProgress(v46.DeliveryProgress - .001f);
        car.moveSpeed = 2.2f;
        yield return CheckReject(loop, forklifts);
        Need(fuel.CompletedFuelCount == 1 && loop.SuccessfulDeliveries == successes + 1, "Rejected vehicle made no fuel stop or payout");
    }

    static IEnumerator CheckNaturalAssembly(FirstProductionLoop loop)
    {
        Need(loop.AcceptedVehicles == 0, "Natural QA starts before any vehicle exists");
        // The serialized wheel team expands into four separately staffed posts at runtime.
        Need(loop.AdminOpenStaffedLine() && loop.progression.processes.All(p => p.hired),
            "Existing staffing control hired all 26 live jobs before the first body");
        var auto = loop.GetComponent<FirstProductionAutoRun>();
        if (!auto) auto = loop.gameObject.AddComponent<FirstProductionAutoRun>();
        auto.SetSpeed(8f);
        auto.Begin();
        Need(auto.Running, "Existing automatic operating mode started");

        int successful = loop.SuccessfulDeliveries;
        int failed = loop.FailedDeliveries;
        int lastTask = -2;
        float wallStart = Time.realtimeSinceStartup;
        float gameStart = Time.time;
        bool trace = Environment.GetCommandLineArgs().Contains("-v46WashDiagnostic");
        float wallDeadline = wallStart + (trace ? 55f : 170f);
        float nextTrace = wallStart;
        const BindingFlags privateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        var previewWash = typeof(FirstProductionLoop).GetMethod("EditorPreviewWashRay", privateInstance);
        var water = (ParticleSystem)typeof(FirstProductionLoop).GetField("water", privateInstance).GetValue(loop);
        var contactField = typeof(VehicleWashSurface).GetField("debugSprayContact", privateInstance);
        var blockedField = typeof(VehicleWashSurface).GetField("debugSprayBlocked", privateInstance);
        var cellsField = typeof(VehicleWashSurface).GetField("debugEligibleSprayCells", privateInstance);
        int sprayFrames = 0, clearContactFrames = 0, obstacleFrames = 0, eligibleFrames = 0;
        CarController first = null;
        int life = -1;
        FirstProductionSimulationGate gate = null;
        bool settledOnLife = false;
        while (auto.Running)
        {
            if (life < 0 && loop.FirstCar)
            {
                first = loop.FirstCar;
                life = first.LifeVersion;
            }
            if (first && first.LifeVersion == life)
            {
                if (!gate) gate = first.GetComponent<FirstProductionSimulationGate>();
                if (gate) settledOnLife |= gate.Contract.settled;
                if (gate && gate.TaskIndex != lastTask)
                {
                    lastTask = gate.TaskIndex;
                    Debug.Log($"V46_NATURAL task={lastTask} progress={first.pathProgress:F4} wash={gate.Wash.Coverage:F4} life={life}");
                }
            }
            if (trace && gate && loop.Spraying && water && water.isPlaying)
            {
                sprayFrames++;
                bool hit = (bool)contactField.GetValue(gate.Wash);
                bool obstructed = (bool)blockedField.GetValue(gate.Wash);
                if (hit && !obstructed) clearContactFrames++;
                if (obstructed) obstacleFrames++;
                if (((List<Vector3>)cellsField.GetValue(gate.Wash)).Count > 0) eligibleFrames++;
            }
            if (trace && Time.realtimeSinceStartup >= nextTrace)
            {
                nextTrace += 5f;
                var args = new object[] { default(Ray), 0f, default(Vector3), false };
                bool shellHit = (bool)previewWash.Invoke(loop, args);
                var ray = (Ray)args[0];
                bool blocked = (bool)args[3];
                bool sceneHit = Physics.Raycast(ray, out var contact, (float)args[1],
                    ~((1 << 2) | (1 << 10)), QueryTriggerInteraction.Ignore);
                Debug.Log($"V46_NATURAL_WASH wall={Time.realtimeSinceStartup - wallStart:F1}s " +
                    $"game={Time.time - gameStart:F1}s speed={Time.timeScale:F1} stage={auto.Stage} " +
                    $"life={life} coverage={(gate ? gate.Wash.Coverage : 0f):P4} car={(first ? first.transform.position : default)} " +
                    $"actor={loop.player.transform.position} muzzle={ray.origin} dir={ray.direction} " +
                    $"spray={loop.Spraying} particles={(water && water.isPlaying)} " +
                    $"shellHit={shellHit} blocked={blocked} sceneHit={(sceneHit ? contact.collider.name : "none")} " +
                    $"sprayFrames={sprayFrames} clearContact={clearContactFrames} obstacleFrames={obstacleFrames} eligibleFrames={eligibleFrames}");
            }
            if (auto.Blocked || Time.realtimeSinceStartup > wallDeadline)
                throw new InvalidOperationException($"Automatic 26-process run stopped at task={lastTask}, " +
                    $"progress={(first ? first.pathProgress : 0f):F4}, coverage={(gate ? gate.Wash.Coverage : 0f):P4}, " +
                    $"wall={Time.realtimeSinceStartup - wallStart:F1}s game={Time.time - gameStart:F1}s stage={auto.Stage}");
            yield return null;
        }
        Need(lastTask == loop.progression.processes.Length && settledOnLife &&
            (!first.gameObject.activeInHierarchy || first.LifeVersion != life) && loop.SuccessfulDeliveries == successful + 1 &&
            loop.FailedDeliveries == failed, "The same body was washed, assembled through every process, settled and exited");
    }

    static IEnumerator CheckDischargeMotion(FirstProductionLoop loop, FactoryV46Production v46,
        CarController car, int previousSuccesses)
    {
        var saddle = car.Dolly.GetComponentsInChildren<Transform>(true)
            .Single(t => t.name == "Dolly_SquareRaised(Clone)");
        float homeY = saddle.localPosition.y;
        float dropHome = v46.dischargeTable.position.y;
        float deadline = Time.time + 110f;
        float maxStroke = 0f, tableTravel = 0f;
        int intermediateFrames = 0;
        while (loop.SuccessfulDeliveries == previousSuccesses)
        {
            if (Time.time > deadline) throw new InvalidOperationException("Waiting for fueled vehicle payout");
            if (saddle && saddle.gameObject.activeInHierarchy)
            {
                float stroke = (homeY - saddle.localPosition.y) * saddle.parent.lossyScale.y;
                maxStroke = Mathf.Max(maxStroke, stroke);
                if (stroke > .005f && stroke < .217f) intermediateFrames++;
            }
            tableTravel = Mathf.Max(tableTravel, dropHome - v46.dischargeTable.position.y);
            yield return null;
        }
        Debug.Log($"V46_MECH saddleStroke={maxStroke:F4} intermediateFrames={intermediateFrames} dischargeTravel={tableTravel:F3}");
        Need(Mathf.Abs(maxStroke - .22142887f) < .003f && intermediateFrames > 0 && tableTravel > .5f,
            "The same saddle retracted continuously, and the discharge table lowered below the floor");
    }

    static IEnumerator CheckInfeedMotion(FactoryV46Production v46)
    {
        var parts = v46.GetComponentsInChildren<Transform>(true);
        bool sliding=v46.gameObject.scene.path==FactoryBlenderV46SceneSetup.TargetPath;
        var shuttle = parts.Single(p => p.name == "SideSupply04_UpperShuttle");
        int visibleHangers = parts.Count(p => p.name == "Loaded body hanger" ||
            p.name.StartsWith("Body hanger ", StringComparison.Ordinal));
        Need(sliding ? visibleHangers>=4 && visibleHangers<=14 : visibleHangers==4,
            "Overhead rail carriages keep queued shells along the loaded section");

        var shuttleHome = shuttle.position;
        var loadingHome = v46.loadingTable.position;
        var sideHome = v46.sideLift.position;
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        int active = (int)typeof(FactoryV46Production).GetField("loadedHead", fields).GetValue(v46);
        var leftJaw = ((Transform[])typeof(FactoryV46Production).GetField("leftJaws", fields).GetValue(v46))[active];
        var rightJaw = ((Transform[])typeof(FactoryV46Production).GetField("rightJaws", fields).GetValue(v46))[active];
        var queued = parts.Where(p => p.name.StartsWith("Queued body ", StringComparison.Ordinal)).ToArray();
        Need(queued.Length == visibleHangers && queued.All(p => p.GetComponentsInChildren<MeshRenderer>(true).Length > 0 &&
            !p.GetComponentInChildren<Collider>(true) && !p.GetComponentInChildren<CarController>(true)),
            "Queued shells share visible Frame_1 meshes and have no colliders or production bodies");
        var leftOpen = leftJaw.localRotation;
        var rightOpen = rightJaw.localRotation;
        var leftHome=leftJaw.localPosition;
        var rightHome=rightJaw.localPosition;
        var slideAxis=(leftHome-rightHome).normalized;
        var vertical=leftJaw.parent.InverseTransformDirection(Vector3.up);
        float slideTravel=0f, headStroke=0f, angleDrift=0f;
        float shuttleTravel = 0f, loadingTravel = 0f, sideTravel = 0f;
        float loadingLow = loadingHome.y, loadingHigh = loadingHome.y;
        float previousLoading = loadingHome.y, previousSide = sideHome.y;
        bool independent = true;
        bool movingLeft = false, movingRight = false, movingLoading = false;
        int parallelShellFrames = 0;
        bool clear = true;
        var body = FirstProductionLoop.Current.LatestCar;
        float deadline = Time.time + 35f;
        while (v46.InfeedBusy)
        {
            if (Time.time > deadline) throw new InvalidOperationException("Waiting for ground landing");
            foreach (var shell in queued)
                if (shell.gameObject.activeInHierarchy)
                {
                    clear &= Vector3.Distance(shell.position, body.transform.position) > 5f;
                    if (body.transform.position.y > 7f) parallelShellFrames++;
                }
            shuttleTravel = Mathf.Max(shuttleTravel, Vector3.Distance(shuttleHome, shuttle.position));
            float rise = Vector3.Distance(loadingHome, v46.loadingTable.position);
            loadingTravel = Mathf.Max(loadingTravel, rise);
            sideTravel = Mathf.Max(sideTravel, Vector3.Distance(sideHome, v46.sideLift.position));
            float loadingY = v46.loadingTable.position.y, sideY = v46.sideLift.position.y;
            loadingLow = Mathf.Min(loadingLow, loadingY);
            loadingHigh = Mathf.Max(loadingHigh, loadingY);
            if (Mathf.Abs(loadingY - previousLoading) > .001f && Mathf.Abs(sideY - previousSide) > .001f)
                independent = false;
            previousLoading = loadingY;
            previousSide = sideY;
            var left = Quaternion.Angle(leftOpen, leftJaw.localRotation);
            var right = Quaternion.Angle(rightOpen, rightJaw.localRotation);
            if(sliding)
            {
                var l=leftJaw.localPosition-leftHome;
                var r=rightJaw.localPosition-rightHome;
                var leftSlide=Vector3.Dot(l,slideAxis);
                var rightSlide=-Vector3.Dot(r,slideAxis);
                movingLeft |= leftSlide>.02f && leftSlide<.40f;
                movingRight |= rightSlide>.02f && rightSlide<.40f;
                slideTravel=Mathf.Max(slideTravel,Mathf.Min(leftSlide,rightSlide));
                headStroke=Mathf.Max(headStroke,Mathf.Abs(Vector3.Dot(l,vertical)));
                angleDrift=Mathf.Max(angleDrift,left,right);
            }
            else
            {
                movingLeft |= left > 2f && left < 26f;
                movingRight |= right > 2f && right < 26f;
            }
            movingLoading |= rise > .3f && rise < 7.9f;
            yield return null;
        }
        Debug.Log($"V46_MECH_QUEUE renderOnly={queued.Length} highBodyAndQueueFrames={parallelShellFrames} physicallySeparated={clear}");
        Need(parallelShellFrames > 0 && clear, "Loaded rail showed queued shells beside the actual order without overlap");
        Debug.Log($"V46_MECH shuttle={shuttleTravel:F3} drop={loadingTravel:F3} supply={sideTravel:F3} jawSamples={movingLeft}/{movingRight}");
        if(sliding)
        {
            Need(slideTravel>.41f&&headStroke>.31f&&angleDrift<.02f,
                $"Both hanger slides move outward with stationary angles and a separate vertical stroke ({slideTravel:F3}/{headStroke:F3}/{angleDrift:F3})");
            Need(independent && loadingHigh - loadingLow > 8f, "Main and side lift travel independently");
            loadingTravel = loadingHigh - loadingLow;
        }
        Need(shuttleTravel > 4.7f && loadingTravel > 8f && sideTravel > 8f &&
            movingLeft && movingRight && movingLoading, "Shuttle, both lifts and both jaws traveled through visible intermediate poses");
    }

    sealed class TrafficFrameSample : IDisposable
    {
        const int Capacity = 120;
        readonly Camera camera;
        readonly List<double> rendered = new List<double>(Capacity);
        readonly List<double> player = new List<double>(Capacity);
        ProfilerRecorder playerLoop;
        int lastCameraFrame = -2;

        public TrafficFrameSample(Camera camera)
        {
            this.camera = camera;
            try { playerLoop = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "PlayerLoop", 1); }
            catch (ArgumentException) { /* Marker is optional on this editor/platform. */ }
            RenderPipelineManager.endCameraRendering += CameraFinished;
        }

        void CameraFinished(ScriptableRenderContext _, Camera renderedCamera)
        {
            if (renderedCamera == camera) lastCameraFrame = Time.frameCount;
        }

        public void Record(bool sharedWork)
        {
            if (!sharedWork) return;
            if (player.Count < Capacity && playerLoop.Valid && playerLoop.Count > 0 && playerLoop.LastValue > 0)
                player.Add(playerLoop.LastValue / 1e6);
            if (rendered.Count < Capacity && lastCameraFrame == Time.frameCount - 1 && Time.unscaledDeltaTime > 0)
                rendered.Add(Time.unscaledDeltaTime * 1000d);
        }

        static string Stats(List<double> durations)
        {
            if (durations.Count < 30) return $"insufficient sample ({durations.Count} frames)";
            durations.Sort();
            return $"frames={durations.Count} meanMs={durations.Average():F2} " +
                $"p95Ms={durations[(int)Math.Ceiling(durations.Count * .95) - 1]:F2}";
        }

        public void Dispose()
        {
            RenderPipelineManager.endCameraRendering -= CameraFinished;
            if (playerLoop.Valid) playerLoop.Dispose();
            Debug.Log($"V46_TRAFFIC_PERF_EDITOR_PLAYER_LOOP {Stats(player)} speed={Time.timeScale:F1} " +
                $"batch={Application.isBatchMode} device={SystemInfo.graphicsDeviceType}");
            Debug.Log($"V46_TRAFFIC_PERF_GAME_CAMERA {Stats(rendered)} name={(camera ? camera.name : "none")} " +
                $"pixels={(camera ? camera.pixelWidth : 0)}x{(camera ? camera.pixelHeight : 0)} " +
                $"device={SystemInfo.graphicsDeviceName} targetFps={Application.targetFrameRate} vSync={QualitySettings.vSyncCount}");
        }
    }

    static IEnumerator CheckReject(FirstProductionLoop loop, FactoryForkliftTransport forklifts)
    {
        using var performance = new TrafficFrameSample(loop.player.viewCamera);
        int failures = loop.FailedDeliveries, trips = forklifts.DeliveredLoads;
        float start = Time.time, next = start;
        var truck = GameObject.Find("Forklift_VehicleDelivery").transform;
        var inbound = GameObject.Find("Forklift_Inbound_01").transform;
        var outbound = GameObject.Find("Forklift_Outbound_01").transform;
        var priorInbound = inbound.position;
        var priorOutbound = outbound.position;
        var priorVehicle = truck.position;
        int sharedWindow = 0, movingTogether = 0, observedFrames = 0, movingFrames = 0, overlapFrames = 0;
        var movementPairs = new int[8];
        bool movedInbound = false, movedOutbound = false, movedVehicle = false;
        var shippingTraffic = UnityEngine.Object.FindFirstObjectByType<ForkliftTrafficCoordinator>();
        var host = GameObject.Find("Warehouse_Background_Fleet");
        var runner = host.GetComponents<MonoBehaviour>().First(x => x.GetType().Name == "WarehouseFleet");
        var stock = ReadStock(runner);
        int slotCount = host.transform.parent.GetComponentsInChildren<FactoryV46RackSlot>().Length;
        var workers = (IList)runner.GetType().GetField("workers", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(runner);
        string RackBlocker(int i)
        {
            var worker = workers[i];
            var rig = worker.GetType().GetField("Rig", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(worker);
            return rig.GetType().GetProperty("Obstruction").GetValue(rig) as string ?? "none";
        }
        var baseline = Enumerable.Range(0, slotCount).Select(stock.CargoAt).ToArray();
        var deposits = new HashSet<int>();
        var pickups = new HashSet<int>();
        void SampleStock()
        {
            for (int i = 0; i < slotCount; i++)
            {
                var cargo = stock.CargoAt(i);
                if (cargo && !baseline[i]) deposits.Add(i);
                else if (!cargo && baseline[i]) pickups.Add(i);
            }
        }
        string Resources(Transform body) => shippingTraffic.OperationHeldMask(body.GetInstanceID()) + "/" +
            shippingTraffic.OperationPendingMask(body.GetInstanceID());
        while (loop.FailedDeliveries == failures)
        {
            if (Time.time > next)
            {
                Debug.Log("V46_QA_REJECT status=" + forklifts.TransportStatus + " available=" + forklifts.Available +
                    " trailer=" + truck.position + " car=" + loop.LatestCar.transform.position +
                    $" held/pending vehicle={Resources(truck)} inbound={Resources(inbound)} outbound={Resources(outbound)}" +
                    $" inboundPos={inbound.position} outboundPos={outbound.position} " +
                    $"inboundBlocker={RackBlocker(0)} outboundBlocker={RackBlocker(1)}");
                SampleStock();
                if (movedInbound && movedOutbound && movedVehicle) sharedWindow++;
                movedInbound = movedOutbound = movedVehicle = false;
                next += 8f;
            }
            bool movedInboundThisFrame = (inbound.position - priorInbound).sqrMagnitude > .000001f;
            movedInbound |= movedInboundThisFrame;
            bool movedOutboundThisFrame = (outbound.position - priorOutbound).sqrMagnitude > .000001f;
            movedOutbound |= movedOutboundThisFrame;
            bool movedVehicleThisFrame = (truck.position - priorVehicle).sqrMagnitude > .000001f;
            movedVehicle |= movedVehicleThisFrame;
            observedFrames++;
            int movers = (movedInboundThisFrame ? 1 : 0) + (movedOutboundThisFrame ? 1 : 0) + (movedVehicleThisFrame ? 1 : 0);
            if (movers != 0) movingFrames++;
            if (movers >= 2)
            {
                overlapFrames++;
                int pair = (movedInboundThisFrame ? 1 : 0) | (movedOutboundThisFrame ? 2 : 0) | (movedVehicleThisFrame ? 4 : 0);
                if (movementPairs[pair]++ == 0)
                    Debug.Log($"V46_QA_TRAFFIC_PAIR mask={pair} " +
                        $"vehicle={truck.position} inbound={inbound.position} outbound={outbound.position} " +
                        $"held/pending vehicle={Resources(truck)} inbound={Resources(inbound)} outbound={Resources(outbound)}");
                if (movers == 3) movingTogether++;
            }
            performance.Record(movedVehicleThisFrame && (movedInboundThisFrame || movedOutboundThisFrame));
            priorInbound = inbound.position;
            priorOutbound = outbound.position;
            priorVehicle = truck.position;
            if (Time.time - start > 360f)
            {
                SampleStock();
                Debug.Log($"V46_QA_TRAFFIC_BEFORE_TIMEOUT allThreeRolesMovedInSame8sWindows={sharedWindow} " +
                    $"simultaneousFrames={movingTogether} rackDeposits={deposits.Count} rackPickups={pickups.Count}");
                throw new InvalidOperationException("Rejected vehicle timed out at " + truck.position + " " + forklifts.TransportStatus);
            }
            yield return null;
        }
        SampleStock();
        Debug.Log($"V46_QA_TRAFFIC allThreeRolesMovedInSame8sWindows={sharedWindow} simultaneousFrames={movingTogether} rackDeposits={deposits.Count} rackPickups={pickups.Count}");
        Debug.Log($"V46_QA_TRAFFIC_OVERLAP observed={observedFrames} moving={movingFrames} twoOrMore={overlapFrames} " +
            $"allFrameRatio={(double)overlapFrames / Math.Max(1, observedFrames):P2} movingFrameRatio={(double)overlapFrames / Math.Max(1, movingFrames):P2} " +
            $"warehousePair={movementPairs[3]} inboundVehicle={movementPairs[5]} outboundVehicle={movementPairs[6]} allThree={movementPairs[7]}");
        Need(forklifts.DeliveredLoads == trips + 1, "Rejected car physically reached the forklift dropoff");
    }

    static IEnumerator SampleSouthernRender()
    {
        const int samples = 40;
        const int width = 1280;
        const int height = 720;
        var camera = Camera.main;
        Need(camera && SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Direct3D11,
            "D3D11 Play mode and the real tagged Main Camera are available");
        var renderTarget = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        var pixel = new Texture2D(1, 1, TextureFormat.RGB24, false);
        var prior = camera.targetTexture;
        var priorActive = RenderTexture.active;
        var times = new double[samples];
        var frameTimes = new double[samples];
        int callbacks = 0;
        int gpuReads = 0;
        var timer = System.Diagnostics.Stopwatch.StartNew();
        void OnRender(UnityEngine.Rendering.ScriptableRenderContext context, Camera rendered)
        {
            if (rendered == camera) callbacks++;
        }
        UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += OnRender;
        try
        {
            camera.targetTexture = renderTarget;
            renderTarget.Create();
            double lastFrame = timer.Elapsed.TotalMilliseconds;
            for (int i = -4; i < samples; i++)
            {
                yield return null;
                double start = timer.Elapsed.TotalMilliseconds;
                camera.Render();
                RenderTexture.active = renderTarget;
                pixel.ReadPixels(new Rect(width / 2, height / 2, 1, 1), 0, 0, false);
                RenderTexture.active = priorActive;
                if (i >= 0)
                {
                    times[i] = timer.Elapsed.TotalMilliseconds - start;
                    frameTimes[i] = start - lastFrame;
                    gpuReads++;
                }
                lastFrame = start;
            }
            Need(callbacks >= samples && gpuReads == samples, "Each measured D3D11 camera render completed its synchronous GPU readback");
            Array.Sort(times);
            Array.Sort(frameTimes);
            int p95 = Mathf.CeilToInt(samples * .95f) - 1;
            Debug.Log($"V46_SOUTH_RENDER camera={camera.name} position={camera.transform.position} " +
                $"device={SystemInfo.graphicsDeviceName} api={SystemInfo.graphicsDeviceType} " +
                $"target={width}x{height} timescale={Time.timeScale} samples={samples} cameraCallbacks={callbacks} " +
                $"gpuReadbacks={gpuReads} renderWithReadbackAvgMs={times.Average():F3} p95Ms={times[p95]:F3} " +
                $"offscreenLoopAvgMs={frameTimes.Average():F3} loopP95Ms={frameTimes[p95]:F3}");
        }
        finally
        {
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= OnRender;
            camera.targetTexture = prior;
            RenderTexture.active = priorActive;
            UnityEngine.Object.Destroy(renderTarget);
            UnityEngine.Object.Destroy(pixel);
        }
    }

    static IEnumerator CheckTargetSouthernSlot()
    {
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var host = GameObject.Find("Warehouse_Background_Fleet");
        var runner = host.GetComponents<MonoBehaviour>().First(x => x.GetType().Name == "WarehouseFleet");
        var type = runner.GetType();
        runner.enabled = false;
        var stock = ReadStock(runner);
        var slots = (Array)type.GetField("slots", fields).GetValue(runner);
        var workers = (IList)type.GetField("workers", fields).GetValue(runner);
        var outbound = workers[1];
        var cargoField = outbound.GetType().GetField("Cargo", fields);
        var rig = outbound.GetType().GetField("Rig", fields).GetValue(outbound);
        var blocker = rig.GetType().GetProperty("Obstruction");
        var approachTarget = type.GetMethod("ApproachTarget", fields);
        var traffic = (ForkliftTrafficCoordinator)type.GetProperty("Traffic", fields).GetValue(runner);
        var body = GameObject.Find("Forklift_Outbound_01").transform;
        int selected = -1;
        float best = float.PositiveInfinity;
        Vector3 selectedApproach = default;
        for (int i = 0; i < slots.Length; i++)
        {
            if (!stock.CargoAt(i)) continue;
            var slot = slots.GetValue(i);
            var facing = (Vector3)slot.GetType().GetField("Facing", fields).GetValue(slot);
            var approach = (Vector3)approachTarget.Invoke(runner, new[] { rig, slot });
            if (approach.x < 87f || approach.x > 94f || approach.z > 8f || facing.z < .5f) continue;
            float distance = Mathf.Abs(approach.x - 89.48f);
            if (distance >= best) continue;
            best = distance;
            selected = i;
            selectedApproach = approach;
        }
        Need(selected >= 0, "Real initial inventory contains a loaded-capable southern 3_2 slot");
        Transform targetCarton = stock.CargoAt(selected);
        var reserved = new List<WarehouseSlots.Ticket>();
        try
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (i == selected) continue;
                var ticket = stock.ReserveAt(!stock.CargoAt(i), i);
                if (ticket.Valid) reserved.Add(ticket);
            }
            runner.enabled = true;
            Debug.Log($"V46_SOUTH_TARGET slot={selected} approach={selectedApproach} selectedCargo={targetCarton.position} heldOtherCandidates={reserved.Count}");
            bool lifted = false, straightReverse = false, leftRack = false;
            int loggedMask = -1;
            float start = Time.time, wallStart = Time.realtimeSinceStartup, next = start;
            while (Time.time - start < 135f && Time.realtimeSinceStartup - wallStart < 90f)
            {
                bool loaded = (Transform)cargoField.GetValue(outbound) == targetCarton && !stock.CargoAt(selected);
                if (loaded)
                {
                    if (!lifted) Debug.Log($"V46_SOUTH_PICKUP body={body.position} cargo={targetCarton.position}");
                    lifted = true;
                    int held = traffic.OperationHeldMask(body.GetInstanceID());
                    if (held != loggedMask)
                    {
                        loggedMask = held;
                        Debug.Log($"V46_SOUTH_ROUTE_LEASE body={body.position} mask={held}");
                    }
                    if (!straightReverse && body.position.z < selectedApproach.z - 1.70f && body.forward.z > .92f)
                    {
                        straightReverse = true;
                        Debug.Log($"V46_SOUTH_STRAIGHT_REVERSE body={body.position} heading={body.forward}");
                    }
                    if (!leftRack && body.position.x < 79f)
                    {
                        leftRack = true;
                        Debug.Log($"V46_SOUTH_AISLE_CLEAR body={body.position} cargo={targetCarton.position}");
                        yield return SampleSouthernRender();
                    }
                    if (body.position.z > 65f && body.position.x >= 90f)
                    {
                        Debug.Log($"V46_SOUTH_DOOR_CLEAR body={body.position} cargo={targetCarton.position} straightReverse={straightReverse} leftRack={leftRack}");
                        Need(lifted && straightReverse && leftRack,
                            "The same selected carton backed out straight, left the rack aisle and crossed the real outbound door");
                        yield break;
                    }
                }
                if (Time.time >= next)
                {
                    next += 8f;
                    Debug.Log($"V46_SOUTH_PROGRESS body={body.position} heading={body.forward} loaded={loaded} obstruction={blocker.GetValue(rig)}");
                }
                yield return null;
            }
            throw new InvalidOperationException($"Southern rack check timed out at {body.position}: {blocker.GetValue(rig)} " +
                $"pickedUp={lifted} squareRetreat={straightReverse} aisleClear={leftRack}");
        }
        finally
        {
            foreach (var ticket in reserved) stock.Cancel(ticket);
        }
    }

    static WarehouseRackInventory<Transform> ReadStock(MonoBehaviour runner)
    {
        var field = runner.GetType().GetField("stock", BindingFlags.Instance | BindingFlags.NonPublic);
        return (WarehouseRackInventory<Transform>)field.GetValue(runner);
    }

    static IEnumerator CheckWarehouse(FactoryForkliftTransport forklifts)
    {
        var host = GameObject.Find("Warehouse_Background_Fleet");
        var runner = host.GetComponents<MonoBehaviour>().First(x => x.GetType().Name == "WarehouseFleet");
        var stock = ReadStock(runner);
        var slots = host.transform.parent.GetComponentsInChildren<FactoryV46RackSlot>();
        Need(slots.Length == 144, "144 real contacts across six rack structures");
        var baseline = Enumerable.Range(0, slots.Length).Select(stock.CargoAt).ToArray();
        var inbound = GameObject.Find("Forklift_Inbound_01").transform;
        var outbound = GameObject.Find("Forklift_Outbound_01").transform;
        var intake = (Component)typeof(FactoryForkliftTransport).GetField("backgroundFleet", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(forklifts);
        const BindingFlags field = BindingFlags.Instance | BindingFlags.NonPublic;
        var workers = (IList)runner.GetType().GetField("workers", field).GetValue(runner);
        var lastPlan = runner.GetType().Assembly.GetType("ForkliftNavigationRuntime")
            .GetProperty("LastFailure", BindingFlags.Static | BindingFlags.NonPublic);
        var traffic = host.GetComponent<ForkliftTrafficCoordinator>();
        foreach (var geometry in outbound.GetComponentsInChildren<ForkliftForkGeometry>())
        foreach (var blade in geometry.parts.Where(p => p.bladeOnly))
        {
            float min = float.PositiveInfinity, max = float.NegativeInfinity;
            for (int corner = 0; corner < 8; corner++)
            {
                var p = blade.localBounds.center + Vector3.Scale(blade.localBounds.extents,
                    new Vector3((corner & 1) == 0 ? 1f : -1f, (corner & 2) == 0 ? 1f : -1f, (corner & 4) == 0 ? 1f : -1f));
                float x = outbound.InverseTransformPoint(geometry.transform.TransformPoint(p)).x;
                min = Mathf.Min(x, min);
                max = Mathf.Max(x, max);
            }
            Debug.Log($"V46_QA_BLADE x=[{min:F3},{max:F3}]");
        }
        string State(int index, Transform body)
        {
            var worker = workers[index];
            var type = worker.GetType();
            var rig = type.GetField("Rig", field).GetValue(worker);
            var status = rig.GetType().GetProperty("Obstruction").GetValue(rig);
            var ticket = (WarehouseSlots.Ticket)type.GetField("Ticket", field).GetValue(worker);
            int owner = body.GetInstanceID();
            return "ticket=" + ticket.Valid + " held=" + traffic.OperationHeldMask(owner) +
                " pending=" + traffic.OperationPendingMask(owner) + " blocker=" + status;
        }
        for (int j = 0; j < 10; j++) forklifts.TryTakeSupplyLoad();
        float start = Time.time, next = start;
        var deposited = new HashSet<int>();
        var pickedUp = new HashSet<int>();
        while (Time.time - start < 210f)
        {
            if (Time.time > next)
            {
                Debug.Log("V46_QA_STOCK inbound=" + inbound.position + " outbound=" + outbound.position +
                    " deposited=" + deposited.Count + " pickedUp=" + pickedUp.Count +
                    " first " + State(0, inbound) + " second " + State(1, outbound) +
                    " lastQuery=" + lastPlan.GetValue(null));
                next += 12f;
            }
            for (int i = 0; i < slots.Length; i++)
            {
                var cargo = stock.CargoAt(i);
                if (cargo && !baseline[i] && deposited.Add(i))
                    Debug.Log("V46_QA_DEPOSIT real support=" + slots[i].transform.position);
                if (!cargo && baseline[i] && pickedUp.Add(i))
                    Debug.Log("V46_QA_PICKUP real support=" + slots[i].transform.position);
            }
            if (deposited.Count > 0 && pickedUp.Count > 0)
            {
                Need(intake && Vector3.Distance(inbound.position, outbound.position) > .5f,
                    "Separate trucks deposited and retrieved real rack stock");
                yield break;
            }
            yield return null;
        }
        throw new InvalidOperationException("Stock transfers timed out. Deposit " + deposited.Count + ", pickup " + pickedUp.Count);
    }

    static IEnumerator Until(Func<bool> check, float seconds, string message)
    {
        float end = Time.time + seconds;
        while (!check())
        {
            if (Time.time > end) throw new InvalidOperationException(message);
            yield return null;
        }
    }
    static void Need(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
        Debug.Log("V46_QA_OK " + message);
    }
}


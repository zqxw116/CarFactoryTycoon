using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Splines;
#if UNITY_EDITOR
using Unity.Collections;
using UnityEngine.Rendering;
#endif

/// <summary>Isolated authoring session using the factory's actual crew, stock and traffic APIs.</summary>
[DefaultExecutionOrder(200)]
public sealed class ProcessAuthoringPreview : MonoBehaviour
{
    public ProductionProgression progression;
    public GameObject[] processRoots;
    public FuelStation fuelStation;
    public bool FuelMode => fuelStation!=null && selectedProcess==progression.processes.Length;
    public CarController[] vehicleInstances;
    [HideInInspector] public GameObject factoryDollyVisual;
    public bool UsesV46Models => factoryDollyVisual != null;
    public int selectedProcess, selectedVehicle;
    public bool robotMode, autoRun;
    public float speed = 1f, vehicleSpeed = 1.2f;
    [SerializeField] bool idleAtStation;
    public bool Idle=>idleAtStation;
    public bool Running { get; private set; }
    public bool Paused { get; private set; }
    public int RunCount { get; private set; }
    public int CompletedRuns { get; private set; }
    public int FailedRuns { get; private set; }
    int fuelBeforeRun;
    public string Status { get; private set; } = "준비";
    public CarController Car => vehicleInstances != null && selectedVehicle >= 0 && selectedVehicle < vehicleInstances.Length ? vehicleInstances[selectedVehicle] : null;
    readonly Dictionary<PartStack,int> initialStock = new Dictionary<PartStack,int>();
    readonly Dictionary<PartStack,int> runStock = new Dictionary<PartStack,int>();
    float oldTimeScale, oldFixedStep;
    bool timeOwned, retryPending, retryPrefetch;
    float preparationTime;
    PrototypeProcessCrew Crew => PrototypeProcessCrew.Ensure(progression,selectedProcess);
    void Awake(){if(GetComponent<ProcessAuthoringCamera>()==null)gameObject.AddComponent<ProcessAuthoringCamera>();}
#if UNITY_EDITOR
    public static event Action<ProcessAuthoringPreview> BeforeSessionStart;
    ProcessAuthoringDoorForklift activeForklift;
    bool HasForklift => activeForklift && activeForklift.isActiveAndEnabled && activeForklift.HasRack;
    internal bool ForkliftDispatchActive => HasForklift && activeForklift.ManualActive;
    internal bool ForkliftNeedsVacancy => HasForklift && activeForklift.StockFull;
    internal bool CanDispatchForklift => !ActiveAttempt && HasForklift && !activeForklift.Busy;
    internal string ForkliftStatus => !HasForklift ? "이 공정에 하역 통로 없음" :
        activeForklift.Busy || !ActiveAttempt ? activeForklift.DispatchStatus : "공정 실행 중";

    internal void RegisterForklift(ProcessAuthoringDoorForklift forklift)
    {
        if (!HasForklift) activeForklift = forklift;
    }

    internal void DispatchForklift()
    {
        if (CanDispatchForklift) activeForklift.RequestManual();
    }
#endif
    void Start()
    {
#if UNITY_EDITOR
        BeforeSessionStart?.Invoke(this);
#endif
        oldTimeScale=Time.timeScale;oldFixedStep=Time.fixedDeltaTime;timeOwned=true;
        if(UnityEngine.SceneManagement.SceneManager.sceneCount!=1)
        {Status="편집 씬만 단독으로 열어 주세요";enabled=false;RestoreClock();return;}
        EconomyManager.Instance.currentMoney=100000000;
        foreach(var vehicle in vehicleInstances)if(vehicle!=null)CarBodyCollision.EnsureCreated(vehicle.gameObject);
        Select(selectedProcess,robotMode,selectedVehicle);
        if (UsesV46Models)
            gameObject.AddComponent<ProcessAuthoringControls>();
    }
    public void Select(int process, bool robot, int vehicle)
    {
        Stop();runStock.Clear();idleAtStation=false;
#if UNITY_EDITOR
        if (activeForklift) activeForklift.ClearDispatchStatus();
        activeForklift = null;
#endif
        foreach(var c in progression.GetComponents<PrototypeProcessCrew>())c.SetPreviewIdle(false);
        selectedProcess=Mathf.Clamp(process,0,fuelStation!=null?progression.processes.Length:progression.processes.Length-1);robotMode=robot;
        selectedVehicle=Mathf.Clamp(vehicle,0,vehicleInstances.Length-1);
        for(int i=0;i<processRoots.Length;i++)
        {
            processRoots[i].SetActive(i==selectedProcess);
            var arms=processRoots[i].transform.Find("RobotArms");if(arms!=null)arms.gameObject.SetActive(robot);
        }
        if(fuelStation!=null)fuelStation.gameObject.SetActive(FuelMode);
        for(int i=0;i<vehicleInstances.Length;i++)if(vehicleInstances[i]!=null)vehicleInstances[i].gameObject.SetActive(i==selectedVehicle);
        for(int i=0;i<progression.processes.Length;i++)
        {
            var entry=progression.processes[i];entry.hired=i==selectedProcess;entry.automated=robot&&i==selectedProcess;
            progression.RefreshProcess(i);
        }
        ProcessAuthoringLayout.Apply(progression,progression.authoringProfile);
        initialStock.Clear();
        if(!FuelMode)foreach(var stock in processRoots[selectedProcess].GetComponentsInChildren<PartStack>(true))initialStock[stock]=stock.Count;
        else {fuelStation.RestoreStaffing(true,robotMode);fuelStation.SetDutyStatus(true);}
        FactoryProcessGuards.ShowPreview(this);
        ResetVehicle();Status="준비 · 실행하거나 배치를 편집하세요";
    }
    void ResetVehicle(ProcessAuthoringProfile profile=null)
    {
        profile=profile??progression.authoringProfile;
        if(Car==null){Status="차종 프리팹이 없습니다";return;}
        var model=profile.vehicles[selectedVehicle];
        ProcessAuthoringLayout.ApplyVehicle(Car,profile,model.id);
        Car.SetPath(progression.mainSpline,vehicleSpeed,0f);
        if (UsesV46Models && Car.Dolly) Car.Dolly.SetSaddleRaised(true);
        if(FuelMode){foreach(var part in Car.GetComponentsInChildren<AssemblyPart>(true))part.SetAssembled();Car.isMoving=false;return;}
        var entry=progression.processes[selectedProcess];
        int earliest=int.MaxValue;PartType first=PartType.None;
        foreach(var part in entry.parts){int index=Constants.GetPartTypeIndex(part);if(index>=0&&index<earliest){earliest=index;first=part;}}
        if(first!=PartType.None)Car.SetCurretParts(first);
        Car.isMoving=false;
    }
    public bool ActiveAttempt => Running || retryPending;
    public void PlayOnce()
    {
#if UNITY_EDITOR
        if (ForkliftDispatchActive) return;
#endif
        if(Car==null)return;
        idleAtStation=false;if(!FuelMode)Crew.SetPreviewIdle(false);else fuelStation.SetDutyStatus(true);
        if(!FuelMode)
        {
            var available=Car.GetComponentsInChildren<AssemblyPart>(true);
            foreach(var type in progression.processes[selectedProcess].parts)
            {
                bool found=false;foreach(var part in available)if(part.myType==type){found=true;break;}
                if(!found){Stop();Status="이 차종에 부품 매핑이 없습니다: "+type;return;}
            }
        }
        Stop();
        runStock.Clear();foreach(var s in initialStock.Keys)runStock[s]=s.Count;
        ProcessAuthoringLayout.Apply(progression,progression.authoringProfile);
        ResetVehicle();if(!FuelMode){Crew.ReloadLayout();Crew.SetDutyStatus(true,false);}retryPending=true;preparationTime=0f;Paused=false;
        SetSpeed(speed);Status="대기 위치 준비 중";
    }
    public void Retry()
    {
#if UNITY_EDITOR
        if (ForkliftDispatchActive) return;
#endif
        idleAtStation=false;if(!FuelMode)Crew.SetPreviewIdle(false);else fuelStation.SetDutyStatus(true);
        Stop();RestoreStock(runStock.Count>0?runStock:initialStock);
        ProcessAuthoringLayout.Apply(progression,progression.authoringProfile,false);
        ResetVehicle();
        if(!FuelMode){Crew.ReloadLayout();Crew.SetDutyStatus(true,false);Crew.BeginPreviewPickup(Car);}
        retryPending=true;retryPrefetch=!FuelMode;preparationTime=0f;Status=FuelMode?"주유 재시도":"부품 먼저 집기 · 차량 진입 대기";Paused=false;SetSpeed(speed);
    }
    public void IdleAtStation()=>IdleAtStationWithProfile(progression.authoringProfile);
    public void IdleAtStationWithProfile(ProcessAuthoringProfile profile)
    {
        Stop();autoRun=false;idleAtStation=true;
        ProcessAuthoringLayout.Apply(progression,profile,false);
        if(Application.isPlaying)ResetVehicle(profile);
        else if(Car!=null)ProcessAuthoringLayout.ApplyVehicle(Car,profile,profile.vehicles[selectedVehicle].id);
        float stop=progression.authoringFuelAnchorProgress;
        if(!FuelMode)
        {
            var entry=progression.processes[selectedProcess];
            var record=profile.Find(entry.authoringId);var frame=ProcessAuthoringLayout.Frame(progression,entry);
            if(Application.isPlaying){Crew.SetPreviewIdle(true);stop=Crew.PreviewStopProgress(Car);}
            else stop=Mathf.Clamp01(entry.gateProgress+record.stopOffsetMeters/Mathf.Max(.01f,progression.mainSpline.CalculateLength()));
            if(entry.workers!=null)foreach(var worker in entry.workers)
            {
                if(worker==null)continue;var actor=record.FindActor(ProcessAuthoringLayout.Key(worker));if(actor==null)continue;
                worker.PrototypeRelease();
                ProcessAuthoringLayout.WithDistance(actor.home,actor.side,profile.actorDistance).Apply(worker.transform,frame);
                if(Application.isPlaying)worker.PrototypeMoveTo(worker.transform.position,Worker.WorkerState.Idle,null);
                else worker.currentState=Worker.WorkerState.Idle;
            }
        }
        else fuelStation.SetDutyStatus(false);
        if(Car!=null)
        {
            if(Application.isPlaying)Car.SetProgress(stop);
            else {var at=ProcessAuthoringLayout.FrameAt(progression.mainSpline,stop);Car.transform.SetPositionAndRotation(at.position,at.rotation);Car.pathProgress=stop;}
            Car.isMoving=false;
        }
        Status="Idle · 차량 정차 / 작업자 일반 대기 / 작업 안 함";
    }
    public void RestoreStock()
    {
#if UNITY_EDITOR
        if (ForkliftDispatchActive) return;
        if (HasForklift) activeForklift.ClearDispatchStatus();
#endif
        RestoreStock(initialStock);
    }
    void RestoreStock(Dictionary<PartStack,int> snapshot)
    {
        foreach(var pair in snapshot)
        {
            if (pair.Key.RestoreShuttleStock(pair.Value)) continue;
            int delta=pair.Value-pair.Key.Count;if(delta>0)pair.Key.Add(delta);
            while(pair.Key.Count>pair.Value)pair.Key.TryConsume();
            pair.Key.ResetReadySlot();
        }
    }
    public void Pause(bool value)
    {Paused=value;if(timeOwned)Time.timeScale=value?0f:speed;Status=value?"일시정지 · 실행/정지 모두 편집 가능":"실행 중";}
    public void SetSpeed(float value)
    {speed=Mathf.Clamp(value,.1f,20f);if(timeOwned&&!Paused)Time.timeScale=speed;}
    public void Stop()
    {
#if UNITY_EDITOR
        if (activeForklift) activeForklift.CancelManual();
#endif
        if(progression!=null)foreach(var crew in progression.GetComponents<PrototypeProcessCrew>())crew.CancelCycle();
        if(fuelStation!=null)fuelStation.CancelCycle();
        if(Car!=null)Car.isMoving=false;
        Running=false;retryPending=false;retryPrefetch=false;Paused=false;Status="정지";
        if(timeOwned)Time.timeScale=oldTimeScale;
    }
    void Update()
    {
        if(retryPending && FuelMode)
        {retryPending=false;Running=true;Car.isMoving=true;RunCount++;fuelBeforeRun=fuelStation.CompletedFuelCount;Status="주유 실행 중";}
        if(retryPending&&retryPrefetch)
        {
            preparationTime+=Time.deltaTime;
            if(Crew.PreviewPickupPending)
            {
                if(preparationTime>15f){Stop();Status="집기 위치 도달 불가 · 슬롯/잡기 위치를 확인하세요";}
                return;
            }
            retryPending=false;retryPrefetch=false;Running=true;Car.isMoving=true;RunCount++;Status="부품 집기 완료 · 차량 진입 중";
        }
        if(retryPending)
        {
            bool home=true;
            var entry=progression.processes[selectedProcess];
            var record=ProcessAuthoringLayout.Record(progression,entry);
            var frame=ProcessAuthoringLayout.Frame(progression,entry);
            if(entry.workers!=null)foreach(var w in entry.workers)
            {
                var data=record?.FindActor(ProcessAuthoringLayout.Key(w));if(w==null||data==null)continue;
                var goal=ProcessAuthoringLayout.WithDistance(data.home,data.side,progression.authoringProfile.actorDistance).WorldPosition(frame);
                if(w.gameObject.activeInHierarchy)home&=Vector3.Distance(w.transform.position,goal)<=w.arriveRadius+.01f;
            }
            if(robotMode && entry.robots!=null)foreach(var robot in entry.robots)
            {
                if(robot==null||robot.robotArm==null)continue;
                if (robot.robotArm.TryGetComponent<ProcessRecessedSuction>(out var fixedWrist) && fixedWrist.UsesProgram)
                {
                    home &= fixedWrist.AtHome;
                    continue;
                }
                var goal=robot.endPos!=null?robot.endPos:robot.stationPilePos;
                if(goal!=null && robot.robotArm.endEffector!=null)
                    home&=Vector3.Distance(robot.robotArm.endEffector.position,goal.position)<=.1f;
            }
            preparationTime+=Time.deltaTime;
            if(preparationTime>15f && !home){Stop();Status="대기 위치 도달 불가 · 목표/관절 범위를 확인하세요";return;}
            if(home)
            {retryPending=false;Running=true;Crew.SetDutyStatus(true,false);Car.isMoving=true;RunCount++;Status="실행 중";}
        }
        if(!Running||Paused||Car==null)return;
        if(Car.pathProgress>=.94f)
        {
            bool success=FuelMode?fuelStation.CompletedFuelCount>fuelBeforeRun:true;
            if(!FuelMode)foreach(var type in progression.processes[selectedProcess].parts)
            {
                bool complete=false;foreach(var part in Car.GetComponentsInChildren<AssemblyPart>(true))if(part.myType==type&&part.IsAssembled){complete=true;break;}
                success&=complete;
            }
            string detail=!FuelMode?Crew.LastFailure:null;
            Stop();if(success){CompletedRuns++;Status="1회 완료";}else{FailedRuns++;Status="통과 종료 · 미완료"+(string.IsNullOrEmpty(detail)?"":" · "+detail);}
            if(autoRun)PlayOnce();
        }
    }
    public void CloseTool(){Stop();if(timeOwned)Time.fixedDeltaTime=oldFixedStep;}
    void RestoreClock()
    {if(!timeOwned)return;Time.timeScale=oldTimeScale;Time.fixedDeltaTime=oldFixedStep;timeOwned=false;}
    void OnDisable(){Stop();RestoreClock();}
    void OnDestroy(){RestoreClock();}
}

#if UNITY_EDITOR
/// <summary>Services a compact stock conveyor from the outer aisle in the V46 Play preview.</summary>
internal sealed class ProcessAuthoringDoorForklift : MonoBehaviour
{
    const string ObjectName = "V46 door stock forklift";
    const string RigTemplatePath = "Assets/@Resource/Prefabs/Vehicles/Forklift_Optimized.prefab";
    const string RigSourcePath = "Assets/@Resource/Models/Vehicles/Forklift_Optimized/Forklift_Optimized.fbx";
    const string ProductionFolder = "Assets/@Resource/Models/Vehicles/Forklift_Production/";
    const string LanePaintPath = "Assets/@Resource/Models/Factory/Factory_V46_Art/Materials/Floor_paint___Safety_yellow.mat";
    const int BatchSize = RackFeedPath.MaxDoorDelivery;
    const float SupportTop = .106f;
    const float TransitClearance = .18f;
    const float WithdrawClearance = .08f;
    const float LiftSpeed = .7f;
    const float ApproachSpeed = 1.5f;
    const float LaneWidth = 5.10f;
    const float RearAllowance = 1.60f;
    const float ManualWaitSeconds = 12f;

    enum Leg { Parked, Raise, Approach, AlignForks, Dock, Land, Withdraw, BackOut, Return }

    static GameObject rigTemplate;
    static Material lanePaint;
    readonly Transform[] doors = new Transform[BatchSize];
    readonly Wheel[] wheels = new Wheel[4];
    readonly List<MeshFilter> sampleMeshes = new();
    readonly List<Material> sampleMaterials = new();
    ProcessAuthoringPreview preview;
    PartStack stock;
    Transform body, carriage;
    Mesh spreadForkMesh, laneMesh;
    MeshFilter fork;
    Mesh originalForkMesh;
    Matrix4x4 forkToBody;
    readonly Transform[] saddles = new Transform[2];
    float saddleCenter;
    bool nativeStockFork, nativeLandingCached;
    Pose nativeLandingTarget;
    float nativeLanding;
    Transform lane;
    Pose laneFrame = new Pose(Vector3.zero, Quaternion.identity);
    Vector3 laneIntake;
    Vector2 laneCoverFloor;
    float laneEnd, laneCenter;
    Pose dock, approach, depot;
    Vector3 sampleScale;
    Bounds sampleBounds;
    Leg leg;
    int appearance;
    float nextCheck, landingLift, travelLift;
    float manualWaitUntil;
    bool manualNeedsVacancy, manualConsumed, manualCommitted;
    string manualStatus = "";
    internal bool HasRack => stock && stock.isActiveAndEnabled && stock.RackFeedEnabled;
    internal bool StockFull => stock && stock.IsFull;
    internal bool Busy => ManualActive || leg != Leg.Parked;
    internal bool ManualActive { get; private set; }
    internal string DispatchStatus => ManualActive ? manualStatus :
        Busy ? "자동 보급 중" : manualStatus;

    public static void Ensure(ProcessAuthoringPreview preview, Transform parent, PartStack stock, Transform sample,
        Pose frame, Vector3 intake, Pose dock, Pose approach, Pose depot, float beltWidth, Vector2 coverDock, float rear)
    {
        if (!preview || !parent || !stock || !sample || !parent.gameObject.activeInHierarchy ||
            !Application.IsPlaying(parent.gameObject)) return;
        var existing = parent.Find(ObjectName);
        var delivery = existing ? existing.GetComponent<ProcessAuthoringDoorForklift>() : null;
        if (!IsStraightLane(frame, dock, approach, depot))
        {
            if (delivery) delivery.gameObject.SetActive(false);
            return;
        }
        if (!delivery)
        {
            if (!rigTemplate) rigTemplate = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(RigTemplatePath);
            if (!rigTemplate) return;
            var root = new GameObject(ObjectName) { hideFlags = HideFlags.DontSaveInEditor };
            root.transform.SetParent(parent, false);
            delivery = root.AddComponent<ProcessAuthoringDoorForklift>();
            if (!delivery.BindModel(rigTemplate))
            {
                Debug.LogError("Could not bind the production forklift visuals for the V46 stock preview.", root);
                root.SetActive(false);
                Destroy(root);
                return;
            }
        }
        delivery.preview = preview;
        delivery.ConfigureForkWidth(stock, beltWidth, coverDock.x);
        delivery.Configure(stock, sample, dock, approach, depot);
        delivery.ConfigureLane(frame, intake, dock, depot,
            coverDock.y > 0f ? new Vector2(-coverDock.y, rear - .20f) : Vector2.zero);
        delivery.gameObject.SetActive(true);
        preview.RegisterForklift(delivery);
    }

    static bool IsStraightLane(Pose frame, Pose dock, Pose approach, Pose depot)
    {
        var forward = dock.rotation * Vector3.forward;
        return Vector3.Dot(forward, frame.rotation * Vector3.back) > .999f &&
            Mathf.Abs(forward.y) < .001f && Quaternion.Angle(dock.rotation, approach.rotation) < .05f &&
            Quaternion.Angle(dock.rotation, depot.rotation) < .05f &&
            Vector3.Dot(forward, (dock.position - approach.position).normalized) > .999f &&
            Vector3.Dot(forward, (approach.position - depot.position).normalized) > .999f;
    }

    bool BindModel(GameObject model)
    {
        body = Instantiate(model, transform, false).transform;
        body.name = "Forklift_Production";
        var pieces = body.GetComponentsInChildren<MeshFilter>(true);
        if (!BindProductionVisuals(pieces)) return false;
        fork = Array.Find(pieces, part => part.name == "tripo_part_5");
        var rearPlate = Array.Find(pieces, part => part.name == "tripo_part_7");
        var innerMast = Array.Find(pieces, part => part.name == "tripo_part_8");
        if (!fork || !rearPlate || !innerMast) return false;
        carriage = new GameObject("Fork carriage").transform;
        carriage.SetParent(body, false);
        fork.transform.SetParent(carriage, true);
        rearPlate.transform.SetParent(carriage, true);
        innerMast.transform.SetParent(carriage, true);
        originalForkMesh = fork.sharedMesh;
        forkToBody = body.worldToLocalMatrix * fork.transform.localToWorldMatrix;
        string[] wheelNames = { "tripo_part_2", "tripo_part_3", "tripo_part_4", "tripo_part_6" };
        for (int i = 0; i < wheelNames.Length; i++)
        {
            var tire = Array.Find(pieces, part => part.name == wheelNames[i]);
            if (tire && tire.sharedMesh) wheels[i] = new Wheel(body, tire);
        }
        return true;
    }

    static bool BindProductionVisuals(MeshFilter[] targets)
    {
        var source = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(ProductionFolder + "Forklift_Production.fbx");
        var rigSource = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(RigSourcePath);
        var chassisMesh = UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>(ProductionFolder + "Forklift_Production_Chassis.asset");
        var mastMesh = UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>(ProductionFolder + "Forklift_Production_FixedMast.asset");
        if (!source || !rigSource || !chassisMesh || !mastMesh) return false;

        var sourceParts = source.GetComponentsInChildren<MeshFilter>(true);
        var sourceChassis = Array.Find(sourceParts, part => part.name == "tripo_part_0");
        var anchor = Array.Find(rigSource.GetComponentsInChildren<MeshFilter>(true), part => part.name == "tripo_part_0");
        var targetChassis = Array.Find(targets, part => part.name == "tripo_part_0");
        var guard = Array.Find(sourceParts, part => part.name == "Overhead_Guard");
        if (!sourceChassis || !anchor || !targetChassis || !guard) return false;

        // Match the Nov. 22 production scene installation. The calibrated chassis and
        // fixed mast are already in template units. The other meshes retain FBX units.
        float templateUnits = anchor.transform.lossyScale.x;
        float importRatio = sourceChassis.transform.lossyScale.x / templateUnits;
        foreach (var target in targets)
        {
            var part = Array.Find(sourceParts, candidate => candidate.name == target.name);
            if (!part || !part.sharedMesh || !part.TryGetComponent<MeshRenderer>(out var sourceRenderer) ||
                !target.TryGetComponent<MeshRenderer>(out var targetRenderer)) return false;
            targetRenderer.sharedMaterials = sourceRenderer.sharedMaterials;
            switch (target.name)
            {
                case "tripo_part_0": target.sharedMesh = chassisMesh; break;
                case "tripo_part_1": target.sharedMesh = mastMesh; break;
                default:
                    target.sharedMesh = part.sharedMesh;
                    target.transform.localScale *= importRatio;
                    break;
            }
        }

        var chassis = targetChassis.transform;
        var donor = sourceChassis.transform;
        var donorInverse = Quaternion.Inverse(donor.rotation);
        var canopy = Instantiate(guard.gameObject, chassis.parent, false).transform;
        canopy.name = guard.name;
        canopy.SetPositionAndRotation(
            chassis.TransformPoint(donorInverse * (guard.transform.position - donor.position) / templateUnits),
            chassis.rotation * donorInverse * guard.transform.rotation);
        canopy.localScale = chassis.localScale * importRatio;
        return true;
    }

    void ConfigureForkWidth(PartStack source, float beltWidth, float shuttleDockWidth)
    {
        bool useNativeFork = shuttleDockWidth > 0f;
        if (nativeStockFork != useNativeFork) nativeLandingCached = false;
        nativeStockFork = useNativeFork;
        if (nativeStockFork)
        {
            if (fork.sharedMesh == originalForkMesh && !saddles[0] && !saddles[1]) return;
            fork.sharedMesh = originalForkMesh;
            if (spreadForkMesh) Destroy(spreadForkMesh);
            spreadForkMesh = null;
            for (int i = 0; i < saddles.Length; i++)
            {
                if (!saddles[i]) continue;
                saddles[i].gameObject.SetActive(false);
                Destroy(saddles[i].gameObject);
                saddles[i] = null;
            }
            return;
        }

        float lateral = source.RackCarrierThickness > 0f ? beltWidth * .5f + .08f : source.partType switch
        {
            PartType.Engine_22 => .43f,
            PartType.EngineCover_23 => .49f,
            _ => .60f
        };
        if (spreadForkMesh && Mathf.Approximately(lateral, saddleCenter)) return;
        if (spreadForkMesh) Destroy(spreadForkMesh);
        saddleCenter = lateral;
        spreadForkMesh = CreateWideForkMesh(originalForkMesh, forkToBody, lateral - .35f);
        fork.sharedMesh = spreadForkMesh;
        if (!saddles[0]) AddForkSaddles(fork.GetComponent<MeshRenderer>().sharedMaterial);
        for (int i = 0; i < saddles.Length; i++)
        {
            var position = saddles[i].localPosition;
            position.x = i == 0 ? -lateral : lateral;
            saddles[i].localPosition = position;
        }
    }

    static Mesh CreateWideForkMesh(Mesh source, Matrix4x4 forkToBody, float spread)
    {
        // The production mesh fuses both fork blades to the lower carriage. Leave the mast
        // and upper carriage intact and spread the blades at their shoulders in body space.
        using var read = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(source);
        var data = read[0];
        using var vertices = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp);
        using var normals = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp);
        using var uv = new NativeArray<Vector2>(data.vertexCount, Allocator.Temp);
        data.GetVertices(vertices);
        data.GetNormals(normals);
        data.GetUVs(0, uv);
        var bodyToFork = forkToBody.inverse;
        var widened = vertices.ToArray();
        for (int i = 0; i < widened.Length; i++)
            widened[i] = bodyToFork.MultiplyPoint3x4(SpreadTineVertex(forkToBody.MultiplyPoint3x4(widened[i]), spread));

        var mesh = new Mesh { name = "V46 wide fork carriage", hideFlags = HideFlags.DontSaveInEditor };
        mesh.vertices = widened;
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uv);
        mesh.subMeshCount = data.subMeshCount;
        for (int i = 0; i < mesh.subMeshCount; i++)
        {
            var section = data.GetSubMesh(i);
            using var indices = new NativeArray<int>(section.indexCount, Allocator.Temp);
            data.GetIndices(indices, i, true);
            mesh.SetIndices(indices, section.topology, i, false);
        }
        if (data.HasVertexAttribute(VertexAttribute.Tangent)) mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    static Vector3 SpreadTineVertex(Vector3 point, float spread)
    {
        float shoulder = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.88f, 1.28f, point.z));
        float belowCarriage = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.125f, .26f, point.y));
        float offCenter = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.13f, .23f, Mathf.Abs(point.x)));
        point.x += Mathf.Sign(point.x) * spread * shoulder * belowCarriage * offCenter;
        return point;
    }

    void AddForkSaddles(Material material)
    {
        // The same saddle supports each of the three longitudinal loading positions.
        const float start = 1.38f, tip = 2.52f, thickness = .04f;
        for (int side = -1; side <= 1; side += 2)
        {
            var rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rail.name = side < 0 ? "Left fork saddle" : "Right fork saddle";
            var collider = rail.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            rail.transform.SetParent(carriage, false);
            rail.transform.localPosition = new Vector3(0f, SupportTop - thickness * .5f, (start + tip) * .5f);
            rail.transform.localScale = new Vector3(.12f, thickness, tip - start);
            rail.GetComponent<MeshRenderer>().sharedMaterial = material;
            saddles[side < 0 ? 0 : 1] = rail.transform;
        }
    }

    void Configure(PartStack source, Transform door, Pose newDock, Pose newApproach, Pose newDepot)
    {
        var newScale = door.lossyScale;
        var newBounds = source.ItemLocalBounds;
        int newAppearance = DoorAppearance(door);
        bool rebuild = !doors[0] || newScale != sampleScale || newBounds != sampleBounds || newAppearance != appearance;
        if (!rebuild && stock == source && SamePose(dock, newDock) &&
            SamePose(approach, newApproach) && SamePose(depot, newDepot)) return;
        CancelManual();
        if (stock) stock.ReleaseRackDelivery(this);
        stock = source;
        dock = newDock;
        approach = newApproach;
        depot = newDepot;
        sampleBounds = newBounds;
        nativeLandingCached = false;
        if (rebuild)
        {
            sampleScale = newScale;
            appearance = newAppearance;
            BuildDoorVisuals(door);
        }
        Park();
    }

    static bool SamePose(Pose a, Pose b) => (a.position - b.position).sqrMagnitude < .000001f &&
        Quaternion.Angle(a.rotation, b.rotation) < .05f;

    void ConfigureLane(Pose frame, Vector3 intake, Pose dockPose, Pose depotPose, Vector2 coverFloor)
    {
        var inverse = Quaternion.Inverse(frame.rotation);
        float center = (inverse * (dockPose.position - frame.position)).x;
        float end = (inverse * (depotPose.position - frame.position)).z + RearAllowance;
        if (lane && SamePose(laneFrame, frame) && laneIntake == intake &&
            Mathf.Approximately(laneCenter, center) && Mathf.Approximately(laneEnd, end) &&
            laneCoverFloor == coverFloor) return;

        var slab = preview.transform.Find("V46 line and floor/Production slab");
        if (!slab || !slab.TryGetComponent<MeshFilter>(out var slabFilter) || !slabFilter.sharedMesh ||
            !slab.TryGetComponent<MeshRenderer>(out var slabRenderer)) return;
        if (!lanePaint) lanePaint = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(LanePaintPath);
        if (!lanePaint) return;

        var frameToWorld = Matrix4x4.TRS(frame.position, frame.rotation, Vector3.one);
        var slabToFrame = frameToWorld.inverse * slab.localToWorldMatrix;
        var bounds = slabFilter.sharedMesh.bounds;
        var slabCenter = slabToFrame.MultiplyPoint3x4(bounds.center);
        var slabExtent = Abs(slabToFrame.MultiplyVector(Vector3.right * bounds.extents.x)) +
            Abs(slabToFrame.MultiplyVector(Vector3.up * bounds.extents.y)) +
            Abs(slabToFrame.MultiplyVector(Vector3.forward * bounds.extents.z));
        var slabMin = slabCenter - slabExtent;
        var slabMax = slabCenter + slabExtent;
        float left = center - LaneWidth * .5f;
        float right = center + LaneWidth * .5f;
        float y = slabMax.y;
        const float stripeWidth = .10f;
        const float paintOffset = .004f;
        var vertices = new List<Vector3>(28);
        var concrete = new List<int>(24);
        var paint = new List<int>(18);

        // Cover only the portions beyond the clipped production slab, at the same elevation.
        float start = intake.z;
        float insideStart = Mathf.Max(start, slabMin.z);
        float insideEnd = Mathf.Min(end, slabMax.z);
        Quad(concrete, left, start, right, Mathf.Min(end, slabMin.z), y);
        Quad(concrete, left, Mathf.Max(start, slabMax.z), right, end, y);
        Quad(concrete, left, insideStart, Mathf.Min(right, slabMin.x), insideEnd, y);
        Quad(concrete, Mathf.Max(left, slabMax.x), insideStart, right, insideEnd, y);
        if (coverFloor.x < slabMin.x)
            Quad(concrete, coverFloor.x, coverFloor.y, slabMin.x, start, y);

        int concreteVertices = vertices.Count;
        Quad(paint, left, start, left + stripeWidth, end, y + paintOffset);
        Quad(paint, right - stripeWidth, start, right, end, y + paintOffset);
        Quad(paint, center - 1.15f, start + .32f, center + 1.15f, start + .44f, y + paintOffset);

        var uv = new Vector2[vertices.Count];
        var slabMaterial = slabRenderer.sharedMaterial;
        if (concreteVertices > 0)
        {
            var seam = new Vector3(Mathf.Clamp(center, slabMin.x, slabMax.x), y,
                Mathf.Clamp(start, slabMin.z, slabMax.z));
            var frameToSlab = slab.worldToLocalMatrix * frameToWorld;
            slabMaterial = MapSlabTexture(slabFilter.sharedMesh, slabRenderer, frameToSlab, seam,
                vertices, concreteVertices, uv);
        }
        if (!lane)
        {
            lane = new GameObject("V46 straight forklift lane") { hideFlags = HideFlags.DontSaveInEditor }.transform;
            lane.SetParent(transform, false);
            laneMesh = new Mesh { name = "V46 straight forklift lane", hideFlags = HideFlags.DontSaveInEditor };
            lane.gameObject.AddComponent<MeshFilter>().sharedMesh = laneMesh;
            lane.gameObject.AddComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
        lane.SetPositionAndRotation(frame.position, frame.rotation);
        lane.GetComponent<MeshRenderer>().sharedMaterials = new[] { slabMaterial, lanePaint };
        laneMesh.Clear();
        laneMesh.SetVertices(vertices);
        laneMesh.uv = uv;
        laneMesh.subMeshCount = 2;
        laneMesh.SetTriangles(concrete, 0);
        laneMesh.SetTriangles(paint, 1);
        laneMesh.RecalculateNormals();
        laneMesh.RecalculateTangents();
        laneFrame = frame;
        laneIntake = intake;
        laneEnd = end;
        laneCenter = center;
        laneCoverFloor = coverFloor;

        void Quad(List<int> triangles, float x0, float z0, float x1, float z1, float height)
        {
            if (x1 - x0 < .001f || z1 - z0 < .001f) return;
            int first = vertices.Count;
            vertices.Add(new Vector3(x0, height, z0));
            vertices.Add(new Vector3(x0, height, z1));
            vertices.Add(new Vector3(x1, height, z1));
            vertices.Add(new Vector3(x1, height, z0));
            triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }
    }

    static Vector3 Abs(Vector3 vector) => new(Mathf.Abs(vector.x), Mathf.Abs(vector.y), Mathf.Abs(vector.z));

    static Material MapSlabTexture(Mesh slab, MeshRenderer renderer, Matrix4x4 frameToSlab,
        Vector3 seam, List<Vector3> corners, int count, Vector2[] result)
    {
        for (int i = 0; i < count; i++) result[i] = new Vector2(corners[i].x, corners[i].z);
        var material = renderer.sharedMaterial;
        if (!slab.isReadable) return material;
        var vertices = slab.vertices;
        var uv = slab.uv;
        if (uv.Length != vertices.Length) return material;

        var localSeam = frameToSlab.MultiplyPoint3x4(seam);
        var materials = renderer.sharedMaterials;
        float closest = float.PositiveInfinity;
        int a = 0, b = 0, c = 0;
        for (int section = 0; section < Mathf.Min(materials.Length, slab.subMeshCount); section++)
        {
            if (!materials[section] || slab.GetTopology(section) != MeshTopology.Triangles) continue;
            var indices = slab.GetTriangles(section);
            for (int i = 0; i + 2 < indices.Length; i += 3)
            {
                var p = vertices[indices[i]];
                var q = vertices[indices[i + 1]];
                var r = vertices[indices[i + 2]];
                if (Mathf.Abs(p.y - slab.bounds.max.y) > .04f || Mathf.Abs(q.y - p.y) > .01f ||
                    Mathf.Abs(r.y - p.y) > .01f || Vector3.Cross(q - p, r - p).y < .001f) continue;
                float distance = ((p + q + r) / 3f - localSeam).sqrMagnitude;
                if (distance >= closest) continue;
                closest = distance;
                material = materials[section];
                a = indices[i];
                b = indices[i + 1];
                c = indices[i + 2];
            }
        }
        if (float.IsPositiveInfinity(closest)) return material;
        var origin = vertices[a];
        var axisB = vertices[b] - origin;
        var axisC = vertices[c] - origin;
        float determinant = axisB.x * axisC.z - axisB.z * axisC.x;
        for (int i = 0; i < count; i++)
        {
            var position = frameToSlab.MultiplyPoint3x4(corners[i]) - origin;
            float weightB = (position.x * axisC.z - position.z * axisC.x) / determinant;
            float weightC = (axisB.x * position.z - axisB.z * position.x) / determinant;
            result[i] = uv[a] + weightB * (uv[b] - uv[a]) + weightC * (uv[c] - uv[a]);
        }
        return material;
    }

    int DoorAppearance(Transform sample)
    {
        // The stock can supply a different pooled display after pickup. Hash the shared visual
        // assets and child-local poses so an otherwise identical layout pass leaves a live trip alone.
        sample.GetComponentsInChildren(true, sampleMeshes);
        var signature = new HashCode();
        foreach (var filter in sampleMeshes)
        {
            if (!VisibleMesh(sample, filter, out var source)) continue;
            signature.Add(filter.sharedMesh.GetInstanceID());
            for (var part = filter.transform; part != sample; part = part.parent)
            {
                signature.Add(part.localPosition);
                signature.Add(part.localRotation);
                signature.Add(part.localScale);
            }
            source.GetSharedMaterials(sampleMaterials);
            signature.Add(sampleMaterials.Count);
            foreach (var material in sampleMaterials) signature.Add(material ? material.GetInstanceID() : 0);
            signature.Add(source.shadowCastingMode);
            signature.Add(source.receiveShadows);
        }
        return signature.ToHashCode();
    }

    static bool VisibleMesh(Transform sample, MeshFilter filter, out MeshRenderer source)
    {
        if (!filter.TryGetComponent(out source) || !source.enabled || !filter.sharedMesh) return false;
        for (var part = filter.transform; part != sample; part = part.parent)
            if (!part.gameObject.activeSelf) return false;
        return true;
    }

    void BuildDoorVisuals(Transform sample)
    {
        var scale = carriage.lossyScale;
        for (int i = 0; i < doors.Length; i++)
        {
            if (doors[i])
            {
                doors[i].gameObject.SetActive(false);
                Destroy(doors[i].gameObject);
            }
            var door = new GameObject($"{stock.partType} forklift load {i + 1}").transform;
            door.gameObject.SetActive(false);
            door.SetParent(carriage, false);
            door.localScale = new Vector3(sampleScale.x / scale.x, sampleScale.y / scale.y, sampleScale.z / scale.z);
            foreach (var filter in sampleMeshes)
            {
                if (!VisibleMesh(sample, filter, out var source)) continue;
                var mesh = new GameObject(filter.name).transform;
                mesh.SetParent(door, false);
                mesh.SetLocalPositionAndRotation(sample.InverseTransformPoint(filter.transform.position),
                    Quaternion.Inverse(sample.rotation) * filter.transform.rotation);
                var childScale = filter.transform.lossyScale;
                mesh.localScale = new Vector3(childScale.x / sampleScale.x, childScale.y / sampleScale.y, childScale.z / sampleScale.z);
                mesh.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var renderer = mesh.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = source.sharedMaterials;
                renderer.shadowCastingMode = source.shadowCastingMode;
                renderer.receiveShadows = source.receiveShadows;
            }
            doors[i] = door;
        }
    }

    bool TryLoad(int requested)
    {
        int count = stock.ReserveRackDelivery(this, nativeStockFork ? 1 : requested);
        if (count <= 0) return false;
        var dockInverse = Quaternion.Inverse(dock.rotation);
        for (int i = 0; i < count; i++)
        {
            if (!stock.TryGetRackDeliveryPose(i, out var target))
            {
                stock.ReleaseRackDelivery(this);
                return false;
            }
            if (i == 0)
            {
                if (nativeStockFork)
                {
                    if (!TryNativeLanding(target, out landingLift))
                    {
                        stock.ReleaseRackDelivery(this);
                        return false;
                    }
                }
                else
                {
                    // Match the oriented part bounds used by the cassette to set its roller height.
                    var lowest = target.position.y + (target.rotation * Vector3.Scale(sampleBounds.center, sampleScale)).y;
                    var extent = Vector3.Scale(sampleBounds.extents, sampleScale);
                    lowest -= Mathf.Abs((target.rotation * Vector3.right).y * extent.x) +
                        Mathf.Abs((target.rotation * Vector3.up).y * extent.y) +
                        Mathf.Abs((target.rotation * Vector3.forward).y * extent.z);
                    landingLift = lowest - stock.RackCarrierThickness - dock.position.y - SupportTop;
                }
                travelLift = landingLift + TransitClearance;
            }
            doors[i].SetLocalPositionAndRotation(
                dockInverse * (target.position - dock.position - Vector3.up * landingLift),
                dockInverse * target.rotation);
        }
        // At the depot, the upright load is already staged on the blades at landing height.
        carriage.localPosition = Vector3.up * landingLift;
        for (int i = 0; i < count; i++) doors[i].gameObject.SetActive(true);
        return true;
    }

    bool TryNativeLanding(Pose target, out float height)
    {
        if (nativeLandingCached && SamePose(nativeLandingTarget, target))
        {
            height = nativeLanding;
            return !float.IsPositiveInfinity(height);
        }

        // Each shuttle reserves one fixed loading seat. Measure the actual load mesh once
        // in that pose and keep it seated on the bare production fork while in transit.
        var dockInverse = Quaternion.Inverse(dock.rotation);
        var toDock = Matrix4x4.TRS(dockInverse * (target.position - dock.position),
            dockInverse * target.rotation, sampleScale);
        var display = doors[0];
        float clearance = float.PositiveInfinity;
        foreach (var part in display.GetComponentsInChildren<MeshFilter>(true))
        {
            var meshToDock = toDock * display.worldToLocalMatrix * part.transform.localToWorldMatrix;
            using var read = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(part.sharedMesh);
            var data = read[0];
            using var positions = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp);
            data.GetVertices(positions);
            var vertices = positions.ToArray();
            for (int i = 0; i < vertices.Length; i++) vertices[i] = meshToDock.MultiplyPoint3x4(vertices[i]);
            for (int section = 0; section < data.subMeshCount; section++)
            {
                var submesh = data.GetSubMesh(section);
                if (submesh.topology != MeshTopology.Triangles) continue;
                using var indices = new NativeArray<int>(submesh.indexCount, Allocator.Temp);
                data.GetIndices(indices, section, true);
                for (int i = 0; i < indices.Length; i += 3)
                {
                    var a = vertices[indices[i]];
                    var b = vertices[indices[i + 1]];
                    var c = vertices[indices[i + 2]];
                    clearance = Mathf.Min(clearance, NativeForkClearance(a, b, c));
                }
            }
        }

        height = clearance;
        nativeLandingTarget = target;
        nativeLanding = height;
        nativeLandingCached = true;
        return !float.IsPositiveInfinity(height);
    }

    static float NativeForkClearance(Vector3 a, Vector3 b, Vector3 c)
    {
        // Body-space survey of the production fork ahead of its heel. The main tread
        // falls 17.36 mm/m after Z=2.497 m. Exclude the small steep final toe bevel.
        const float inner = .2724f, outer = .4210f, start = 1.86f, end = 2.994f;
        const float crown = .066734f, taperStart = 2.497f, taper = .01736f;
        float clearance = float.PositiveInfinity;
        Span<Vector3> polygon = stackalloc Vector3[8];
        Span<Vector3> temporary = stackalloc Vector3[8];
        for (int side = -1; side <= 1; side += 2)
        {
            polygon[0] = a;
            polygon[1] = b;
            polygon[2] = c;
            int count = ClipForkFootprint(polygon, 3, temporary, 0, inner * side, side);
            count = ClipForkFootprint(temporary, count, polygon, 0, outer * side, -side);
            count = ClipForkFootprint(polygon, count, temporary, 2, start, 1);
            count = ClipForkFootprint(temporary, count, polygon, 2, end, -1);
            for (int i = 0; i < count; i++)
            {
                var current = polygon[i];
                clearance = Mathf.Min(clearance, current.y - crown + taper * Mathf.Max(0f, current.z - taperStart));
                var next = polygon[(i + 1) % count];
                if ((current.z < taperStart) == (next.z < taperStart)) continue;
                float atCrown = Mathf.LerpUnclamped(current.y, next.y, (taperStart - current.z) / (next.z - current.z));
                clearance = Mathf.Min(clearance, atCrown - crown);
            }
        }
        return clearance;
    }

    static int ClipForkFootprint(Span<Vector3> input, int count, Span<Vector3> output, int axis, float edge, int side)
    {
        if (count == 0) return 0;
        int length = 0;
        var previous = input[count - 1];
        float last = (previous[axis] - edge) * side;
        for (int i = 0; i < count; i++)
        {
            var point = input[i];
            float current = (point[axis] - edge) * side;
            if ((last < 0f) != (current < 0f)) output[length++] = Vector3.LerpUnclamped(previous, point, last / (last - current));
            if (current >= 0f) output[length++] = point;
            previous = point;
            last = current;
        }
        return length;
    }

    internal void RequestManual()
    {
        if (Busy || !HasRack) return;
        ManualActive = true;
        manualNeedsVacancy = stock.IsFull;
        manualConsumed = false;
        manualCommitted = false;
        manualWaitUntil = Time.time + ManualWaitSeconds;
        manualStatus = manualNeedsVacancy ? "픽업 슬롯 대기" : "벨트 정렬 대기";
    }

    void BeginManualTrip()
    {
        if (Time.time >= manualWaitUntil)
        {
            CancelManual(manualNeedsVacancy ? "픽업 슬롯 사용 중" : "하역 자리 확보 실패");
            return;
        }
        if (manualNeedsVacancy)
        {
            if (stock.IsFull)
            {
                if (!stock.TryTakeReady(this, null, out _, out _)) return;
                manualConsumed = true;
            }
            manualNeedsVacancy = false;
            manualStatus = "벨트 정렬 대기";
            return;
        }
        if (!TryLoad(1)) return;
        manualStatus = "지게차 이동 중";
        leg = Leg.Raise;
    }

    internal void ClearDispatchStatus() => manualStatus = "";

    internal void CancelManual(string reason = "배차 취소")
    {
        if (!ManualActive) return;
        ManualActive = false;
        manualStatus = manualCommitted ? "1개 입고 · 배차 종료" :
            manualConsumed ? reason + " · 재고 1개 사용" : reason;
        if (stock) stock.ReleaseRackDelivery(this);
        Park();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (!HasRack)
        {
            CancelManual("하역 통로 닫힘");
            return;
        }
        if (dt <= 0f) return;

        switch (leg)
        {
            case Leg.Parked:
                if (ManualActive)
                {
                    BeginManualTrip();
                    break;
                }
                if (!preview || !preview.ActiveAttempt) break;
                if (stock.IsFull || Time.time < nextCheck) break;
                nextCheck = Time.time + .4f;
                if (TryLoad(BatchSize)) leg = Leg.Raise;
                break;
            case Leg.Raise:
                if (LiftTo(travelLift, dt)) leg = Leg.Approach;
                break;
            case Leg.Approach:
                if (DriveTo(approach, ApproachSpeed, dt)) leg = Leg.AlignForks;
                break;
            case Leg.AlignForks:
                // Lower the attached load to bearing height before the open ends of the
                // saddles enter beneath the footprints of any already-seated panels.
                if (LiftTo(landingLift, dt)) leg = Leg.Dock;
                break;
            case Leg.Dock:
                if (ManualActive) manualStatus = "하역 위치 진입";
                if (DriveTo(dock, .65f, dt)) leg = Leg.Land;
                break;
            case Leg.Land:
                if (!LiftTo(landingLift, dt)) break;
                // Door roots coincide with their reserved staging positions at the moment of credit.
                bool committed = stock.CommitRackDelivery(this, holdIntake: true) > 0;
                if (committed) HideLoad();
                if (ManualActive)
                {
                    manualCommitted = committed;
                    manualStatus = committed ? "1개 입고 · 복귀 중" : "하역 실패 · 복귀 중";
                }
                leg = Leg.Withdraw;
                break;
            case Leg.Withdraw:
                // A rejected load stays attached and backs out at the same bearing height.
                if (!LiftTo(doors[0].gameObject.activeSelf ? landingLift : landingLift - WithdrawClearance, dt)) break;
                // The rack can move the landed panels now that the saddles are below their bottoms.
                stock.ReleaseRackDelivery(this);
                leg = Leg.BackOut;
                break;
            case Leg.BackOut:
                if (DriveTo(approach, .65f, dt)) leg = Leg.Return;
                break;
            case Leg.Return:
                if (DriveTo(depot, ApproachSpeed, dt))
                {
                    if (ManualActive)
                    {
                        ManualActive = false;
                        manualStatus = manualCommitted ? "하역 완료 · 1개 입고" : "하역 실패";
                    }
                    Park();
                }
                break;
        }
    }

    bool DriveTo(Pose target, float speed, float dt)
    {
        var position = Vector3.MoveTowards(body.position, target.position, speed * dt);
        float signedTravel = Vector3.Dot(position - body.position, body.forward);
        body.position = position;
        foreach (var wheel in wheels) wheel?.Roll(signedTravel);
        return position == target.position;
    }

    bool LiftTo(float height, float dt)
    {
        float newHeight = Mathf.MoveTowards(carriage.localPosition.y, height, LiftSpeed * dt);
        carriage.localPosition = Vector3.up * newHeight;
        return newHeight == height;
    }

    void HideLoad()
    {
        foreach (var door in doors)
            if (door && door.gameObject.activeSelf) door.gameObject.SetActive(false);
    }

    void Park()
    {
        HideLoad();
        body.SetPositionAndRotation(depot.position, depot.rotation);
        carriage.localPosition = Vector3.up * .12f;
        leg = Leg.Parked;
        nextCheck = Time.time + .45f;
    }

    void OnDisable()
    {
        CancelManual();
        if (stock) stock.ReleaseRackDelivery(this);
        if (stock && carriage) Park();
    }

    void OnDestroy()
    {
        if (spreadForkMesh) Destroy(spreadForkMesh);
        if (laneMesh) Destroy(laneMesh);
    }

    sealed class Wheel
    {
        readonly Transform pivot;
        readonly float radius;
        float angle;

        public Wheel(Transform body, MeshFilter wheel)
        {
            pivot = new GameObject("Pivot " + wheel.name).transform;
            pivot.SetParent(body, false);
            var bounds = wheel.sharedMesh.bounds;
            pivot.position = wheel.transform.TransformPoint(bounds.center);
            radius = Mathf.Max(.05f, Mathf.Max(wheel.transform.TransformVector(Vector3.right * bounds.extents.x).magnitude,
                wheel.transform.TransformVector(Vector3.forward * bounds.extents.z).magnitude));
            wheel.transform.SetParent(pivot, true);
        }

        public void Roll(float distance)
        {
            angle = Mathf.Repeat(angle + Mathf.Rad2Deg * distance / radius, 360f);
            pivot.localRotation = Quaternion.AngleAxis(angle, Vector3.right);
        }
    }
}
#endif

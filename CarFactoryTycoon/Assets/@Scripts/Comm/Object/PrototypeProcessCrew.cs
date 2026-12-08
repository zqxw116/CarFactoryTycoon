using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Splines;

/// <summary>Prototype timed assembly. Legacy stopping/continuous-work controllers remain available to old scenes.</summary>
public sealed class PrototypeProcessCrew : MonoBehaviour, ILineGate, ITargetedLineGate
{
    public ProductionProgression progression;
    public int processIndex;
    public bool WorkersOnDuty = true, Overtime;
    public int CompletedPartCount { get; private set; }
    public int StrikeCount { get; private set; }
    public int MissedPartCount { get; private set; }
    public CarController CurrentCar => car;
    public AssemblyPart PreviewPartFor(Worker worker)
    {foreach(var s in slots)if(s.worker==worker)return s.part;return null;}
#if UNITY_EDITOR
    public bool TryGetPreviewAttachment(ref int slotIndex, out AssemblyPart part, out float progress)
    {
        part = null;
        progress = 0f;
        if (PreviewIdle || previewAwaitingEntry || !car) return false;

        while (slotIndex < slots.Count)
        {
            var slot = slots[slotIndex++];
            if (slot.phase != Phase.Attach || !slot.part || !slot.part.IsPlayerAttaching) continue;

            if (slot.worker)
            {
                // Approaching the work stand leaves elapsed at zero until the part starts fitting.
                if (slot.elapsed <= 0f) continue;
                progress = Mathf.Clamp01(slot.elapsed / Mathf.Max(.01f, Settings.npcAttachSeconds));
            }
            else
            {
                if (!slot.robot || (SourceRobotHandoffs && !IsReservedDock(car))) continue;
                if (slot.suction && !slot.suctionDockedCar && (slot.fixedWrist
                    ? slot.suctionPhase >= 2 : slot.suction.dockProgress > 0f || slot.suction.dockAlongBelt > 0f)) continue;

                // Robot targets can reach the end of their path before the live part seats.
                var transform = slot.part.transform;
                var target = slot.part.AttachmentWorldPosition;
                float pickupDistance = Vector3.Distance(slot.source, target);
                if (pickupDistance > .01f)
                    progress = 1f - Vector3.Distance(transform.position, target) / pickupDistance;
                else
                {
                    var rotation = slot.part.AttachmentWorldRotation;
                    float pickupAngle = Mathf.Max(1f, Quaternion.Angle(slot.pickupRotation, rotation));
                    progress = 1f - Quaternion.Angle(transform.rotation, rotation) / pickupAngle;
                }
                progress = Mathf.Clamp01(progress);
            }
            part = slot.part;
            return true;
        }
        return false;
    }
#endif

    public bool IsBusy { get { foreach(var s in slots) if(s.part!=null)return true;return false; } }
    public float LowestCondition { get { float c=100;foreach(var s in slots)if(s.worker!=null)c=Mathf.Min(c,s.worker.condition);return c; } }
    public string StatusText => !Entry.hired ? "미고용" : Entry.automated ? (IsBusy?"로봇 체결 중":"로봇 대기") :
        !WorkersOnDuty?"근무 종료":IsBusy?"체결 중 · 컨디션 "+Mathf.RoundToInt(LowestCondition)+"%":"작업자 대기 · 컨디션 "+Mathf.RoundToInt(LowestCondition)+"%";
    enum Phase { Fetch, Approach, WaitDock, Attach, Hits }
    const float FasteningContactRadius = .09f;

    sealed class Slot
    {
        public Worker worker;
        public WorkerReachEnvelope reach;
        public StationController robot;
        public ProcessSuctionMount suction;
        public ProcessRecessedSuction fixedWrist;
        public float authoredSeatingRadius;
        public int suctionPhase;
        public Quaternion suctionCarryPose;
        public Vector3 suctionRelease;
        public bool suctionReleasing;
        public CarController suctionDockedCar;
        public float suctionDockTimeout;
        public Transform tracker;
        public Vector3 home, source, gripOffset, pathFrom, carryFrom;
        public Quaternion carryRotation;
        public ProcessGripSettings grip, readyGrip;
        public Vector3 sourceScale,robotGripLocal;
        public Quaternion pickupRotation;
        public ProcessActorLayout layout;
        public ProcessVehicleOverride vehicleLayout;
        public Phase pathPhase;
        public Vector3[] detour;
        public int detourStep;
        public bool pathStarted;
        public float pathProgress, pathLength, robotPathProgress;
        public AssemblyPart part;
        public PartStack stock;
        public Phase phase;
        public float elapsed, nextHit;
        public bool consumed, attached;
        public UnityEngine.Object pickupOwner;
        public PrototypeAssemblyEffects effects;
        public Renderer[] renderers;
        public Vector3 carLocalWorkContact;
        public Vector3? pickupStance;
        public float pickupHandHeight;
        public float pickupEvaluationChangedAt = -1f;
        public int pickupEvaluationFrame, pickupEvaluations;
    }
    readonly List<Slot> slots=new List<Slot>();
    readonly HashSet<PartType> attempted=new HashSet<PartType>();
    readonly Dictionary<PartType,PartStack> stocks=new Dictionary<PartType,PartStack>();
    CarController car;
    AssemblyPart[] parts;
    bool configured, robotMode, accepted, ownsStop, previewAwaitingEntry;
    int carVersion;
    float cycleStarted;
    LineTrafficManager registeredTraffic;
    CarController skippedCar;
    int skippedVersion;
    float retryAt;
    bool Scenario => FirstProductionLoop.Current?.IsScenario == true;
    bool SourceRobotHandoffs => FirstProductionLoop.IsBlenderScenario(gameObject.scene.name);
    readonly List<WorkBounds> scenarioSensors = new List<WorkBounds>();
    int sensorFrame = -1;

    // Store the same authored box projections used by the work-zone test.
    // The dedicated line moves its vehicles before the crews update.
    internal readonly struct WorkBounds
    {
        readonly Vector3 center, right, up, forward, extents;

        internal WorkBounds(Transform origin, BoxCollider collider)
        {
            center = collider ? origin.TransformPoint(collider.center) : origin.position;
            right = origin.right;
            up = origin.up;
            forward = origin.forward;
            var scale = origin.lossyScale;
            extents = collider
                ? Vector3.Scale(collider.size * .5f, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)))
                : Vector3.zero;
        }

        float ProjectRadius(Vector3 axis) =>
            Mathf.Abs(Vector3.Dot(right * extents.x, axis)) +
            Mathf.Abs(Vector3.Dot(up * extents.y, axis)) +
            Mathf.Abs(Vector3.Dot(forward * extents.z, axis));

        internal bool Detects(WorkBounds body)
        {
            var offset = body.center - center;
            return Mathf.Abs(Vector3.Dot(offset, right)) <= extents.x + body.ProjectRadius(right) &&
                Mathf.Abs(Vector3.Dot(offset, up)) <= extents.y + body.ProjectRadius(up) &&
                Mathf.Abs(Vector3.Dot(offset, forward)) <= extents.z + body.ProjectRadius(forward);
        }
    }

    static readonly Unity.Profiling.ProfilerMarker ScenarioCrewProfile = new Unity.Profiling.ProfilerMarker("V46.Crew.Update");


    bool Skipped(CarController candidate) => candidate == skippedCar && candidate.LifeVersion == skippedVersion &&
        (!Scenario || Time.time < retryAt);

    void Defer(CarController candidate)
    {
        skippedCar = candidate;
        skippedVersion = candidate.LifeVersion;
        retryAt = Time.time + 1.25f;
    }
    public string LastFailure { get; private set; }
    public float GateProgress => StopProgress(car);
    float StopProgress(CarController candidate)
    {
        if(progression==null || progression.mainSpline==null)return 1f;
        if (SourceRobotHandoffs && Entry.automated && Entry.robots!=null &&
            progression.authoringProfile && (!candidate || candidate.authoringVehicleId==progression.authoringProfile.defaultVehicleId))
            foreach (var robot in Entry.robots)
                if (robot && robot.BlenderScenarioDockProgress>=0f) return robot.BlenderScenarioDockProgress;
        float length = Scenario && candidate && candidate.targetSpline == progression.mainSpline && candidate.SplineLength > 0f
            ? candidate.SplineLength : progression.mainSpline.CalculateLength();
        float meters=ProcessAuthoringLayout.Record(progression,Entry)?.stopOffsetMeters??2f;
        var model=candidate!=null?progression.authoringProfile?.FindVehicle(candidate.authoringVehicleId):null;
        if(model!=null)foreach(var data in model.overrides)
            if(data.processId==Entry.authoringId&&data.overrideStop){meters=data.stopOffsetMeters;break;}
        return Mathf.Clamp01(Entry.gateProgress+Mathf.Clamp(meters,.1f,Mathf.Max(.1f,Settings.workZoneMeters-.1f))/Mathf.Max(.01f,length));
    }
    public bool GateEnabled => isActiveAndEnabled && accepted && !robotMode && WorkersOnDuty &&
        car!=null && car.gameObject.activeInHierarchy && car.LifeVersion==carVersion;
    bool ApproachingWorkerDock => car != null && accepted && !robotMode && car.targetSpline == progression.mainSpline &&
        car.pathProgress <= GateProgress + .08f / Mathf.Max(1f, car.SplineLength);
    public bool Blocks(CarController candidate) => GateEnabled && candidate==car && candidate.LifeVersion==carVersion;
    public bool PreviewPickupPending
    {get{if(!previewAwaitingEntry)return false;foreach(var slot in slots)if(slot.part!=null&&slot.phase==Phase.Fetch)return true;return false;}}
    // Explicit authoring-only entry point. The main game still starts from FindDetected().
    public bool BeginPreviewPickup(CarController candidate)
    {
        CancelCycle();Configure();
        if(candidate==null||!candidate.CanRepair||!candidate.gameObject.activeInHierarchy)return false;
        parts=candidate.GetComponentsInChildren<AssemblyPart>(true);
        if(!CanAccept(candidate)){parts=null;return false;}
        car=candidate;carVersion=car.LifeVersion;cycleStarted=Time.time;previewAwaitingEntry=true;accepted=false;
        foreach(var slot in slots)Assign(slot);
        return IsBusy;
    }
    public bool PreviewIdle {get;private set;}
    public float PreviewStopProgress(CarController candidate)=>StopProgress(candidate);
    public void SetPreviewIdle(bool value){PreviewIdle=value;if(value)CancelCycle();}
    public void ReloadLayout(){CancelCycle();LastFailure=null;configured=false;Configure();}
    // Rebind authoring data without cancelling a moving vehicle or consuming stock again.
    public void RefreshAuthoredLayout()
    {
        var record=ProcessAuthoringLayout.Record(progression,Entry);if(record==null)return;
        var frame=ProcessAuthoringLayout.Frame(progression,Entry);
        foreach(var slot in slots)
        {
            slot.layout=record.FindActor(ProcessAuthoringLayout.Key(slot.worker!=null?(Component)slot.worker:slot.robot));
            if(slot.layout==null)continue;
            slot.home=ProcessAuthoringLayout.WithDistance(slot.layout.home,slot.layout.side,progression.authoringProfile.actorDistance).WorldPosition(frame);
            if(slot.part!=null){slot.grip=ProcessPartGrip.Find(progression,slot.part.myType,car.authoringVehicleId);slot.readyGrip=ProcessPartGrip.ReadyHands(slot.grip);
                if(slot.stock?.ReadyDisplay!=null)slot.sourceScale=slot.stock.ReadyDisplay.transform.lossyScale;
                ProcessPartGrip.Apply(slot.part,slot.grip,slot.sourceScale);
                slot.robotGripLocal=ProcessPartGrip.RobotLocal(slot.grip,slot.sourceScale,slot.part.transform.lossyScale);slot.gripOffset=slot.part.AttachmentWorldPosition-AssembledContact(slot);}
            if(slot.phase==Phase.Fetch&&slot.stock!=null){slot.source=slot.stock.ReadyPosition;slot.pickupRotation=slot.stock.ReadyRotation;slot.pickupStance=null;}
            if(slot.worker!=null)
            {
                if(slot.worker.handIK!=null){slot.worker.handIK.bodySupport=slot.layout.bodySupport;var rig=slot.worker.handIK.GetComponent<WorkerInteractionRig>();if(rig!=null)rig.enabled=slot.layout.useAnimationRigging;}
                if(slot.part!=null&&car!=null)CacheWorkerHandTargets(slot);
                if(slot.part!=null&&slot.consumed&&!slot.attached)slot.worker.PrototypeGrip(slot.part,false);
            }
        }
    }
    public void CancelCycle()
    {
        CancelAll(); car=null; parts=null; attempted.Clear();
    }
    void ReleaseStop()
    {
        if(ownsStop && car!=null && car.gameObject.activeInHierarchy && car.LifeVersion==carVersion)
        {
            if (!Scenario) car.SetProgress(Mathf.Max(car.pathProgress, GateProgress));
            car.isMoving = true;
        }
        ownsStop=false;accepted=false;previewAwaitingEntry=false;
    }
    bool CanAccept(CarController candidate)
    {
        return robotMode || candidate.pathProgress < StopProgress(candidate) && CanAcceptHandWork(parts);
    }

    internal bool CanReserveAutoDock(CarController candidate, AssemblyPart[] vehicleParts)
    {
        if (!isActiveAndEnabled || !configured || robotMode || !Entry.hired || !WorkersOnDuty ||
            car != null && car != candidate || Skipped(candidate) ||
            candidate.pathProgress >= StopProgress(candidate))
            return false;
        return CanAcceptHandWork(vehicleParts);
    }

    bool CanAcceptHandWork(AssemblyPart[] vehicleParts)
    {
        int available=0;
        foreach(var slot in slots)if(slot.worker!=null && slot.worker.isActiveAndEnabled &&
            slot.worker.condition>0f && !slot.worker.IsResting)available++;
        if(available==0)return false;
        bool needed=false;
        foreach(var type in Entry.parts)
        {
            AssemblyPart part=null;
            foreach(var item in vehicleParts)if(item!=null&&item.myType==type){part=item;break;}
            if(part==null||part.IsAssembled)continue;
            if(part.IsPlayerAttaching)return false;
            needed=true;
            if(!part.IsPlayerAttached && part.currentWork<=0 &&
                (!stocks.TryGetValue(type,out var stock)||!stock.HasReadyPart))return false;
        }
        return needed;
    }

    void UpdateStop()
    {
        if(!GateEnabled || ownsStop)return;
        if((GateProgress-car.pathProgress)*car.SplineLength<=.04f)
        {car.isMoving=false;ownsStop=true;}
    }
    ProductionProgression.ProcessEntry Entry => progression.processes[processIndex];
    PrototypeBalanceSettings Settings => progression.prototypeSettings;

    public static PrototypeProcessCrew Ensure(ProductionProgression p,int index)
    {
        PrototypeProcessCrew found=null;
        foreach(var c in p.GetComponents<PrototypeProcessCrew>())if(c.processIndex==index){found=c;break;}
        if(found==null){found=p.gameObject.AddComponent<PrototypeProcessCrew>();found.progression=p;found.processIndex=index;}
        found.Configure();
        var day=PrototypeDayCycle.Current;
        if(day!=null)found.SetDutyStatus(day.WorkersOnDuty,!day.ContinuousSimulation&&day.GameHour>=20f&&day.GameHour<22f&&day.OvertimeEnabled);
        return found;
    }
    void Configure()
    {
        var e=Entry;
        if(e.humanStation!=null)e.humanStation.enabled=false;
        if(e.wheel!=null)e.wheel.enabled=false; // Keep the lift hardware, never stop a flowing vehicle.
        if(e.robots!=null)foreach(var r in e.robots)if(r!=null){r.prototypeMode=true;r.enabled=false;}
        if(e.workers!=null)foreach(var w in e.workers)if(w!=null)w.prototypeMode=true;
        if(registeredTraffic==null && LineTrafficManager.Instance!=null)
        {registeredTraffic=LineTrafficManager.Instance;registeredTraffic.RegisterGate(this);}
        if(configured && robotMode==e.automated)return;
        CancelAll(); slots.Clear(); stocks.Clear(); configured=true;robotMode=e.automated;
        if(e.humanStation!=null && e.humanStation.partStacks!=null)
            foreach(var stack in e.humanStation.partStacks)if(stack!=null)stocks[stack.partType]=stack;
        if(e.wheel!=null && e.wheel.humanPartStacks!=null)
            foreach(var stack in e.wheel.humanPartStacks)if(stack!=null)stocks[stack.partType]=stack;
        if(!robotMode && e.workers!=null)foreach(var w in e.workers)
        {
            if(w==null)continue;
            var layout=ProcessAuthoringLayout.Record(progression,e)?.FindActor(ProcessAuthoringLayout.Key(w));
            var home=layout!=null?ProcessAuthoringLayout.WithDistance(layout.home,layout.side,progression.authoringProfile.actorDistance).WorldPosition(ProcessAuthoringLayout.Frame(progression,e)):w.transform.position;
            if(w.handIK!=null)w.handIK.bodySupport=layout!=null&&layout.bodySupport;
            var rig=w.handIK!=null?w.handIK.GetComponent<WorkerInteractionRig>():null;
            if(layout!=null&&layout.useAnimationRigging&&rig==null)Debug.LogError("Prepare the worker interaction rig in edit mode: "+w.name,w);
            if(rig!=null)rig.enabled=layout!=null&&layout.useAnimationRigging;
            slots.Add(new Slot{worker=w,home=home,layout=layout,reach=WorkerReachEnvelope.Ensure(w)});
        }
        if(robotMode && e.robots!=null)foreach(var r in e.robots)
        {
            if(r==null||r.robotArm==null)continue;
            if(r.trackingTarget==null)
            {
                r.trackingTarget=new GameObject("PrototypeTrackingTarget").transform;
                r.trackingTarget.SetParent(r.transform,false);
                r.trackingTarget.position=(r.endPos!=null?r.endPos:r.stationPilePos).position;
            }
            r.robotArm.targetPartType=r.targetPartType;
            r.robotArm.SetTarget(r.trackingTarget);
            slots.Add(new Slot{robot=r,tracker=r.trackingTarget,fixedWrist=r.robotArm.GetComponent<ProcessRecessedSuction>(),layout=ProcessAuthoringLayout.Record(progression,e)?.FindActor(ProcessAuthoringLayout.Key(r))});
        }
        car=null;parts=null;attempted.Clear();
    }
    public void SetDutyStatus(bool onDuty,bool overtime)
    { if(WorkersOnDuty==onDuty&&Overtime==overtime)return;WorkersOnDuty=onDuty;Overtime=overtime;if(!onDuty&&!robotMode)CancelCycle(); }
    public float HammerInterval(Worker worker) => Mathf.Max(WorkerHammerAnimation.Duration,Settings.npcHitInterval)*(2f-Mathf.Clamp01(worker.condition/100f));

    public bool Detects(CarController candidate)
    {
        if(candidate==null || !candidate.gameObject.activeInHierarchy || !candidate.CanRepair || candidate.targetSpline!=progression.mainSpline)return false;
        if (Scenario && candidate.TryGetComponent<FirstProductionSimulationGate>(out var simulation) && simulation.Live)
            return DetectScenarioCar(candidate, simulation);
        var contract = candidate.GetComponent<ProductionContract>();
        if (contract != null && contract.requireWholeWash && (processIndex >= contract.processCount || !candidate.TryGetComponent<VehicleWashSurface>(out var wash) || !wash.IsClean))
            return false;
        // The dedicated line physically parks at the authored dock. Its exact
        // berth reservation is also valid when an older box sensor ends short.
        if (Scenario && IsReservedDock(candidate)) return true;
        bool hasBox=false;
        if(Entry.robots!=null)foreach(var robot in Entry.robots)
        {
            if(robot==null || !robot.TryGetComponent<BoxCollider>(out var box) || box.size.sqrMagnitude < .0001f)continue;
            hasBox=true;
            var scale=box.transform.lossyScale;
            var half=Vector3.Scale(box.size*.5f,new Vector3(Mathf.Abs(scale.x),Mathf.Abs(scale.y),Mathf.Abs(scale.z)));
            var center=candidate.transform.position;Vector3 radius=Vector3.zero;
            if(candidate.TryGetComponent<BoxCollider>(out var body))
            {
                center=body.transform.TransformPoint(body.center);var size=Vector3.Scale(body.size*.5f,body.transform.lossyScale);
                var x=body.transform.right*Mathf.Abs(size.x);var y=body.transform.up*Mathf.Abs(size.y);var z=body.transform.forward*Mathf.Abs(size.z);
                radius=new Vector3(Mathf.Abs(Vector3.Dot(x,box.transform.right))+Mathf.Abs(Vector3.Dot(y,box.transform.right))+Mathf.Abs(Vector3.Dot(z,box.transform.right)),
                    Mathf.Abs(Vector3.Dot(x,box.transform.up))+Mathf.Abs(Vector3.Dot(y,box.transform.up))+Mathf.Abs(Vector3.Dot(z,box.transform.up)),
                    Mathf.Abs(Vector3.Dot(x,box.transform.forward))+Mathf.Abs(Vector3.Dot(y,box.transform.forward))+Mathf.Abs(Vector3.Dot(z,box.transform.forward)));
            }
            var delta=center-box.transform.TransformPoint(box.center);
            if(Mathf.Abs(Vector3.Dot(delta,box.transform.right))<=half.x+radius.x &&
                Mathf.Abs(Vector3.Dot(delta,box.transform.up))<=half.y+radius.y &&
                Mathf.Abs(Vector3.Dot(delta,box.transform.forward))<=half.z+radius.z)return true;
        }
        return !hasBox && StationWorkZone.Contains(candidate,progression.mainSpline,Entry.gateProgress,Settings.workZoneMeters);
    }
    bool DetectScenarioCar(CarController candidate, FirstProductionSimulationGate simulation)
    {
        var contract = simulation.Contract;
        if (contract && contract.requireWholeWash &&
            (processIndex >= contract.processCount || !simulation.Wash || !simulation.Wash.IsClean)) return false;
        if (SourceRobotHandoffs && robotMode && (!simulation.GateEnabled || simulation.TaskIndex!=processIndex)) return false;
        if (IsReservedDock(candidate, simulation)) return true;
        if (sensorFrame != Time.frameCount)
        {
            sensorFrame = Time.frameCount;
            scenarioSensors.Clear();
            if (Entry.robots != null) foreach (var robot in Entry.robots)
                if (robot && robot.TryGetComponent<BoxCollider>(out var box) && box.size.sqrMagnitude >= .0001f)
                    scenarioSensors.Add(new WorkBounds(box.transform, box));
        }
        if (scenarioSensors.Count == 0)
            return StationWorkZone.Contains(candidate, progression.mainSpline, Entry.gateProgress, Settings.workZoneMeters);
        var body = simulation.DetectionBounds;
        foreach (var sensor in scenarioSensors)
            if (sensor.Detects(body)) return true;
        return false;
    }

    bool IsReservedDock(CarController candidate) => candidate && candidate.CanRepair &&
        candidate.targetSpline == progression.mainSpline && candidate.TryGetComponent<FirstProductionSimulationGate>(out var gate) &&
        IsReservedDock(candidate, gate);

    bool IsReservedDock(CarController candidate, FirstProductionSimulationGate gate) =>
        gate.Live && gate.TaskIndex == processIndex && gate.GateEnabled &&
        Mathf.Abs(candidate.pathProgress - (SourceRobotHandoffs && robotMode ? gate.GateProgress : StopProgress(candidate))) *
        candidate.SplineLength <= .06f;

    CarController FrontReservedDock(CarController before)
    {
        var traffic = LineTrafficManager.Instance;
        if (!traffic) return null;
        foreach (var candidate in traffic.ActiveCars)
        {
            if (candidate == before && before) break;
            if (IsReservedDock(candidate)) return candidate;
        }
        return null;
    }

    CarController FindDetected()
    {
        if(LineTrafficManager.Instance==null)return null;
        if (Scenario)
        {
            var front = FrontReservedDock(null);
            if (front) return Skipped(front) ? null : front;
        }
        foreach(var candidate in LineTrafficManager.Instance.ActiveCars)
            if(Detects(candidate) && !Skipped(candidate))return candidate;
        return null;
    }
    void Update()
    {
        using var sample = ScenarioCrewProfile.Auto();
        if(progression==null||!progression.prototypeMode||Settings==null)return;
        if(!configured)Configure();
        if(PreviewIdle){ReturnArms();return;}
        bool scenario = Scenario;
        // Robot posts never use the idle condition recovery scan.
        var detected = !scenario || !robotMode ? FindDetected() : null;
        bool zoneOccupied = detected != null;
        if(!robotMode)foreach(var s in slots)if(s.worker!=null && s.worker.isActiveAndEnabled)
        {
            if(!zoneOccupied)s.worker.condition=Mathf.Min(100,s.worker.condition+Settings.idleRecoveryPerSecond*Time.deltaTime);
            if(s.part==null)s.worker.PrototypeMoveTo(s.home,Worker.WorkerState.Idle,null);
        }
        if(!Entry.hired || (!robotMode&&!WorkersOnDuty)){CancelCycle();ReturnArms();return;}
        if(car==null && parts!=null){CancelAll();parts=null;attempted.Clear();}
        // A pre-fetched part for a following body must not hold the sole worker
        // while the body physically occupying the dock waits for completion.
        if (scenario && car && !ownsStop && !slots.Exists(slot => slot.part && slot.attached))
        {
            var front = FrontReservedDock(car);
            if (front)
            {
                Debug.Log($"V46_SIM_CREW_HANDOFF post={processIndex + 1} from={car.GetComponent<ProductionContract>().ScenarioOrderId} " +
                    $"to={front.GetComponent<ProductionContract>().ScenarioOrderId}", this);
                CancelCycle();
            }
        }
        if(car!=null&&previewAwaitingEntry&&Detects(car))
        {previewAwaitingEntry=false;accepted=!robotMode;cycleStarted=Time.time;}
        // A short entry sensor may end before the authored dock. A worker who already
        // fetched for this car keeps its gate until docking, cancellation or departure.
        if(car!=null && (car.LifeVersion!=carVersion || !car.gameObject.activeInHierarchy || !car.CanRepair || (!previewAwaitingEntry&&!ApproachingWorkerDock&&!Detects(car))))
        {CancelAll();car=null;parts=null;attempted.Clear();}
        if(car==null)
        {
            attempted.Clear();
            var candidate = scenario && !robotMode ? detected : FindDetected();
            if(candidate!=null && !Skipped(candidate))
            {
                parts = scenario && candidate.TryGetComponent<FirstProductionSimulationGate>(out var simulation) && simulation.Live
                    ? simulation.VehicleParts : candidate.GetComponentsInChildren<AssemblyPart>(true);
                if(CanAccept(candidate))
                {car=candidate;carVersion=car.LifeVersion;accepted=!robotMode;cycleStarted=Time.time;LastFailure=null;}
                else { Defer(candidate); parts = null; }
            }
        }
        if(car!=null)
        {
            UpdateStop();
            // Arrival is controlled by the line lever and traffic ahead of this car.
            // Start the work timeout at the dock so a stopped line cannot consume more stock.
            if(!ownsStop)cycleStarted=Time.time;
            if(!robotMode && ownsStop && Time.time-cycleStarted>Mathf.Max(45f,Entry.parts.Length*15f))
            {
                var details = new System.Text.StringBuilder();
                foreach (var slot in slots)
                    if (slot.part != null)
                        details.Append(" · ").Append(slot.phase).Append(" worker=")
                            .Append(slot.worker != null ? slot.worker.transform.position.ToString("F2") : "robot")
                            .Append(" part=").Append(slot.part.AttachmentWorldPosition.ToString("F2"));
                LastFailure="Worker cycle timed out; check reach and authored route." + details;
                Debug.LogWarning(LastFailure, this); if (Scenario) Defer(car); CancelCycle(); return;
            }
            foreach(var s in slots)
            {
                if(s.part==null){if(s.stock!=null)Clear(s);Assign(s);}
                if(s.part!=null)Tick(s);
            }
            if(!robotMode && !IsBusy)foreach(var s in slots)Assign(s);
            if(!robotMode && !IsBusy)
            { Defer(car); ReleaseStop(); car = null; parts = null; }
        }
        ReturnArms();
    }
    void Assign(Slot slot)
    {
        if(slot.worker!=null&&(!slot.worker.isActiveAndEnabled||slot.worker.IsResting||slot.worker.condition<=0f))return;
        if(slot.robot!=null&&!slot.robot.gameObject.activeInHierarchy)return;
        foreach(var type in Entry.parts)
        {
            if(attempted.Contains(type))continue;
            if(slot.robot!=null && slot.robot.targetPartType!=type)continue;
            AssemblyPart part=null;
            foreach(var candidate in parts)if(candidate!=null&&candidate.myType==type){part=candidate;break;}
            if(part==null||part.IsAssembled){attempted.Add(type);continue;}
            if(part.IsPlayerAttaching)continue;
            // A wheel pair stays on its own side of the moving car.
            if(slot.worker!=null && slots.Count==2 && Entry.wheel!=null)
            {
                float homeSide=car.transform.InverseTransformPoint(slot.home).x;
                float partSide=car.transform.InverseTransformPoint(part.AttachmentWorldPosition).x;
                if((homeSide<0)!=(partSide<0))continue;
            }
            if(!stocks.TryGetValue(type,out var stock))continue;
            bool alreadyAttached=part.IsPlayerAttached||part.currentWork>0;
            var owner=slot.worker!=null?(UnityEngine.Object)slot.worker:slot.robot.robotArm;
            if(!alreadyAttached && !stock.TryReserveReady(owner))continue;
            slot.suction = slot.robot ? slot.robot.robotArm.GetComponent<ProcessSuctionMount>() : null;
            if (slot.suction && !slot.suction.Supports(car.authoringVehicleId)) slot.suction = null;
            slot.suctionPhase = 0;
            var calibration = slot.robot && progression.TryGetComponent<ProcessAuthoringPreview>(out var authoring) &&
                authoring.UsesV46Models ? ProcessAuthoringRobotCalibration.Match(slot.robot, car.authoringVehicleId) : null;
            slot.authoredSeatingRadius = calibration ? calibration.seatingRadius : 0f;
            if (!stock.RackFeedEnabled && slot.suction && slot.fixedWrist)
                slot.fixedWrist.PresentReadyPart(stock, stock.ReadyDisplay ? stock.ReadyDisplay.transform.lossyScale : part.transform.lossyScale);
            else if (!stock.RackFeedEnabled && slot.suction) slot.suction.PresentReadyPart(stock);
            Vector3 source=stock.ReadyPosition;
            slot.grip=ProcessPartGrip.Find(progression,type,car.authoringVehicleId);slot.sourceScale=stock.ReadyDisplay!=null?stock.ReadyDisplay.transform.lossyScale:part.transform.lossyScale;
            slot.readyGrip=ProcessPartGrip.ReadyHands(slot.grip);
            ProcessPartGrip.Apply(part,slot.grip,slot.sourceScale);slot.robotGripLocal=ProcessPartGrip.RobotLocal(slot.grip,slot.sourceScale,part.transform.lossyScale);slot.pickupRotation=stock.ReadyRotation;
            slot.vehicleLayout=null;
            var model=progression.authoringProfile?.FindVehicle(car.authoringVehicleId);
            if(model!=null && slot.layout!=null)foreach(var data in model.overrides)
                if(data.processId==Entry.authoringId && data.actorId==slot.layout.id && (data.part==PartType.None||data.part==type))
                {slot.vehicleLayout=data;if(data.part==type)break;}
            attempted.Add(type);slot.part=part;slot.renderers=car.GetPartRenderers(part);slot.stock=stock;slot.source=source;slot.consumed=false;
            if(slot.worker!=null)CacheWorkerHandTargets(slot);
            slot.pickupOwner=owner;slot.attached=alreadyAttached;slot.elapsed=0;
            slot.phase=alreadyAttached?Phase.Hits:Phase.Fetch;
            if(slot.robot!=null)slot.gripOffset=part.AttachmentWorldPosition-AssembledContact(slot);
            slot.nextHit=Time.time+(slot.worker!=null?HammerInterval(slot.worker):Settings.robotSparkInterval);
            if(slot.effects==null)
            {
                var actor=slot.worker!=null?slot.worker.gameObject:slot.robot.gameObject;
                slot.effects=actor.GetComponent<PrototypeAssemblyEffects>();
                if(slot.effects==null)slot.effects=actor.AddComponent<PrototypeAssemblyEffects>();
                slot.effects.Configure(slot.robot!=null);
            }
            return;
        }
    }
    void CacheWorkerHandTargets(Slot s)
    {
        var w = s.worker;
        if (!WorkerHandIK.TryComputeGrip(s.part.transform, w.maxGripHalfSpan, w.gripEndInset, w.gripFaceInset,
            out var left, out var right, out _))
        {
            s.carLocalWorkContact = car.transform.InverseTransformPoint(AssembledContact(s));
            s.pickupHandHeight = s.source.y;
            return;
        }
        var center = (left + right) * .5f;
        var scale = s.part.transform.lossyScale;
        var contact = ProcessPartGrip.Contact(s.part.AttachmentWorldPosition, s.part.AttachmentWorldRotation, scale, center);
        s.carLocalWorkContact = car.transform.InverseTransformPoint(contact);
        s.pickupHandHeight = ProcessPartGrip.Contact(s.source, s.pickupRotation, scale, center).y;
    }

    Vector3 Contact(Slot s)
    {
        if (s.suction) return s.part.transform.TransformPoint(s.suction.partContact);
        if(s.robot!=null&&s.grip!=null)return s.part.transform.TransformPoint(
            s.part.IsPlayerAttaching ? CarriedRobotGrip(s) : s.robotGripLocal);
        if(s.worker!=null && s.part.IsPlayerAttached && s.grip?.workerStrikeContact is Vector3 workerContact)
            return s.part.transform.TransformPoint(workerContact);
        Vector3 origin=s.robot!=null?s.robot.robotArm.joints[0].bone.position:s.worker.transform.position+Vector3.up*1.2f;
        Vector3 best=s.part.GetArmLookWorldPos();float distance=float.MaxValue;
        if(s.renderers!=null)foreach(var renderer in s.renderers)
        {
            if(renderer==null)continue;Vector3 point=renderer.bounds.ClosestPoint(origin);float d=(point-origin).sqrMagnitude;
            if(d<distance){distance=d;best=point;}
        }
        return best;
    }
    Vector3 AssembledContact(Slot s)
    {
        if (s.suction) return ProcessPartGrip.Contact(s.part.AttachmentWorldPosition, s.part.AttachmentWorldRotation,
            s.part.transform.lossyScale, s.suction.partContact);
        if(s.robot!=null&&s.grip!=null)return ProcessPartGrip.Contact(s.part.AttachmentWorldPosition,s.part.AttachmentWorldRotation,s.part.transform.lossyScale,s.robotGripLocal);
        var origin=s.robot!=null?s.robot.robotArm.joints[0].bone.position:s.worker.transform.position+Vector3.up*1.2f;
        var goal=s.part.AttachmentWorldPosition;
        var rotation=s.part.AttachmentWorldRotation*Quaternion.Inverse(s.part.transform.rotation);
        var best=goal;float distance=float.MaxValue;
        foreach(var renderer in s.renderers)
        {
            if(renderer==null)continue;
            var local=renderer.localBounds;var bounds=new Bounds();bool first=true;
            for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
            {
                var world=renderer.transform.TransformPoint(local.center+Vector3.Scale(local.extents,new Vector3(x,y,z)));
                var point=goal+rotation*(world-s.part.transform.position);
                if(first){bounds=new Bounds(point,Vector3.zero);first=false;}else bounds.Encapsulate(point);
            }
            var contact=bounds.ClosestPoint(origin);float d=(contact-origin).sqrMagnitude;
            if(d<distance){distance=d;best=contact;}
        }
        return best;
    }
    public static bool WorkerCanReach(Worker worker,Vector3 point,float allowance=.55f)
    {
        var animator=worker!=null?worker.GetComponentInChildren<Animator>():null;
        if(animator==null||!animator.isHuman)return false;
        for(int side=0;side<2;side++)
        {
            bool left=side==0;var shoulder=animator.GetBoneTransform(left?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm);
            var elbow=animator.GetBoneTransform(left?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm);
            var hand=animator.GetBoneTransform(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand);
            if(shoulder!=null&&elbow!=null&&hand!=null&&Vector3.Distance(shoulder.position,point)<=Vector3.Distance(shoulder.position,elbow.position)+Vector3.Distance(elbow.position,hand.position)+allowance)return true;
        }
        return false;
    }
    static bool PrefersPreciseFirstStrike(PartType type) =>
        type == PartType.Controll_21 || type == PartType.FrontWindow_33 ||
        type == PartType.Bumper_51 || type == PartType.CarSeat_Left_25;

    bool RobotReached(Slot s)
    {
        if(s.robot==null)return WorkerCanReach(s.worker,Contact(s),.8f);
        if (s.suction) return s.suction.AtFace(Contact(s), SuctionPose(s, s.part.transform.rotation), .017f);
        var end=s.robot.robotArm.endEffector;
        var defaultReach = s.grip?.robotMeshSpace == true
            ? FasteningContactRadius
            : StationConfig.Instance.assembleReachThreshold + StationConfig.Instance.reachReleaseMargin;
        if (SourceRobotHandoffs) defaultReach = Mathf.Min(.075f,defaultReach);
        return end != null && Vector3.Distance(end.position, Contact(s)) <= RobotContactRadius(s, defaultReach);
    }
    bool UsesSharedStationModels => gameObject.scene.name == FactoryStationCells.MainFactoryScene ||
        (progression.TryGetComponent<ProcessAuthoringPreview>(out var preview) && preview.UsesV46Models);

    float RobotContactRadius(Slot slot, float defaultReach)
    {
        if (slot.grip != null && slot.grip.robotContactRadius > 0f)
            return Mathf.Min(defaultReach, slot.grip.robotContactRadius);
        // The standard R3 can seat the engine at the existing grip before completing attachment.
        if (UsesSharedStationModels && slot.part.myType == PartType.Engine_22)
            return Mathf.Min(defaultReach, .045f);
        return defaultReach;
    }

    Vector3 Stand(Slot s)
    {
        var point=s.part.AttachmentWorldPosition;
        if(!robotMode)
        {
            var data=s.layout;
            if(data!=null && s.vehicleLayout!=null && s.vehicleLayout.overrideWait)
                return ProcessAuthoringLayout.WithDistance(s.vehicleLayout.assemblyWait,data.side,progression.authoringProfile.actorDistance).WorldPosition(ProcessAuthoringLayout.Frame(progression,Entry));
            if(data!=null)return ProcessAuthoringLayout.WithDistance(data.assemblyWait,data.side,progression.authoringProfile.actorDistance).WorldPosition(ProcessAuthoringLayout.Frame(progression,Entry));
        }
        return DefaultWorkStand(s);
    }
    Vector3 DefaultWorkStand(Slot s)
    {
        // Production meshes may share the chassis pivot. Stand next to the installed geometry.
        var point = car.transform.TransformPoint(s.carLocalWorkContact);
        return DefaultWorkStandFor(car, point, s.home, s.worker != null ? s.worker.PrototypeBodyRadius : .32f);
    }
    public static Vector3 DefaultWorkStandFor(CarController candidate,Vector3 attachment,Vector3 home,float actorRadius=.32f)
    {
        float side=Vector3.Dot(home-candidate.transform.position,candidate.transform.right)<0?-1:1;
        var body = candidate.GetComponent<BoxCollider>();
        var footprint = body ? new Bounds(body.center, body.size) : new Bounds(Vector3.zero,new Vector3(2.4f,2f,4.6f));
        var collision = candidate.GetComponentInChildren<CarBodyCollision>();
        var hull = collision != null ? collision.GetComponent<MeshCollider>() : null;
        if(hull != null && hull.enabled && hull.sharedMesh != null)
        {
            // The root trigger senses stations; the exterior hull is what stops the torso.
            // Transform its local bounds so vehicle offsets, orientation and scale are respected.
            var bounds=hull.sharedMesh.bounds;
            bool first=true;
            for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
            {
                var corner=candidate.transform.InverseTransformPoint(hull.transform.TransformPoint(
                    bounds.center+Vector3.Scale(bounds.extents,new Vector3(x,y,z))));
                if(first){footprint=new Bounds(corner,Vector3.zero);first=false;}else footprint.Encapsulate(corner);
            }
        }
        float scaleX=Mathf.Max(.0001f,candidate.transform.TransformVector(Vector3.right).magnitude);
        float scaleZ=Mathf.Max(.0001f,candidate.transform.TransformVector(Vector3.forward).magnitude);
        // Match ConstrainActorStep's torso radius and leave room for its 2cm cast skin.
        float clearance=Mathf.Max(.1f,actorRadius)+.035f;
        var local=candidate.transform.InverseTransformPoint(attachment);
        var relative=local-footprint.center;
        if(Mathf.Abs(relative.x)*scaleX<.5f && (footprint.extents.z-Mathf.Abs(relative.z))*scaleZ+.35f < (footprint.extents.x-Mathf.Abs(relative.x))*scaleX)
        {
            local.x=footprint.center.x+side*.35f/scaleX;
            local.z=footprint.center.z+Mathf.Sign(relative.z)*(footprint.extents.z+clearance/scaleZ);
        }
        else local.x=footprint.center.x+side*Mathf.Max(footprint.extents.x+clearance/scaleX,Mathf.Abs(relative.x)+.55f/scaleX);
        var point=candidate.transform.TransformPoint(local);
        point.y=home.y;return point;
    }
    Vector3 WorkStand(Slot s)
    {
        if(s.layout!=null && s.vehicleLayout!=null && s.vehicleLayout.overrideWork)
            return ProcessAuthoringLayout.WithDistance(s.vehicleLayout.workPose,s.layout.side,progression.authoringProfile.actorDistance).WorldPosition(ProcessAuthoringLayout.Frame(progression,Entry));
        if(s.layout!=null && s.layout.hasWorkPose)
            return ProcessAuthoringLayout.WithDistance(s.layout.workPose,s.layout.side,progression.authoringProfile.actorDistance).WorldPosition(ProcessAuthoringLayout.Frame(progression,Entry));
        return DefaultWorkStand(s);
    }
    AuthoringCurve Curve(Slot s,int kind)
    {
        if(s.vehicleLayout!=null && s.vehicleLayout.overridePaths)
        {var v=s.vehicleLayout;return kind==0?v.fetchPath:kind==1?v.approachPath:kind==2?v.walkPath:v.carryPath;}
        var a=s.layout;return a==null?null:kind==0?a.fetchPath:kind==1?a.approachPath:kind==2?a.walkPath:a.carryPath;
    }
    bool MoveWorker(Slot s,Vector3 goal,Worker.WorkerState state,AuthoringCurve curve)
    {
        if(curve==null || !curve.enabled)
        {
            if(state==Worker.WorkerState.Working && s.layout!=null && !s.layout.hasWorkPose && !(s.vehicleLayout!=null&&s.vehicleLayout.overrideWork))
            {
                var localGoal=car.transform.InverseTransformPoint(goal);var localWorker=car.transform.InverseTransformPoint(s.worker.transform.position);
                if(Mathf.Abs(localGoal.x)<.75f && Mathf.Abs(localWorker.z-localGoal.z)>.15f)
                {
                    float side=Vector3.Dot(s.home-car.transform.position,car.transform.right)<0?-1:1;
                    var corner=car.transform.TransformPoint(new Vector3(side*1.5f,0,localGoal.z));corner.y=s.home.y;
                    s.worker.PrototypeMoveTo(corner,state,s.part);return false;
                }
            }
            return s.worker.PrototypeMoveTo(goal,state,s.part);
        }
        var frame=ProcessAuthoringLayout.Frame(progression,Entry);
        goal.y=s.home.y;
        if(!s.pathStarted || s.pathPhase!=s.phase)
        {
            s.pathStarted=true;s.pathPhase=s.phase;s.pathProgress=0;s.pathFrom=s.worker.transform.position;
            s.pathLength = ProcessAuthoringPath.Length(curve, frame.rotation, s.pathFrom, goal);
            s.detour = null;
            s.detourStep = 0;
            if (!ProcessAuthoringPath.Walkable(curve, frame.rotation, s.pathFrom, goal, out var obstruction) &&
                (!Scenario || !TryDetour(s, goal, obstruction)))
            { LastFailure = "Worker path blocked at " + obstruction; Cancel(s); return false; }
        }
        if (s.detour != null)
        {
            if (s.detourStep >= s.detour.Length) return s.worker.PrototypeMoveTo(goal, state, s.part);
            if (s.worker.PrototypeMoveTo(s.detour[s.detourStep], state, s.part)) s.detourStep++;
            return false;
        }
        s.pathProgress=Mathf.Clamp01(s.pathProgress+s.worker.moveSpeed*Time.deltaTime/s.pathLength);
        var point=ProcessAuthoringPath.Evaluate(curve,frame.rotation,s.pathFrom,goal,s.pathProgress);
        return s.worker.PrototypeMoveTo(point,state,s.part)&&s.pathProgress>=1f;
    }
    static bool TryDetour(Slot slot, Vector3 goal, Vector3 obstruction)
    {
        Vector3 from = slot.worker.transform.position;
        float radius = Mathf.Max(.23f, slot.worker.PrototypeBodyRadius);
        bool SegmentClear(Vector3 a, Vector3 b)
        {
            Vector3 travel = Vector3.ProjectOnPlane(b - a, Vector3.up);
            return travel.sqrMagnitude < .00001f || !Physics.SphereCast(a + Vector3.up * .85f, radius,
                travel.normalized, out _, travel.magnitude, (1 << 0) | (1 << 11), QueryTriggerInteraction.Ignore);
        }

        // The baked pedestrian mesh cannot see a vehicle which only just parked.
        // Try the corners of its live hull, beyond the same torso sweep used above.
        foreach (var hull in Physics.OverlapSphere(obstruction, .12f, 1 << CarBodyCollision.CarBodyLayer, QueryTriggerInteraction.Ignore))
        {
            var bounds = hull.bounds;
            bounds.Expand(2f * (radius + .13f));
            var corners = new[] {
                new Vector3(bounds.min.x, from.y, bounds.min.z), new Vector3(bounds.max.x, from.y, bounds.min.z),
                new Vector3(bounds.max.x, from.y, bounds.max.z), new Vector3(bounds.min.x, from.y, bounds.max.z)
            };
            var usable = new bool[corners.Length];
            for (int i = 0; i < corners.Length; i++)
                usable[i] = NavMesh.SamplePosition(corners[i], out _, .23f, NavMesh.AllAreas);
            for (int first = 0; first < corners.Length; first++)
            {
                if (!usable[first] || !SegmentClear(from, corners[first])) continue;
                if (SegmentClear(corners[first], goal))
                { slot.detour = new[] { corners[first] }; return true; }
                for (int last = 0; last < corners.Length; last++)
                {
                    if (last == first || !usable[last] || !SegmentClear(corners[first], corners[last]) ||
                        !SegmentClear(corners[last], goal)) continue;
                    slot.detour = new[] { corners[first], corners[last] };
                    return true;
                }
            }
        }

        var route = new NavMeshPath();
        if (!NavMesh.SamplePosition(from, out var start, .45f, NavMesh.AllAreas) ||
            !NavMesh.SamplePosition(goal, out var end, .45f, NavMesh.AllAreas) ||
            !NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, route) ||
            route.status != NavMeshPathStatus.PathComplete) return false;
        var routeCorners = route.corners;
        foreach (var corner in routeCorners)
        {
            if (!SegmentClear(from, corner)) return false;
            from = new Vector3(corner.x, goal.y, corner.z);
        }
        if (!SegmentClear(from, goal)) return false;
        slot.detour = routeCorners;
        return true;
    }

    Vector3 ReadyGripCenter(Slot s)=>ProcessPartGrip.Contact(s.source,s.pickupRotation,s.sourceScale,(s.grip.left+s.grip.right)*.5f);
    Vector3 FetchStand(Slot s)
    {
        if(s.grip==null||s.worker==null)return s.source;
        var center=ReadyGripCenter(s);var away=Vector3.ProjectOnPlane(s.home-center,Vector3.up);
        if(away.sqrMagnitude<.001f)away=-s.worker.transform.forward;
        ReadyWristPoints(s,out var a,out var b);
        return s.reach!=null&&s.reach.Ready?(s.grip.anatomicalWrist?s.reach.BalancedStandFor(a,b,away,s.home.y,s.grip.reachFraction):s.reach.StandFor(a,b,away,s.home.y,s.grip.reachFraction)):center;
    }
    void ReadyWristPoints(Slot s,out Vector3 a,out Vector3 b)
    {
        a=ProcessPartGrip.Contact(s.source,s.pickupRotation,s.sourceScale,s.readyGrip.left);
        b=ProcessPartGrip.Contact(s.source,s.pickupRotation,s.sourceScale,s.readyGrip.right);
        var across=b-a;var finger=Vector3.ProjectOnPlane(s.pickupRotation*Vector3.Scale(s.sourceScale,s.grip.finger),across);
        if(finger.sqrMagnitude<.000001f)finger=s.worker.transform.forward;finger.Normalize();
        a-=finger*s.worker.handIK.palmOffset;b-=finger*s.worker.handIK.palmOffset;
    }
    bool PickupEvaluationStalled(Slot slot, int evaluations)
    {
        if (evaluations >= 3) return false;
        float now = Time.realtimeSinceStartup;
        if (slot.pickupEvaluationChangedAt < 0f || slot.pickupEvaluations != evaluations)
        {
            slot.pickupEvaluations = evaluations;
            slot.pickupEvaluationChangedAt = now;
            slot.pickupEvaluationFrame = Time.frameCount;
            return false;
        }
        return now - slot.pickupEvaluationChangedAt > 4f && Time.frameCount - slot.pickupEvaluationFrame >= 3;
    }

    bool ReadyHandsTouch(Slot s)
    {
        if(s.worker.handIK==null||!s.worker.handIK.TryGetWristTargets(out var left,out var right,out var lr,out var rr))return false;
        var animator=s.worker.handIK.GetComponent<Animator>();if(animator==null||!animator.isHuman)return false;
        return (s.reach==null||s.reach.Contains(left,right))&&Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.LeftHand).position,left)<.12f&&
            Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.RightHand).position,right)<.12f;
    }
    Vector3 RobotAssemblyGoal(Slot s)=>s.grip!=null?AssembledContact(s):s.part.AttachmentWorldPosition-s.gripOffset;
    Vector3 RobotPickupTrim(Slot s)=>s.robot && SourceRobotHandoffs ? s.robot.BlenderScenarioPickupTrim : Vector3.zero;
    Vector3 PickupContact(Slot s)
    {
        var point=s.grip!=null?ProcessPartGrip.Contact(s.source,s.pickupRotation,s.sourceScale,s.grip.robot):s.source-s.gripOffset;
        return point+s.pickupRotation*RobotPickupTrim(s);
    }
    Vector3 CarriedRobotGrip(Slot s)
    {
        var trim=RobotPickupTrim(s);
        if(trim==Vector3.zero) return s.robotGripLocal;
        // Preserve the engine's displayed pose at pickup, then phase into its
        // normal fitted contact as the arm traverses the existing carry path.
        var local=Vector3.Scale(trim,ProcessPartGrip.ScaleRatio(Vector3.one,s.part.transform.lossyScale));
        return s.robotGripLocal+local*(1f-s.robotPathProgress);
    }
    Quaternion SuctionPose(Slot s, Quaternion partRotation) =>
        s.suction.ToolRotation(partRotation, s.part.transform.lossyScale);

    Quaternion SuctionCarryRotation(Slot s) => Quaternion.Slerp(s.pickupRotation, s.part.AttachmentWorldRotation,
        Mathf.SmoothStep(0f, 1f, s.robotPathProgress));

    Vector3 SuctionPickup(Slot s) =>
        ProcessPartGrip.Contact(s.source, s.pickupRotation, s.sourceScale, s.suction.partContact);

    void PositionSuction(Slot s, Vector3 point, Quaternion rotation, bool carrying, bool steady, float rate)
    {
        s.suction.Activate();
        var arm = s.robot.robotArm;
        float speed = s.suction.dockProgress > 0f && s.phase == Phase.Attach
            ? (s.suctionPhase == 0 ? 1.4f : .40f)
            : StationConfig.Instance.trackingTargetSpeed;
        s.tracker.position = Vector3.MoveTowards(s.tracker.position, s.suction.PivotAt(point, rotation),
            speed * Time.deltaTime);
        arm.TrackTargetNow(rate, steady);
        if (s.phase == Phase.Attach && carrying && s.part)
        {
            s.suctionCarryPose = s.suction.LimitCarryRotation(SuctionCarryRotation(s), s.part.transform.lossyScale);
            rotation = SuctionPose(s, s.suctionCarryPose);
        }
        s.suction.Align(rotation, carrying);
    }

    void StopSuctionCarAt(Slot s, float progress)
    {
        if (previewAwaitingEntry || s.suctionDockedCar || !car.isMoving || car.pathProgress < progress) return;
        car.SetProgress(progress);
        car.isMoving = false;
        s.suctionDockedCar = car;
        s.suctionDockTimeout = Time.time + 8f;
    }

    void TrackFixedWrist(Slot s)
    {
        var cycle = s.fixedWrist;
        StopSuctionCarAt(s, cycle.dockProgress);
        switch (s.phase)
        {
            case Phase.Fetch:
                if (cycle.Move(cycle.ready)) s.suctionPhase = 2;
                break;
            case Phase.Approach:
                cycle.Move(cycle.parked);
                break;
            case Phase.Attach:
                if (s.suctionPhase == 0 && cycle.Move(cycle.Transfer)) s.suctionPhase = 1;
                if (s.suctionPhase == 1 && cycle.Move(cycle.approach)) s.suctionPhase = 2;
                if (s.suctionPhase == 2 && s.suctionDockedCar && cycle.Move(cycle.install)) s.suctionPhase = 3;
                break;
            case Phase.Hits:
                cycle.Move(cycle.install);
                break;
        }
    }

    void TrackSuction(Slot s)
    {
        if (s.fixedWrist)
        {
            TrackFixedWrist(s);
            return;
        }
        var mount = s.suction;
        bool fixedDock = mount.dockProgress > 0f;
        if (fixedDock) StopSuctionCarAt(s, mount.dockProgress);
        Vector3 contact;
        Quaternion rotation;
        if (s.phase == Phase.Fetch || s.phase == Phase.Approach)
        {
            contact = SuctionPickup(s);
            rotation = SuctionPose(s, s.pickupRotation);
            var normal = ProcessSuctionMount.Normal(rotation);
            if (s.phase == Phase.Approach)
                contact += normal * mount.approachClearance + Vector3.up * .085f;
            else if (s.suctionPhase < 2)
            {
                contact += normal * mount.approachClearance;
                if (mount.rackApproachOffset != 0f && s.suctionPhase == 0)
                    contact += rotation * Vector3.up * mount.rackApproachOffset;
                if (mount.AtWaypoint(contact, rotation, .025f))
                    s.suctionPhase = mount.rackApproachOffset == 0f ? 2 : s.suctionPhase + 1;
            }
        }
        else if (s.phase == Phase.Attach)
        {
            if (!fixedDock || s.suctionDockedCar)
                s.robotPathProgress = Mathf.MoveTowards(s.robotPathProgress, 1f, Time.deltaTime / .65f);
            rotation = SuctionPose(s, SuctionCarryRotation(s));
            contact = AssembledContact(s);
            var normal = ProcessSuctionMount.Normal(SuctionPose(s, s.part.AttachmentWorldRotation));
            if (fixedDock && !s.suctionDockedCar)
            {
                var pickupRotation = SuctionPose(s, s.pickupRotation);
                contact = SuctionPickup(s) + ProcessSuctionMount.Normal(pickupRotation) * mount.approachClearance +
                    Vector3.up * .085f;
                PositionSuction(s, contact, pickupRotation, true, true, 1.45f);
                return;
            }
            if (!fixedDock && mount.dockAlongBelt > 0f)
            {
                // The isolated authoring workbench holds the wheel at its reachable service point.
                var belt = car.transform.forward;
                float along = Vector3.Dot(contact - s.robot.robotArm.transform.position, belt);
                if (along >= mount.dockAlongBelt && car.isMoving)
                {
                    s.suctionDockedCar = car;
                    s.suctionDockTimeout = Time.time + 8f;
                    car.isMoving = false;
                }
                if (!s.suctionDockedCar) contact += belt * (mount.dockAlongBelt - along);
                if (s.robotPathProgress < .999f)
                {
                    var pickupRotation = SuctionPose(s, s.pickupRotation);
                    contact = SuctionPickup(s) + ProcessSuctionMount.Normal(pickupRotation) * mount.approachClearance +
                        Vector3.up * .085f;
                    PositionSuction(s, contact, rotation, true, false, 1.45f);
                    return;
                }
            }
            if (s.suctionPhase == 0)
            {
                contact += normal * mount.transferClearance;
                if (fixedDock && s.robotPathProgress >= .999f &&
                    mount.AtWaypoint(contact, SuctionPose(s, s.part.AttachmentWorldRotation), .008f))
                    s.suctionPhase = 1;
                else if (!fixedDock && (mount.dockAlongBelt == 0f || s.suctionDockedCar) && s.robotPathProgress >= .999f &&
                    (mount.Pad.position - contact).sqrMagnitude <= .030f * .030f) s.suctionPhase = 1;
            }
        }
        else
        {
            contact = Contact(s);
            rotation = SuctionPose(s, s.part.transform.rotation);
        }
        bool steady = s.phase == Phase.Fetch || s.suctionDockedCar;
        PositionSuction(s, contact, rotation, s.consumed, steady, s.phase == Phase.Attach ? 2.35f : 1.45f);
    }

    void FollowRobotContact(Slot s)
    {
        if(s.robot==null||s.part==null||s.phase==Phase.Fetch||s.phase==Phase.Hits||!s.consumed)return;
        if (s.suction)
        {
            var carriedRotation = s.fixedWrist ? s.fixedWrist.PartRotation(s.part.transform.lossyScale)
                : s.phase == Phase.Attach ? s.suctionCarryPose : s.pickupRotation;
            var carriedRoot = ProcessPartGrip.RootAtContact(s.suction.Pad.position, carriedRotation,
                s.part.transform.lossyScale, s.suction.partContact);
            s.part.UpdateAttachmentCarryPose(this, carriedRoot, carriedRotation);
            return;
        }
        var rotation=s.grip!=null?Quaternion.Slerp(s.pickupRotation,s.part.AttachmentWorldRotation,s.robotPathProgress):s.part.AttachmentWorldRotation;
        var position=s.grip!=null?ProcessPartGrip.RootAtContact(s.robot.robotArm.endEffector.position,rotation,s.part.transform.lossyScale,CarriedRobotGrip(s)):s.robot.robotArm.endEffector.position+s.gripOffset;
        s.part.UpdateAttachmentCarryPose(this,position,rotation);
    }
    void Tick(Slot s)
    {
        bool sourceRobot = s.robot && SourceRobotHandoffs;
        bool stoppedAtRobot = sourceRobot && IsReservedDock(car);
        // A retried preview may fetch early, but cannot chase/fasten onto a vehicle outside the work zone.
        if(previewAwaitingEntry&&s.phase!=Phase.Fetch)
        {
            if (s.suction) { TrackSuction(s); FollowRobotContact(s); return; }
            if(s.robot!=null){s.robot.robotArm.TrackTargetNow();FollowRobotContact(s);return;}
            if(s.phase==Phase.Attach||s.phase==Phase.Hits)return;
        }
        if (s.suctionDockedCar && Time.time > s.suctionDockTimeout)
        {
            LastFailure = "흡착판의 안전 체결 위치에 도달하지 못했습니다.";
            Cancel(s);
            return;
        }
        var carryCurve=Curve(s,3);
        if(!s.suction&&s.robot!=null&&s.grip!=null&&s.consumed&&s.phase!=Phase.Hits &&
            (!sourceRobot || s.phase==Phase.Attach && stoppedAtRobot))
            s.robotPathProgress=Mathf.Clamp01(s.robotPathProgress+Time.deltaTime/Mathf.Max(.1f,Settings.robotAttachSeconds));
        // Recheck at every write, so component Update order cannot grant a late hit.
        if(!car.CanRepair || (!previewAwaitingEntry && !ApproachingWorkerDock && !Detects(car)))return;
        if(s.part.IsAssembled){Finish(s);return;}
        if(s.tracker!=null && !s.suction)
        {
            if (sourceRobot && s.phase==Phase.Approach)
                s.tracker.position=Vector3.MoveTowards(s.tracker.position,PickupContact(s)+Vector3.up*.10f,
                    StationConfig.Instance.trackingTargetSpeed*Time.deltaTime);
            else if(s.phase!=Phase.Fetch && s.phase!=Phase.Hits && carryCurve!=null && carryCurve.enabled)
            {
                if(s.grip==null)s.robotPathProgress=Mathf.Clamp01(s.robotPathProgress+Time.deltaTime/Mathf.Max(.1f,Settings.robotAttachSeconds));
                var goal=ProcessAuthoringPath.Evaluate(carryCurve,ProcessAuthoringLayout.Frame(progression,Entry).rotation,PickupContact(s),RobotAssemblyGoal(s),s.robotPathProgress);
                s.tracker.position=Vector3.MoveTowards(s.tracker.position,goal,StationConfig.Instance.trackingTargetSpeed*Time.deltaTime);
            }
            else s.tracker.position=Vector3.MoveTowards(s.tracker.position,
                s.robot!=null && (s.phase==Phase.Approach || s.phase==Phase.Attach)
                    ? RobotAssemblyGoal(s) : s.phase==Phase.Fetch ? PickupContact(s) : Contact(s),
                StationConfig.Instance.trackingTargetSpeed*Time.deltaTime);
        }
        if(s.robot!=null)
        {
            float motorRate = s.grip?.robotMeshSpace==true && s.part.myGroup!=PartGroup.Wheel &&
                s.part.myType!=PartType.BehindLight_RightSmall_68 && s.part.myType!=PartType.Bumper2_69 &&
                (s.phase==Phase.Attach || s.phase==Phase.Hits)
                ? (PrefersPreciseFirstStrike(s.part.myType) ? 3.0f : 2.35f) : 1f;
            if (sourceRobot) motorRate = s.phase==Phase.Attach ? 2.35f : s.phase==Phase.Hits ? 1.5f : 1.45f;
            bool stablePickup = s.phase == Phase.Fetch && (s.tracker.position - PickupContact(s)).sqrMagnitude < .000025f &&
                (sourceRobot || UsesSharedStationModels);
            bool stableDock=stoppedAtRobot && s.phase==Phase.Attach && s.robotPathProgress>=.999f &&
                (s.tracker.position-RobotAssemblyGoal(s)).sqrMagnitude<.000025f;
            if (s.suction) TrackSuction(s);
            else s.robot.robotArm.TrackTargetNow(motorRate,stablePickup || stableDock);
            FollowRobotContact(s);
        }
        switch(s.phase)
        {
            case Phase.Fetch:
                bool fetched;
                if (s.worker != null)
                {
                    if (s.grip != null && s.reach != null) s.reach.SamplePickupShoulders(s.worker);
                    var pickupStand = s.pickupStance ?? FetchStand(s);
                    s.worker.ApproachWorkHeight(pickupStand, s.pickupHandHeight);
                    fetched = MoveWorker(s, pickupStand, Worker.WorkerState.Fetching, Curve(s,0));
                    // Anchoring the feet after arrival keeps the animated shoulders from moving the goal during the grasp.
                    if (fetched && s.grip?.workerMeshSpace == true) s.pickupStance = pickupStand;
                }
                else
                {
                    float reach=RobotPickupTrim(s)!=Vector3.zero?.008f:s.grip!=null?.04f:StationConfig.Instance.assembleReachThreshold;
                    fetched = s.suction
                        ? s.suctionPhase == 2 && s.suction.AtFace(SuctionPickup(s), SuctionPose(s, s.pickupRotation), .009f)
                        : s.robot.robotArm.endEffector!=null && Vector3.Distance(s.robot.robotArm.endEffector.position,PickupContact(s))<=reach;
                }
                if(!fetched){s.elapsed=0;s.pickupEvaluationChangedAt=-1f;break;}
                if(s.worker!=null&&s.grip!=null)
                {
                    ReadyWristPoints(s,out var readyLeft,out var readyRight);
                    var facing = ReadyGripCenter(s);
                    var feet = s.worker.transform.position;
                    if (s.grip.workerMeshSpace && Vector3.ProjectOnPlane(facing - feet, Vector3.up).sqrMagnitude < .0001f)
                    {
                        // An overhead pickup can have no horizontal direction from the worker's feet.
                        facing = feet + Vector3.Cross(readyRight - readyLeft, Vector3.up);
                    }
                    s.worker.PrototypeFacePoint(facing);
                    var display = s.stock.ReadyDisplay;
                    var target = display ? display.transform : null;
                    bool insideReach = s.reach == null || s.reach.Contains(readyLeft, readyRight);
                    s.worker.PrototypeReachReady(target, s.readyGrip);
                    s.elapsed += Time.deltaTime;

                    // Update requests the pose before the Animator evaluates it. A long
                    // simulation frame must not exhaust the timeout before the hands move.
                    int evaluations = s.worker.handIK != null ? s.worker.handIK.EvaluatedGripFrames(target) : 0;
                    if (PickupEvaluationStalled(s, evaluations))
                    {
                        LastFailure = "Pickup hand IK did not evaluate; check the worker Animator.";
                        Cancel(s);
                        break;
                    }
                    if (s.elapsed < .3f || evaluations == 0 || !insideReach || !ReadyHandsTouch(s))
                    {
                        if (s.elapsed > 2f && evaluations >= 3)
                        {
                            LastFailure = insideReach ? "Pickup hands out of reach; edit the slot or grip contacts."
                                : "Pickup outside measured arm reach; edit slot or contacts.";
                            Cancel(s);
                        }
                        break;
                    }
                }
                if(!s.stock.TryTakeReady(s.pickupOwner,s.worker!=null?(s.worker.handPos!=null?s.worker.handPos:s.worker.transform):s.suction ? s.suction.Pad : s.robot.robotArm.endEffector,out var pickupPosition,out var pickupRotation)){Cancel(s);break;}
                s.consumed=true;
                if(s.reach!=null)s.reach.ClearPickupShoulders();
                if(!s.part.TryBeginPlayerAttachment(this,pickupPosition,pickupRotation)){Cancel(s);break;}
                if(s.worker!=null){s.carryFrom=pickupPosition;s.carryRotation=pickupRotation;s.worker.PrototypeGrip(s.part,s.grip==null);}
                s.phase=Phase.Approach;s.elapsed=0;FollowRobotContact(s);
                break;
            case Phase.Approach:
                if (sourceRobot && !stoppedAtRobot) break;
                var approachStand=s.worker!=null?Stand(s):Vector3.zero;
                bool arrived=s.worker==null||MoveWorker(s,approachStand,Worker.WorkerState.MovingToPart,Curve(s,1));
                if (s.suction && s.fixedWrist)
                {
                    arrived = s.fixedWrist.AtHome;
                    if (arrived) s.suctionPhase = 0;
                }
                else if (s.suction)
                {
                    var rotation = SuctionPose(s, s.pickupRotation);
                    var clear = SuctionPickup(s) + ProcessSuctionMount.Normal(rotation) * s.suction.approachClearance + Vector3.up * .085f;
                    arrived = s.suction.AtWaypoint(clear, rotation, .052f);
                    if (arrived) s.suctionPhase = 0;
                }
                if(s.part==null)break;
                if(s.worker!=null)
                {
                    s.elapsed+=Time.deltaTime;float lift=s.grip!=null?Mathf.SmoothStep(0,1,s.elapsed/.35f):1;
                    s.part.UpdateAttachmentCarryPose(this,Vector3.Lerp(s.carryFrom,s.worker.PrototypeCarryPoint,lift),Quaternion.Slerp(s.carryRotation,s.worker.PrototypeCarryRotation,lift));
                    if (lift >= 1f)
                    {
                        var postureStand=s.part.myGroup==PartGroup.Wheel?approachStand:WorkStand(s);
                        s.worker.ApproachWorkHeight(postureStand,car.transform.TransformPoint(s.carLocalWorkContact).y);
                    }
                    arrived&=lift>=1;
                }
                if(arrived){s.phase=s.worker!=null?Phase.WaitDock:Phase.Attach;s.elapsed=0;}
                break;
            case Phase.WaitDock:
                var waitStand=Stand(s);
                var waitPostureStand=s.part.myGroup==PartGroup.Wheel?waitStand:WorkStand(s);
                s.worker.ApproachWorkHeight(waitPostureStand,car.transform.TransformPoint(s.carLocalWorkContact).y);
                s.worker.PrototypeMoveTo(waitStand,Worker.WorkerState.MovingToPart,s.part);
                s.part.UpdateAttachmentCarryPose(this,s.worker.PrototypeCarryPoint,s.worker.PrototypeCarryRotation);
                if(ownsStop){s.phase=Phase.Attach;s.elapsed=0;s.carryFrom=s.part.transform.position;s.carryRotation=s.part.transform.rotation;}
                break;
            case Phase.Attach:
                if (s.worker != null) s.worker.ApproachWorkHeight(WorkStand(s), car.transform.TransformPoint(s.carLocalWorkContact).y);
                if(s.worker!=null && !MoveWorker(s,WorkStand(s),Worker.WorkerState.Working,Curve(s,2)))
                {if(s.part!=null)s.part.UpdateAttachmentCarryPose(this,s.worker.PrototypeCarryPoint,s.worker.PrototypeCarryRotation);break;}
                if(s.part==null)break;
                if(s.worker!=null) s.worker.PrototypeFacePoint(AssembledContact(s));
                if(s.worker!=null && !WorkerCanReach(s.worker,AssembledContact(s)))
                {LastFailure="Worker target out of reach; edit the work position or attachment.";Cancel(s);break;}
                if(s.worker!=null && s.elapsed<=0f){s.carryFrom=s.part.transform.position;s.carryRotation=s.part.transform.rotation;}
                if(s.robot!=null)
                {
                    if (sourceRobot && !stoppedAtRobot) break;
                    FollowRobotContact(s);
                    var carried=s.part.transform.position;
                    float seatingRadius = sourceRobot ? .038f : StationConfig.Instance.assembleReachThreshold;
                    if (s.suction && (s.suctionPhase < (s.fixedWrist ? 3 : 1) || !s.suction.AtFace(AssembledContact(s),
                        SuctionPose(s, s.part.AttachmentWorldRotation), .010f))) break;
                    if (s.authoredSeatingRadius > 0f)
                        seatingRadius = Mathf.Min(seatingRadius, s.authoredSeatingRadius);
                    if(Vector3.Distance(carried,s.part.AttachmentWorldPosition)>RobotContactRadius(s,seatingRadius) ||
                        (s.grip!=null&&Quaternion.Angle(s.part.transform.rotation,s.part.AttachmentWorldRotation)>1f))break;
                    bool seated=sourceRobot || s.suction ? s.part.CompleteRobotAttachment(this) : s.part.CompletePlayerAttachment(this);
                    if(!seated){Cancel(s);break;}
                    s.attached=true;s.phase=Phase.Hits;
                    s.nextHit=Time.time+(sourceRobot ? Mathf.Max(.18f,Settings.robotSparkInterval) : Settings.robotSparkInterval);
                    break;
                }
                s.elapsed+=Time.deltaTime;
                float duration=s.worker!=null?Settings.npcAttachSeconds:Settings.robotAttachSeconds;
                if(carryCurve!=null && carryCurve.enabled)
                {
                    var t=Mathf.Clamp01(s.elapsed/Mathf.Max(.01f,duration));
                    var point=ProcessAuthoringPath.Evaluate(carryCurve,ProcessAuthoringLayout.Frame(progression,Entry).rotation,s.carryFrom,s.part.AttachmentWorldPosition,t);
                    if(!s.part.UpdateAttachmentCarryPose(this,point,Quaternion.Slerp(s.carryRotation,s.part.AttachmentWorldRotation,t))){Cancel(s);break;}
                }
                else if(!s.part.AdvancePlayerAttachment(this,s.elapsed/Mathf.Max(.01f,duration))){Cancel(s);break;}
                if(s.elapsed<duration)break;
                if(!s.part.CompletePlayerAttachment(this)){Cancel(s);break;}
                s.attached=true;s.phase=Phase.Hits;
                if(s.worker!=null)s.worker.PrototypeRelease();
                s.nextHit=Time.time+(s.worker!=null?HammerInterval(s.worker):Settings.robotSparkInterval);
                break;
            case Phase.Hits:
                if (sourceRobot && (!stoppedAtRobot || !s.part.IsPlayerAttached)) break;
                if(s.worker!=null)
                {
                    var stand = WorkStand(s);
                    s.worker.ApproachWorkHeight(stand, car.transform.TransformPoint(s.carLocalWorkContact).y);
                    s.worker.PrototypeMoveTo(stand,Worker.WorkerState.Working,s.part);
                    s.worker.PrototypeFacePoint(Contact(s));
                }
                s.effects.WorkingPart=s.part;
                var impact=Contact(s);
                s.effects.WorkContact=impact;
                s.effects.AlignHammerShaft=s.grip?.workerStrikeContact.HasValue==true;
                s.effects.AimWristAtWorkContact=s.worker!=null && s.grip?.workerMeshSpace==true &&
                    PrefersPreciseFirstStrike(s.part.myType);
                if(s.worker!=null && !s.effects.HammerRunning && Time.time>=s.nextHit-WorkerHammerAnimation.Duration)
                    s.effects.BeginHammerSwing();
                if(!RobotReached(s)){if(s.worker!=null){LastFailure="Worker hammer target out of reach.";Cancel(s);}else s.nextHit=Mathf.Max(s.nextHit,Time.time);break;}
                if(Time.time<s.nextHit)break;
                if (s.robot != null && s.grip?.robotMeshSpace == true && s.part.PlayerHitsRemaining(3) == 3 &&
                    PrefersPreciseFirstStrike(s.part.myType) && Time.time < s.nextHit + .16f &&
                    Vector3.Distance(s.suction ? s.suction.Pad.position : s.robot.robotArm.endEffector.position, impact) > .035f) break;
                // Keep fastening inside the existing work window. Precision tracking may settle the initial impact.
                int due=s.robot!=null && !sourceRobot?Mathf.Clamp(Mathf.FloorToInt((Time.time-s.nextHit)/Mathf.Max(.01f,Settings.robotSparkInterval))+1,1,3):1;
                for(int hit=0;hit<due && s.part!=null;hit++)
                {
                    bool fastened=sourceRobot || s.suction ? s.part.TryRobotFasten(3) : s.part.TryPlayerHammer(3);
                    if(!fastened)break;
                    StrikeCount++;
                    s.effects.Pulse(impact,s.part.IsAssembled);
                    if(s.worker!=null)s.effects.EndHammerSwing();
                    if(s.worker!=null)s.nextHit=Time.time+HammerInterval(s.worker);
                    else if (sourceRobot) s.nextHit=Time.time+Mathf.Max(.01f,Settings.robotSparkInterval);
                    else s.nextHit+=Mathf.Max(.01f,Settings.robotSparkInterval);
                    if(s.part.IsAssembled)Finish(s);
                }
                break;
        }
    }
    void Finish(Slot s)
    {
        CompletedPartCount++;
        if (s.suction)
        {
            s.suctionRelease = s.suction.Pad.position +
                ProcessSuctionMount.Normal(SuctionPose(s, s.part.transform.rotation)) * s.suction.approachClearance;
            s.suctionReleasing = true;
            if (s.fixedWrist) s.suctionPhase = 0;
        }
        if(s.worker!=null)s.worker.condition=Mathf.Max(0,s.worker.condition-Settings.conditionCost*(Overtime?Settings.overtimeFatigueMultiplier:1f));
        Clear(s);
    }
    void Cancel(Slot s)
    {
        if(s.part==null){Clear(s);return;}
        if(!s.attached)
        {
            s.part.CancelPlayerAttachment(this);
            if(s.consumed&&s.stock!=null)s.stock.Add(1);
        }
        else s.part.StopWorldAssembly();
        if(!s.part.IsAssembled)MissedPartCount++;
        Clear(s);
    }
    void Clear(Slot s)
    {
        if(s.worker!=null)s.worker.PrototypeRelease();
        if(s.reach!=null)s.reach.ClearPickupShoulders();
        if(s.stock!=null && s.pickupOwner!=null)s.stock.ReleaseReadyReservation(s.pickupOwner);
        if(s.effects!=null)
        {
            s.effects.WorkingPart=null;
            s.effects.WorkContact=null;
            s.effects.AlignHammerShaft=false;
            s.effects.AimWristAtWorkContact=false;
        }
        s.pickupStance=null; s.pickupEvaluationChangedAt=-1f;
        s.part=null;s.stock=null;s.pickupOwner=null;s.consumed=false;s.attached=false;s.pathStarted=false;s.robotPathProgress=0;
        s.detour = null;
        if (s.suction && !s.suctionReleasing)
        {
            ResumeSuctionDock(s);
            s.suction.RestoreHome();
        }
        if(s.tracker!=null && !s.suctionReleasing)
        {
            var home=s.robot.endPos!=null?s.robot.endPos:s.robot.stationPilePos;
            if(home!=null)s.tracker.position=home.position;
        }
    }
    static void ResumeSuctionDock(Slot s)
    {
        if (s.suctionDockedCar) s.suctionDockedCar.isMoving = true;
        s.suctionDockedCar = null;
    }

    void CancelAll()
    {
        foreach (var slot in slots)
        {
            slot.suctionReleasing = false;
            ResumeSuctionDock(slot);
            Cancel(slot);
        }
        ReleaseStop();
    }
    void ReturnArms()
    {
        foreach(var s in slots)if(s.part==null&&s.robot!=null&&s.tracker!=null)
        {
            if (s.fixedWrist && s.fixedWrist.UsesProgram)
            {
                if (s.suctionReleasing)
                {
                    if (s.suctionPhase == 0 && s.fixedWrist.Move(s.fixedWrist.approach))
                    {
                        ResumeSuctionDock(s);
                        s.suctionPhase = 1;
                    }
                    if (s.suctionPhase == 1 && s.fixedWrist.Move(s.fixedWrist.Transfer)) s.suctionPhase = 2;
                    if (s.suctionPhase == 2 && s.fixedWrist.Move(s.fixedWrist.parked)) s.suctionReleasing = false;
                }
                else s.fixedWrist.Move(s.fixedWrist.parked);
                continue;
            }
            if (s.suctionReleasing && s.suction)
            {
                var rotation = s.suction.FlangeRotation;
                if (Vector3.Distance(s.suction.Pad.position, s.suctionRelease) > .045f)
                {
                    PositionSuction(s, s.suctionRelease, rotation, true, true, 1.45f);
                    continue;
                }
                s.suctionReleasing = false;
                ResumeSuctionDock(s);
            }
            if (s.suction) s.suction.ReturnToHome();
            var home=s.robot.endPos!=null?s.robot.endPos:s.robot.stationPilePos;
            if(home!=null)s.tracker.position=Vector3.MoveTowards(s.tracker.position,home.position,StationConfig.Instance.trackingTargetSpeed*Time.deltaTime);
        }
    }
    void OnDisable(){CancelCycle();if(registeredTraffic!=null)registeredTraffic.UnregisterGate(this);registeredTraffic=null;}
}

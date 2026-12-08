using UnityEngine;

/// Keeps a simulation vehicle at its own unfinished task while other stations keep moving.
public sealed class FirstProductionSimulationGate : MonoBehaviour, ILineGate, ITargetedLineGate
{
    public CarController Car { get; private set; }
    public ProductionContract Contract { get; private set; }
    public VehicleWashSurface Wash { get; private set; }
    public bool Released { get; private set; }
    FirstProductionAutoRun run;
    FirstProductionLoop loop;
    LineTrafficManager traffic;
    AssemblyPart[] parts;
    int version;
    int detectionBoundsFrame = -1;
    PrototypeProcessCrew.WorkBounds detectionBounds;
    internal AssemblyPart[] VehicleParts => parts;
    internal PrototypeProcessCrew.WorkBounds DetectionBounds
    {
        get
        {
            if (detectionBoundsFrame != Time.frameCount)
            {
                detectionBoundsFrame = Time.frameCount;
                Car.TryGetComponent<BoxCollider>(out var body);
                detectionBounds = new PrototypeProcessCrew.WorkBounds(body ? body.transform : Car.transform, body);
            }
            return detectionBounds;
        }
    }
    float washStop, earliestStop;
    PrototypeProcessCrew dockCrew;
    int dockIndex = -2;
    int retryTask = -2, retries;
    int evaluatedFrame = -1, cachedTask;
    int watchedRobotTask = -1;
    float robotDockedAt;
    internal void InvalidateTask() => evaluatedFrame = -1;

    internal bool TryRetry(int task)
    {
        if (retryTask != task) { retryTask = task; retries = 0; }
        return ++retries <= 2;
    }
    int washArrivalFrame = -1;
    Vector3 washArrivalPosition;

    public bool Live => Car && Car.gameObject.activeInHierarchy && Car.LifeVersion == version;
    public bool GateEnabled => Live && run && run.Running && !Released && !Contract.settled && Car.CanRepair && TaskIndex < Contract.processCount;
    public bool Blocks(CarController candidate) => candidate == Car && GateEnabled;
    public float GateProgress => StopFor(TaskIndex);
    public int TaskIndex
    {
        get
        {
            if (evaluatedFrame == Time.frameCount) return cachedTask;
            evaluatedFrame = Time.frameCount;
            if (!Wash.IsClean) return cachedTask = -1;
            for (int i = 0; i < Contract.processCount; i++)
                if (!Complete(loop.progression.processes[i].parts)) return cachedTask = i;
            return cachedTask = Contract.processCount;
        }
    }

    public void Initialize(FirstProductionAutoRun owner, FirstProductionLoop factory, CarController car)
    {
        if (run == owner && version == car.LifeVersion) return;
        if (Contract) Contract.SettlementCompleted -= Settled;
        run = owner; loop = factory; Car = car; version = car.LifeVersion;
        Contract = car.GetComponent<ProductionContract>();
        Wash = car.GetComponent<VehicleWashSurface>();
        parts = car.GetComponentsInChildren<AssemblyPart>(true);
        detectionBoundsFrame = -1;
        Released = false;
        dockCrew = null;
        dockIndex = -2;
        retryTask = -2;
        retries = 0;
        InvalidateTask();
        watchedRobotTask = -1;
        washArrivalFrame = -1;
        earliestStop = car.pathProgress + .03f / Mathf.Max(1f, car.SplineLength);
        washStop = Mathf.Max(loop.WashProgress, car.pathProgress + .03f / Mathf.Max(1f, car.SplineLength));
        Contract.SettlementCompleted += Settled;
        if (!traffic) traffic = FindFirstObjectByType<LineTrafficManager>();
        if (traffic) traffic.RegisterGate(this);
    }

    internal void ObserveRobotAtDock()
    {
        int task = TaskIndex;
        if (!GateEnabled || task < 0 || !loop.progression.processes[task].automated ||
            (StopFor(task) - Car.pathProgress) * Car.SplineLength > .045f)
        {
            watchedRobotTask = -1;
            return;
        }
        var crew = DockCrew(task);
        if (!crew || !crew.IsBusy || crew.CurrentCar != Car)
        {
            watchedRobotTask = -1;
            return;
        }
        if (watchedRobotTask != task)
        {
            watchedRobotTask = task;
            robotDockedAt = Time.time;
            return;
        }
        if (Time.time - robotDockedAt < 32f) return;
        if (loop.AssignBackupCrew(task))
            Debug.Log($"V46_SIM_CREW_BACKUP id={Contract.ScenarioOrderId} post={task + 1} at={Time.time:F2}s", this);
        watchedRobotTask = -1;
    }

    internal bool IsParkedForWash()
    {
        if (!Live || !traffic || !GateEnabled || Wash.IsClean || Car.targetSpline != loop.progression.mainSpline)
            return false;

        // A registered gate holds one centimetre before its stop. Also check the real
        // body pose so a lifted or still-drifting body cannot start a stationary wash.
        float gap = (washStop - Car.pathProgress) * Mathf.Max(1f, Car.SplineLength);
        Vector3 position = Car.transform.position;
        Vector3 berth = loop.progression.mainSpline.EvaluatePosition(washStop);
        if (Mathf.Abs(gap) > .02f || (position - berth).sqrMagnitude > .03f * .03f)
        {
            washArrivalFrame = -1;
            return false;
        }

        if (washArrivalFrame == Time.frameCount) return false;
        bool settled = washArrivalFrame >= 0 &&
            (position - washArrivalPosition).sqrMagnitude <= .001f * .001f;
        washArrivalFrame = Time.frameCount;
        washArrivalPosition = position;
        return settled;
    }

    public float StopFor(int index)
    {
        if (index < 0) return washStop;
        if (index >= Contract.processCount) return Contract.endProgress;
        var entry = loop.progression.processes[index];
        float length = Mathf.Max(1f, Car.SplineLength);
        float stop = entry.gateProgress + 2.5f / length;
        var crew = DockCrew(index);
        if (crew)
        {
            // Traffic stops just before the limit. Keep an available worker's approach on
            // the accepted side of its dock even if one fast frame crosses the sensor.
            float dock = crew.PreviewStopProgress(Car);
            // Keep stationary vehicles in reach while the local crew waits for stock
            // or retries a blocked pickup or attachment route.
            stop = run.IsScenario || crew.CanReserveAutoDock(Car, parts) ? dock : dock + .25f / length;
        }
        if (loop.Blocks(Car)) stop = Mathf.Min(stop, loop.GateProgress);
        return Mathf.Max(earliestStop, Mathf.Min(stop, Contract.endProgress - .25f / Mathf.Max(1f, Car.SplineLength)));
    }

    internal bool WaitsForDockCrew(int index)
    {
        var crew = DockCrew(index);
        return crew && crew.CanReserveAutoDock(Car, parts) && crew.Detects(Car);
    }

    PrototypeProcessCrew DockCrew(int index)
    {
        if (dockIndex == index) return dockCrew;
        dockIndex = index;
        dockCrew = null;
        foreach (var crew in loop.progression.GetComponents<PrototypeProcessCrew>())
        {
            if (crew.processIndex != index) continue;
            dockCrew = crew;
            break;
        }
        return dockCrew;
    }

    bool Complete(PartType[] required)
    {
        foreach (var type in required)
        {
            bool found = false;
            foreach (var part in parts)
                if (part.myType == type) { found = true; if (!part.IsAssembled) return false; }
            if (!found) return false;
        }
        return true;
    }

    public void StopObservation()
    {
        if (Contract) Contract.SettlementCompleted -= Settled;
        if (traffic) traffic.UnregisterGate(this);
        run = null;
    }
    public void ReleaseRejected() => Released = true;
    void Settled(ProductionContract contract, bool accepted)
    {
        if (accepted && contract.isCompleteVehicle && run && run.Running) run.ObserveFinalDeparture(Car);
    }
    void OnDestroy()
    {
        if (Contract) Contract.SettlementCompleted -= Settled;
        if (traffic) traffic.UnregisterGate(this);
    }
}

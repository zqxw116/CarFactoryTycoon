using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// Schedules the player across a continuously supplied line. Crews, traffic, wages and purchases
/// keep their regular updates; the operator uses the same stock and tools as the player.
public sealed class FirstProductionAutoRun : MonoBehaviour
{
    public bool Running { get; private set; }
    public bool Blocked { get; private set; }
    public string Stage { get; private set; } = "대기";
    float selectedSpeed = 1f;
    public float Speed => Running && !PrototypeDayCycle.SettlementOpen ? Time.timeScale : selectedSpeed;
    public Transform Focus { get; private set; }
    internal bool IsScenario => loop && loop.IsScenario;

    FirstProductionLoop loop;
    FirstProductionAutoOperator actor;
    PrototypeLineController line;
    PrototypeServicesInteraction services;
    PrototypeLineController.LeverPosition oldLever;
    float oldTime;
    bool oldAutomaticWash;
    bool oldContinuousSimulation;
    bool investmentOpened;
    bool firstScenarioWashComplete;
    readonly Stack<IEnumerator> steps = new Stack<IEnumerator>();
    Coroutine driver;
    CarController vehicle;
    int version;
    readonly List<FirstProductionSimulationGate> vehicles = new List<FirstProductionSimulationGate>();
    LineTrafficManager traffic;
    CarController departing;
    int departingVersion;
    bool finalObserved;
    float nextInvestment;

    public int ActiveVehicles
    {
        get
        {
            int count = 0;
            foreach (var gate in vehicles) if (gate && gate.Live && !gate.Contract.settled) count++;
            return count;
        }
    }
    public void ObserveFinalDeparture(CarController car)
    {
        if (finalObserved || IsScenario) return;
        finalObserved = true;
        departing = car;
        departingVersion = car.LifeVersion;
    }

    void Update()
    {
        if (!Running || Blocked || !traffic) return;
        // Keep the existing bounded request queue supplied. Spawning still obeys pool and traffic gaps.
        if (!finalObserved && !PreparingNewRow && loop.spawner.PendingCount < loop.spawner.queueCapacity)
            loop.spawner.RequestAutomaticVehicle();
        foreach (var car in traffic.ActiveCars)
        {
            if (!car || car.targetSpline != loop.progression.mainSpline || !car.TryGetComponent<ProductionContract>(out _)) continue;
            var gate = Track(car);
            if (IsScenario) gate.ObserveRobotAtDock();
        }
        vehicles.RemoveAll(g => !g || !g.Live);
    }

    internal FirstProductionSimulationGate Track(CarController car)
    {
        var gate = car.GetComponent<FirstProductionSimulationGate>();
        if (!gate) gate = car.gameObject.AddComponent<FirstProductionSimulationGate>();
        gate.Initialize(this, loop, car);
        if (!vehicles.Contains(gate)) vehicles.Add(gate);
        return gate;
    }

    public void Begin()
    {
        if (Running) return;
        loop = GetComponent<FirstProductionLoop>();
        line = PrototypeLineController.Current;
        if (!loop || !loop.player || !loop.spawner || !line || PrototypeDayCycle.SettlementOpen
            || loop.player.InteractionUIOpen || loop.player.MapMode) return;
        if (loop.player.interactor.HeldPart || loop.player.interactor.IsAttaching)
        {
            Stage = "들고 있는 부품을 내려놓은 뒤 시작하세요";
            return;
        }
        actor = GetComponent<FirstProductionAutoOperator>();
        if (!actor) actor = gameObject.AddComponent<FirstProductionAutoOperator>();
        services = loop.progression.GetComponent<PrototypeServicesInteraction>();
        loop.BeginAdminSession();
        oldTime = Time.timeScale;
        oldLever = line.lever;
        oldAutomaticWash = loop.AdminWashVehicles;
        loop.SetAdminWashVehicles(false);
        loop.SimulationRunning = true;
        traffic = FindFirstObjectByType<LineTrafficManager>();
        oldContinuousSimulation = PrototypeDayCycle.Current != null && PrototypeDayCycle.Current.ContinuousSimulation;
        PrototypeDayCycle.Current?.SetContinuousSimulation(true);
        Blocked = false;
        departing = null;
        finalObserved = false;
        firstScenarioWashComplete = false;
        nextInvestment = 0;
        Running = true;
        SetSpeed(selectedSpeed);
        actor.Begin(loop);
        line.SetLever(PrototypeLineController.LeverPosition.Low);
        Show("생산 준비", loop.player.transform);
        steps.Push(Production());
        driver = StartCoroutine(Drive());
    }

    public void SetSpeed(float speed)
    {
        selectedSpeed = Mathf.Clamp(speed, .5f, 8f);
        if (Running) SetClock(selectedSpeed);
    }

    static void SetClock(float value)
    {
        var day = PrototypeDayCycle.Current;
        var clock = FindFirstObjectByType<TimeScaleUI>();
        if (day && day.IsSettlement)
        {
            day.SetResumeTimeScale(value);
            if (clock) clock.SetSettlementResumeScale(value);
        }
        else if (clock) clock.SetScale(value);
        else Time.timeScale = value;
    }

    void Show(string stage, Transform subject) { Stage = stage; Focus = subject; }

    // Retain ownership of nested interactions on stop and let Unity schedule scaled waits.
    IEnumerator Drive()
    {
        yield return null;
        while (Running && steps.Count != 0)
        {
            if (finalObserved)
            {
                actor.Cancel();
                Show("출고문 · 완성차 출발", departing ? departing.transform : null);
                while (departing && departing.gameObject.activeInHierarchy && departing.LifeVersion == departingVersion) yield return null;
                driver = null;
                Finish("완성차 출고 완료");
                yield break;
            }
            if (PrototypeDayCycle.SettlementOpen) { yield return null; continue; }
            object delay;
            try
            {
                var step = steps.Peek();
                if (!step.MoveNext()) { (steps.Pop() as IDisposable)?.Dispose(); continue; }
                delay = step.Current;
                if (delay is IEnumerator nested) { steps.Push(nested); continue; }
            }
            catch (Exception ex)
            {
                if (!(ex is InvalidOperationException)) Debug.LogException(ex, this);
                driver = null;
                Block("진행 막힘 · " + Stage + " · " + ex.Message + " · 종료하여 수동 복귀");
                yield break;
            }
            yield return delay;
        }
        driver = null;
        Finish("완성차 출고 완료");
    }

    bool WashOperatorNeeded()
    {
        if (!IsScenario) return false;
        var infeed = loop.spawner.v46;
        if (!firstScenarioWashComplete || infeed.InfeedBusy ||
            (loop.spawner.PendingCount > 0 && traffic.CanSpawnAt(infeed.IncomingProgress))) return true;
        foreach (var gate in vehicles)
            if (gate && gate.Live && !gate.Wash.IsClean &&
                (loop.WashProgress - gate.Car.pathProgress) * gate.Car.SplineLength < .12f) return true;
        return false;
    }

    IEnumerator Production()
    {
        while (true)
        {
            if (Time.time >= nextInvestment && CanInvest())
            {
                yield return Invest();
                nextInvestment = Time.time + 4f;
            }

            bool washOperatorNeeded = WashOperatorNeeded();
            FirstProductionSimulationGate selected = null;
            int task = -1;
            // Downstream manual work frees space for the rest of the line. Crews work in parallel.
            foreach (var gate in vehicles)
            {
                if (!gate || !gate.GateEnabled) continue;
                int index = gate.TaskIndex;
                // New contracts wait at the old outlet until their physical row opens.
                if (index >= loop.VisibleProcesses) continue;
                if (index < 0)
                {
                    if (!gate.IsParkedForWash()) continue;
                }
                else if (washOperatorNeeded || (IsScenario && index > 1) || gate.Car.pathProgress < gate.StopFor(index) - .08f / Mathf.Max(1f, gate.Car.SplineLength))
                    continue;
                if (index >= 0 && (CrewBusy(gate.Car, index) || gate.WaitsForDockCrew(index))) continue;
                // A staged wash must clear quickly when the live input buffer is full.
                // Once washed, assembly crews can work in parallel with later wash cycles.
                if (selected && IsScenario && task < 0) continue;
                if (selected && (!IsScenario || index >= 0) && selected.Car.pathProgress >= gate.Car.pathProgress) continue;
                selected = gate; task = index;
            }
            if (!selected)
            {
                var head = loop.OldestUnsettledCar();
                Show("연속 생산 · 체결 / 검사 / 지게차 인수", head ? head.transform : loop.player.transform);
                yield return null;
                continue;
            }

            vehicle = selected.Car;
            version = vehicle.LifeVersion;
            if (task < 0)
            {
                Show("분사건 · 차체 전체 세척", loop.player.transform);
                yield return actor.Wash(loop, vehicle);
                CheckOperator();
                if (!selected.Wash.IsClean) throw new InvalidOperationException("세척 미완료");
                if (IsScenario && !selected.Contract.OpeningInventory) firstScenarioWashComplete = true;
                continue;
            }

            var process = loop.progression.processes[task];
            Show(process.displayName + " · 부품 집기 / 부착 / 망치 체결", loop.player.transform);
            var stock = process.humanStation ? process.humanStation.partStacks : process.wheel?.humanPartStacks;
            if (stock != null)
                foreach (var stack in stock)
                    if (stack && !stack.HasReadyPart && services && services.supply && services.supply.WorkerCount > 0)
                    {
                        Show(process.displayName + " · 창고 보급 대기", stack.transform);
                        yield return Until(() => stack.HasReadyPart || !Live, 600, "창고 보급");
                    }
            yield return actor.Work(loop, vehicle, task);
            selected.InvalidateTask();
            if (Live && selected.TaskIndex == task)
            {
                if (!IsScenario && loop.SuccessfulDeliveries == 0) { CheckOperator(); throw new InvalidOperationException(process.displayName + " 체결 미완료"); }
                if (IsScenario && selected.TryRetry(task))
                {
                    if (loop.player.interactor.HeldPart) loop.player.interactor.TryThrow();
                    Show(process.displayName + " · 체결 재시도", vehicle.transform);
                    yield return new WaitForSeconds(1f);
                    continue;
                }
                if (loop.player.interactor.HeldPart) loop.player.interactor.TryThrow();
                selected.ReleaseRejected();
                Show(process.displayName + " · " + (actor.Failure ?? "체결 미완료") + " · 불합격 처리로 이동", vehicle.transform);
                yield return new WaitForSeconds(2f);
            }
        }
    }

    bool CrewBusy(CarController car, int index)
    {
        foreach (var crew in loop.progression.GetComponents<PrototypeProcessCrew>())
            if (crew.processIndex == index) return crew.CurrentCar == car && crew.IsBusy;
        return false;
    }

    bool PreparingNewRow
    {
        get
        {
            int open = loop.OpenedProcesses;
            if (open >= loop.progression.processes.Length ||
                loop.progression.processes[open].row == loop.progression.processes[open - 1].row) return false;
            for (int i = 0; i < open; i++) if (!loop.progression.processes[i].hired) return false;
            return EconomyManager.Instance.currentMoney >= loop.settings.UnlockPrice(open) + loop.settings.firstHireCost;
        }
    }

    bool CanInvest()
    {
        if (PreparingNewRow && (ActiveVehicles > 0 || loop.spawner.PendingCount > 0)) return false;
        int funds = EconomyManager.Instance.currentMoney;
        if (services && services.supply && services.supply.WorkerCount == 0 &&
            (loop.SuccessfulDeliveries > 0 || funds >= loop.progression.prototypeSettings.hirePrice)) return true;
        if (loop.VisibleProcesses == loop.progression.processes.Length && services && services.fuel &&
            !services.fuel.AttendantHired && !services.fuel.IsAutomated && services.fuel.CanChangeStaff &&
            funds >= loop.progression.prototypeSettings.hirePrice) return true;
        for (int i = 0; i < loop.OpenedProcesses; i++)
            if (!loop.progression.processes[i].hired && funds >= loop.settings.firstHireCost) return true;
        return loop.OpenedProcesses < loop.progression.processes.Length &&
            funds >= loop.settings.UnlockPrice(loop.OpenedProcesses) + loop.settings.firstHireCost;
    }

    bool Live => vehicle && vehicle.gameObject.activeInHierarchy && vehicle.LifeVersion == version;

    IEnumerator Invest()
    {
        if (services && services.supply && services.supply.WorkerCount == 0 &&
            (loop.SuccessfulDeliveries > 0 || EconomyManager.Instance.currentMoney >= loop.progression.prototypeSettings.hirePrice))
        {
            Show("창고 · 보급자 고용", services.warehousePost);
            yield return actor.Approach(loop, services.warehousePost.position, 2.6f);
            CheckOperator();
            services.TryHireSupply();
        }
        if (loop.VisibleProcesses == loop.progression.processes.Length && services && services.fuel &&
            !services.fuel.AttendantHired && !services.fuel.IsAutomated)
        {
            Show("주유소 · 주유원 고용", services.fuelPost);
            yield return actor.Approach(loop, services.fuelPost.position, 2.3f);
            CheckOperator();
            services.fuel.TryHireAttendant();
        }
        int open = loop.OpenedProcesses;
        int funds = EconomyManager.Instance.currentMoney;
        int index = open - 1;
        bool hire = false;
        for (int i = 0; i < open; i++)
            if (!loop.progression.processes[i].hired && funds >= loop.settings.firstHireCost)
            { index = i; hire = true; break; }
        if (hire)
        {
            yield return PurchaseAt(index, true);
            yield break;
        }
        // Budget both transactions before extending the line. Newly opened interior
        // and wheel stations can then run their authored worker sequence on the next car.
        if (open >= loop.progression.processes.Length ||
            funds < loop.settings.UnlockPrice(open) + loop.settings.firstHireCost) yield break;
        yield return PurchaseAt(index, false);
        if (loop.OpenedProcesses > open) yield return PurchaseAt(open, true);
    }

    IEnumerator PurchaseAt(int index, bool hire)
    {
        var post = loop.progression.processes[index].hiringPost;
        Show(hire ? "투자 · 작업자 고용" : "투자 · 다음 공정 해금", post);
        yield return actor.Approach(loop, post.position, 1.5f);
        CheckOperator();
        if (!loop.OpenAutoInvestment(index)) throw new InvalidOperationException("현장 표지 접근 실패");
        investmentOpened = true;
        bool bought = hire ? loop.TryStaffProcess(false) : loop.TryUnlockNextProcess();
        loop.CloseInvestment();
        investmentOpened = false;
        if (bought) { Show(loop.LastResult, post); yield return new WaitForSeconds(1.4f); }
    }

    void CheckOperator()
    {
        if (!string.IsNullOrEmpty(actor.Failure)) throw new InvalidOperationException(actor.Failure);
    }

    IEnumerator Until(Func<bool> condition, float timeout, string label)
    {
        float end = Time.time + timeout;
        while (!condition())
        {
            if (Time.time > end) throw new InvalidOperationException(label + " 대기 시간 초과");
            yield return null;
        }
    }

    void Block(string reason)
    {
        Blocked = true;
        while (steps.Count > 0) (steps.Pop() as IDisposable)?.Dispose();
        if (investmentOpened && loop && loop.InvestmentOpen) loop.CloseInvestment();
        investmentOpened = false;
        if (actor) actor.Cancel();
        if (line) line.SetLever(PrototypeLineController.LeverPosition.Stop);
        Show(reason, loop && loop.player ? loop.player.transform : null);
    }

    public void End() { if (Running) Finish("수동 조작으로 복귀"); }
    void OnDisable() => End();
    void Finish(string reason)
    {
        Running = false;
        Blocked = false;
        if (driver != null) StopCoroutine(driver);
        driver = null;
        while (steps.Count > 0) (steps.Pop() as IDisposable)?.Dispose();

        if (investmentOpened && loop && loop.InvestmentOpen) loop.CloseInvestment();
        investmentOpened = false;
        if (actor) actor.Cancel();
        if (line) line.SetLever(oldLever);
        if (loop) { loop.SimulationRunning = false; loop.RestoreAdminWash(oldAutomaticWash); }
        PrototypeDayCycle.Current?.SetContinuousSimulation(oldContinuousSimulation);
        foreach (var gate in vehicles) if (gate) gate.StopObservation();
        vehicles.Clear();
        SetClock(oldTime);
        Show(reason, null);
    }
}

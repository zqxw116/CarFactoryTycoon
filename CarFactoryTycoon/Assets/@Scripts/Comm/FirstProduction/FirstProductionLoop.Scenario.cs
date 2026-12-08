using System;
using UnityEngine;

public sealed partial class FirstProductionLoop
{
    internal const string ScenarioScene = "Factory_Simulation_V46";
    internal const string BlenderScenarioScene = "Factory_Simulation_Blender_V46";
    internal static bool IsBlenderScenario(string scene) => scene == BlenderScenarioScene;
    internal static bool IsScenarioName(string scene) => scene == ScenarioScene || IsBlenderScenario(scene);
    internal bool IsScenario => IsScenarioName(gameObject.scene.name);
    internal bool ObservingScenario => IsScenario && SimulationRunning;
    const int OpeningSupplyCrew = 5;
    const int MaxOpeningCars = 20;

    bool OpenScenario()
    {
        saveWallet = EconomyManager.Instance;
        saveWallet.currentMoney = 100000;
        OpenedProcesses = progression.processes.Length;
        OutletPrefix = OpenedProcesses;

        for (int index = 0; index < OpenedProcesses; index++)
        {
            var process = progression.processes[index];
            process.hired = true;
            // Only automate posts with a matching, authored arm for every required part.
            bool robotPost = index == 1 || (index > 3 && index % 6 == 3) || index == 19 || index >= 23;
            process.automated = robotPost && process.wheel == null && process.robots != null &&
                Array.TrueForAll(process.parts, type => Array.Exists(process.robots,
                    robot => robot && robot.robotArm && robot.targetPartType == type));
            progression.RefreshProcess(index);
        }
        savedFuelAutomated = true;
        AutomaticInputPurchased = true;
        var supply = services ? services.supply : null;
        if (supply)
            for (int index = supply.WorkerCount; index < OpeningSupplyCrew; index++)
                if (!supply.Hire()) break;
        PrototypeDayCycle.Current?.SetContinuousSimulation(true);
        return true;
    }

    void BeginScenario()
    {
        if (!v46 || !CarPool.Instance)
        {
            Debug.LogError("The v46 simulation requires the physical infeed and pooled A V7 vehicles.", this);
            return;
        }

        var run = gameObject.AddComponent<FirstProductionAutoRun>();
        run.Begin();
        if (!run.Running)
        {
            Debug.LogError("The v46 simulation could not start its production operator.", this);
            return;
        }

        // Seed the line in its normal travel order. The front car has completed the
        // last post and still needs actual inspection, fuel and dispatch.
        float last = (v46.DeliveryProgress * length) - .85f;
        var head = CarPool.Instance.Get();
        head.SetPath(progression.mainSpline, spawner.globalLineSpeed, last / length);
        var body = head.GetComponentInChildren<CarBodyCollision>(true);
        float carLength = body && body.TryGetComponent<BoxCollider>(out var box) ?
            box.size.z * Mathf.Abs(box.transform.lossyScale.z) : spawner.carSize.z;
        // Leave the real crew a walk-up gap between parked bodies as well as a
        // collision-safe chassis gap on each turnaround.
        traffic.minGap = Mathf.Max(traffic.minGap, carLength + 3.65f);
        // Keep the complete real wash berth available for the first fresh body.
        float first = (WashProgress * length) + traffic.minGap + .65f;
        float spacing = Mathf.Max(traffic.minGap + .65f, (last - first) / (MaxOpeningCars - 1));
        var crews = progression.GetComponents<PrototypeProcessCrew>();
        var byPost = new PrototypeProcessCrew[OpenedProcesses];
        foreach (var crew in crews) byPost[crew.processIndex] = crew;

        SeedScenarioCar(run, head, byPost, false);
        int ordinal = 1;
        for (float meters = last - spacing; meters >= first - .001f; meters -= spacing)
        {
            var car = CarPool.Instance.Get();
            car.SetPath(progression.mainSpline, spawner.globalLineSpeed, meters / length);
            // One opening vehicle missed an upstream fastening. The installed scanner
            // must identify it and dispatch the vehicle forklift through the reject lane.
            SeedScenarioCar(run, car, byPost, ordinal == 4);
            ordinal++;
        }
        spawner.RequestAutomaticVehicle();
        LastResult = "공장 시뮬레이션 · 연속 생산";
        if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null && player.viewCamera)
            gameObject.AddComponent<FirstProductionAutoCamera>().Follow(run, player);
        Debug.Log($"V46_SIM_START floorCars={ordinal} spacing={spacing:F2}m minimum={traffic.minGap:F2}m " +
            $"body={carLength:F2}m openingStart={first:F2}m toInspection={last:F2}m", this);
    }

    void SeedScenarioCar(FirstProductionAutoRun run, CarController car, PrototypeProcessCrew[] crews, bool incomplete)
    {
        if (car.Dolly) car.Dolly.UseFactoryDolly(v46.dollyPlate, v46.dollyRaised, true);
        Stamp(car);
        var entry = entries[entries.Count - 1];
        entry.contract.OpeningInventory = true;
        // Opening inventory has physically passed the wash position already.
        entry.wash.CompleteForAdmin();
        for (int index = 0; index < crews.Length; index++)
        {
            var process = progression.processes[index];
            float dock = crews[index] ? crews[index].PreviewStopProgress(car) : process.gateProgress + 2.5f / length;
            if (car.pathProgress < dock - .15f / length) break;
            if (incomplete && index == 0) continue;
            foreach (var part in entry.parts)
            {
                if (Array.IndexOf(process.parts, part.myType) < 0) continue;
                part.SetActive(true);
                part.SetAssembled();
            }
        }
        var gate = run.Track(car);
        if (incomplete) gate.ReleaseRejected();
    }

    void DrawScenarioHud()
    {
        GUI.Box(new Rect(18, 20, 490, 32),
            $"v46 공장 시뮬레이션     출고 {SuccessfulDeliveries} · 검수 미통과 {FailedDeliveries}     시점 [V]");
    }

    internal bool AssignBackupCrew(int index)
    {
        var process = progression.processes[index];
        if (!process.automated || process.workers == null || !Array.Exists(process.workers, worker => worker)) return false;
        // RefreshProcess owns the mode transition. Its crew releases the old robot's
        // work/stock claim, carries forward completed steps, and configures the actual worker.
        process.automated = false;
        progression.RefreshProcess(index);
        ApplyProcessVisibility(index);
        return true;
    }
}

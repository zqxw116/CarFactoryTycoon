using UnityEngine;

public sealed partial class FirstProductionLoop
{
    ProductionDispatchInspection sharedDispatchInspection;
    // Purchased work is recorded immediately. A new physical row waits until the
    // previous outlet has finished using the empty floor as its loaded-forklift road.
    public int VisibleProcesses => progression != null && OutletPrefix < OpenedProcesses &&
        progression.processes[OutletPrefix - 1].row != progression.processes[OpenedProcesses - 1].row
        ? OutletPrefix : OpenedProcesses;

    internal float PendingOutletProgress(ProductionContract contract)
    {
        return contract.processCount > VisibleProcesses ? DeliveryEnd(VisibleProcesses) : contract.endProgress;
    }
    void AdvanceOutlet()
    {
        if(OutletPrefix>=OpenedProcesses)return;
        foreach(var e in entries)if(!e.returned&&e.prefix<=OutletPrefix)return;
        foreach(var pair in outlets)if(pair.Key<=OutletPrefix&&pair.Value.IsBusy)return;
        int next = OpenedProcesses;
        foreach (var e in entries)
            if (!e.returned && e.prefix > OutletPrefix) next = Mathf.Min(next, e.prefix);
        int previouslyVisible = VisibleProcesses;
        OutletPrefix=next;
        if (VisibleProcesses != previouslyVisible) ApplyOpenProcesses();
        foreach (var pair in outlets)
            if (pair.Key != OutletPrefix) pair.Value.gameObject.SetActive(false);
        if (OutletPrefix < progression.processes.Length) EnsureOutlet(OutletPrefix).gameObject.SetActive(true);
    }
    float DeliveryEnd(int prefix)
    {
        var entry = progression.processes[prefix - 1];
        float stop = ProcessAuthoringLayout.Record(progression, entry)?.stopOffsetMeters ?? 2f;
        var profile = progression.authoringProfile;
        if (profile != null)
            foreach (var vehicle in profile.vehicles)
                foreach (var item in vehicle.overrides)
                    if (item.overrideStop && item.processId == entry.authoringId)
                        stop = Mathf.Max(stop, item.stopOffsetMeters);
        float dock = Mathf.Clamp(stop, .1f, Mathf.Max(.1f, progression.prototypeSettings.workZoneMeters - .1f));
        float workingEnd = entry.gateProgress + dock / length;
        if (prefix >= progression.processes.Length)
            return Mathf.Clamp01(Mathf.Max(progression.EndFor(prefix), workingEnd + .35f / length));

        // Keep a whole vehicle ahead of the last worker dock. The next car can occupy
        // that dock while the leading car is scanned and taken off the belt.
        var manager = traffic != null ? traffic : FindFirstObjectByType<LineTrafficManager>();
        float separation = manager != null ? manager.minGap : 6.3f;
        float stationPitch = (progression.processes[prefix].gateProgress - entry.gateProgress) * length;
        float buffer = Mathf.Max(separation + .35f, stationPitch);
        return Mathf.Clamp01(workingEnd + buffer / length);
    }
    ProductionDispatch EnsureOutlet(int prefix)
    {
        if(outlets.TryGetValue(prefix,out var result))return result;
        var root = new GameObject("IntermediateDispatch_" + prefix);
        root.SetActive(false);
        root.transform.SetParent(transform, false);
        if (sharedDispatchInspection == null)
        {
            var art = FindFirstObjectByType<FactoryInteriorArt>();
            if (art != null && art.scanner != null)
                sharedDispatchInspection = ProductionDispatchInspection.Create(art, transform);
        }
        result = root.AddComponent<ProductionDispatch>();
        result.simpleHandover = true;
        result.forklifts = forklifts;
        result.inspection = sharedDispatchInspection;
        result.Initialize(progression.mainSpline, DeliveryEnd(prefix));
        outlets[prefix] = result;
        root.SetActive(prefix == OutletPrefix);
        return result;
    }
}

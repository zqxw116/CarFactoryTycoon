using UnityEngine;

/// <summary>Holds newer contracts before a deferred physical row until the previous outlet clears.</summary>
public sealed class PendingProductionOutletGate:MonoBehaviour,ILineGate,ITargetedLineGate
{
    FirstProductionLoop loop;
    CarController car;
    ProductionContract contract;
    LineTrafficManager traffic;
    int version;
    public float GateProgress=>contract!=null&&loop!=null?loop.PendingOutletProgress(contract):1f;
    public bool GateEnabled=>isActiveAndEnabled&&loop!=null&&loop.isActiveAndEnabled&&car!=null&&
        car.gameObject.activeInHierarchy&&car.LifeVersion==version&&contract!=null&&!contract.settled&&
        contract.processCount>loop.OutletPrefix&&(!contract.isCompleteVehicle||contract.processCount>loop.VisibleProcesses);
    public bool Blocks(CarController candidate)=>GateEnabled&&candidate==car;
    public void Initialize(FirstProductionLoop owner,CarController vehicle,ProductionContract promise)
    {
        loop=owner;car=vehicle;contract=promise;version=vehicle.LifeVersion;
        if(traffic==null){traffic=LineTrafficManager.Instance;if(traffic!=null)traffic.RegisterGate(this);}
    }
    void OnDestroy(){if(traffic!=null)traffic.UnregisterGate(this);}
}

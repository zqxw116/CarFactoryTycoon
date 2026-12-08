using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Splines;
using Unity.Mathematics;

/// <summary>Ordered hiring, row unlocks and per-vehicle processing contracts. The authored spline never changes.</summary>
[DefaultExecutionOrder(-120)]
public sealed class ProductionProgression : MonoBehaviour
{
    [Serializable] public class ProcessEntry
    {
        public string displayName;
        public string authoringId;
        public int row;
        public PartType[] parts;
        public WorkerStation humanStation;
        public Worker[] workers;
        public StationController[] robots;
        public GameObject humanRoot;
        public Transform hiringPost;
        public GameObject[] robotDecor;
        public WheelStation wheel;
        public Transform wheelPlatform;
        public Transform Platform => wheelPlatform != null ? wheelPlatform : wheel != null ? wheel.liftPlatform : null;
        public float gateProgress;
        public bool hired;
        public bool automated;
        public int workerLevel;
        [NonSerialized] public bool automationApplied;
        [NonSerialized] public bool experienced;
    }
    [Serializable] class SaveData
    {
        public int version=1, prefix=1, money;
        public bool[] automated, experienced;
        public int[] levels;
    }
    public static ProductionProgression Current {get;private set;}
    public ProcessAuthoringProfile authoringProfile;
    public FuelStation authoringFuelStation;
    public float authoringFuelAnchorProgress;
    public SplineContainer mainSpline;
    public SplineConveyorDeformer conveyor;
    public ProcessEntry[] processes;
    public GameObject[] finishingRoots;
    public GameObject[] constructionRows;
    [Tooltip("Prototype mode bypasses legacy hiring progression and production saves.")]
    public bool prototypeMode;
    public PrototypeBalanceSettings prototypeSettings;
    [Tooltip("Temporary prototype sale payout until balance settings are wired.")]
    public int prototypeSalePrice=100;
    public bool persistProgress=true;
    public int SelectedProcess {get;set;}
    public int CurrentRow {get {return processes[Mathf.Clamp(HiredPrefix-1,0,processes.Length-1)].row;}}
    public int HiredPrefix {get;private set;}=1;
    public int HiredCountInRow {get {int n=0; foreach(var p in processes)if(p.row==CurrentRow&&p.hired)n++;return n;}}
    public int ProcessCountInRow {get {int n=0; foreach(var p in processes)if(p.row==CurrentRow)n++;return n;}}
    public bool IsTransitioning => Time.unscaledTime<buildUntil;
    public bool CanHireNext => !prototypeMode&&!IsTransitioning&&HiredPrefix<processes.Length&&processes[HiredPrefix].row==CurrentRow;
    public int NextHireCost => 45+HiredPrefix*20;
    public string NextHireName => HiredPrefix<processes.Length?processes[HiredPrefix].displayName:"고용 완료";
    public bool CanUnlockNextRow => !prototypeMode&&!IsTransitioning&&HiredPrefix<processes.Length&&processes[HiredPrefix].row==CurrentRow+1;
    public int NextRowCost => 250*(CurrentRow+1)*(CurrentRow+1);
    public bool CompleteVehicleProduction => prototypeMode||HiredPrefix==processes.Length;
    public string StatusText => IsTransitioning?"생산 구간 확장 중":CompleteVehicleProduction?"완성차 생산 / 전체 조립 공정 개방":string.Format("{0}줄 작업장 {1}/{2} / 차체 가공 납품",CurrentRow+1,HiredCountInRow,ProcessCountInRow);
    readonly Dictionary<int,ProductionDispatch> outlets=new Dictionary<int,ProductionDispatch>();
    readonly Dictionary<int,int> inFlight=new Dictionary<int,int>();
    readonly List<int> obsolete=new List<int>();
    float buildUntil;
    bool started, changedMoney;
    float saveTimer;
    EconomyManager economy;
    const string SaveKey="CarFactoryTycoon.Production.v1";

    ProcessAuthoringProfile runtimeProfile;
    void Awake()
    {
        Current=this;
        if(processes==null||processes.Length==0){enabled=false;Current=null;return;}
        var runtime = WheelProcessMigration.ForRuntime(authoringProfile);
        if (runtime != authoringProfile) authoringProfile = runtimeProfile = runtime;
        WheelProcessMigration.ExpandScene(this, GetComponent<ProcessAuthoringPreview>());
        economy=EconomyManager.Instance;
        if(prototypeMode)
        {
            HiredPrefix=0;
            foreach(var p in processes)
            {
                p.hired=false;p.automated=false;p.workerLevel=0;p.experienced=false;p.automationApplied=false;
            }
        }
        else
        {
            if(persistProgress) Load();
            HiredPrefix=Mathf.Clamp(HiredPrefix,1,processes.Length);
            for(int i=0;i<processes.Length;i++) processes[i].hired=i<HiredPrefix;
        }
        FactoryStationCells.InstallMain(this);
        ConfigurePickupSlots();
        ProcessAuthoringLayout.Apply(this, authoringProfile);
        ApplyAll();
    }
    public void ConfigurePickupSlots()
    {
        foreach(var entry in processes)
        {
            var stacks=entry.humanStation!=null?entry.humanStation.partStacks:entry.wheel!=null?entry.wheel.humanPartStacks:null;
            if(stacks==null)continue;
            for(int i=0;i<stacks.Length;i++)
            {
                var stack=stacks[i];if(stack==null)continue;
                StationController robot=null;
                if(entry.robots!=null)foreach(var candidate in entry.robots)if(candidate!=null && candidate.targetPartType==stack.partType){robot=candidate;break;}
                if(robot!=null && robot.stationPileMesh!=null && robot.stationPileMesh!=stack.gameObject)robot.stationPileMesh.SetActive(false);
                if(ProcessAuthoringLayout.HasStock(this,entry,stack))continue;
                Vector3 position;Quaternion rotation=stack.GetTopSlotWorldRot();
                if(robot!=null && robot.stationPilePos!=null)
                {
                    position=robot.stationPilePos.position;
                    if(robot.stationPileMesh!=null)robot.stationPileMesh.SetActive(false);
                }
                else
                {
                    var worker=entry.workers!=null && entry.workers.Length>0?entry.workers[Mathf.Min(i,entry.workers.Length-1)]:null;
                    var home=worker!=null?worker.transform.position:stack.transform.position;
                    var side=Vector3.ProjectOnPlane(stack.transform.position-home,Vector3.up).normalized;
                    if(side.sqrMagnitude<.1f)side=Vector3.right;
                    position=home+side*.8f+Vector3.up*.95f;
                }
                stack.ConfigureReadySlot(position,rotation);
                // Vehicle-part pivots vary widely. Centre the visible part on the stand,
                // rather than centring its original vehicle-space pivot.
                var readyBounds=stack.ReadyBounds;
                var stageCenter=position+Vector3.up*.45f;
                float actorFloor=entry.workers!=null && entry.workers.Length>0 && entry.workers[0]!=null?entry.workers[0].transform.position.y:position.y-.9f;
                stageCenter.y=Mathf.Max(stageCenter.y,actorFloor+readyBounds.extents.y+.18f);
                position+=stageCenter-readyBounds.center;
                stack.ConfigureReadySlot(position,rotation);
                // The authored robot pile point originally shared the inventory's footprint.
                // Keep pickup fixed beside the actor and move only the backing inventory behind it.
                bool foundPile=false;Bounds pileBounds=default;
                var display=stack.ReadyDisplay;
                foreach(var renderer in stack.GetComponentsInChildren<Renderer>())
                {
                    if(display!=null && renderer.transform.IsChildOf(display.transform))continue;
                    if(renderer.name=="ReadySlotStand" || renderer.GetComponentInParent<PortableAssemblyPart>()!=null)continue;
                    if(!foundPile){pileBounds=renderer.bounds;foundPile=true;}else pileBounds.Encapsulate(renderer.bounds);
                }
                if(foundPile && display!=null)
                {
                    var origin=robot!=null?robot.transform.position:entry.workers!=null && entry.workers.Length>0 && entry.workers[0]!=null?entry.workers[0].transform.position:position-Vector3.right;
                    var away=Vector3.ProjectOnPlane(position-origin,Vector3.up).normalized;
                    if(away.sqrMagnitude<.1f)away=Vector3.right;
                    var abs=new Vector3(Mathf.Abs(away.x),Mathf.Abs(away.y),Mathf.Abs(away.z));
                    var slotBounds=stack.ReadyBounds;
                    float slotFar=Vector3.Dot(slotBounds.center,away)+Vector3.Dot(slotBounds.extents,abs);
                    float pileNear=Vector3.Dot(pileBounds.center,away)-Vector3.Dot(pileBounds.extents,abs);
                    float shift=Mathf.Max(0f,slotFar+.2f-pileNear);
                    if(shift>0f){stack.transform.position+=away*shift;stack.ConfigureReadySlot(position,rotation);}
                }
                // A fixed visible stand is created once; transfers only reuse the stack's pooled display.
                var stand=stack.transform.Find("ReadySlotStand");
                if(stand==null)
                {
                    var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name="ReadySlotStand";
                    stand=go.transform;stand.SetParent(stack.transform,true);go.GetComponent<Collider>().enabled=false;
                    go.layer=2;
                }
                var lower=stack.ReadyBounds.center;
                lower.y=stack.ReadyBounds.min.y;
                stand.SetPositionAndRotation(lower-Vector3.up*.06f,Quaternion.identity);
                stand.localScale=new Vector3(.6f,.12f,.6f);
            }
        }
    }
    void Start()
    {
        started=true;
        if(!prototypeMode&&economy!=null)economy.OnMoneyChanged+=OnMoney;
    }
    void OnMoney(int amount,int delta,Vector3? pos){changedMoney=true;}
    void Update()
    {
        if(prototypeMode)return;
        for(int i=0;i<HiredPrefix;i++)
        {
            var p=processes[i];
            if(p.automated&&!p.automationApplied&&CanSwitch(p)) ApplyProcess(p);
        }
        var cars=LineTrafficManager.Instance.ActiveCars;
        // Capture leaves the car in traffic until its dolly clears the belt.
        for(int i=cars.Count-1;i>=0;i--)
        {
            var car=cars[i];
            if(car==null||!car.TryGetComponent<ProductionContract>(out var contract)||contract.isCompleteVehicle||contract.settled||contract.dispatch==null)continue;
            if((contract.endProgress-car.pathProgress)*car.SplineLength<=.09f) contract.dispatch.TryCapture(car);
        }
        if(changedMoney&&Time.unscaledTime>=saveTimer){Save();changedMoney=false;saveTimer=Time.unscaledTime+2f;}
        if(outlets.Count>0)CleanupOutlets(); // Also retire externally cancelled old contracts once their outlet becomes idle.
    }
    public bool TryHireNext()
    {
        if(!CanHireNext||!EconomyManager.Instance.TrySpend(NextHireCost))return false;
        return AddProcess();
    }
    public bool IsProcessHired(int index) => index>=0&&processes!=null&&index<processes.Length&&processes[index]!=null&&processes[index].hired;
    public bool IsProcessAutomated(int index) => index>=0&&processes!=null&&index<processes.Length&&processes[index]!=null&&processes[index].automated;

    /// <summary>Prototype hiring is independent for each station and available in any order.</summary>
    public bool TryHireProcess(int index)
    {
        if(!prototypeMode||!ValidProcessIndex(index))return false;
        var loop = FirstProductionLoop.Current;
        if (loop != null && loop.progression == this && !loop.CanInvestAt(index)) return false;
        var process=processes[index];
        if(process.hired||process.automated||!CanSwitch(process))return false;
        var manager=EconomyManager.Instance;
        int cost = loop != null && loop.progression == this ? loop.settings.firstHireCost : prototypeSettings != null ? prototypeSettings.hirePrice : 0;
        if(manager==null||!manager.TrySpend(cost))return false;
        process.hired=true;
        SelectedProcess=index;
        ApplyProcess(process);
        return true;
    }

    /// <summary>Prototype robots can be purchased directly at any idle, unautomated station.</summary>
    public bool TryPurchaseRobot(int index)
    {
        if(!prototypeMode||!ValidProcessIndex(index))return false;
        var loop = FirstProductionLoop.Current;
        if (loop != null && loop.progression == this && !loop.CanInvestAt(index)) return false;
        var process=processes[index];
        if(process.automated||!CanSwitch(process))return false;
        var manager=EconomyManager.Instance;
        int cost=prototypeSettings!=null?prototypeSettings.robotPrice:1000;
        if(manager==null||!manager.TrySpend(cost))return false;
        process.hired=true;
        process.automated=true;
        SelectedProcess=index;
        ApplyProcess(process);
        return true;
    }

    bool ValidProcessIndex(int index)=>processes!=null&&index>=0&&index<processes.Length&&processes[index]!=null;
    public bool TryUnlockNextRow()
    {
        if(!CanUnlockNextRow||!EconomyManager.Instance.TrySpend(NextRowCost))return false;
        return AddProcess(); // Exactly ONE first process is included, never the whole row.
    }
    bool AddProcess()
    {
        processes[HiredPrefix].hired=true;
        SelectedProcess=HiredPrefix++;
        buildUntil=Time.unscaledTime+.75f;
        ApplyAll();Save();return true;
    }
    public int WorkerUpgradeCost(int index)=>35+index*15+processes[index].workerLevel*45;
    public int AutomationCost(int index)=>400+index*90;
    bool Valid(int index)=>!prototypeMode&&index>=0&&index<HiredPrefix;
    public bool CanUpgradeWorker(int index)=>Valid(index)&&!processes[index].automated&&processes[index].workerLevel<3;
    public bool CanAutomate(int index)=>Valid(index)&&!processes[index].automated&&processes[index].experienced;
    public bool CanRest(int index)
    {
        if(!Valid(index)||processes[index].automated)return false;
        foreach(var w in processes[index].workers)if(w!=null&&w.CanRestNow)return true;
        return false;
    }
    public bool TryUpgradeWorker(int index)
    {
        if(!CanUpgradeWorker(index)||!EconomyManager.Instance.TrySpend(WorkerUpgradeCost(index)))return false;
        processes[index].workerLevel++;ApplySpeeds(processes[index]);Save();return true;
    }
    public bool TryAutomate(int index)
    {
        if(!CanAutomate(index)||!EconomyManager.Instance.TrySpend(AutomationCost(index)))return false;
        processes[index].automated=true;
        if(CanSwitch(processes[index]))ApplyProcess(processes[index]);
        Save();return true;
    }
    public bool TryRest(int index)
    {
        if(!CanRest(index))return false;
        bool result=false;foreach(var w in processes[index].workers)if(w!=null)result|=w.TryPreemptiveRest();return result;
    }
    public void MarkExperienced(PartType part)
    {
        for(int i=0;i<HiredPrefix;i++)if(Array.IndexOf(processes[i].parts,part)>=0)processes[i].experienced=true;
        changedMoney=true;
    }
    bool CanSwitch(ProcessEntry p)
    {
        if(prototypeMode)
        {
            int processIndex=Array.IndexOf(processes,p);
            if(processIndex>=0)
            {
                var crew=PrototypeProcessCrew.Ensure(this,processIndex);
                if(crew!=null&&crew.IsBusy)return false;
            }
        }
        if(p.wheel!=null)return p.wheel.currentState==WheelStation.LiftState.Idle;
        if(p.humanStation!=null&&p.humanStation.currentState!=WorkerStation.WorkState.Idle)return false;
        if(p.workers!=null)foreach(var w in p.workers)if(w!=null&&w.IsBusy)return false;
        return true;
    }
    void ApplySpeeds(ProcessEntry p)
    {
        if(p.workers!=null)foreach(var w in p.workers)if(w!=null)w.assembleSpeed=4f*(1f+.5f*p.workerLevel);
    }
    public void RefreshProcess(int index)
    { if(ValidProcessIndex(index))ApplyProcess(processes[index]); }
    void ApplyProcess(ProcessEntry p)
    {
        if(prototypeMode)
        {
            bool humanActive=p.hired&&!p.automated;
            bool robotActive=p.hired&&p.automated;
            if(p.humanRoot!=null)p.humanRoot.SetActive(humanActive);
            if(p.wheel!=null)
            {
                p.wheel.gameObject.SetActive(true);
                p.wheel.SetHumanMode(humanActive);
            }
            if(p.humanStation!=null)
            {
                p.humanStation.mainLineSpline=mainSpline;
                p.humanStation.gateProgress=p.gateProgress;
                p.humanStation.workZoneMeters=prototypeSettings!=null?prototypeSettings.workZoneMeters:6f;
                p.humanStation.enabled=humanActive;
            }
            if(p.workers!=null)foreach(var w in p.workers)if(w!=null)
            {
                w.prototypeMode=true;
                w.prototypeSettings=prototypeSettings;
                w.prototypeSpline=mainSpline;
                w.prototypeStartProgress=p.gateProgress;
                w.prototypeWorkMeters=prototypeSettings!=null?prototypeSettings.workZoneMeters:6f;
                w.gameObject.SetActive(humanActive);
            }
            if(p.robots!=null)foreach(var r in p.robots)if(r!=null)
            {
                r.prototypeMode=true;
                r.prototypeSettings=prototypeSettings;
                r.prototypeSpline=mainSpline;
                r.prototypeStartProgress=p.gateProgress;
                r.workZoneMeters=prototypeSettings!=null?prototypeSettings.workZoneMeters:6f;
                r.gameObject.SetActive(robotActive);
            }
            if(p.robotDecor!=null)foreach(var decor in p.robotDecor)if(decor!=null)decor.SetActive(robotActive);
            p.automationApplied=robotActive;
            int processIndex=Array.IndexOf(processes,p);
            if(processIndex>=0)PrototypeProcessCrew.Ensure(this,processIndex);
            return;
        }
        // Hiring must not force a previously purchased conversion through an active manual cycle.
        if(p.hired&&p.automated&&!p.automationApplied&&!CanSwitch(p)){ApplySpeeds(p);return;}
        bool auto=p.hired&&p.automated;
        if(p.wheel!=null)
        {
            p.wheel.gameObject.SetActive(p.hired);
            p.wheel.SetHumanMode(!auto);
        }
        if(p.humanRoot!=null)p.humanRoot.SetActive(p.hired&&!auto);
        if(p.humanStation!=null)p.humanStation.enabled=p.hired&&!auto;
        if(p.robots!=null)foreach(var r in p.robots)if(r!=null)r.gameObject.SetActive(auto);
        if(p.robotDecor!=null)foreach(var decor in p.robotDecor)if(decor!=null)decor.SetActive(auto);
        p.automationApplied=auto;
        ApplySpeeds(p);
    }
    void ApplyAll()
    {
        foreach(var p in processes)ApplyProcess(p);
        bool complete=CompleteVehicleProduction;
        if(finishingRoots!=null)foreach(var root in finishingRoots)if(root!=null)root.SetActive(complete);
        if(constructionRows!=null)foreach(var cover in constructionRows)if(cover!=null)cover.SetActive(!complete);
        if(!complete&&!prototypeMode)EnsureOutlet(HiredPrefix);
        float visibleEnd=complete?1f:EndFor(HiredPrefix);
        // Old contract outlets remain operational until their vehicles have been delivered.
        if(conveyor!=null)conveyor.SetProductionEnd(visibleEnd);
        CleanupOutlets();
        var footprint=GetComponent<FactoryExpansion>();if(footprint!=null)footprint.ApplyPrefix(HiredPrefix);
    }
    public float EndFor(int prefix)
    {
        int i=Mathf.Clamp(prefix-1,0,processes.Length-1);
        float next=i+1<processes.Length?processes[i+1].gateProgress:1f;
        float length=mainSpline.CalculateLength();
        return Mathf.Min(processes[i].gateProgress+3.0f/length,Mathf.Max(processes[i].gateProgress+.7f/length,next-.7f/length));
    }
    ProductionDispatch EnsureOutlet(int prefix)
    {
        if(outlets.TryGetValue(prefix,out var outlet)&&outlet!=null)return outlet;
        var go=new GameObject("ContractDispatch_"+prefix);go.transform.SetParent(transform,false);
        outlet=go.AddComponent<ProductionDispatch>();outlet.Initialize(mainSpline,EndFor(prefix));outlets[prefix]=outlet;
        return outlet;
    }
    public void Stamp(CarController car)
    {
        if(prototypeMode)
        {
            var allParts=new List<PartType>();foreach(var process in processes)allParts.AddRange(process.parts);
            var prototypeContract=car.GetComponent<ProductionContract>();if(prototypeContract==null)prototypeContract=car.gameObject.AddComponent<ProductionContract>();
            int salePrice=prototypeSettings!=null?prototypeSettings.vehicleRevenue:prototypeSalePrice;
            prototypeContract.ResetContract(allParts.ToArray(),1f,salePrice,true,processes.Length,null);
            car.sellPrice=salePrice;
            return;
        }
        var required=new List<PartType>();for(int i=0;i<HiredPrefix;i++)required.AddRange(processes[i].parts);
        var c=car.GetComponent<ProductionContract>();if(c==null)c=car.gameObject.AddComponent<ProductionContract>();
        bool complete=CompleteVehicleProduction;
        c.ResetContract(required.ToArray(),complete?1f:EndFor(HiredPrefix),15+HiredPrefix*12,complete,HiredPrefix,complete?null:EnsureOutlet(HiredPrefix));
        if(!inFlight.ContainsKey(HiredPrefix))inFlight[HiredPrefix]=0;
        inFlight[HiredPrefix]++;
    }
    public void ContractReturned(ProductionContract contract)
    {
        int key=contract.processCount;
        if(inFlight.ContainsKey(key))inFlight[key]=Mathf.Max(0,inFlight[key]-1);
        CleanupOutlets();
    }
    void CleanupOutlets()
    {
        obsolete.Clear();foreach(var pair in outlets)
            if(pair.Key!=HiredPrefix&&(!inFlight.ContainsKey(pair.Key)||inFlight[pair.Key]==0)&&(pair.Value==null||pair.Value.IsIdle))obsolete.Add(pair.Key);
        foreach(int key in obsolete){if(outlets[key]!=null)Destroy(outlets[key].gameObject);outlets.Remove(key);}
    }
    public void Save()
    {
        if(prototypeMode||!persistProgress||!started||economy==null)return;
        var data=new SaveData{prefix=HiredPrefix,money=economy.currentMoney,automated=new bool[processes.Length],experienced=new bool[processes.Length],levels=new int[processes.Length]};
        for(int i=0;i<processes.Length;i++){data.automated[i]=processes[i].automated;data.experienced[i]=processes[i].experienced;data.levels[i]=processes[i].workerLevel;}
        PlayerPrefs.SetString(SaveKey,JsonUtility.ToJson(data));PlayerPrefs.Save();
    }
    void Load()
    {
        if(!PlayerPrefs.HasKey(SaveKey))return;
        try
        {
            var d=JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(SaveKey));
            if (d == null || d.version != 1 || d.automated == null || d.levels == null || d.experienced == null) return;
            int count = d.automated.Length;
            if (count != d.levels.Length || count != d.experienced.Length) return;
            int firstWheel = Array.FindIndex(processes, p => p.parts.Length == 1 && p.parts[0] == PartType.Wheel_FrontRight_41);
            bool oldTeam = count == processes.Length - 3 && firstWheel >= 0;
            if (count != processes.Length && !oldTeam) return;
            HiredPrefix = Mathf.Clamp(d.prefix + (oldTeam && d.prefix > firstWheel ? 3 : 0), 1, processes.Length);
            EconomyManager.Instance.currentMoney = Mathf.Max(0, d.money);
            for (int i = 0; i < processes.Length; i++)
            {
                int source = oldTeam && i > firstWheel ? Mathf.Max(firstWheel, i - 3) : i;
                processes[i].automated = d.automated[source];
                processes[i].workerLevel = Mathf.Clamp(d.levels[source], 0, 3);
                processes[i].experienced = d.experienced[source];
            }
        }
        catch(Exception e){Debug.LogWarning("[Production] Save could not be read: "+e.Message);}
    }
    void OnDestroy() { if (runtimeProfile != null) Destroy(runtimeProfile); }
    void OnApplicationPause(bool pause){if(pause)Save();}
    void OnApplicationQuit(){Save();}
    void OnDisable()
    {
        if(started){Save();if(economy!=null&&!prototypeMode)economy.OnMoneyChanged-=OnMoney;}
        if(Current==this)Current=null;
    }
}

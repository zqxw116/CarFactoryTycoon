using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Splines;

/// <summary>Physical infeed and final transfers for the v46 production environment.</summary>
public sealed partial class FactoryV46Production : MonoBehaviour
{
    public Transform feedStart, feedBend, feedReturn, feedTop, feedLanding;
    public Transform hanger, loadingTable, sideLift, sideStart, sideTop;
    public Transform northLeftJaw, northRightJaw, northLeftOpen, northRightOpen;
    public SplineContainer testTrack;
    public Transform entry, wheelTest, dollyRise, waterTest, scanner, reject, discharge, fuelStop;
    public Transform entryCarrier, riseCarrier, dischargeTable, dischargeCover, dischargeFarCover, returnRollers;
    [SerializeField] FactoryReturn07Shutter return07Shutter;
    [SerializeField] FactoryReturn07Shutter return01Shutter;
    [SerializeField] FactoryReturn07Shutter receiver03Shutter;
    [SerializeField] FactoryReturn07Shutter sideSupplyShutter;
    public Transform entryNearCover, entryFarCover, riseNearCover, riseFarCover, sideNearCover, sideFarCover;
    public Transform chassisSupport, testHanger, testHangerNearJaw, testHangerFarJaw;
    public Transform dollyPlate, dollyRaised, dollyFlush;
    public Vector3[] fuelRoad;
    public Collider[] floors;
    public Transform[] receivingLeaves;
    public GameObject finishing;

    const int DefaultHangerCount = 4;
    Transform[] hangerHeads, queuedBodies, leftJaws, rightJaws;
    int HangerCount => hangerHeads.Length;
    Quaternion leftJawRest, rightJawRest;
    Vector3 hangerOffset;
    Vector3 entryCarrierPark;
    bool parkedEntryCarrier;
    Transform upperShuttle;
    float railDistance;
    float railStraight, railCurve, railLength, loadingDistance;
    int loadedHead;

    const float HangerSpeed = 6f;
    const float HoistSpeed = 3.4f;
    const float TestSpeed = 2.5f;
    const float CarrierDepth = .77f;
    readonly WaitForSeconds idle = new WaitForSeconds(.25f);
    Coroutine feeding, testing;
    CarController feedCar, testCar;
    int feedLife, testLife;
    FinalInspectionLane inspection;
    ProductionDispatch rejectDispatch;
    FuelStation fuel;
    SplineContainer assembly;
    float deliveryProgress;
    float testLength, splitAt, riseAt, rejectAt;
    bool defectCleared;
    readonly Dictionary<Transform, Quaternion> coverRest = new Dictionary<Transform, Quaternion>();

    void Awake()
    {
        parkedEntryCarrier = entryCarrier && FirstProductionLoop.IsBlenderScenario(gameObject.scene.name);
        if (parkedEntryCarrier) entryCarrierPark = entryCarrier.position;
        foreach (var leaf in new[] {entryNearCover, entryFarCover, riseNearCover, riseFarCover,
            sideNearCover, sideFarCover, dischargeCover, dischargeFarCover})
            if (leaf) coverRest.Add(leaf, leaf.rotation);
        if (HasReturn07Shutter) return07Shutter.SetOpening(0f);
        if (return01Shutter && return01Shutter.IsBound) return01Shutter.SetOpening(0f);
        ParkSideSupply();
    }

    public bool InfeedBusy => feeding != null;
    public float IncomingProgress { get; private set; }
    public float DeliveryProgress => deliveryProgress;
    // Loaded vehicles overhang the forklift blades. The denser continuous line
    // needs a wider physical passing envelope on the surveyed west apron.
    internal float RejectRoadX => FirstProductionLoop.IsScenarioName(gameObject.scene.name) ? 23.2f : 25.15f;

    public void ConfigureInfeed(SplineContainer spline, ProcessAuthoringProfile profile = null, bool denseHangers = false)
    {
        assembly = spline;
        if (Application.isPlaying) InitializeHangers(profile, denseHangers);
        foreach (var part in GetComponentsInChildren<Transform>(true))
        {
            if (part.name == "SideSupply04_UpperShuttle") upperShuttle = part;
        }
        IncomingProgress = FindProgress(spline, feedLanding.position);
        deliveryProgress = FindProgress(spline, entry.position);
        if (Application.isPlaying && SourceTransfer) StartNorthDollySupply();
    }

    public void ConfigureInspection(FinalInspectionLane lane, FactoryInteriorArt art, FuelStation finalFuel, FactoryForkliftTransport forklifts)
    {
        inspection = lane;
        fuel = finalFuel;
        testLength = testTrack.CalculateLength();
        splitAt = FindProgress(testTrack, wheelTest.position);
        riseAt = FindProgress(testTrack, dollyRise.position);
        rejectAt = FindProgress(testTrack, reject.position);
        inspection.InitializeV46(testTrack, wheelTest.position, waterTest.position, scanner.position, art, chassisSupport, SourceTransfer);
        if (SourceTransfer) ConfigureSourceTransfer(art);
        var rejectHost = new GameObject("V46 defect forklift handoff");
        rejectHost.transform.SetParent(transform, false);
        rejectDispatch = rejectHost.AddComponent<ProductionDispatch>();
        rejectDispatch.forklifts = forklifts;
    }

    public void Receive(CarController car)
    {
        if (InfeedBusy || !car) return;
        feedCar = car;
        feedLife = car.LifeVersion;
        car.isMoving = false;
        if (car.Dolly) car.Dolly.UseFactoryDolly(dollyPlate, dollyRaised,
            FirstProductionLoop.IsScenarioName(gameObject.scene.name));
        feeding = StartCoroutine(SourceTransfer ? ReceiveFromNorthDock(car) : ReceiveRoutine(car));
    }

    public void TryInspect(CarController car, ProductionContract contract)
    {
        if (testing != null || !inspection || car.targetSpline != assembly || car.pathProgress < deliveryProgress - .00001f) return;
        testCar = car;
        testLife = car.LifeVersion;
        defectCleared = false;
        car.isMoving = false;
        testing = StartCoroutine(InspectRoutine(car, contract));
    }

    static bool Live(CarController car, int life) => car && car.gameObject.activeInHierarchy && car.LifeVersion == life;

    void InitializeHangers(ProcessAuthoringProfile profile, bool dense)
    {
        if (!hanger || hangerHeads != null) return;
        hangerOffset = hanger.position - feedTop.position;
        railStraight = Vector3.Distance(feedStart.position, feedBend.position);
        railCurve = Mathf.PI * Vector3.Distance(feedBend.position, feedReturn.position) * .5f;
        railLength = 2f * (railStraight + railCurve);
        int count = dense ? Mathf.Clamp(Mathf.FloorToInt(railLength / 8.4f), DefaultHangerCount, 14) : DefaultHangerCount;
        hangerHeads = new Transform[count];
        queuedBodies = new Transform[count];
        leftJaws = new Transform[count];
        rightJaws = new Transform[count];
        loadingDistance = railStraight + railCurve + feedReturn.position.x - feedTop.position.x;
        leftJawRest = northLeftJaw ? northLeftJaw.localRotation : Quaternion.identity;
        rightJawRest = northRightJaw ? northRightJaw.localRotation : Quaternion.identity;
        // Reference poses from Blender must be inactive before cloning a live hanger.
        if (SourceTransfer)
        {
            if (northLeftOpen) northLeftOpen.gameObject.SetActive(false);
            if (northRightOpen) northRightOpen.gameObject.SetActive(false);
        }
        hangerHeads[0] = hanger;
        leftJaws[0] = northLeftJaw;
        rightJaws[0] = northRightJaw;
        for (int i = 1; i < HangerCount; i++)
        {
            var copy = Instantiate(hanger, hanger.parent);
            copy.name = "Body hanger " + (i + 1);
            hangerHeads[i] = copy;
            if (northLeftJaw) leftJaws[i] = copy.Find(northLeftJaw.name);
            if (northRightJaw) rightJaws[i] = copy.Find(northRightJaw.name);
        }
        foreach (var head in hangerHeads) head.gameObject.SetActive(true);
        if (northLeftOpen) northLeftOpen.gameObject.SetActive(false);
        if (northRightOpen) northRightOpen.gameObject.SetActive(false);
        if (SourceTransfer)
        {
            northSlides = new NorthSlide[count];
            for(int i=0;i<count;i++)
            {
                northSlides[i] = new NorthSlide(hangerHeads[i],leftJaws[i],rightJaws[i]);
                northSlides[i].Lift(NorthLiftStroke);
            }
        }
        InitializeQueuedBodies(profile);
        PoseHangers(null);
    }

    void InitializeQueuedBodies(ProcessAuthoringProfile profile)
    {
        var template = profile ? profile.FindVehicle(profile.defaultVehicleId)?.prefab : null;
        if (!template) return;
        var frame = System.Array.Find(template.GetComponentsInChildren<AssemblyPart>(true),
            part => part.myType == PartType.Frame_1);
        if (!frame) return;

        var shellParts = frame.GetComponentsInChildren<MeshRenderer>(true);
        for (int i = 0; i < HangerCount; i++)
        {
            var shell = new GameObject("Queued body " + (i + 1)).transform;
            shell.SetParent(transform, false);
            shell.localScale = template.transform.localScale;
            queuedBodies[i] = shell;
            foreach (var source in shellParts)
            {
                if (!source.TryGetComponent<MeshFilter>(out var sourceMesh) || !sourceMesh.sharedMesh)
                    continue;
                var display = new GameObject(source.name).transform;
                display.SetParent(shell, false);
                var pose = template.transform.worldToLocalMatrix * source.transform.localToWorldMatrix;
                display.localPosition = pose.GetColumn(3);
                display.localRotation = pose.rotation;
                display.localScale = pose.lossyScale;
                display.gameObject.AddComponent<MeshFilter>().sharedMesh = sourceMesh.sharedMesh;
                var renderer = display.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = source.sharedMaterials;
                renderer.shadowCastingMode = source.shadowCastingMode;
                renderer.receiveShadows = source.receiveShadows;
            }
        }
    }

    float HangerDistance(int index) => Mathf.Repeat(railDistance - index * railLength / HangerCount, railLength);

    float LoadLeadingHanger(CarController car)
    {
        // Replace the leading display shell with the ordered car on the same carriage.
        float lead = -1f;
        for (int i = 0; i < HangerCount; i++)
        {
            float candidate = HangerDistance(i);
            if (candidate <= lead || candidate >= loadingDistance - .005f) continue;
            lead = candidate;
            loadedHead = i;
        }
        PoseHangers(car);
        SetNorthJaw(loadedHead, 0f);
        return railDistance + loadingDistance - lead;
    }

    IEnumerator ReceiveRoutine(CarController car)
    {
        var dolly = car.Dolly;
        var top = feedTop.position;
        var landing = (Vector3)assembly.EvaluatePosition(IncomingProgress);
        var facingLine = Quaternion.LookRotation(Vector3.left);
        var tableRest = loadingTable ? loadingTable.position : landing;

        var sideRest = sideLift ? sideLift.position : sideStart.position;
        var sideGround = sideStart.position;
        var upperDock = sideTop.position;
        var shuttleRest = upperShuttle ? upperShuttle.position : sideTop.position;

        void SetSupplyOpening(float position) => SetCovers(sideNearCover, sideFarCover, position);
        if (dolly)
        {
            dolly.DetachInPlace();
            dolly.MoveDetachedTo(sideGround, facingLine);
        }

        yield return MoveHangers(LoadLeadingHanger(car), car);

        // The dolly is placed under the closed side cover before the first frame.
        // The main lift starts at grade and rises empty to meet the upper shuttle.
        yield return AnimateFraction(.35f, SetSupplyOpening);
        yield return Animate(sideGround, upperDock, HoistSpeed, (p, t) =>
        {
            if (dolly && Live(car, feedLife)) dolly.MoveDetachedTo(p, facingLine);
            if (sideLift) sideLift.position = sideRest + p - sideGround;
            if (loadingTable) loadingTable.position = tableRest + (top - landing) * t;
        });
        yield return Animate(upperDock, top, HangerSpeed, (p, t) =>
        {
            if (upperShuttle) upperShuttle.position = shuttleRest + p - upperDock;
            if (dolly && Live(car, feedLife)) dolly.MoveDetachedTo(p, facingLine);
        });
        if (upperShuttle)
            yield return Animate(upperShuttle.position, shuttleRest, HangerSpeed, (p, _) => upperShuttle.position = p);
        if (Live(car, feedLife) && dolly) dolly.Reattach();
        yield return AnimateFraction(.4f, t => SetNorthJaw(loadedHead, t));

        yield return Animate(top, landing, HoistSpeed, (p, t) =>
        {
            if (Live(car, feedLife)) car.transform.SetPositionAndRotation(p, facingLine);
            if (loadingTable) loadingTable.position = tableRest + p - landing;
            if (sideLift) sideLift.position = sideRest + Vector3.Lerp(upperDock, sideGround, t) - sideGround;
        });
        yield return AnimateFraction(.35f, t => SetSupplyOpening(1f - t));
        if (Live(car, feedLife))
        {
            car.SetProgress(IncomingProgress);
            car.isMoving = true;
        }
        feedCar = null;
        feeding = null;
    }

    void ParkSideSupply()
    {
        if (!SourceTransfer || !sideSupplyShutter || !sideSupplyShutter.IsBound) return;
        sideLift.position = sideSupplyShutter.ParkedTablePosition;
        sideSupplyShutter.SetOpening(0f);
    }

    IEnumerator MoveHangers(float destination, CarController attached)
    {
        if (destination <= railDistance) yield break;
        yield return Animate(Vector3.right * railDistance, Vector3.right * destination, HangerSpeed, (p, _) =>
        {
            railDistance = p.x;
            PoseHangers(attached);
        });
    }

    void PoseHangers(CarController attached)
    {
        for (int i = 0; i < HangerCount; i++)
        {
            float distance = HangerDistance(i);
            bool hasRealBody = i == loadedHead && Live(attached, feedLife);
            bool hasQueuedBody = !hasRealBody && distance < loadingDistance - .005f;
            bool returnLane = distance >= railStraight + railCurve;
            distance -= returnLane ? railStraight + railCurve : 0f;
            var start = returnLane ? feedReturn.position : feedStart.position;
            var heading = returnLane ? Vector3.left : Vector3.right;
            Vector3 p;
            if (distance <= railStraight)
            {
                p = start + heading * distance;
            }
            else
            {
                float angle = Mathf.PI * (distance - railStraight) / railCurve;
                float direction = returnLane ? -1f : 1f;
                var center = start + heading * railStraight - Vector3.forward * direction * (railCurve / Mathf.PI);
                p = center + new Vector3(Mathf.Sin(angle) * direction, 0f,
                    Mathf.Cos(angle) * direction) * (railCurve / Mathf.PI);
                heading = new Vector3(Mathf.Cos(angle) * direction, 0f, -Mathf.Sin(angle) * direction);
            }
            var rotation = Quaternion.LookRotation(heading);
            hangerHeads[i].SetPositionAndRotation(p + hangerOffset, rotation * Quaternion.Euler(0f, 90f, 0f));
            if (queuedBodies[i])
            {
                queuedBodies[i].SetPositionAndRotation(p + Vector3.up * (SourceTransfer ? NorthLiftStroke : 0f), rotation);
                if (queuedBodies[i].gameObject.activeSelf != hasQueuedBody)
                    queuedBodies[i].gameObject.SetActive(hasQueuedBody);
            }
            if (!hasRealBody) SetNorthJaw(i, hasQueuedBody || SourceTransfer ? 0f : 1f);
            if (hasRealBody)
                attached.transform.SetPositionAndRotation(p + Vector3.up * (SourceTransfer ? northSlides[i].Elevation : 0f), rotation);
        }
    }

    void SetNorthJaw(int head, float amount)
    {
        if (SourceTransfer)
        {
            northSlides[head].Open(amount);
            return;
        }
        var axis = Vector3.forward;
        if (leftJaws[head]) leftJaws[head].localRotation =
            Quaternion.AngleAxis(-29f * amount, axis) * leftJawRest;
        if (rightJaws[head]) rightJaws[head].localRotation =
            Quaternion.AngleAxis(29f * amount, axis) * rightJawRest;
    }

    static IEnumerator AnimateFraction(float seconds, System.Action<float> pose)
    {
        return Animate(Vector3.zero, Vector3.right, 1f / seconds,
            (_, fraction) => pose(Mathf.SmoothStep(0f, 1f, fraction)));
    }

    IEnumerator InspectRoutine(CarController car, ProductionContract contract)
    {
        // Unregister outside LineTrafficManager's current iteration.
        yield return null;
        if (!Live(car, testLife)) { testing = null; yield break; }
        car.LeaveLine();
        var dolly = car.Dolly;
        var rotation = Quaternion.LookRotation(Vector3.left);
        var entryRest = entryCarrier ? entryCarrier.position : entry.position;
        if (parkedEntryCarrier) entryRest.y = entry.position.y;
        var riseRest = SourceTransfer ? receiverBenchRest : riseCarrier ? riseCarrier.position : dollyRise.position;
        var dischargeRest = HasReturn07Shutter ? return07Shutter.LoadedTablePosition :
            dischargeTable ? dischargeTable.position : discharge.position;
        float progress = 0f;
        if (SourceTransfer)
        {
            yield return InspectSourceWheelBench(car, contract, dolly, entryRest, riseRest);
            progress = receiverClearProgress;
        }
        else
        {
            yield return InspectLegacyWheelBench(car,contract,dolly,rotation,entryRest,riseRest);
            progress=riseAt;
        }

        yield return MoveAlongTest(car, contract, progress, rejectAt);
        if (Live(car, testLife))
        {
            bool passed = inspection.Passed(car, out var reason);
            contract.inspectionFailure = reason;
            inspection.Forget(car);
            if (!passed)
            {
                while (Live(car, testLife) && !defectCleared)
                {
                    if (!rejectDispatch.IsBusy) rejectDispatch.TryCaptureRejected(car, contract);
                    yield return idle;
                }
                if (defectCleared && dolly)
                    yield return ReclaimRejectedDolly(dolly, dischargeRest);
            }
            else
            {
                yield return MoveAlongTest(car, contract, rejectAt, 1f, false);
                if (Live(car, testLife))
                    yield return Discharge(car, contract, dolly, dischargeRest);
            }
        }
        if (dischargeTable) dischargeTable.position = HasReturn07Shutter ? return07Shutter.ParkedTablePosition : dischargeRest;
        SetDischargeCovers(0f);
        testCar = null;
        testing = null;
    }

    IEnumerator InspectLegacyWheelBench(CarController car, ProductionContract contract, CarDolly dolly,
        Quaternion rotation, Vector3 entryRest, Vector3 riseRest)
    {
        float progress=0f;
        if (dolly) dolly.DetachInPlace();
        Vector3 hangerRest = testHanger ? testHanger.position : entry.position;
        Vector3 jawNearRest = testHangerNearJaw ? testHangerNearJaw.position : entry.position;
        Vector3 jawFarRest = testHangerFarJaw ? testHangerFarJaw.position : entry.position;
        yield return AnimateFraction(.35f, t => SetCovers(entryNearCover, entryFarCover, t));
        if (parkedEntryCarrier)
            yield return Animate(entryCarrier.position,entryRest,HoistSpeed,(p,_) => entryCarrier.position=p);

        // Lower the empty carrier into the return tunnel as the chassis enters the split belts.
        bool wheelHoldDone = false;
        while (progress < riseAt && Live(car, testLife))
        {
            progress = Mathf.Min(riseAt, progress + TestSpeed * Time.deltaTime / testLength);
            if (!wheelHoldDone && progress >= splitAt)
            {
                progress = splitAt;
                float hold = Time.time + 1.65f;
                while (Time.time < hold && Live(car, testLife))
                {
                    SetTestPose(car, contract, progress);
                    yield return null;
                }
                wheelHoldDone = true;
            }
            SetTestPose(car, contract, progress);
            var p = Mathf.InverseLerp(0f, splitAt, progress);
            var carrier = Vector3.Lerp(entry.position, dollyRise.position, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.15f, 1f, p)));
            carrier.y -= Mathf.SmoothStep(0f, CarrierDepth, p * 4f);
            if (dolly) dolly.MoveDetachedTo(carrier, rotation);
            if (entryCarrier) entryCarrier.position = entryRest - Vector3.up * Mathf.SmoothStep(0f, CarrierDepth, p * 4f);

            var hangerShift = Vector3.left * Mathf.Abs(entry.position.x - car.transform.position.x);
            if (testHanger) testHanger.position = hangerRest + hangerShift;
            if (testHangerNearJaw) testHangerNearJaw.position = jawNearRest + hangerShift;
            if (testHangerFarJaw) testHangerFarJaw.position = jawFarRest + hangerShift;
            yield return null;
        }
        var riseEnd = dollyRise.position;
        if (entryCarrier)
            yield return Animate(entryCarrier.position, parkedEntryCarrier ? entryCarrierPark : entryRest, HoistSpeed,
                (p, _) => entryCarrier.position = p);
        if (riseCarrier)
            yield return Animate(riseCarrier.position, riseRest - Vector3.up * CarrierDepth, HoistSpeed,
                (p, _) => riseCarrier.position = p);
        yield return AnimateFraction(.35f, t =>
        {
            SetCovers(entryNearCover, entryFarCover, 1f - t);
            SetCovers(riseNearCover, riseFarCover, t);
        });
        yield return Animate(riseEnd - Vector3.up * CarrierDepth, riseEnd, HoistSpeed, (p, t) =>
        {
            if (dolly && Live(car, testLife)) dolly.MoveDetachedTo(p, rotation);
            if (riseCarrier) riseCarrier.position = riseRest + p - riseEnd;
        });
        if (Live(car, testLife) && dolly) dolly.Reattach();
        var returnShift = Vector3.left * Mathf.Abs(entry.position.x - car.transform.position.x);
        yield return AnimateFraction(.35f, t =>
        {
            if (testHangerNearJaw) testHangerNearJaw.position = jawNearRest + returnShift + Vector3.forward * (t * .28f);
            if (testHangerFarJaw) testHangerFarJaw.position = jawFarRest + returnShift + Vector3.back * (t * .28f);
        });
        yield return Animate(returnShift, Vector3.zero, HangerSpeed, (p, t) =>
        {
            if (testHanger) testHanger.position = hangerRest + p;
            if (testHangerNearJaw) testHangerNearJaw.position = jawNearRest + p + Vector3.forward * ((1f - t) * .28f);
            if (testHangerFarJaw) testHangerFarJaw.position = jawFarRest + p + Vector3.back * ((1f - t) * .28f);
        });
        if (entryCarrier) entryCarrier.position = entryRest;
        if (riseCarrier) riseCarrier.position = riseRest;
        yield return AnimateFraction(.35f, t => SetCovers(riseNearCover, riseFarCover, 1f - t));
    }

    IEnumerator MoveAlongTest(CarController car, ProductionContract contract, float progress, float target, bool isTesting = true)
    {
        while (progress < target && Live(car, testLife))
        {
            progress = Mathf.Min(target, progress + TestSpeed * Time.deltaTime / testLength);
            SetTestPose(car, isTesting ? contract : null, progress);
            yield return null;
        }
    }

    internal void DefectClearOfLine(CarController car)
    {
        if (car == testCar && Live(car, testLife)) defectCleared = true;
    }

    IEnumerator ReclaimRejectedDolly(CarDolly dolly, Vector3 tableRest)
    {
        var facing = Quaternion.LookRotation(Vector3.right);
        yield return Animate(reject.position, discharge.position, TestSpeed, (p, _) => dolly.MoveDetachedTo(p, facing));
        yield return OpenDischarge(tableRest);
        yield return AnimateFraction(.45f, t => dolly.SetSaddleTravel(t));
        Vector3 lower = discharge.position;
        lower.y = returnRollers.position.y;
        yield return Animate(discharge.position, lower, HoistSpeed, (p, _) =>
        {
            dolly.MoveDetachedTo(p, facing);
            if (dischargeTable) dischargeTable.position = tableRest + p - discharge.position;
        });
        yield return Animate(lower, returnRollers.position, HangerSpeed, (p, _) => dolly.MoveDetachedTo(p, facing));
        dolly.gameObject.SetActive(false);
        dolly.Reattach();
        if (HasReturn07Shutter)
            yield return Animate(dischargeTable.position, return07Shutter.ParkedTablePosition, HoistSpeed,
                (p, _) => dischargeTable.position = p);
        else
            yield return Animate(lower, discharge.position, HoistSpeed, (p, _) =>
            {
                if (dischargeTable) dischargeTable.position = tableRest + p - discharge.position;
            });
        if (HasReturn07Shutter)
            yield return Animate(Vector3.one, Vector3.zero, 5f, (_, t) => SetDischargeCovers(1f - t));
        else SetDischargeCovers(0f);
    }

    static float FindProgress(SplineContainer spline, Vector3 target)
    {
        const int samples = 1024;
        float best = float.PositiveInfinity;
        int nearest = 0;
        for (int i = 0; i <= samples; i++)
        {
            float distance = ((Vector3)spline.EvaluatePosition(i / (float)samples) - target).sqrMagnitude;
            if (distance >= best) continue;
            best = distance;
            nearest = i;
        }
        float left = Mathf.Max(0f, (nearest - 1f) / samples);
        float right = Mathf.Min(1f, (nearest + 1f) / samples);
        for (int i = 0; i < 12; i++)
        {
            float a = Mathf.Lerp(left, right, 1f / 3f);
            float b = Mathf.Lerp(left, right, 2f / 3f);
            if (((Vector3)spline.EvaluatePosition(a) - target).sqrMagnitude <
                ((Vector3)spline.EvaluatePosition(b) - target).sqrMagnitude) right = b;
            else left = a;
        }
        return (left + right) * .5f;
    }

    void SetTestPose(CarController car, ProductionContract contract, float progress)
    {
        var p = (Vector3)testTrack.EvaluatePosition(progress);
        var t = (Vector3)testTrack.EvaluateTangent(progress);
        var rotation = t.sqrMagnitude > .00001f ? Quaternion.LookRotation(t) : car.transform.rotation;
        car.transform.SetPositionAndRotation(p, rotation);
        if (contract != null) inspection.AdvanceV46(car, contract, progress);
    }

    IEnumerator Discharge(CarController car, ProductionContract contract, CarDolly dolly, Vector3 tableRest)
    {
        var from = car.transform.position;
        float tireOffset = LowestTireOffset(car);
        var floor = from;
        floor.y = fuelStop.position.y - tireOffset;
        yield return OpenDischarge(tableRest);
        yield return Animate(from, floor, HoistSpeed, (p, _) =>
        {
            if (Live(car, testLife)) car.transform.position = p;
            if (dischargeTable) dischargeTable.position = tableRest + p - from;
        });
        if (!Live(car, testLife)) yield break;
        if (dolly) yield return AnimateFraction(.45f, t => dolly.SetSaddleTravel(t));
        int fuelRoadNext = 0;
        if (dolly)
        {
            var carRotation = car.transform.rotation;
            dolly.DetachInPlace();
            // Pull the wheeled vehicle clear before the empty table drops below floor.
            while (fuelRoadNext < fuelRoad.Length && Vector3.ProjectOnPlane(fuelRoad[fuelRoadNext] - floor, Vector3.up).magnitude < 3.7f)
                fuelRoadNext++;
            var clear = fuelRoadNext < fuelRoad.Length ? fuelRoad[fuelRoadNext++] : floor + Vector3.right * 3.7f;
            clear.y = floor.y;
            yield return DriveOnFloor(car, floor, clear);
            var rollerHeight = new Vector3(floor.x, returnRollers.position.y, floor.z);
            yield return Animate(floor, rollerHeight, HoistSpeed, (p, _) =>
            {
                dolly.MoveDetachedTo(p, carRotation);
                if (dischargeTable) dischargeTable.position = tableRest + p - from;
            });
            yield return Animate(rollerHeight, returnRollers.position, HangerSpeed,
                (p, _) => dolly.MoveDetachedTo(p, carRotation));
            dolly.gameObject.SetActive(false);
            dolly.Reattach();
            floor = clear;
        }
        if (dischargeTable)
        {
            var returnPosition = HasReturn07Shutter ? return07Shutter.ParkedTablePosition : tableRest;
            yield return Animate(dischargeTable.position, returnPosition, HoistSpeed, (p, _) => dischargeTable.position = p);
        }
        yield return Animate(Vector3.one, Vector3.zero, 5f, (_, t) => SetDischargeCovers(1f - t));
        var stop = fuelStop.position;
        stop.y = floor.y;
        for (int i = fuelRoadNext; i < fuelRoad.Length; i++)
        {
            var bend = fuelRoad[i];
            bend.y = floor.y;
            if ((bend - floor).sqrMagnitude < .0001f) continue;
            yield return DriveOnFloor(car, floor, bend);
            floor = bend;
        }
        yield return DriveOnFloor(car, floor, stop);
        if (!Live(car, testLife)) yield break;
        car.transform.rotation = fuelStop.rotation;
        while (Live(car, testLife) && !fuel.TryAcceptLiftVehicle(car)) yield return idle;
        while (Live(car, testLife) && !fuel.ReleasedLiftVehicle(car)) yield return null;
        if (!Live(car, testLife)) yield break;
        car.CompleteV46Inspection(contract);
    }

    bool HasReturn07Shutter => return07Shutter && return07Shutter.IsBound;

    IEnumerator OpenDischarge(Vector3 tableRest)
    {
        yield return Animate(Vector3.zero, Vector3.one, 5f, (_, t) => SetDischargeCovers(t));
        if (HasReturn07Shutter)
            yield return Animate(dischargeTable.position, tableRest, HoistSpeed, (p, _) => dischargeTable.position = p);
    }

    void SetDischargeCovers(float amount)
    {
        if (HasReturn07Shutter) return07Shutter.SetOpening(amount);
        else SetCovers(dischargeCover, dischargeFarCover, amount);
    }

    void SetCovers(Transform near, Transform far, float amount)
    {
        if (near && coverRest.TryGetValue(near, out var nearRest))
            near.rotation = Quaternion.AngleAxis(-82f * amount, Vector3.right) * nearRest;
        if (far && coverRest.TryGetValue(far, out var farRest))
            far.rotation = Quaternion.AngleAxis(82f * amount, Vector3.right) * farRest;
    }

    IEnumerator DriveOnFloor(CarController car, Vector3 start, Vector3 stop)
    {
        var facing = Quaternion.LookRotation(stop - start);
        var original = car.transform.rotation;
        return Animate(start, stop, TestSpeed, (p, t) =>
        {
            if (Live(car, testLife))
                car.transform.SetPositionAndRotation(p, Quaternion.Slerp(original, facing, Mathf.Clamp01(t * 4f)));
        });
    }

    static float LowestTireOffset(CarController car)
    {
        float lowest = float.PositiveInfinity;
        foreach (var part in car.GetComponentsInChildren<AssemblyPart>(false))
        {
            if (part.myGroup != PartGroup.Wheel) continue;
            foreach (var wheel in car.GetPartRenderers(part))
                if (wheel && wheel.enabled) lowest = Mathf.Min(lowest, wheel.bounds.min.y);
        }
        return float.IsPositiveInfinity(lowest) ? 0f : lowest - car.transform.position.y;
    }

    static IEnumerator Animate(Vector3 from, Vector3 to, float speed, System.Action<Vector3, float> pose)
    {
        float distance = Vector3.Distance(from, to), traveled = 0f;
        while (traveled < distance)
        {
            traveled = Mathf.Min(distance, traveled + speed * Time.deltaTime);
            float t = traveled / distance;
            pose(Vector3.Lerp(from, to, t), t);
            yield return null;
        }
        pose(to, 1f);
    }

    void OnDisable()
    {
        if (SourceTransfer) ResetSourceTransfer(testCar);
        if (parkedEntryCarrier) entryCarrier.position = entryCarrierPark;
        if (HasReturn07Shutter)
        {
            dischargeTable.position = return07Shutter.ParkedTablePosition;
            return07Shutter.SetOpening(0f);
        }
        if (feeding != null) StopCoroutine(feeding);
        StopNorthDollySupply();
        ParkSideSupply();
        if (testing != null) StopCoroutine(testing);
        foreach (var car in new[] { feedCar, testCar })
        {
            if (!car || !car.gameObject.activeInHierarchy) continue;
            if (car.Dolly) car.Dolly.Restore();
            if (CarPool.Instance != null) CarPool.Instance.Return(car);
        }
        feeding = testing = null;
        feedCar = testCar = null;
    }
}




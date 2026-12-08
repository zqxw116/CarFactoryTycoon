using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Splines;

/// <summary>Moving end-of-line tests. The traffic manager retains ownership of the car's progress.</summary>
public sealed class FinalInspectionLane : MonoBehaviour
{
    public float EntryProgress { get; private set; }
    public float RollerProgress { get; private set; }
    public float ScanProgress { get; private set; }

    SplineContainer line;
    float sprayStart, sprayEnd, rollerEnd, scanEnd;
    bool v46;
    bool sourceWheelBench;
    Transform chassisSupport;
    Vector3 supportRest;
    FinalInspectionEquipment equipment;
    readonly Dictionary<CarController, Inspection> inspections = new Dictionary<CarController, Inspection>();

    public void Initialize(SplineContainer spline, float lastAssemblyEnd)
    {
        if (equipment != null || spline == null || lastAssemblyEnd >= 1f) return;
        line = spline;
        float length = Mathf.Max(.01f, line.CalculateLength());
        float span = 1f - Mathf.Clamp01(lastAssemblyEnd);
        EntryProgress = lastAssemblyEnd + Mathf.Min(span * .12f, 5f / length);
        sprayEnd = EntryProgress + Mathf.Min(span * .18f, 5.5f / length);
        float rollerCenter = Mathf.Lerp(lastAssemblyEnd, 1f, .52f);
        float halfRoller = Mathf.Min(span * .13f, 3.5f / length);
        RollerProgress = rollerCenter - halfRoller;
        rollerEnd = rollerCenter + halfRoller;
        ScanProgress = Mathf.Lerp(lastAssemblyEnd, 1f, .83f);
        scanEnd = ScanProgress + Mathf.Min(span * .10f, 2.5f / length);
        equipment = gameObject.AddComponent<FinalInspectionEquipment>();
        var art = FindFirstObjectByType<FactoryInteriorArt>();
        float wetIn = 0f, wetOut = 0f, driveIn = 0f, driveOut = 0f, scanIn = 0f, scanOut = 0f;
        bool onAuthoredLine = art != null
            && TryGetSpan(art.waterBooth, "Tile_InspectionWater_001", out wetIn, out wetOut)
            && TryGetSpan(art.driveDeck, "Endless_rubber_belt", out driveIn, out driveOut)
            && TryGetSpan(art.scanner, "Tile_InspectionScan_000", out scanIn, out scanOut)
            && lastAssemblyEnd < wetIn && wetOut < driveIn && driveOut < scanIn && scanOut < 1f;
        if (onAuthoredLine)
        {
            EntryProgress = wetIn;
            sprayEnd = wetOut;
            RollerProgress = driveIn;
            rollerEnd = driveOut;
            ScanProgress = scanIn;
            scanEnd = scanOut;
            rollerCenter = (driveIn + driveOut) * .5f;
            halfRoller = (driveOut - driveIn) * .5f;
        }
        sprayStart = EntryProgress;
        equipment.Build(line, EntryProgress, sprayEnd, rollerCenter, halfRoller * length * 2f,
            (ScanProgress + scanEnd) * .5f, scanEnd, art, onAuthoredLine);
    }

    internal void InitializeV46(SplineContainer spline, Vector3 wheel, Vector3 water, Vector3 scan, FactoryInteriorArt art, Transform support, bool physicalHandoff = false)
    {
        line = spline;
        v46 = true;
        sourceWheelBench = physicalHandoff;
        chassisSupport = support;
        if (support) supportRest = support.position;
        float length = line.CalculateLength();
        float roller = StationWorkZone.ProgressAt(line, wheel);
        float wet = StationWorkZone.ProgressAt(line, water);
        float scanner = StationWorkZone.ProgressAt(line, scan);
        RollerProgress = EntryProgress = Mathf.Max(0f, roller - 2.3f / length);
        rollerEnd = roller + 2.3f / length;
        sprayStart = wet - 2.2f / length;
        sprayEnd = wet + 2.2f / length;
        ScanProgress = scanner - 1.8f / length;
        scanEnd = scanner + 1.8f / length;
        equipment = gameObject.AddComponent<FinalInspectionEquipment>();
        equipment.Build(line, sprayStart, sprayEnd, roller, 4.6f, scanner, scanEnd, art, true, true, physicalHandoff);
    }

    internal float SourceDeckTop => equipment.DeckTop;

    internal int PrepareSourceWheelTest(CarController car, ProductionContract contract, float progress)
    {
        AdvanceAt(car,contract,progress);
        return inspections[car].wheels.Count;
    }

    internal void SpinSourceWheels(CarController car, bool supported)
    {
        if (!car || !inspections.TryGetValue(car,out var test) || test.version!=car.LifeVersion) return;
        if (!supported || test.wheels.Count!=4)
        {
            if (test.spinning) test.RestoreWheels();
            test.rollerLift=0f;
            test.beltSpeed=0f;
            return;
        }
        EjectLooseParts(car,test);
        test.rollerLift=1f;
        const float wheelDegreesPerSecond=960f;
        test.beltSpeed=test.wheelRadiusSum/test.wheels.Count*wheelDegreesPerSecond*Mathf.Deg2Rad;
        test.spinAngle=Mathf.Repeat(test.spinAngle+wheelDegreesPerSecond*Time.deltaTime,360f);
        foreach (var wheel in test.wheels) wheel.Spin(car,test.spinAngle);
        test.spinning=true;
    }

    static void EjectLooseParts(CarController car,Inspection test)
    {
        if (test.ejected) return;
        foreach (var loose in test.looseParts) PrototypeCarDebris.DropSideways(loose,car);
        test.ejected=true;
    }

    bool TryGetSpan(GameObject model, string partName, out float entry, out float exit)
    {
        entry = exit = 0f;
        var renderer = FinalInspectionEquipment.ModelRenderer(model, partName);
        if (renderer == null) return false;
        // Use mesh corners, not the station root: the FBX groups share the factory origin.
        var bounds = renderer.localBounds;
        Vector3 center = renderer.transform.TransformPoint(bounds.center);
        float at = StationWorkZone.ProgressAt(line, center);
        Vector3 tangent = ((Vector3)line.EvaluateTangent(at)).normalized;
        // The projected half-length of an oriented box is the sum of its three edge projections.
        float extent = Mathf.Abs(Vector3.Dot(tangent, renderer.transform.TransformVector(Vector3.right * bounds.extents.x)))
            + Mathf.Abs(Vector3.Dot(tangent, renderer.transform.TransformVector(Vector3.up * bounds.extents.y)))
            + Mathf.Abs(Vector3.Dot(tangent, renderer.transform.TransformVector(Vector3.forward * bounds.extents.z)));
        if (extent < .1f || Vector3.ProjectOnPlane(center - (Vector3)line.EvaluatePosition(at), Vector3.up).magnitude > 1f)
            return false;
        entry = StationWorkZone.ProgressAt(line, center - tangent * extent);
        exit = StationWorkZone.ProgressAt(line, center + tangent * extent);
        return exit > entry;
    }

    public void Advance(CarController car, ProductionContract contract)
    {
        if (line == null || car == null || contract == null || !contract.isCompleteVehicle ||
            !contract.requireWholeWash || car.targetSpline != line) return;
        AdvanceAt(car, contract, car.pathProgress);
    }

    internal void AdvanceV46(CarController car, ProductionContract contract, float progress) =>
        AdvanceAt(car, contract, progress);

    void AdvanceAt(CarController car, ProductionContract contract, float progress)
    {
        if (progress < EntryProgress) return;
        if (!inspections.TryGetValue(car, out var test) || test.version != car.LifeVersion)
        {
            car.CloseRepairWindow();
            test = new Inspection(car, contract);
            inspections[car] = test;
        }

        test.spraying = progress >= sprayStart && progress <= sprayEnd;
        test.rollerLift = test.deckRise = 0f;
        test.scanPhase = progress >= ScanProgress && progress < scanEnd ? Mathf.InverseLerp(ScanProgress, scanEnd, progress) : -1f;
        if (!sourceWheelBench && progress >= RollerProgress)
        {
            float roller = Mathf.InverseLerp(RollerProgress, rollerEnd, progress);
            if (roller >= .32f) EjectLooseParts(car,test);
            if (progress < rollerEnd)
            {
                test.rollerLift = Mathf.SmoothStep(0f, 1f, Mathf.Min(roller, 1f - roller) * 4f);
                // Advance is called immediately after the conveyor reapplies the spline pose.
                var up = car.transform.up;
                float gap = test.wheels.Count == 0 ? 0f : Mathf.Max(0f, test.tireBottom + car.transform.position.y - equipment.DeckTop);
                test.deckRise = (gap + .16f) * test.rollerLift;
                float supported = v46 ? test.rollerLift : Mathf.Clamp01((test.deckRise - gap) / .16f);
                car.transform.position += up * (((v46 ? .06f : .16f) + .012f * Mathf.Sin(Time.time * 46f)) * supported);
                car.transform.rotation *= Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 39f) * .7f * supported);
                test.spinAngle = Mathf.Repeat(test.spinAngle + 940f * Time.deltaTime * supported, 360f);
                foreach (var wheel in test.wheels) wheel.Spin(car, test.spinAngle);
                test.spinning = true;
            }
            else if (test.spinning) test.RestoreWheels();
        }
        if (progress >= scanEnd && !test.finished)
        {
            test.finished = true;
            equipment.ShowResult(string.IsNullOrEmpty(test.reason));
        }
    }

    public bool RequiresFuelStop(CarController car)
    {
        if (car == null || car.targetSpline != line || !car.TryGetComponent<ProductionContract>(out var contract) ||
            !contract.isCompleteVehicle || !contract.requireWholeWash || contract.settled) return false;
        // Reserve the stop before the inspection result arrives, even on a long traffic frame.
        return !inspections.TryGetValue(car, out var test) || test.version != car.LifeVersion ||
               !test.finished || string.IsNullOrEmpty(test.reason);
    }

    public bool Passed(CarController car, out string reason)
    {
        if (car != null && inspections.TryGetValue(car, out var test) && test.version == car.LifeVersion && test.finished)
        {
            reason = test.reason;
            return string.IsNullOrEmpty(reason);
        }
        reason = "최종 스캔 미완료";
        return false;
    }

    public void Forget(CarController car)
    {
        if (car == null || !inspections.TryGetValue(car, out var test)) return;
        if (test.version == car.LifeVersion && test.spinning) test.RestoreWheels();
        inspections.Remove(car);
    }

    void LateUpdate()
    {
        if (equipment == null) return;
        bool spraying = false;
        float lift = 0f, rise = 0f, scan = -1f, beltSpeed=0f;
        Collider scannedHull = null;
        foreach (var entry in inspections)
        {
            if (entry.Key == null || !entry.Key.isActiveAndEnabled || entry.Value.version != entry.Key.LifeVersion) continue;
            spraying |= entry.Value.spraying;
            if (entry.Value.scanPhase > scan)
            {
                scan = entry.Value.scanPhase;
                scannedHull = entry.Value.hull;
            }
            rise = Mathf.Max(rise, entry.Value.deckRise);
            lift = Mathf.Max(lift, entry.Value.rollerLift);
            beltSpeed = Mathf.Max(beltSpeed,entry.Value.beltSpeed);
        }
        if (chassisSupport && !sourceWheelBench) chassisSupport.position = supportRest + Vector3.up * (lift * .16f);
        equipment.Animate(spraying, lift, v46 ? 0f : rise, scan, scannedHull,beltSpeed);
    }

    sealed class Inspection
    {
        public readonly int version;
        public readonly List<AssemblyPart> looseParts = new List<AssemblyPart>();
        public readonly List<Wheel> wheels = new List<Wheel>();
        public readonly string reason;
        public readonly Collider hull;
        public bool spraying, ejected, spinning, finished;
        public float rollerLift, deckRise, spinAngle, scanPhase = -1f;
        public float wheelRadiusSum, beltSpeed;
        public float tireBottom = float.PositiveInfinity;

        public Inspection(CarController car, ProductionContract contract)
        {
            version = car.LifeVersion;
            var body = car.GetComponentInChildren<CarBodyCollision>();
            hull = body != null ? body.GetComponent<Collider>() : null;
            var wash = car.GetComponent<VehicleWashSurface>();
            if (wash == null || !wash.IsClean) reason = "차량 전체 세척 미완료";
            var parts = car.GetComponentsInChildren<AssemblyPart>(true);
            if (contract.requiredParts == null || contract.requiredParts.Length == 0)
            {
                reason = "필수 부품 목록 누락";
                return;
            }
            foreach (var type in contract.requiredParts)
            {
                var domain = VehicleInspectionRules.DomainOf(type);
                if (domain == VehicleInspectionDomain.None) continue;
                bool found = false;
                foreach (var part in parts)
                {
                    if (part.myType != type) continue;
                    found = true;
                    if (part.IsAssembled)
                    {
                        if (part.myGroup == PartGroup.Wheel)
                        {
                            var wheel = new Wheel(car, part);
                            wheels.Add(wheel);
                            wheelRadiusSum+=wheel.Radius;
                            tireBottom = Mathf.Min(tireBottom, wheel.tireBottom);
                        }
                        continue;
                    }
                    bool attached = !part.IsPlayerAttaching && (part.IsPlayerAttached || part.currentWork > 0f);
                    if (attached && !looseParts.Contains(part)) looseParts.Add(part);
                    if (reason == null)
                        reason = Defect(type, domain, attached ? "체결 미완료" : "미부착");
                }
                if (!found && reason == null) reason = Defect(type, domain, "누락");
            }
        }

        static string Defect(PartType type, VehicleInspectionDomain domain, string defect)
        {
            string stage = domain == VehicleInspectionDomain.Sealing ? "수밀 불량" : "체결 불량";
            return stage + " · " + PlayerAssemblyInteractor.PartLabel(type) + " " + defect;
        }

        public void RestoreWheels()
        {
            foreach (var wheel in wheels) wheel.Restore();
            spinning = false;
        }
    }

    sealed class Wheel
    {
        public readonly float tireBottom;
        public readonly float Radius;
        readonly Transform wheel;
        readonly Quaternion rotation;
        readonly Vector3 position, center;
        public Wheel(CarController car, AssemblyPart part)
        {
            wheel = part.transform;
            position = wheel.localPosition;
            rotation = wheel.localRotation;
            // Imported wheel meshes may share the body origin. Spin around the tire center.
            var renderers = car.GetPartRenderers(part);
            var bounds = new Bounds(wheel.position, Vector3.zero);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (i == 0) bounds = renderers[i].bounds;
                else bounds.Encapsulate(renderers[i].bounds);
            }
            center = wheel.parent.InverseTransformPoint(bounds.center);
            tireBottom = bounds.min.y - car.transform.position.y;
            Radius=bounds.extents.y;
        }
        public void Spin(CarController car, float angle)
        {
            var axle = wheel.parent.InverseTransformDirection(car.transform.right);
            var spin = Quaternion.AngleAxis(angle, axle);
            wheel.SetLocalPositionAndRotation(center + spin * (position - center), spin * rotation);
        }
        public void Restore() => wheel.SetLocalPositionAndRotation(position, rotation);
    }
}

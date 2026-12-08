using System.Linq;
using TMPro;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;

/// <summary>Reusable scan/press and covered side outlet for one production generation.</summary>
public sealed class ProductionDispatch : MonoBehaviour
{
    public float gateProgress;
    public SplineContainer mainSpline;
    public bool simpleHandover;
    public FactoryForkliftTransport forklifts;
    public ProductionDispatchInspection inspection;
    int capturedLife;
    public bool IsBusy => car != null;
    public bool IsIdle => !IsBusy;

    enum Phase { Scan, Press, Transfer, Close, Forklift }
    Phase phase;
    CarController car;
    ProductionContract contract;
    Transform laser, shutter, press, marker;
    TextMeshPro label;
    Material shellMaterial, trimMaterial, signalMaterial;
    float elapsed;
    bool valid, leftLine;
    Vector3 capturePosition;
    Quaternion captureRotation;
    float forkliftStageDistance, forkliftStageStartProgress;
    const float ForkliftStageLength = .65f;
    // Full vehicle collider: 2.37m wide x 5.12m long. The short dock retains turning clearance.
    const float SideDistance = 3.2f;
    Quaternion transferRotation;
    static readonly Color Ready = new Color(0.2f, 0.8f, 1f);
    static readonly Color Pass = new Color(0.15f, 1f, 0.35f);
    static readonly Color Fail = new Color(1f, 0.12f, 0.08f);

    public void Initialize(SplineContainer spline, float progress)
    {
        if (IsBusy) return;
        mainSpline = spline;
        gateProgress = Mathf.Clamp01(progress);
        if (spline != null)
        {
            SplineUtility.Evaluate(spline.Spline, gateProgress, out float3 pos, out float3 tangent, out float3 up);
            var forward = inspection != null ? spline.transform.TransformDirection((Vector3)tangent) : Vector3.right;
            var normal = Vector3.up;
            // The reused scanner faces along the conveyor; legacy side outlets keep
            // their world -Z service aisle and retain the captured car orientation.
            transform.SetPositionAndRotation(spline.transform.TransformPoint((Vector3)pos),
                forward.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(forward, normal) : Quaternion.identity);
        }
        if (laser == null) BuildVisuals();
        ResetVisuals();
    }

    public bool TryCapture(CarController candidate)
    {
        if (!isActiveAndEnabled || IsBusy || candidate == null || !candidate.gameObject.activeInHierarchy) return false;
        var promise = candidate.GetComponent<ProductionContract>();
        if (promise == null || promise.dispatch != this || promise.settled || promise.isCompleteVehicle ||
            candidate.pathProgress + 0.0001f < promise.endProgress) return false;
        if (laser == null) BuildVisuals();
        if (forklifts != null && !forklifts.Available) return false;
        car = candidate;
        capturedLife = candidate.LifeVersion;
        contract = promise;
        car.isMoving = false; // Remain a traffic obstacle until the dolly clears the main belt.
        capturePosition = car.transform.position;
        captureRotation = car.transform.rotation;
        forkliftStageDistance = 0f;
        forkliftStageStartProgress = car.pathProgress;
        transferRotation = Quaternion.LookRotation(Vector3.Dot(car.transform.forward, Vector3.right) >= 0f ? Vector3.right : Vector3.left, Vector3.up);
        valid = contract.Validate(out var missing);
        marker.position = missing != null && missing.transform.parent != null
            ? missing.transform.parent.TransformPoint(missing.assembledPos) + Vector3.up * 0.2f
            : capturePosition + Vector3.up * 1.5f;
        marker.gameObject.SetActive(false);
        shutter.localPosition = new Vector3(1.8f, 5f, 0f);
        phase = Phase.Scan;
        elapsed = 0f;
        leftLine = false;
        if (simpleHandover) car.CloseRepairWindow();
        if (inspection != null)
        {
            inspection.Attach(this);
            inspection.Show(this, car, 0f, null);
            laser.gameObject.SetActive(false);
            SetSignal(Ready, "체결 검사 중");
        }
        else if (simpleHandover)
        {
            phase = Phase.Transfer;
            laser.gameObject.SetActive(false);
            SetSignal(valid ? Pass : Fail, valid ? "인수 대기 +" + contract.payout : contract.FailureReason + " / 0");
        }
        else SetSignal(Ready, "SCANNING");

        return true;
    }

    void Update()
    {
        if (car == null) return;
        if (car.LifeVersion != capturedLife) { car = null; Release(false); return; }
        if (!car.gameObject.activeInHierarchy || contract == null || (contract.dispatch != this && !contract.isCompleteVehicle))
        {
            Release(false);
            return;
        }
        if (phase == Phase.Forklift) return;
        elapsed += Time.deltaTime;
        switch (phase)
        {
            case Phase.Scan:
                laser.localPosition = new Vector3(0f, 1.65f, Mathf.Lerp(-2.4f, 2.4f, Mathf.Clamp01(elapsed)));
                if (inspection != null) inspection.Show(this, car, Mathf.Clamp01(elapsed / 1.1f), null);
                if (elapsed < 1.1f) break;
                laser.gameObject.SetActive(false);
                SetSignal(valid ? Pass : Fail, valid ? "체결 확인 · 인수 대기 +" + contract.payout : contract.FailureReason + " / 0");
                if (inspection != null) inspection.Show(this, car, -1f, valid);
                marker.gameObject.SetActive(!valid && !simpleHandover);
                phase = valid || simpleHandover ? Phase.Transfer : Phase.Press;
                elapsed = 0f;
                break;
            case Phase.Press:
                float compression = Mathf.Clamp01(elapsed / 0.65f);
                contract.SetCompression(compression);
                press.localPosition = new Vector3(0f, Mathf.Lerp(3.25f, 0.85f, compression), 0f);
                if (elapsed < 1f) break;
                marker.gameObject.SetActive(false);
                phase = Phase.Transfer;
                elapsed = 0f;
                break;
            case Phase.Transfer:
                if (forklifts != null)
                {
                    if (AdvanceForkliftStage() && forklifts.TryTransport(this, car)) phase = Phase.Forklift;
                    break;
                }
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 2f));
                float side = SideDistance * t;
                car.transform.SetPositionAndRotation(capturePosition + transform.right * side, Quaternion.Slerp(captureRotation, transferRotation, t));
                if (!leftLine && side > 2.6f) { car.LeaveLine(); leftLine = true; }
                if (!valid)
                    press.localPosition = new Vector3(0f, Mathf.Lerp(0.85f, 3.25f, Mathf.Clamp01(elapsed / 0.5f)), 0f);
                if (elapsed < 2f) break;
                phase = Phase.Close;
                elapsed = 0f;
                break;
            case Phase.Close:
                float close = Mathf.Clamp01(elapsed / 0.5f);
                shutter.localPosition = new Vector3(1.8f, Mathf.Lerp(5f, 1.65f, close), 0f);
                if (close >= 1f) Release(true);
                break;
        }
    }

    // The captured car remains registered as a stopped line obstacle until pickup.
    // Advance physically along its captured heading; never invoke MoveStep/SnapToProgress.
    bool AdvanceForkliftStage()
    {
        if(forkliftStageDistance >= ForkliftStageLength)return true;
        if(car == null || car.SplineLength <= .0001f || car.moveSpeed <= 0f)return false;
        float step = Mathf.Min(ForkliftStageLength-forkliftStageDistance,car.moveSpeed*Time.deltaTime);
        if(step <= 0f)return false;
        var hull=car.GetComponentsInChildren<Collider>(true).FirstOrDefault(x=>x.name=="CarBodyCollision" && x.enabled && !x.isTrigger);
        if(!hull)return false;
        var sweep=hull.bounds; var direction=captureRotation*Vector3.forward;
        foreach(var hit in Physics.BoxCastAll(sweep.center,sweep.extents,direction,Quaternion.identity,step,~0,QueryTriggerInteraction.Ignore))
            if(hit.collider && !hit.collider.transform.IsChildOf(car.transform))return false;
        forkliftStageDistance += step;
        car.transform.position += (captureRotation*Vector3.forward)*step;
        // The live traffic manager uses this value for gap distance, even if the
        // captured vehicle has moved a short distance beyond spline progress 1.
        car.pathProgress = forkliftStageStartProgress + forkliftStageDistance/car.SplineLength;
        return forkliftStageDistance >= ForkliftStageLength;
    }
    internal bool TryCaptureRejected(CarController candidate, ProductionContract promise)
    {
        if (IsBusy || !candidate || !promise || promise.settled || !forklifts || !forklifts.Available) return false;
        car = candidate;
        capturedLife = candidate.LifeVersion;
        contract = promise;
        valid = false;
        phase = Phase.Forklift;
        if (forklifts.TryTransport(this, car)) return true;
        car = null;
        contract = null;
        return false;
    }

    public void AbortForkliftDelivery()
    {
        if (phase != Phase.Forklift || car == null) return;
        if (contract != null && contract.isCompleteVehicle)
        {
            // Preserve the rejected car for a new attempt if the forklift could not reach it.
            forklifts.Cancel(this);
            car = null;
            contract = null;
        }
        else Release(false);
    }

    public void FinishForkliftDelivery(CarController delivered)
    {
        if (phase == Phase.Forklift && car == delivered && car.LifeVersion == capturedLife) Release(true);
    }

    void Release(bool completed)
    {
        if (forklifts != null) forklifts.Cancel(this);
        var outgoing = car;
        var promise = contract;
        car = null;
        contract = null;
        if (outgoing != null)
        {
            if (completed && promise != null && !promise.settled)
            {
                promise.settled = true; // Claim settlement before callbacks or pool reuse.
                if (valid)
                {
                    Vector3 rewardPosition = phase == Phase.Forklift ? outgoing.transform.position + Vector3.up * 2f
                        : transform.TransformPoint(new Vector3(1.8f, 3.5f, 0f));
                    EconomyManager.Instance.SellCar(promise.payout, rewardPosition);
                    if (promise.payout > 0) CashPopup.Show(rewardPosition, promise.payout, 1.2f);
                }
                promise.NotifySettlement(valid);
            }
            // External pool returns already disabled the vehicle. Never enqueue it twice.
            if (outgoing.gameObject.activeInHierarchy)
            {
                outgoing.LeaveLine();
                if (promise != null) promise.RestorePoses();
                if (outgoing.Dolly != null) outgoing.Dolly.Restore();
                if (CarPool.Instance != null) CarPool.Instance.Return(outgoing);
                else outgoing.gameObject.SetActive(false);
            }
        }
        ResetVisuals();
    }

    void ResetVisuals()
    {
        if (laser == null) return;
        laser.gameObject.SetActive(!simpleHandover);
        press.gameObject.SetActive(!simpleHandover);
        laser.localPosition = new Vector3(0f, 1.65f, -2.4f);
        shutter.localPosition = new Vector3(1.8f, 1.65f, 0f);
        press.localPosition = new Vector3(0f, 3.25f, 0f);
        marker.gameObject.SetActive(false);
        SetSignal(Ready, "체결 검사 · 지게차 인수 대기");
        if (inspection != null) inspection.Show(this, null, -1f, null);
    }

    void SetSignal(Color color, string text)
    {
        if (signalMaterial != null)
        {
            signalMaterial.color = color;
            signalMaterial.SetColor("_BaseColor", color);
            signalMaterial.SetColor("_EmissionColor", color * 2f);
        }
        if (label != null) { label.text = text; label.color = color; }
    }

    Material MakeMaterial(Color color, bool glow = false)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Standard");
        var material = new Material(shader) { color = color };
        material.SetColor("_BaseColor", color);
        if (glow) { material.EnableKeyword("_EMISSION"); material.SetColor("_EmissionColor", color * 2f); }
        return material;
    }

    Transform Box(string objectName, Vector3 position, Vector3 size, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = objectName;
        go.transform.SetParent(transform, false);
        go.transform.localPosition = position;
        go.transform.localScale = size;
        var collider = go.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        go.GetComponent<Renderer>().sharedMaterial = material;
        return go.transform;
    }

    void BuildVisuals()
    {
        shellMaterial = MakeMaterial(new Color(0.12f, 0.16f, 0.2f));
        trimMaterial = MakeMaterial(new Color(0.38f, 0.43f, 0.46f));
        signalMaterial = MakeMaterial(Ready, true);
        // Most of the enclosure sits beside the belt; its short gate frame leaves the next stage visible.
        if (forklifts == null)
        {
            Box("SideTunnelRoof", new Vector3(3.25f, 3.4f, 0f), new Vector3(2.9f, 0.25f, 6.2f), shellMaterial);
            Box("SideTunnelNearWall", new Vector3(3.25f, 1.65f, -3.1f), new Vector3(2.9f, 3.5f, 0.25f), shellMaterial);
            Box("SideTunnelFarWall", new Vector3(3.25f, 1.65f, 3.1f), new Vector3(2.9f, 3.5f, 0.25f), shellMaterial);
            Box("SideTunnelBackWall", new Vector3(4.7f, 1.65f, 0f), new Vector3(0.25f, 3.5f, 6.2f), shellMaterial);
            Box("TransferDeck", new Vector3(2.8f, -0.12f, 0f), new Vector3(3.8f, 0.2f, 6.2f), trimMaterial);
            shutter = Box("OpaqueDeliveryShutter", new Vector3(1.8f, 1.65f, 0f), new Vector3(0.22f, 3.5f, 6.2f), shellMaterial);
        }
        else
        {
            shutter = new GameObject("ForkliftHandoff").transform;
            shutter.SetParent(transform, false);
        }
        if (inspection == null)
        {
            Box("ScannerLeft", new Vector3(-1.65f, 1.6f, 0f), new Vector3(0.14f, 3.2f, 0.2f), trimMaterial);
            Box("ScannerRight", new Vector3(1.65f, 1.6f, 0f), new Vector3(0.14f, 3.2f, 0.2f), trimMaterial);
            Box("ScannerHeader", new Vector3(0f, 3.25f, 0f), new Vector3(3.45f, 0.15f, 0.25f), trimMaterial);
        }
        press = Box("RejectPress", new Vector3(0f, 3.25f, 0f), new Vector3(2.8f, 0.2f, 4.7f), trimMaterial);
        laser = Box("ScanLight", new Vector3(0f, 1.65f, -2.4f), new Vector3(2.9f, 0.035f, 0.06f), signalMaterial);
        marker = Box("MissingPartMarker", Vector3.zero, new Vector3(0.22f, 0.4f, 0.22f), signalMaterial);
        var sign = new GameObject("DeliveryStatus");
        sign.transform.SetParent(transform, false);
        sign.transform.localPosition = new Vector3(0f, 3.7f, 0f);
        sign.transform.localRotation = Quaternion.Euler(45f, 0f, 0f);
        label = sign.AddComponent<TextMeshPro>();
        if (TMP_Settings.defaultFontAsset != null) label.font = TMP_Settings.defaultFontAsset;
        label.fontSize = 3f;
        label.alignment = TextAlignmentOptions.Center;
        label.rectTransform.sizeDelta = new Vector2(5f, 0.8f);
        label.raycastTarget = false;
    }

    void OnEnable()
    {
        if (inspection == null) return;
        inspection.Attach(this);
        FactoryProcessGuards.OpenDeliveryBay(FindFirstObjectByType<FactoryInteriorArt>(), transform.position);
    }
    void OnDisable()
    {
        Release(false);
        if (inspection != null) FactoryProcessGuards.CloseDeliveryBay(FindFirstObjectByType<FactoryInteriorArt>());
    }
    void OnDestroy()
    {
        if (shellMaterial != null) Destroy(shellMaterial);
        if (trimMaterial != null) Destroy(trimMaterial);
        if (signalMaterial != null) Destroy(signalMaterial);
    }
}

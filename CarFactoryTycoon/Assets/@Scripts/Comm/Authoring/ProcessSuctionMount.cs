using UnityEngine;

/// <summary>Workbench calibration for the R3 tool flange and one part's exterior contact patch.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RoboticArmIK))]
public sealed class ProcessSuctionMount : MonoBehaviour
{
    const float UnloadedWristSwing = 88f;
    static readonly float UnloadedWristCos = Mathf.Cos(UnloadedWristSwing * Mathf.Deg2Rad);

    public string vehicleId;
    public Transform flange;
    public Vector3 partContact;
    public Vector3 partOutward = Vector3.left;
    public Vector3 padInFlange;
    public float approachClearance = .22f;
    public float transferClearance = .42f;
    public bool turnReadyDisplay;
    public Vector3 readyOffset;
    public float rackApproachOffset;
    public float dockAlongBelt;
    [Range(0f, 1f)] public float dockProgress;
    [Min(0f)] public float wristExtension;
    public Transform Pad { get; private set; }

    Quaternion home;
    RoboticArmIK arm;
    Transform wristPivot;
    Vector3 homePosition;
    float extension;
    PartStack presentedStock;
    Vector3 presentedPosition;
    Quaternion presentedRotation;

    public Quaternion FlangeRotation => flange.rotation;
    public void Activate()
    {
        arm.SolverPivot = wristPivot ? wristPivot : flange;
        extension = Mathf.MoveTowards(extension, wristExtension, .45f * Time.deltaTime);
    }

    void Awake()
    {
        if (!flange) { enabled = false; return; }
        home = flange.localRotation;
        arm = GetComponent<RoboticArmIK>();
        homePosition = flange.localPosition;
        if (wristExtension > 0f)
        {
            wristPivot = new GameObject("Neutral wrist pivot").transform;
            wristPivot.SetParent(flange.parent, false);
            wristPivot.localPosition = homePosition;
        }
        Pad = new GameObject("Suction contact").transform;
        Pad.SetParent(flange, false);
        Pad.localPosition = padInFlange;
        if (flange.name == "tripo_part_11")
        {
            foreach (var part in GetComponentsInChildren<MeshFilter>(true))
            {
                if (part.name != "tripo_part_4") continue;
                SuctionWristSkin.Bind(part.transform, flange);
                break;
            }
        }
    }

    public bool Supports(string id) => isActiveAndEnabled && Pad && id == vehicleId;

    Vector3 Outward(Quaternion partRotation, Vector3 scale)
    {
        var normal = Vector3.Scale(partOutward, ProcessPartGrip.ScaleRatio(Vector3.one, scale));
        return (partRotation * normal).normalized;
    }

    public Quaternion ToolRotation(Quaternion partRotation, Vector3 partScale)
    {
        // Flange +X points back from the pads. The long axis spans the part horizontally.
        var outward = Outward(partRotation, partScale);
        var down = Vector3.ProjectOnPlane(partRotation * Vector3.down, outward).normalized;
        return Quaternion.LookRotation(down, Vector3.Cross(down, outward));
    }

    public Vector3 PivotAt(Vector3 contact, Quaternion toolRotation) =>
        contact - toolRotation * (Vector3.Scale(padInFlange, flange.lossyScale) - Vector3.right * extension);

    public Quaternion LimitCarryRotation(Quaternion partRotation, Vector3 partScale)
    {
        // Preserve the seal while keeping the part in front of the wrist during transport.
        float maxFlangeTilt = (dockProgress > 0f ? 76f : 70f) * Mathf.Deg2Rad;
        var normal = Normal(ToolRotation(partRotation, partScale));
        var safe = Vector3.RotateTowards(flange.parent.right, normal, maxFlangeTilt, 0f);
        return Quaternion.FromToRotation(normal, safe) * partRotation;
    }

    public static Vector3 Normal(Quaternion toolRotation) => toolRotation * Vector3.right;

    public void Align(Quaternion rotation, bool carrying)
    {
        if (!carrying)
        {
            rotation = Quaternion.RotateTowards(flange.rotation, rotation, 420f * Time.deltaTime);
            // During a fast reach the main arm can turn past the still-aligning plate.
            // Keep the unloaded flange within the silver ring's bend range.
            Vector3 wrist = flange.parent.rotation * (home * Vector3.right);
            Vector3 plate = Normal(rotation);
            if (Vector3.Dot(wrist, plate) < UnloadedWristCos)
            {
                var limited = Vector3.RotateTowards(wrist, plate, UnloadedWristSwing * Mathf.Deg2Rad, 0f);
                rotation = Quaternion.FromToRotation(plate, limited) * rotation;
            }
        }
        flange.rotation = rotation;
        PlaceWrist();
    }

    void PlaceWrist()
    {
        if (wristPivot) flange.position = wristPivot.position - flange.right * extension;
    }

    public bool AtWaypoint(Vector3 point, Quaternion rotation, float tolerance) =>
        (Pad.position - point).sqrMagnitude <= tolerance * tolerance &&
        Quaternion.Angle(flange.rotation, rotation) < 1f;

    public bool AtFace(Vector3 point, Quaternion rotation, float tolerance)
    {
        var difference = Pad.position - point;
        return difference.sqrMagnitude <= tolerance * tolerance &&
            Vector3.Dot(difference, Normal(rotation)) >= -.0015f &&
            Quaternion.Angle(flange.rotation, rotation) < 1f;
    }

    public void PresentReadyPart(PartStack stock)
    {
        var position = stock.ReadyPosition;
        var rotation = stock.ReadyRotation;
        if (!turnReadyDisplay && readyOffset == Vector3.zero) return;
        if (presentedStock == stock && (position - presentedPosition).sqrMagnitude < .000001f &&
            Quaternion.Angle(rotation, presentedRotation) < .1f) return;
        if (turnReadyDisplay) rotation = Quaternion.AngleAxis(180f, Vector3.up) * rotation;
        presentedStock = stock;
        presentedPosition = position + readyOffset;
        presentedRotation = rotation;
        stock.ConfigureReadySlot(presentedPosition, presentedRotation);
        var stand = stock.transform.Find("ReadySlotStand");
        if (stand)
        {
            var bounds = stock.ReadyBounds;
            stand.position = new Vector3(bounds.center.x, bounds.min.y - .06f, bounds.center.z);
        }
    }

    public void RestoreHome()
    {
        if (!Pad) return;
        flange.localRotation = home;
        extension = 0f;
        flange.localPosition = homePosition;
        arm.SolverPivot = null;
    }

    public void ReturnToHome()
    {
        if (!Pad) return;
        flange.localRotation = Quaternion.RotateTowards(flange.localRotation, home, 280f * Time.deltaTime);
        extension = Mathf.MoveTowards(extension, 0f, .45f * Time.deltaTime);
        arm.SolverPivot = null;
        PlaceWrist();
    }

    void OnDisable() => RestoreHome();
    void OnDestroy()
    {
        if (wristPivot) Destroy(wristPivot.gameObject);
    }
}

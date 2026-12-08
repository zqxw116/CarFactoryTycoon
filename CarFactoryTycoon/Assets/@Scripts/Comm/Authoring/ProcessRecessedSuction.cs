using System.Collections.Generic;
using UnityEngine;

/// <summary>Fixed-wrist motion for the two recessed V46 authoring stations.</summary>
[ExecuteAlways]
[RequireComponent(typeof(RoboticArmIK), typeof(ProcessSuctionMount))]
public sealed class ProcessRecessedSuction : MonoBehaviour
{
    public GameObject originalFloor;
    public GameObject originalProductionFloor;
    public GameObject recessedFloor;
    public Vector3 standardMountLocal;
    public Vector3 loweredMountLocal;
    public Vector3 ready;
    public Vector3 parked;
    public Vector3 approach;
    public Vector3 install;
    [Range(0f, 1f)] public float dockProgress;
    ProcessSuctionMount mount;
    RoboticArmIK arm;
    bool matchingVehicle = true;
    static readonly Dictionary<GameObject, ProcessRecessedSuction> FloorOwners = new();

    public bool UsesProgram => matchingVehicle && isActiveAndEnabled;

    public Vector3 Transfer => new Vector3(0f, parked.y, parked.z);
    public bool AtHome => arm && arm.IsAtAuthoredPose(parked);

    void OnEnable()
    {
        arm = GetComponent<RoboticArmIK>();
        mount = GetComponent<ProcessSuctionMount>();
        if (Application.isPlaying) arm.AuthoringPoseMode = UsesProgram;
        SetFloor(UsesProgram);
    }

    void OnDisable()
    {
        if (arm) arm.AuthoringPoseMode = false;
        SetFloor(false);
    }

    public bool ConfigureForVehicle(string vehicleId)
    {
        if (!mount) mount = GetComponent<ProcessSuctionMount>();
        if (!arm) arm = GetComponent<RoboticArmIK>();
        matchingVehicle = mount && mount.vehicleId == vehicleId;
        transform.localPosition = matchingVehicle ? loweredMountLocal : standardMountLocal;
        if (Application.isPlaying) arm.AuthoringPoseMode = UsesProgram;
        SetFloor(UsesProgram);
        return matchingVehicle;
    }

    public void SetFloor(bool active)
    {
        if (recessedFloor && recessedFloor.activeSelf != active) recessedFloor.SetActive(active);
        if (!originalFloor) return;
        if (active)
            FloorOwners[originalFloor] = this;
        else
        {
            if (FloorOwners.TryGetValue(originalFloor, out var owner) && owner && owner != this) return;
            FloorOwners.Remove(originalFloor);
        }
        if (originalFloor.activeSelf == active) originalFloor.SetActive(!active);
        if (originalProductionFloor && originalProductionFloor.activeSelf == active)
            originalProductionFloor.SetActive(!active);
    }

    public bool Move(Vector3 angles)
    {
        if (!arm) return false;
        return arm.MoveToAuthoredPose(angles, 65f);
    }

    public Quaternion PartRotation(Vector3 scale) =>
        mount.Pad.rotation * Quaternion.Inverse(mount.ToolRotation(Quaternion.identity, scale));

    public void PresentReadyPart(PartStack stock, Vector3 scale)
    {
        var unitRotation = mount.ToolRotation(Quaternion.identity, scale);
        var pad = arm.EvaluateAuthoredPose(mount.Pad, ready);
        var rotation = pad.rotation * Quaternion.Inverse(unitRotation);
        var root = ProcessPartGrip.RootAtContact(pad.position, rotation, scale, mount.partContact);
        stock.ConfigureReadySlot(root, rotation);
        var stand = stock.transform.Find("ReadySlotStand");
        if (stand)
        {
            var bounds = stock.ReadyBounds;
            stand.position = new Vector3(bounds.center.x, bounds.min.y - .06f, bounds.center.z);
        }
    }
}


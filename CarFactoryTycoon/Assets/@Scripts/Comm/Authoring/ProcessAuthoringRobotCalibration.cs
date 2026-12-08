using UnityEngine;

/// <summary>Line-local R3 fit adjustments for one vehicle in the process authoring scene.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(StationController))]
public sealed class ProcessAuthoringRobotCalibration : MonoBehaviour
{
    public string vehicleId;
    public Vector3 restOffset;
    public Vector3 readyOffset;
    [Min(0f)] public float seatingRadius;

    internal static ProcessAuthoringRobotCalibration Match(StationController station, string vehicleId)
    {
        return station && station.TryGetComponent<ProcessAuthoringRobotCalibration>(out var calibration) &&
            calibration.isActiveAndEnabled && calibration.vehicleId == vehicleId
            ? calibration : null;
    }
}


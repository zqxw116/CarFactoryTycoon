using System;
using UnityEngine;

[Serializable]
public class ProcessPartOverride
{
    public PartType type;
    public bool overridePose,overrideGrip;
    public AuthoringPose attachment;
    public Vector3 leftGrip,rightGrip,finger = Vector3.forward;
    public bool overrideRobotGrip;
    public Vector3 robotGrip;
    public bool overrideWorkerStrikeContact;
    public Vector3 workerStrikeContact;
    public Vector3 readyOffset;
    public bool reverseReadyHands;
    public Vector3 robotMountOffset;
    [Min(0)] public float robotContactRadius;
}

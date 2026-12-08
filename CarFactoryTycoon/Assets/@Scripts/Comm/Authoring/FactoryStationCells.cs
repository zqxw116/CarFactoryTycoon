using System.Collections.Generic;
using UnityEngine;

/// <summary>Uses the existing process investment anchor and ownership for the current console.</summary>
public static class FactoryStationCells
{
    public const string ControlVisual = "Station control console";
    public const string GuideGroup = "Process cell safety guides";
    public const string PedestalName = "Factory arm pedestal";
    public const float FloorOffset = -.41f;
    public const float ArmWorldScale = .74649f;
    public const string MainFactoryScene = "Car_Factory 3";
    const float ConsoleRear = 4.25f;
    const float MainAisleConsoleRear = 3.73f;
    const float ConsoleRight = 1.25f;
    internal const string DashboardProcessId = "65352d4c2d7140e183839a379f0257bc";
    internal const string EngineProcessId = "af6a84b5879a4ea7bb725ed0596659ee";
    internal const string EngineCoverProcessId = "148b1283c4f64eb09ddb9f02604fcd12";
    internal const string RightDoorProcessId = "14d5ad2252434197bf49d8b14b1b2513";
    internal const string LeftDoorProcessId = "9ceb8379c2a14339bc44781360b0b041";

    // X is toward the belt from the station's authored anchor; Y is along belt travel.
    // Mount coordinates are independent of stored grips, stop markers and vehicle offsets.
    static readonly Dictionary<PartType,Vector2> MountOffset = new()
    {
        { PartType.Controll_21, new(.621f, 0f) },
        { PartType.Engine_22, new(.684f, -.65f) },
        { PartType.EngineCover_23, new(.511f, 0f) },
        { PartType.CarSeat_Right_24, new(.389f, -.35f) },
        { PartType.CarSeat_Left_25, new(.480f, -.244f) },
        { PartType.BehindWindow_Left_31, new(.20f, -.20f) },
        { PartType.BehindWindow_Right_32, new(.50f, -.35f) },
        { PartType.FrontWindow_33, new(.694f, -.50f) },
        { PartType.FrontDoor_Right_35, new(.35f, 0f) },
        { PartType.FrontDoor_Left_34, new(0f, -.35f) },
        { PartType.Bumper_51, new(.706f, 0f) },
        { PartType.Trunk_52, new(.694f, -.18f) },
        { PartType.Hood_53, new(.735f, -.35f) },
        { PartType.Wheel_FrontRight_41, new(.35f, .70f) },
        { PartType.Wheel_BehindRight_42, new(.50f, -.70f) },
        { PartType.Wheel_BehindLeft_44, new(.70f, 0f) },
        { PartType.BackMirror_Left_61, new(.70f, -.20f) },
        { PartType.FrontLight_Left_63, new(.133f, -.70f) },
        { PartType.FrontLight_Right_64, new(.317f, -.35f) },
        { PartType.BehindLight_RightBig_65, new(.16f, -.55f) },
        { PartType.BehindLight_LeftSmall_67, new(.16f, .55f) },
        { PartType.BehindLight_RightSmall_68, new(.35f, 0f) },
        { PartType.Bumper2_69, new(.723f, .50f) }
    };

    public static bool HasControl(ProductionProgression.ProcessEntry entry)
        => entry.hiringPost && entry.hiringPost.Find(ControlVisual);

    public static int WorkSide(ProductionProgression.ProcessEntry entry, ProcessLayoutRecord record, Pose frame)
    {
        if (record != null)
            foreach (var actor in record.actors)
                if (actor.kind == ProcessActorKind.Robot && actor.side != 0)
                    return actor.side < 0 ? -1 : 1;
        if (entry.robots != null)
            foreach (var station in entry.robots)
                if (station)
                    return Vector3.Dot(station.transform.position - frame.position, frame.right) < 0f ? -1 : 1;
        return 1;
    }

    public static Pose DefaultControlPose(ProductionProgression.ProcessEntry entry, ProcessLayoutRecord record, Pose frame, out int side)
    {
        side = WorkSide(entry, record, frame);
        // The playable factory's service aisle is outside its original continuous line guard.
        string scene = entry.hiringPost.gameObject.scene.name;
        bool main = scene == MainFactoryScene;
        // These preview consoles sit in front of the arm and inside the line-end guard,
        // clear of the longitudinal stock belt and forklift lane.
        var authoredConveyorPart = entry.authoringId switch
        {
            EngineProcessId => PartType.Engine_22,
            EngineCoverProcessId => PartType.EngineCover_23,
            _ => PartType.None,
        };
        bool inboardConsole = scene == "ProcessAuthoringV46" &&
            ((entry.authoringId is DashboardProcessId or RightDoorProcessId or LeftDoorProcessId) ||
             (authoredConveyorPart != PartType.None && record?.stocks.Exists(stock =>
                 stock.part == authoredConveyorPart &&
                 (stock.conveyor.mode is ProcessStockConveyorMode.UTurn or ProcessStockConveyorMode.ParallelShuttle)) == true));
        float rear = main ? MainAisleConsoleRear : ConsoleRear;
        var mark = inboardConsole ? new Vector3(side * 2.40f, FloorOffset, 1.55f) :
            new Vector3(side * rear, FloorOffset, side * ConsoleRight);
        var front = (main ? Vector3.right : Vector3.left) * side;
        return new Pose(mark, Quaternion.LookRotation(front, Vector3.up));
    }

    public static Pose ControlPose(Pose defaultPose, AuthoringPose offset) =>
        new(defaultPose.position + offset.position, defaultPose.rotation * Quaternion.Euler(offset.euler));

    public static void PlaceControl(ProductionProgression.ProcessEntry entry, ProcessLayoutRecord record, Pose frame)
    {
        var defaultPose = DefaultControlPose(entry, record, frame, out int side);
        var pose = ControlPose(defaultPose, record?.controlOffset ?? default);
        entry.hiringPost.SetPositionAndRotation(frame.position + frame.rotation * pose.position,
            frame.rotation * pose.rotation);
        var guides = entry.hiringPost.parent.Find("V46 production equipment/" + GuideGroup);
        if (guides)
            foreach (Transform bar in guides)
            {
                var position = bar.localPosition;
                position.x = side * Mathf.Abs(position.x);
                bar.localPosition = position;
            }
    }

    public static void InstallControl(ProductionProgression.ProcessEntry entry, ProcessLayoutRecord record, Pose frame,
        GameObject prefab)
    {
        var post = entry.hiringPost;
        if (!post || !prefab) return;
        if (!HasControl(entry))
        {
            // Keep the authored frame, post identity, index and active state for both existing investment UIs.
            foreach (Transform child in post) child.gameObject.SetActive(false);
            foreach (var collider in post.GetComponents<Collider>()) collider.enabled = false;
            var console = Object.Instantiate(prefab, post, false);
            console.name = ControlVisual;
        }
        PlaceControl(entry, record, frame);
    }

    public static bool BindArm(StationController station, RoboticArmIK replacement)
    {
        var old = station.robotArm;
        var parent = old.transform.parent;
        var parentScale = parent.lossyScale;
        if (Mathf.Abs(parentScale.x - parentScale.y) > .0001f ||
            Mathf.Abs(parentScale.x - parentScale.z) > .0001f || parentScale.x <= 0f)
            return false;
        var root = replacement.transform;
        root.gameObject.name = "RobotArm";
        root.SetLocalPositionAndRotation(old.transform.localPosition, old.transform.localRotation);
        root.localScale = Vector3.one * (ArmWorldScale / parentScale.x);
        if (station.trackingTarget && station.trackingTarget.IsChildOf(old.transform))
            station.trackingTarget = null;
        replacement.targetPartType = station.targetPartType;
        replacement.target = station.trackingTarget;
        replacement.gameObject.SetActive(old.gameObject.activeSelf);
        station.robotArm = replacement;
        return true;
    }

    public static void PlaceMount(StationController station, Pose frame)
    {
        if (!MountOffset.TryGetValue(station.targetPartType, out var offset)) return;
        var root = station.robotArm.transform;
        var anchor = station.transform.position;
        float side = Mathf.Sign(Vector3.Dot(anchor - frame.position, frame.right));
        var position = anchor + frame.rotation * new Vector3(-side * offset.x, 0f, offset.y);
        position.y = root.position.y;
        root.position = position;
    }

    public static void SeatPedestal(StationController station, GameObject support, Pose frame)
    {
        var root = station.robotArm.transform;
        var visual = support.GetComponentInChildren<MeshRenderer>(true);
        support.name = PedestalName;
        support.transform.SetParent(root, true);
        support.transform.SetPositionAndRotation(root.position, Quaternion.Euler(0f, root.eulerAngles.y, 0f));
        var height = root.position.y - (frame.position.y + FloorOffset);
        var size = support.transform.localScale;
        size.y *= height / visual.bounds.size.y;
        support.transform.localScale = size;
        var center = visual.bounds.center;
        support.transform.position += new Vector3(root.position.x - center.x, root.position.y - visual.bounds.max.y,
            root.position.z - center.z);
    }

    internal static void InstallMain(ProductionProgression progression)
    {
        if (progression.gameObject.scene.name != MainFactoryScene) return;
        var assets = Resources.Load<FactoryStationAssets>(FactoryStationAssets.Resource);
        if (!assets || !assets.arm || !assets.console)
        {
            Debug.LogError("The shared production station models are missing.", progression);
            return;
        }
        foreach (var entry in progression.processes)
        {
            var frame = ProcessAuthoringLayout.Frame(progression, entry);
            for (int i = 0; i < entry.robots.Length; i++)
            {
                var station = entry.robots[i];
                if (!station || !station.robotArm) continue;
                var old = station.robotArm;
                var arm = Object.Instantiate(assets.arm, old.transform.parent, false);
                if (!BindArm(station, arm))
                {
                    arm.gameObject.SetActive(false);
                    Object.Destroy(arm.gameObject);
                    Debug.LogError("Cannot install R3 under an unevenly scaled mount.", station);
                    continue;
                }
                PlaceMount(station, frame);
                if (entry.robotDecor != null && i < entry.robotDecor.Length && entry.robotDecor[i])
                    SeatPedestal(station, entry.robotDecor[i], frame);
                old.gameObject.SetActive(false);
                Object.Destroy(old.gameObject);
            }
            InstallControl(entry, ProcessAuthoringLayout.Record(progression, entry),
                frame, assets.console);
        }
    }
}

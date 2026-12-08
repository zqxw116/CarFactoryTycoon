#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Part conveyors for the V46 workbench.</summary>
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class ProcessAuthoringDoorCassette : MonoBehaviour
{
    public const string ObjectName = "V46 door stock cassette";
    const float DefaultBeltWidth = .92f;
    const float DashboardIntakeX = -4.10f;
    const float DashboardRearGuard = -4.867f;
    const float DashboardEndExtension = 2.25f;
    const int DashboardSeats = 10;
    const float FixedEdge = 4.997f;
    const float RightOriginalRear = -3.471f;
    const float RightRear = -3.760f;
    const float FrontEdge = 2.62f;
    const float ForkliftSetback = 1.28f;
    const float ShuttleForkliftSetback = 1.88f;
    const float ShuttleForkEntryLength = 1.20f;
    const float BeltTileLength = .56f;
    static readonly int BaseMapTransform = Shader.PropertyToID("_BaseMap_ST");
    const string MaterialFolder = "Assets/@Resource/Models/Factory/Factory_V46_Art/Materials/";
    const string BeltMaterial = "Assets/@Resource/Models/Factory/Factory_V46_BlenderSource/Materials/SourceMat_bd0a765bae5c.mat";

    static Material steelMaterial, beltMaterial, dockMaterial;
    static Material shuttleCasingMaterial, shuttleGuideMaterial;
    readonly Transform[] routeGuards = new Transform[9];
    readonly bool[] routeGuardActive = new bool[9];
    readonly Vector3[] routeGuardPosition = new Vector3[9], routeGuardScale = new Vector3[9];
    readonly List<Transform>[] guardExtensions = { new(), new(), new(), new() };
    Mesh mesh;
    Mesh shuttleMesh;
    MeshRenderer shuttleRenderer;
    Mesh carrierMesh;
    Bounds carrierBounds;
    Quaternion carrierRotation;
    Vector3 carrierScale;
    RackFeedPath conveyorPath;
    Vector3 conveyorDimensions, conveyorPartSize;
    int conveyorCapacity, conveyorBatch;
    bool conveyorKeepHeading;
    bool shuttleChassis;
    float conveyorStockGap;
    Vector3 feedSize;
    Vector2 feedDock;
    PartStack stockForBelt;
    MeshRenderer beltRenderer;
    MaterialPropertyBlock beltBlock;
    float lastBeltTravel = -1f;
    float lastShuttleTravel = float.NaN;
    float lastShuttleDistance = float.NaN;
    Renderer legacyStand;
    bool legacyStandWasEnabled;

    public static bool TryApply(ProcessAuthoringPreview preview, ProductionProgression.ProcessEntry entry,
        PartStack stock, ProcessStockLayout settings, Pose frame, AuthoringPose ready, float actorDistance)
    {
        if (!preview || !preview.UsesV46Models || preview.gameObject.scene.name != "ProcessAuthoringV46" ||
            !Application.IsPlaying(preview.gameObject)) return false;
        bool dashboard = stock.partType == PartType.Controll_21 && entry.authoringId == FactoryStationCells.DashboardProcessId;
        bool right = stock.partType == PartType.FrontDoor_Right_35 && entry.authoringId == FactoryStationCells.RightDoorProcessId;
        bool left = stock.partType == PartType.FrontDoor_Left_34 && entry.authoringId == FactoryStationCells.LeftDoorProcessId;
        var fixture = stock.transform.Find(ObjectName);
        var cassette = fixture ? fixture.GetComponent<ProcessAuthoringDoorCassette>() : null;
        var recipe = settings.conveyor;
        bool engine = stock.partType == PartType.Engine_22 && entry.authoringId == FactoryStationCells.EngineProcessId;
        bool cover = stock.partType == PartType.EngineCover_23 && entry.authoringId == FactoryStationCells.EngineCoverProcessId;
        bool shuttle = recipe.mode == ProcessStockConveyorMode.ParallelShuttle &&
            (dashboard || engine || cover || right || left);
        bool configured = recipe.mode == ProcessStockConveyorMode.UTurn || shuttle;
        bool legacy = recipe.mode == ProcessStockConveyorMode.Unspecified && (dashboard || right || left);
        if ((!configured && !legacy) || settings.packing?.enabled == true || stock.PoolCapacity < 1)
            return ApplyExistingPacking();
        if (shuttle && (recipe.seats < 2 || stock.PoolCapacity < recipe.seats))
        {
            if (!cassette) Debug.LogWarning($"V46 shuttle needs {recipe.seats} {stock.partType} slots; the pool has {stock.PoolCapacity}.", stock);
            return ApplyExistingPacking();
        }
        var sample = stock.InventoryExample;
        if (!sample)
        {
            // The preview can select a previously inactive stock before PartStack.Start.
            stock.ConfigureReadySlot(ready.WorldPosition(frame), ready.WorldRotation(frame));
            sample = stock.InventoryExample;
            if (!sample) return ApplyExistingPacking();
        }

        var rotation = right || left
            ? Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(settings.inventory.euler) * Quaternion.Euler(settings.itemEuler)
            : Quaternion.Euler(ready.euler);
        var pickup = ready.position;
        if (configured && recipe.pickupEulerOffset != Vector3.zero)
        {
            var profile = preview.progression.authoringProfile;
            int vehicle = preview.selectedVehicle;
            string vehicleId = profile && vehicle >= 0 && vehicle < profile.vehicles.Count
                ? profile.vehicles[vehicle].id : profile?.defaultVehicleId;
            var grip = ProcessPartGrip.Find(preview.progression, stock.partType, vehicleId);
            var rackRotation = rotation * Quaternion.Euler(recipe.pickupEulerOffset);
            if (grip?.configured == true)
            {
                var contact = ProcessPartGrip.Contact(pickup, rotation, sample.lossyScale, grip.robot);
                pickup = ProcessPartGrip.RootAtContact(contact, rackRotation, sample.lossyScale, grip.robot);
            }
            rotation = rackRotation;
        }
        if (configured) pickup += recipe.pickupPositionOffset;
        var part = RotatedBounds(stock.ItemLocalBounds, sample.lossyScale, rotation);
        var center = pickup + new Vector3(part.center.x, part.min.y, part.center.z);
        if (right || left)
        {
            var root = Quaternion.Inverse(frame.rotation) * (stock.transform.position - frame.position);
            var legacyRoot = right ? new Vector3(3.64167f, .1f, -2.45134f) : new Vector3(-1.65767f, .1f, -3.67193f);
            center.x = right ? 2.520f : -2.453f;
            if (right) center.z = -1.800f + part.center.z;
            center += root - legacyRoot;
        }
        float floor = FactoryStationCells.FloorOffset;
        float carrierThickness = configured && !shuttle ? Mathf.Max(0f, recipe.carrierThickness) : 0f;
        float railHeight = center.y - floor - carrierThickness;
        if (railHeight < .13f || Mathf.Abs(center.x) - part.extents.x < 1.62f)
            return ApplyExistingPacking();

        float side = Mathf.Sign(center.x);
        float beltWidth = configured ? recipe.beltWidth : DefaultBeltWidth;
        bool compactCover = configured && cover && recipe.dockWidth > .10f &&
            recipe.dockWidth <= beltWidth && recipe.outerLimit > FixedEdge;
        float outerLimit = compactCover ? recipe.outerLimit : FixedEdge;
        float dockWidth = compactCover ? recipe.dockWidth : beltWidth;
        // The upright cover's shallow underside rises 0.173 m per metre inboard of its wing tips.
        float dockRise = compactCover ? Mathf.Max(0f, (part.extents.x - dockWidth * .5f) * .173f) : 0f;
        float intakeX = configured ? recipe.intakeX : dashboard ? DashboardIntakeX :
            center.x + side * 2f * RackFeedPath.DoorTurnRadius;
        float radius = configured || dashboard ? (intakeX - center.x) * side * .5f : RackFeedPath.DoorTurnRadius;
        if (!(beltWidth >= (shuttle ? 1.04f : .10f) && radius >= beltWidth * .5f + (shuttle ? .035f : .10f) &&
            Mathf.Abs(intakeX) + beltWidth * .5f <= outerLimit)) return ApplyExistingPacking();

        float frontExtension = configured ? Mathf.Max(0f, recipe.frontGuardExtension) : dashboard ? DashboardEndExtension : 0f;
        float rearExtension = configured ? Mathf.Max(0f, recipe.rearGuardExtension) : dashboard ? DashboardEndExtension : 0f;
        float rearGuard = configured ? recipe.rearGuardZ : dashboard ? DashboardRearGuard : right ? RightRear : -4.692f;
        float rearClearance = configured ? Mathf.Max(0f, recipe.rearClearance) : dashboard ? .16f : .09f;
        // A rotating part sweeps its outside corner. A fixed-heading part keeps its longitudinal half-depth.
        bool keepHeading = shuttle || (configured && recipe.keepHeading);
        // The whole part is seated on the moving deck before it traverses the fixed guide.
        float shuttleLength = Mathf.Max(.72f, Mathf.Ceil((part.size.z + .12f) / .05f) * .05f);
        float turnSweep = shuttle ? shuttleLength * .5f :
            keepHeading ? radius + (compactCover ? Mathf.Max(part.extents.z, beltWidth * .5f) : part.extents.z) :
            new Vector2(radius + part.extents.x, part.extents.z).magnitude;
        float turnDepth = center.z - (rearGuard - rearExtension) - turnSweep - rearClearance;
        float frontEdge = configured ? recipe.frontZ : FrontEdge + frontExtension;
        int seats = configured ? Mathf.Clamp(recipe.seats, 1, stock.PoolCapacity) :
            dashboard ? Mathf.Min(DashboardSeats, stock.PoolCapacity) : stock.PoolCapacity;
        int batch = shuttle ? 1 : configured ? Mathf.Clamp(recipe.maxLoading, 1, RackFeedPath.MaxDoorDelivery) :
            dashboard ? 1 : RackFeedPath.MaxDoorDelivery;
        float stockGap = configured ? recipe.stockGap : 0f;
        var dimensions = new Vector3(turnDepth, radius, frontEdge - center.z);
        var path = cassette && cassette.conveyorPath != null && cassette.conveyorDimensions == dimensions &&
            cassette.conveyorPath.UsesShuttle == shuttle &&
            cassette.conveyorPartSize == part.size && cassette.conveyorCapacity == seats &&
            cassette.conveyorBatch == batch && cassette.conveyorKeepHeading == keepHeading &&
            cassette.conveyorStockGap == stockGap
            ? cassette.conveyorPath
            : shuttle
            ? new RackFeedPath(side, dimensions.x, dimensions.z, new Vector2(part.size.x, part.size.z),
                2f * dimensions.y, shuttleLength, stockGap, seats, ShuttleForkEntryLength)
            : new RackFeedPath(side, dimensions.x, dimensions.z,
                new Vector2(part.size.x, part.size.z), seats, dimensions.y,
                rotateParts: !keepHeading, maxLoading: batch, stockGap: stockGap);
        if (!path.IsValid || !path.FitsBetween(side * 1.60f - center.x, side * outerLimit - center.x))
        {
            if (!cassette) Debug.LogWarning($"V46 stock conveyor could not fit {stock.partType} at {center:F3}, item {part.size:F3}, run {dimensions:F3}.", stock);
            return ApplyExistingPacking();
        }

        if (!cassette)
        {
            if (!steelMaterial) steelMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                MaterialFolder + "V44___Dark_blue_powder_coat_on_powered_picker_frame.mat");
            if (!beltMaterial) beltMaterial = AssetDatabase.LoadAssetAtPath<Material>(BeltMaterial);
            if (!dockMaterial) dockMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                MaterialFolder + "V40___Desaturated_blue_guide_housings.mat");
            if (!steelMaterial || !beltMaterial) return false;
            var rack = new GameObject(ObjectName) { hideFlags = HideFlags.DontSaveInEditor };
            rack.transform.SetParent(stock.transform, false);
            cassette = rack.AddComponent<ProcessAuthoringDoorCassette>();
            cassette.beltRenderer = cassette.GetComponent<MeshRenderer>();
            cassette.beltRenderer.sharedMaterials = new[] { steelMaterial, beltMaterial, dockMaterial ? dockMaterial : steelMaterial };
            cassette.BindGuides(entry);
        }

        bool pathChanged = cassette.conveyorPath != path;
        cassette.conveyorPath = path;
        cassette.conveyorDimensions = dimensions;
        cassette.conveyorPartSize = part.size;
        cassette.conveyorCapacity = seats;
        cassette.conveyorBatch = batch;
        cassette.conveyorKeepHeading = keepHeading;
        cassette.conveyorStockGap = stockGap;
        if (pathChanged) cassette.feedSize = Vector3.zero;
        var floorOrigin = new Vector3(center.x, floor, center.z);
        var intakeEnd = floorOrigin + path.PointAt(path.Length);
        var outward = Vector3.forward;
        // The mast stops outside the end while the spread blades flank the full-width intake.
        var dock = intakeEnd + outward * (shuttle ? ShuttleForkliftSetback : ForkliftSetback);
        // At this hold point the longest fork and its three doors are clear of the front guide.
        var approach = dock + outward * 1.35f;
        var depot = dock + outward * 2.10f;
        var dockRotation = Quaternion.LookRotation(frame.rotation * -outward, Vector3.up);

        cassette.gameObject.SetActive(true);
        var conveyorFrame = new Pose(frame.position + frame.rotation * floorOrigin, frame.rotation);
        cassette.transform.SetPositionAndRotation(conveyorFrame.position, conveyorFrame.rotation);
        cassette.SelectChassisMaterials(shuttle);
        // The narrower cover rails bear on the underside just inboard of the wingtips.
        // Raise both fixed belts and the shuttle together, without moving their part or forklift poses.
        cassette.RebuildMesh(path, beltWidth, railHeight + (shuttle ? dockRise : 0f), dockWidth,
            shuttle ? 0f : dockRise);
        cassette.HideLegacyStand();
        if (compactCover) cassette.FitCompactCoverGuides(frame, intakeEnd.z, rearGuard - rearExtension, outerLimit);
        else cassette.OpenForkliftRoute(frame, intakeEnd.x, Mathf.Max(part.size.x, beltWidth), right && legacy,
            dashboard, frontExtension, rearExtension);

        var carrier = carrierThickness > 0f ? cassette.BuildCarrier(part, rotation, sample.lossyScale, carrierThickness) : null;
        var itemOffset = new Vector3(-part.center.x, railHeight + carrierThickness - part.min.y, -part.center.z);
        stock.ConfigureRackFeed(path, conveyorFrame, itemOffset, frame.rotation * rotation, part.size,
            frame.position + frame.rotation * approach, carrier, dockMaterial ? dockMaterial : steelMaterial, carrierThickness);
        cassette.stockForBelt = stock;
        AlignStockObstacle(stock);
        ProcessAuthoringDoorForklift.Ensure(preview, cassette.transform, stock, sample, frame, intakeEnd,
            new Pose(frame.position + frame.rotation * dock, dockRotation),
            new Pose(frame.position + frame.rotation * approach, dockRotation),
            new Pose(frame.position + frame.rotation * depot, dockRotation), beltWidth,
            new Vector2(shuttle ? dockWidth : 0f, compactCover ? outerLimit : 0f), rearGuard - rearExtension);
        if (pathChanged)
            Debug.Log($"V46 stock {stock.partType}: {path.SeatCount} belt seats, " +
                $"{path.LoadingCount} line-end loading positions at ({intakeEnd.x:F3}, {intakeEnd.z:F3}), " +
                $"dock ({dock.x:F3}, {dock.z:F3}), belt length {path.Length:F3} m, item {part.size:F3} m.", stock);
        return true;

        bool ApplyExistingPacking()
        {
            if (!cassette) return false;
            cassette.RestoreGuides();
            cassette.RestoreLegacyStand();
            cassette.gameObject.SetActive(false);
            stock.ClearRackFeed();
            stock.SetWorldPacking(settings.packing, frame, settings.side, actorDistance, settings.itemEuler);
            AlignStockObstacle(stock);
            return true;
        }
    }

    static void AlignStockObstacle(PartStack stock)
    {
        if (!stock.TryGetComponent<BoxCollider>(out var box) ||
            !stock.TryGetComponent<NavMeshObstacle>(out var obstacle)) return;
        obstacle.center = box.center;
        obstacle.size = box.size;
    }

    Mesh BuildCarrier(Bounds part, Quaternion rotation, Vector3 scale, float thickness)
    {
        var bounds = new Bounds(new Vector3(part.center.x, part.min.y - thickness * .5f, part.center.z),
            new Vector3(part.size.x, thickness, part.size.z));
        if (carrierMesh && carrierBounds == bounds && carrierRotation == rotation && carrierScale == scale)
            return carrierMesh;
        if (!carrierMesh) carrierMesh = new Mesh { name = "V46 transfer carrier", hideFlags = HideFlags.DontSaveInEditor };
        carrierBounds = bounds;
        carrierRotation = rotation;
        carrierScale = scale;
        var builder = new RackMesh();
        builder.Box(bounds.center, bounds.size);
        builder.WriteInPartSpace(carrierMesh, Quaternion.Inverse(rotation), scale);
        return carrierMesh;
    }

    static Bounds RotatedBounds(Bounds bounds, Vector3 scale, Quaternion rotation)
    {
        var half = Vector3.Scale(bounds.extents, Abs(scale));
        var extents = Abs(rotation * Vector3.right * half.x) + Abs(rotation * Vector3.up * half.y) +
            Abs(rotation * Vector3.forward * half.z);
        return new Bounds(rotation * Vector3.Scale(bounds.center, scale), extents * 2f);
    }

    static Vector3 Abs(Vector3 value) => new(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));


    void BindGuides(ProductionProgression.ProcessEntry entry)
    {
        if (!entry.hiringPost || !entry.hiringPost.parent) return;
        var guideGroup = entry.hiringPost.parent.Find("V46 production equipment/" + FactoryStationCells.GuideGroup);
        if (!guideGroup) return;
        routeGuards[0] = guideGroup.Find("Approach end · line");
        routeGuards[1] = guideGroup.Find("Approach end · aisle");
        routeGuards[2] = guideGroup.Find("Aisle side · departure");
        routeGuards[3] = guideGroup.Find("Line side · departure");
        routeGuards[4] = guideGroup.Find("Departure end · line");
        routeGuards[5] = guideGroup.Find("Departure end · aisle");
        routeGuards[6] = guideGroup.Find("Line side · approach");
        routeGuards[7] = guideGroup.Find("Aisle side · approach");
        routeGuards[8] = guideGroup.Find("Aisle side · centre");
        for (int i = 0; i < routeGuards.Length; i++)
        {
            var guard = routeGuards[i];
            if (!guard) continue;
            routeGuardActive[i] = guard.gameObject.activeSelf;
            routeGuardPosition[i] = guard.localPosition;
            routeGuardScale[i] = guard.localScale;
        }
    }

    void FitCompactCoverGuides(Pose frame, float intakeZ, float rearInnerZ, float outerLimit)
    {
        RestoreGuides();
        const float inboard = 1.64f;
        float outboard = outerLimit - .06f;
        float rearZ = rearInnerZ - .10f;
        float rearHalf = (outboard - inboard) * .5f;
        Place(4, -(inboard + rearHalf * .5f), rearZ, rearHalf, false);
        Place(5, -(outboard - rearHalf * .5f), rearZ, rearHalf, false);
        Place(3, -inboard, rearZ + .59f, 1.18f, true);
        if (routeGuards[1]) routeGuards[1].gameObject.SetActive(false);

        // Leave the outside edge open only where the wide fork blades enter and retract.
        float sideLength = (intakeZ - CoverForkReach - rearZ) / 3f;
        if (sideLength < .10f) return;
        Place(2, -outboard, rearZ + sideLength * .5f, sideLength, true);
        Place(8, -outboard, rearZ + sideLength * 1.5f, sideLength, true);
        Place(7, -outboard, rearZ + sideLength * 2.5f, sideLength, true);

        void Place(int index, float x, float z, float length, bool along)
        {
            var rail = routeGuards[index];
            if (!GuardBounds(rail, frame, out var old)) return;
            float previousLength = along ? old.size.z : old.size.x;
            if (previousLength < .001f) return;
            var scale = rail.localScale;
            scale.x *= length / previousLength;
            rail.localScale = scale;
            if (GuardBounds(rail, frame, out var resized))
                rail.position += frame.rotation * new Vector3(x - resized.center.x, 0f, z - resized.center.z);
        }
    }

    void OpenForkliftRoute(Pose frame, float intakeX, float width, bool extendRear, bool dashboard,
        float frontExtension, float rearExtension)
    {
        RestoreGuides();
        if (extendRear) ExtendRightRearGuides(frame);
        if (frontExtension > .001f || rearExtension > .001f) ExtendEndGuides(frame, frontExtension, rearExtension);
        float laneHalfWidth = Mathf.Max(.80f, width * .5f + .07f);
        float openFrom = intakeX - laneHalfWidth;
        float openTo = intakeX + laneHalfWidth;
        if (dashboard) ExtendDashboardFrontCap(frame, openTo);
        for (int i = 0; i < 2; i++)
        {
            var guard = routeGuards[i];
            if (!routeGuardActive[i] || !GuardBounds(guard, frame, out var bounds)) continue;
            if (bounds.max.x <= openFrom || bounds.min.x >= openTo) continue;

            // Retain the longest piece of this rail on the same guard line, closing only
            // the part alongside the new unloading opening.
            float lower = Mathf.Max(0f, openFrom - bounds.min.x);
            float upper = Mathf.Max(0f, bounds.max.x - openTo);
            float remaining = Mathf.Max(lower, upper);
            if (remaining < .28f)
            {
                guard.gameObject.SetActive(false);
                continue;
            }
            float x = lower >= upper ? bounds.min.x + lower * .5f : bounds.max.x - upper * .5f;
            var scale = guard.localScale;
            scale.x *= remaining / bounds.size.x;
            guard.localScale = scale;
            // Recompute the collider centre after scaling; it need not be on the root pivot.
            if (GuardBounds(guard, frame, out var clipped))
                guard.position += frame.rotation * Vector3.right * (x - clipped.center.x);
        }
    }

    void ExtendRightRearGuides(Pose frame)
    {
        float added = RightOriginalRear - RightRear;
        for (int i = 2; i <= 3; i++)
        {
            var rail = routeGuards[i];
            if (!GuardBounds(rail, frame, out var bounds) || bounds.size.z < .001f) continue;
            var scale = rail.localScale;
            scale.x *= (bounds.size.z + added) / bounds.size.z;
            rail.localScale = scale;
            // Grow the rear end and leave the other end in place.
            if (GuardBounds(rail, frame, out var extended))
                rail.position += frame.rotation * Vector3.forward * (bounds.max.z - extended.max.z);
        }
        for (int i = 4; i <= 5; i++)
            if (routeGuards[i]) routeGuards[i].position -= frame.rotation * Vector3.forward * added;
    }

    void ExtendEndGuides(Pose frame, float frontExtension, float rearExtension)
    {
        var longitudinal = frame.rotation * Vector3.forward;
        for (int i = 0; i <= 1; i++)
        {
            var front = routeGuards[i];
            var rear = routeGuards[4 + i];
            if (front) front.position += longitudinal * frontExtension;
            if (rear) rear.position -= longitudinal * rearExtension;
            ExtendSideRail(routeGuards[2 + i], frame, -1f, rearExtension, guardExtensions[i]);
            ExtendSideRail(routeGuards[6 + i], frame,  1f, frontExtension, guardExtensions[2 + i]);
        }
    }

    void ExtendDashboardFrontCap(Pose frame, float openingEdge)
    {
        var rail = routeGuards[0];
        if (!GuardBounds(rail, frame, out var bounds) || bounds.size.x < .001f ||
            bounds.min.x <= openingEdge) return;
        // Keep the line-side endpoint and close the extra gap alongside the forklift opening.
        var scale = rail.localScale;
        scale.x *= (bounds.max.x - openingEdge) / bounds.size.x;
        rail.localScale = scale;
        if (GuardBounds(rail, frame, out var extended))
            rail.position += frame.rotation * Vector3.right * (bounds.max.x - extended.max.x);
    }

    void ExtendSideRail(Transform source, Pose frame, float direction, float extension, List<Transform> sections)
    {
        if (extension <= .001f || !source || !source.gameObject.activeSelf || !GuardBounds(source, frame, out var bounds) ||
            bounds.size.z < .001f) return;
        float edge = direction < 0f ? bounds.min.z : bounds.max.z;
        int count = Mathf.CeilToInt(extension / bounds.size.z);
        float sectionLength = extension / count;
        var longitudinal = frame.rotation * Vector3.forward;
        for (int i = 0; i < count; i++)
        {
            if (i == sections.Count)
            {
                var inspectable = Instantiate(source, source.parent);
                inspectable.name = $"{source.name} extension {i + 1}";
                inspectable.gameObject.hideFlags = HideFlags.DontSaveInEditor;
                sections.Add(inspectable);
            }
            var rail = sections[i];
            rail.SetPositionAndRotation(source.position, source.rotation);
            var scale = source.localScale;
            scale.x *= sectionLength / bounds.size.z;
            rail.localScale = scale;
            float centerZ = edge + direction * (i + .5f) * sectionLength;
            if (GuardBounds(rail, frame, out var section))
                rail.position += longitudinal * (centerZ - section.center.z);
            rail.gameObject.SetActive(true);
        }
    }

    static bool GuardBounds(Transform obstacle, Pose frame, out Bounds bounds)
    {
        bounds = default;
        if (!obstacle || !obstacle.TryGetComponent<BoxCollider>(out var box)) return false;
        var inverse = Quaternion.Inverse(frame.rotation);
        var half = box.size * .5f;
        var extents = Abs(inverse * obstacle.TransformVector(Vector3.right * half.x)) +
            Abs(inverse * obstacle.TransformVector(Vector3.up * half.y)) +
            Abs(inverse * obstacle.TransformVector(Vector3.forward * half.z));
        bounds = new Bounds(inverse * (obstacle.TransformPoint(box.center) - frame.position), extents * 2f);
        return true;
    }

    void RestoreGuides()
    {
        foreach (var run in guardExtensions)
            foreach (var rail in run)
                if (rail) rail.gameObject.SetActive(false);
        for (int i = 0; i < routeGuards.Length; i++)
        {
            var guard = routeGuards[i];
            if (!guard) continue;
            guard.localPosition = routeGuardPosition[i];
            guard.localScale = routeGuardScale[i];
            guard.gameObject.SetActive(routeGuardActive[i]);
        }
    }

    void OnDestroy()
    {
        RestoreGuides();
        RestoreLegacyStand();
        if (mesh) Destroy(mesh);
        if (shuttleMesh) Destroy(shuttleMesh);
        if (carrierMesh) Destroy(carrierMesh);
        foreach (var run in guardExtensions)
            foreach (var rail in run)
                if (rail) Destroy(rail.gameObject);
    }

    // The shared placement pass creates the legacy stand after the cassette's first layout.
    void Start() => HideLegacyStand();

    void HideLegacyStand()
    {
        if (legacyStand) return;
        var stand = transform.parent.Find("ReadySlotStand");
        if (!stand || !stand.TryGetComponent(out legacyStand)) return;
        legacyStandWasEnabled = legacyStand.enabled;
        legacyStand.enabled = false;
    }

    void RestoreLegacyStand()
    {
        if (legacyStand) legacyStand.enabled = legacyStandWasEnabled;
        legacyStand = null;
    }

    void LateUpdate()
    {
        if (!stockForBelt || !stockForBelt.RackFeedEnabled || !beltRenderer) return;
        if (shuttleRenderer && conveyorPath.UsesShuttle)
        {
            float shuttleDistance = stockForBelt.RackShuttleDistance;
            if (!lastShuttleDistance.Equals(shuttleDistance))
            {
                shuttleRenderer.transform.localPosition = conveyorPath.PointAt(shuttleDistance);
                lastShuttleDistance = shuttleDistance;
            }
            float rollerTravel = stockForBelt.RackShuttleBeltTravel;
            if (!lastShuttleTravel.Equals(rollerTravel))
            {
                SetRollerTravel(shuttleRenderer, rollerTravel);
                lastShuttleTravel = rollerTravel;
            }
        }
        float travel = stockForBelt.RackBeltTravel;
        if (lastBeltTravel.Equals(travel)) return;
        lastBeltTravel = travel;
        SetRollerTravel(beltRenderer, travel);
    }

    void SetRollerTravel(MeshRenderer renderer, float travel)
    {
        beltBlock ??= new MaterialPropertyBlock();
        var scale = beltMaterial.GetTextureScale("_BaseMap");
        var offset = beltMaterial.GetTextureOffset("_BaseMap");
        beltBlock.SetVector(BaseMapTransform,
            new Vector4(scale.x, scale.y, offset.x, offset.y + Mathf.Repeat(travel / BeltTileLength, 1f)));
        renderer.SetPropertyBlock(beltBlock, 1);
    }

    void OnDisable()
    {
        if (beltRenderer && beltBlock != null) beltRenderer.SetPropertyBlock(null, 1);
        if (shuttleRenderer && beltBlock != null) shuttleRenderer.SetPropertyBlock(null, 1);
        lastBeltTravel = -1f;
        lastShuttleTravel = float.NaN;
        lastShuttleDistance = float.NaN;
    }

    const float CoverForkReach = 1.32f;

    void SelectChassisMaterials(bool shuttle)
    {
        if (shuttleChassis == shuttle) return;
        shuttleChassis = shuttle;
        if (shuttle)
        {
            if (!shuttleCasingMaterial) shuttleCasingMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                MaterialFolder + "V44___Neutral_grey_formed_deck_track.mat");
            if (!shuttleGuideMaterial) shuttleGuideMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                MaterialFolder + "V41___Hardened_guide_and_roller_ends.mat");
        }
        var casing = shuttle && shuttleCasingMaterial ? shuttleCasingMaterial : steelMaterial;
        var guide = shuttle && shuttleGuideMaterial ? shuttleGuideMaterial : dockMaterial;
        beltRenderer.sharedMaterials = new[] { casing, beltMaterial, guide ? guide : casing };
        if (shuttleRenderer) shuttleRenderer.sharedMaterials = beltRenderer.sharedMaterials;
    }

    void RebuildMesh(RackFeedPath path, float width, float height, float dockWidth, float dockRise)
    {
        var size = new Vector3(width, path.Length, height);
        var dock = new Vector2(dockWidth, dockRise);
        if (mesh && feedSize == size && feedDock == dock) return;
        feedSize = size;
        feedDock = dock;
        var builder = new RackMesh();
        if (path.UsesShuttle)
        {
            builder.Conveyor(path, width, height, dockWidth, dockRise, 0f, path.InnerDeckEnd, true,
                coverCasing: true);
            builder.Conveyor(path, width, height, dockWidth, dockRise, path.OuterDeckStart, path.Length, false,
                coverCasing: true, forkEntry: true);
            builder.ShuttleGuide(path.PointAt(path.ShuttleInner), path.PointAt(path.ShuttleOuter));
            RebuildShuttle(path, width, height);
        }
        else
        {
            builder.Conveyor(path, width, height, dockWidth, dockRise, 0f, path.Length, true);
            if (shuttleRenderer) shuttleRenderer.gameObject.SetActive(false);
        }

        if (!mesh)
        {
            mesh = new Mesh { name = ObjectName, hideFlags = HideFlags.DontSaveInEditor };
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }
        builder.Write(mesh);
    }

    void RebuildShuttle(RackFeedPath path, float width, float height)
    {
        if (!shuttleRenderer)
        {
            var shuttle = new GameObject("V46 stock transfer shuttle") { hideFlags = HideFlags.DontSaveInEditor };
            shuttle.transform.SetParent(transform, false);
            shuttleMesh = new Mesh { name = shuttle.name, hideFlags = HideFlags.DontSaveInEditor };
            shuttle.AddComponent<MeshFilter>().sharedMesh = shuttleMesh;
            shuttleRenderer = shuttle.AddComponent<MeshRenderer>();
            shuttleRenderer.sharedMaterials = beltRenderer.sharedMaterials;
        }
        shuttleRenderer.gameObject.SetActive(true);
        shuttleRenderer.transform.localPosition = path.PointAt(path.ShuttleOuter);
        lastShuttleTravel = float.NaN;
        lastShuttleDistance = float.NaN;
        var builder = new RackMesh();
        builder.ShuttleDeck(width, path.ShuttleLength, height);
        builder.Write(shuttleMesh);
    }

    sealed class RackMesh
    {
        readonly List<Vector3> vertices = new(), normals = new();
        readonly List<Vector2> uv = new();
        readonly List<int> steel = new(), belt = new(), dock = new();

        const float RimWidth = .024f;
        const float GuideTop = .155f;
        const float GuideHeadHalfWidth = .095f;
        const float CarriageLength = .76f;
        const float ForkEntryDepth = .20f;
        const float ForkInnerEdge = .235f;
        const float ForkOuterEdge = .460f;

        public void ShuttleGuide(Vector3 inner, Vector3 outer)
        {
            // The 2F bogie and the lift guides separate the fixed flanged rail from the moving carriage.
            var center = (inner + outer) * .5f;
            float length = Mathf.Abs(inner.x - outer.x) + CarriageLength + .08f;
            Box(center + Vector3.up * .015f, new Vector3(length, .026f, .24f), guide: true);
            Box(center + Vector3.up * .078f, new Vector3(length, .10f, .064f), guide: true);
            Box(center + Vector3.up * .1415f,
                new Vector3(length, GuideTop - .128f, 2f * GuideHeadHalfWidth), guide: true);
        }

        public void ShuttleDeck(float width, float length, float height)
        {
            float deckBottom = height - .13f;
            Box(Vector3.up * (height - .065f), new Vector3(width, .13f, length), rollerTop: true);
            var bearing = new Vector3(0f, (deckBottom + GuideTop) * .5f, 0f);
            const float throat = GuideHeadHalfWidth + .009f;
            // The carriage bears on the flange with its inward lips retained below it.
            Box(bearing, new Vector3(CarriageLength, deckBottom - GuideTop, 2f * throat), guide: true);
            for (int side = -1; side <= 1; side += 2)
            {
                const float lipBottom = .102f;
                float sideHeight = deckBottom - lipBottom;
                Box(new Vector3(0f, lipBottom + sideHeight * .5f, side * (throat + .020f)),
                    new Vector3(CarriageLength, sideHeight, .040f), guide: true);
                Box(new Vector3(0f, lipBottom + .010f, side * (throat - .022f)),
                    new Vector3(CarriageLength, .020f, .044f), guide: true);
            }
        }

        public void Box(Vector3 center, Vector3 size, bool guide = false, bool rollerTop = false)
        {
            var x = Vector3.right * size.x * .5f;
            var y = Vector3.up * size.y * .5f;
            var z = Vector3.forward * size.z * .5f;
            var triangles = guide ? dock : steel;
            Face(center + x, y, z, Vector3.right, triangles);
            Face(center - x, y, -z, Vector3.left, triangles);
            if (rollerTop)
            {
                var top = center + y;
                var edge = Vector3.right * RimWidth;
                var left = top - x;
                var right = top + x;
                float travel = size.z / BeltTileLength;
                Quad(left - z + edge, left + z + edge, right + z - edge, right - z - edge,
                    Vector3.up, belt, Vector2.zero, new Vector2(0f, travel), new Vector2(1f, travel), Vector2.right);
                Quad(left - z, left + z, left + z + edge, left - z + edge, Vector3.up, steel,
                    Vector2.zero, new Vector2(0f, travel), new Vector2(1f, travel), Vector2.right);
                Quad(right - z - edge, right + z - edge, right + z, right - z, Vector3.up, steel,
                    Vector2.zero, new Vector2(0f, travel), new Vector2(1f, travel), Vector2.right);
            }
            else Face(center + y, z, x, Vector3.up, triangles);
            Face(center - y, z, -x, Vector3.down, triangles);
            Face(center + z, x, y, Vector3.forward, triangles);
            Face(center - z, x, -y, Vector3.back, triangles);
        }

        void Face(Vector3 center, Vector3 across, Vector3 up, Vector3 normal, List<int> triangles)
        {
            Quad(center - across - up, center + across - up, center + across + up, center - across + up,
                normal, triangles, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
        }

        public void Conveyor(RackFeedPath path, float width, float height, float dockWidth, float dockRise,
            float from, float to, bool extendHead, bool coverCasing = false, bool forkEntry = false)
        {
            const float frontOverhang = .20f;
            float start = extendHead ? from - frontOverhang : from;
            float noseStart = forkEntry ? to - ShuttleForkEntryLength : to;
            int deckSegments = Mathf.CeilToInt((noseStart - start) / .085f);
            int noseSegments = forkEntry ? Mathf.CeilToInt(ShuttleForkEntryLength / .085f) : 0;
            int segments = deckSegments + noseSegments;
            var previous = Section(start);
            for (int i = 1; i <= segments; i++)
            {
                bool withinNose = i > deckSegments;
                float distance = withinNose
                    ? Mathf.Lerp(noseStart, to, (i - deckSegments) / (float)noseSegments)
                    : Mathf.Lerp(start, noseStart, i / (float)deckSegments);
                var next = Section(distance);
                var casing = !coverCasing && distance > path.IntakeStraightStart ? dock : steel;
                if (withinNose) ForkSpans(previous, next, i == deckSegments + 1);
                else Span(previous.beltLeft, next.beltLeft, next.beltRight, previous.beltRight, Vector3.up, belt);
                Span(previous.left, next.left, next.beltLeft, previous.beltLeft, Vector3.up, steel);
                Span(previous.beltRight, next.beltRight, next.right, previous.right, Vector3.up, steel);
                Span(previous.shoulderLeft, next.shoulderLeft, next.left, previous.left,
                    (Vector3.down - next.across).normalized, casing);
                Span(previous.right, next.right, next.shoulderRight, previous.shoulderRight,
                    (Vector3.down + next.across).normalized, casing);
                Span(previous.footLeft, next.footLeft, next.shoulderLeft, previous.shoulderLeft, -next.across, casing);
                Span(previous.shoulderRight, next.shoulderRight, next.footRight, previous.footRight, next.across, casing);
                Span(previous.footLeft, previous.footRight, next.footRight, next.footLeft, Vector3.down, steel);
                if (i == 1)
                {
                    var normal = -path.DirectionAt(from);
                    End(previous.left, previous.right, previous.shoulderRight, previous.shoulderLeft, normal, steel);
                    End(previous.shoulderLeft, previous.shoulderRight, previous.footRight, previous.footLeft, normal, steel);
                }
                if (i == segments)
                {
                    var normal = path.DirectionAt(to);
                    if (withinNose) ForkEnd(next, normal);
                    else
                    {
                        var endMaterial = coverCasing ? steel : dock;
                        End(next.right, next.left, next.shoulderLeft, next.shoulderRight, normal, endMaterial);
                        End(next.shoulderRight, next.shoulderLeft, next.footLeft, next.footRight, normal, endMaterial);
                    }
                }

                previous = next;

                void Span(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, List<int> triangles)
                {
                    float before = previous.uv, after = next.uv;
                    Quad(a, b, c, d, normal, triangles,
                        new Vector2(0f, before), new Vector2(0f, after),
                        new Vector2(1f, after), new Vector2(1f, before));
                }
            }

            DeckSection Section(float distance)
            {
                var direction = path.DirectionAt(Mathf.Max(0f, distance));
                float taper = Mathf.InverseLerp(path.Length - CoverForkReach - .22f, path.Length - CoverForkReach, distance);
                float sectionWidth = Mathf.Lerp(width, dockWidth, taper);
                // Delay the rise until the belt is inside the cover's measured wing tips.
                const float coverWingSpan = 1.9476f;
                float rise = dockRise * Mathf.InverseLerp(coverWingSpan, dockWidth, sectionWidth);
                var center = path.PointAt(distance) + Vector3.up * (height + rise);
                if (distance < 0f) center += direction * distance;
                var across = Vector3.Cross(Vector3.up, direction);
                float halfWidth = sectionWidth * .5f;
                float halfBody = halfWidth - Mathf.Min(.13f, halfWidth * .44f);
                if (coverCasing) halfBody = Mathf.Max(halfBody, ForkOuterEdge + .025f);
                var shoulder = center + Vector3.down * .07f;
                var foot = new Vector3(center.x, .012f, center.z);
                return new DeckSection(center - across * halfWidth, center + across * halfWidth,
                    center - across * (halfWidth - RimWidth), center + across * (halfWidth - RimWidth),
                    shoulder - across * halfBody, shoulder + across * halfBody,
                    foot - across * halfBody, foot + across * halfBody, across, distance / BeltTileLength);
            }

            void End(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, List<int> triangles)
            {
                Quad(a, b, c, d, normal, triangles, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            }
        }

        readonly struct DeckSection
        {
            public readonly Vector3 left, right, beltLeft, beltRight, shoulderLeft, shoulderRight, footLeft, footRight, across;
            public readonly float uv;

            public DeckSection(Vector3 left, Vector3 right, Vector3 beltLeft, Vector3 beltRight, Vector3 shoulderLeft,
                Vector3 shoulderRight, Vector3 footLeft, Vector3 footRight, Vector3 across, float uv)
            {
                this.left = left;
                this.right = right;
                this.beltLeft = beltLeft;
                this.beltRight = beltRight;
                this.shoulderLeft = shoulderLeft;
                this.shoulderRight = shoulderRight;
                this.footLeft = footLeft;
                this.footRight = footRight;
                this.across = across;
                this.uv = uv;
            }

            public Vector3 Across(float offset) => (left + right) * .5f + across * offset;
        }

        void ForkSpans(DeckSection before, DeckSection after, bool first)
        {
            var down = Vector3.down * ForkEntryDepth;
            var back = Vector3.Cross(before.across, Vector3.up);
            float halfRoller = (before.beltRight - before.beltLeft).magnitude * .5f;
            RollerStrip(-halfRoller, -ForkOuterEdge);
            RollerStrip(-ForkInnerEdge, ForkInnerEdge);
            RollerStrip(ForkOuterEdge, halfRoller);
            Slot(-ForkOuterEdge, -ForkInnerEdge);
            Slot(ForkInnerEdge, ForkOuterEdge);

            void RollerStrip(float left, float right)
            {
                float uLeft = Mathf.InverseLerp(-halfRoller, halfRoller, left);
                float uRight = Mathf.InverseLerp(-halfRoller, halfRoller, right);
                Quad(before.Across(left), after.Across(left), after.Across(right), before.Across(right), Vector3.up, belt,
                    new Vector2(uLeft, before.uv), new Vector2(uLeft, after.uv),
                    new Vector2(uRight, after.uv), new Vector2(uRight, before.uv));
            }

            void Slot(float left, float right)
            {
                var a = before.Across(left);
                var b = after.Across(left);
                var c = after.Across(right);
                var d = before.Across(right);
                Metal(a + down, b + down, c + down, d + down, Vector3.up);
                Metal(a, b, b + down, a + down, before.across);
                Metal(d + down, c + down, c, d, -before.across);
                if (first) Metal(d, a, a + down, d + down, back);
            }
        }

        void ForkEnd(DeckSection nose, Vector3 normal)
        {
            var drop = Vector3.down * ForkEntryDepth;
            var lowerLeft = new Vector3(nose.footLeft.x, nose.left.y - ForkEntryDepth, nose.footLeft.z);
            var lowerRight = new Vector3(nose.footRight.x, nose.right.y - ForkEntryDepth, nose.footRight.z);
            var leftOutside = nose.Across(-ForkOuterEdge);
            var rightOutside = nose.Across(ForkOuterEdge);
            var leftInside = nose.Across(-ForkInnerEdge);
            var rightInside = nose.Across(ForkInnerEdge);
            // Keep the two outside bearing strips and the center roller strip through the intake face.
            var rightAtShoulder = new Vector3(rightOutside.x, nose.shoulderRight.y, rightOutside.z);
            var leftAtShoulder = new Vector3(leftOutside.x, nose.shoulderLeft.y, leftOutside.z);
            Metal(nose.right, rightOutside, rightAtShoulder, nose.shoulderRight, normal);
            Metal(nose.shoulderRight, rightAtShoulder, rightOutside + drop, lowerRight, normal);
            Metal(rightInside, leftInside, leftInside + drop, rightInside + drop, normal);
            Metal(leftOutside, nose.left, nose.shoulderLeft, leftAtShoulder, normal);
            Metal(leftAtShoulder, nose.shoulderLeft, lowerLeft, leftOutside + drop, normal);
            Metal(lowerRight, lowerLeft, nose.footLeft, nose.footRight, normal);
        }

        void Metal(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            Quad(a, b, c, d, normal, steel, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, List<int> triangles,
            Vector2 uvA, Vector2 uvB, Vector2 uvC, Vector2 uvD)
        {
            int first = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);
            for (int i = 0; i < 4; i++) normals.Add(normal);
            uv.Add(uvA);
            uv.Add(uvB);
            uv.Add(uvC);
            uv.Add(uvD);
            triangles.Add(first);
            triangles.Add(first + 1);
            triangles.Add(first + 2);
            triangles.Add(first);
            triangles.Add(first + 2);
            triangles.Add(first + 3);
        }

        public void Write(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = 3;
            mesh.SetTriangles(steel, 0);
            mesh.SetTriangles(belt, 1);
            mesh.SetTriangles(dock, 2);
        }

        public void WriteInPartSpace(Mesh mesh, Quaternion rotation, Vector3 scale)
        {
            var inverseScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
            for (int i = 0; i < vertices.Count; i++)
            {
                vertices[i] = Vector3.Scale(rotation * vertices[i], inverseScale);
                normals[i] = Vector3.Scale(rotation * normals[i], scale).normalized;
            }
            Write(mesh);
        }
    }
}
#endif

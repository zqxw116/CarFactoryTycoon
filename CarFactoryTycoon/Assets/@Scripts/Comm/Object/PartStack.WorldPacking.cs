using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class PartStack
{
    bool worldPackingActive;
    Vector3[] packedLocalPositions;
    Quaternion packedLocalRotation;
    int packingSignature;
    GameObject packingSample;
    public Vector3 PackedWorldSize {get;private set;}
    public bool HasWorldPacking=>worldPackingActive;
    public int InventoryExampleIndex {get{if(items==null)return -1;for(int i=0;i<items.Length;i++)if(i!=stagedDisplayIndex&&items[i]!=null)return i;return -1;}}
    public Transform InventoryExample=>InventoryExampleIndex>=0?items[InventoryExampleIndex].transform:null;
    public Vector3 PackedSlotWorld(int index)=>transform.TransformPoint(GetSlotLocalPos(Mathf.Clamp(index,0,capacity-1)));
    public void SetWorldPacking(ProcessStockPacking settings, Pose frame, int side, float distance, Vector3 itemEuler)
    {
        if(settings==null||!settings.enabled)
        {
            if(worldPackingActive){worldPackingActive=false;ApplyLayout();}
            return;
        }
        EnsureBuilt();if(items==null||items.Length==0||items[0]==null)return;
        var rotation=frame.rotation*Quaternion.Euler(itemEuler);
        int signature=settings.Signature()^transform.position.GetHashCode()^transform.rotation.GetHashCode()^transform.lossyScale.GetHashCode()^rotation.GetHashCode()^frame.position.GetHashCode()^frame.rotation.GetHashCode()^distance.GetHashCode();
        if(worldPackingActive&&packingSignature==signature&&packingSample!=null&&packingSample==items[0]&&packedLocalPositions!=null&&packedLocalPositions.Length==items.Length)return;
        RestoreStagedDisplay();
        if(packedLocalPositions==null||packedLocalPositions.Length!=items.Length)packedLocalPositions=new Vector3[items.Length];
        var sample=items[0].transform;var oldPosition=sample.localPosition;var oldRotation=sample.localRotation;
        sample.SetPositionAndRotation(Vector3.zero,rotation);
        bool has=false;var bounds=new Bounds();
        foreach(var filter in sample.GetComponentsInChildren<MeshFilter>(true))
        {
            if(filter.sharedMesh==null)continue;var b=filter.sharedMesh.bounds;
            for(int c=0;c<8;c++){var point=filter.transform.TransformPoint(b.center+Vector3.Scale(b.extents,kCorners[c]));if(!has){bounds=new Bounds(point,Vector3.zero);has=true;}else bounds.Encapsulate(point);}
        }
        sample.localPosition=oldPosition;sample.localRotation=oldRotation;
        if(!has)bounds=new Bounds(Vector3.zero,Vector3.one*.15f);
        PackedWorldSize=bounds.size;
        var start=transform.position;
        var end=frame.position+frame.rotation*(settings.end+Vector3.right*(side*distance));
        var c1=frame.position+frame.rotation*(settings.control1+Vector3.right*(side*distance));
        var c2=frame.position+frame.rotation*(settings.control2+Vector3.right*(side*distance));
        var direction=end-start;if(direction.sqrMagnitude<.000001f)direction=frame.rotation*Vector3.right;direction.Normalize();
        var row=Vector3.Cross(Vector3.up,direction);if(row.sqrMagnitude<.000001f)row=frame.rotation*Vector3.forward;row.Normalize();
        var size=bounds.size;
        float alongSize=Mathf.Abs(direction.x)*size.x+Mathf.Abs(direction.y)*size.y+Mathf.Abs(direction.z)*size.z;
        if(settings.curve)alongSize=size.magnitude;
        float rowSize=Mathf.Abs(row.x)*size.x+Mathf.Abs(row.y)*size.y+Mathf.Abs(row.z)*size.z;
        float a=Mathf.Max(.001f,settings.gap.x+(settings.centerSpacing?0:alongSize));
        float bStep=Mathf.Max(.001f,settings.gap.y+(settings.centerSpacing?0:rowSize));
        float h=Mathf.Max(.001f,settings.gap.z+(settings.centerSpacing?0:size.y));
        int layers=Mathf.Max(1,settings.layers),columns=Mathf.Max(1,settings.columns);
        for(int i=0;i<items.Length;i++)
        {
            int level=i%layers,ground=i/layers,column=ground%columns,line=ground/columns;
            var anchor=StockPackingGeometry.Along(start,end,c1,c2,settings.curve,column*a);
            var world=anchor+row*(line*bStep)+Vector3.up*(level*h)+frame.rotation*(settings.offset+settings.rowOffset*line+settings.layerOffset*level);
            world+=Vector3.up*bounds.extents.y-bounds.center;
            packedLocalPositions[i]=transform.InverseTransformPoint(world);
        }
        worldPackingActive=true;packingSignature=signature;packingSample=items[0];packedLocalRotation=Quaternion.Inverse(transform.rotation)*rotation;
        ApplyItemLayout();BuildFillOrder();FitCollider(false);Refresh();
    }

    // An opt-in conveyor uses the actual front pooled display as its pickup source.
    public bool RackFeedEnabled { get; private set; }
    public float RackBeltTravel { get; private set; }
    public float RackShuttleDistance { get; private set; }
    public float RackShuttleBeltTravel { get; private set; }
    bool HasRackShuttle => RackFeedEnabled && rackFeedPath.UsesShuttle;
    public int RackFeedSeatCount => RackFeedEnabled ? rackFeedPath.SeatCount : 0;
    RackFeedPath rackFeedPath;
    Pose rackFeedFrame;
    Vector3 rackItemOffset;
    Quaternion rackItemRotation;
    Vector3 rackLoadingRoot, rackDeliveryApproach;
    float[] rackItemDistances;
    int rackHead, rackGap;
    UnityEngine.Object rackDeliveryOwner;
    UnityEngine.Object rackIntakeHoldOwner;
    int rackDeliveryReserved, rackReservedFirst, rackPendingCount, rackPendingFirst;
    bool rackAdvancing;
    bool rackIntaking;
    Mesh rackCarrierMesh;
    internal float RackCarrierThickness { get; private set; }
    float nextRackIntake;
    Coroutine rackMotion;
    readonly List<(Transform item, int index, float from, float to)> rackMoves = new();

    internal void ConfigureRackFeed(RackFeedPath path, Pose frame, Vector3 itemOffset, Quaternion itemRotation,
        Vector3 itemSize, Vector3 approach, Mesh carrierMesh, Material carrierMaterial, float carrierThickness)
    {
        EnsureBuilt();
        if (items == null || items.Length == 0 || items[0] == null) return;
        bool unchanged = RackFeedEnabled && rackFeedPath == path && rackFeedFrame.position == frame.position &&
            rackFeedFrame.rotation == frame.rotation && rackItemOffset == itemOffset && rackDeliveryApproach == approach &&
            packingSample == items[0] && Quaternion.Angle(readyRotation, itemRotation) < .001f &&
            rackCarrierMesh == carrierMesh && RackCarrierThickness == carrierThickness;
        if (unchanged) return;

        RestoreStagedDisplay();
        ResetRackFeedMotion();
        RackFeedEnabled = true;
        rackFeedPath = path;
        RackShuttleDistance = path.ShuttleOuter;
        RackShuttleBeltTravel = 0f;
        rackFeedFrame = frame;
        rackItemOffset = itemOffset;
        rackItemRotation = Quaternion.Inverse(frame.rotation) * itemRotation;
        rackLoadingRoot = RackItemPose(path.LoadingDistance(path.LoadingCount - 1)).position;
        rackDeliveryApproach = approach;
        if (rackItemDistances == null || rackItemDistances.Length != items.Length) rackItemDistances = new float[items.Length];
        if (packedLocalPositions == null || packedLocalPositions.Length != items.Length)
            packedLocalPositions = new Vector3[items.Length];
        for (int i = 0; i < items.Length; i++)
            packedLocalPositions[i] = transform.InverseTransformPoint(
                RackItemPose(path.SlotDistance(Mathf.Min(i, path.SeatCount - 1))).position);
        worldPackingActive = true;
        packingSample = items[0];
        // Custom packing still uses its own signature when the default conveyor is released.
        packingSignature = 0;
        PackedWorldSize = itemSize;
        packedLocalRotation = Quaternion.Inverse(transform.rotation) * itemRotation;
        if (carrierMesh || rackCarrierMesh) SetRackCarriers(carrierMesh, carrierMaterial);
        rackCarrierMesh = carrierMesh;
        RackCarrierThickness = carrierThickness;
        ApplyItemLayout();
        BuildFillOrder();
        FitCollider(false);
        ConfigureReadySlot(PackedSlotWorld(0), itemRotation);
    }

    internal void ClearRackFeed()
    {
        if (!RackFeedEnabled) return;
        RackFeedEnabled = false;
        rackFeedPath = null;
        packingSample = null;
        if (rackCarrierMesh) SetRackCarriers(null, null);
        rackCarrierMesh = null;
        RackCarrierThickness = 0f;
        readySlotConfigured = false;
        ResetReadySlot();
    }

    // Carriers belong to the belt display pool. The portable/assembly prefab stays unchanged.
    void SetRackCarriers(Mesh mesh, Material material)
    {
        const string carrierName = "Rack transfer carrier";
        foreach (var item in items)
        {
            if (!item) continue;
            var carrier = item.transform.Find(carrierName);
            if (!carrier)
            {
                if (!mesh) continue;
                var visual = new GameObject(carrierName) { layer = item.layer, hideFlags = HideFlags.DontSaveInEditor };
                carrier = visual.transform;
                carrier.SetParent(item.transform, false);
                visual.AddComponent<MeshFilter>();
                visual.AddComponent<MeshRenderer>();
            }
            carrier.GetComponent<MeshFilter>().sharedMesh = mesh;
            carrier.GetComponent<MeshRenderer>().sharedMaterial = material;
            carrier.gameObject.SetActive(mesh);
        }
    }

    public bool TryGetRackDelivery(out Vector3 approach, out Vector3 loadingRoot)
    {
        approach = rackDeliveryApproach;
        loadingRoot = rackLoadingRoot;
        return RackFeedEnabled;
    }

    public int ReserveRackDelivery(UnityEngine.Object owner, int requested)
    {
        if (!RackFeedEnabled || !isActiveAndEnabled || !owner || rackPendingCount != 0) return 0;
        if (rackDeliveryOwner) return rackDeliveryOwner == owner ? rackDeliveryReserved : 0;
        int quantity = Mathf.Clamp(requested, 0, Mathf.Min(rackFeedPath.LoadingCount, Capacity - count));
        while (quantity > 0 && !RackCanReceive(quantity)) quantity--;
        rackDeliveryReserved = quantity;
        rackReservedFirst = rackFeedPath.LoadingCount - quantity;
        if (quantity > 0) rackDeliveryOwner = owner;
        return rackDeliveryReserved;
    }

    public bool TryGetRackDeliveryPose(int index, out Pose pose)
    {
        pose = default;
        if (!RackFeedEnabled || index < 0) return false;
        if (rackDeliveryOwner)
        {
            if (index >= rackDeliveryReserved) return false;
            index += rackReservedFirst;
        }
        if (index >= rackFeedPath.LoadingCount) return false;
        pose = RackItemPose(rackFeedPath.LoadingDistance(index));
        return true;
    }

    public int CommitRackDelivery(UnityEngine.Object owner, bool holdIntake = false)
    {
        if (!RackFeedEnabled || !owner || owner != rackDeliveryOwner) return 0;
        int quantity = rackDeliveryReserved;
        int first = rackReservedFirst;
        ReleaseRackDelivery(owner);
        if (!isActiveAndEnabled || rackPendingCount != 0 || quantity <= 0 ||
            !RackCanReceive(quantity)) return 0;

        int previousCount = count;
        count += quantity;
        rackPendingCount = quantity;
        rackPendingFirst = first;
        rackIntakeHoldOwner = holdIntake ? owner : null;
        nextRackIntake = Time.time + .15f;
        for (int i = 0; i < quantity; i++)
        {
            int index = (rackHead + previousCount + i) % items.Length;
            var door = items[index];
            if (!door) continue;
            MoveRackItem(door.transform, index, rackFeedPath.LoadingDistance(first + i));
            door.SetActive(true);
        }
        return quantity;
    }

    public void ReleaseRackDelivery(UnityEngine.Object owner)
    {
        if (owner == rackIntakeHoldOwner) rackIntakeHoldOwner = null;
        if (owner != rackDeliveryOwner) return;
        rackDeliveryOwner = null;
        rackDeliveryReserved = 0;
        rackReservedFirst = 0;
    }

    bool RackCanReceive(int quantity)
    {
        return rackGap == 0 && rackMotion == null && count + quantity <= Capacity &&
            rackFeedPath.CanUnload(count, quantity);
    }

    bool RackFrontOccupied => count > rackPendingCount;

    internal bool RestoreShuttleStock(int amount)
    {
        if (!HasRackShuttle) return false;
        count = Mathf.Clamp(amount, 0, Capacity);
        ResetReadySlot();
        return true;
    }

    void ResetRackFeedMotion()
    {
        StopRackFeedMotion();
        rackAdvancing = false;
        rackHead = 0;
        rackGap = 0;
        rackIntaking = false;
        rackPendingCount = 0;
        rackPendingFirst = 0;
        rackDeliveryOwner = null;
        rackIntakeHoldOwner = null;
        rackDeliveryReserved = 0;
        rackReservedFirst = 0;
        RackShuttleDistance = rackFeedPath?.ShuttleOuter ?? 0f;
        RackShuttleBeltTravel = 0f;
    }

    void StopRackFeedMotion()
    {
        if (rackMotion != null) StopCoroutine(rackMotion);
        rackMotion = null;
        rackMoves.Clear();
    }

    void RefreshRackFeed(bool slide = false, bool closePickup = false)
    {
        if (items == null || items.Length == 0 || rackItemDistances == null || rackItemDistances.Length != items.Length)
            return;
        closePickup |= rackAdvancing;
        StopRackFeedMotion();
        count = Mathf.Min(count, Capacity);
        if (count <= 0) readyReservation = null;
        int seated = count - rackPendingCount;
        for (int row = 0; row < items.Length; row++)
        {
            int index = (rackHead + row) % items.Length;
            var display = items[index];
            if (!display) continue;
            if (row >= count)
            {
                if (display.activeSelf) display.SetActive(false);
                continue;
            }

            int slot = row + rackGap;
            var piece = display.transform;
            if (row >= seated)
            {
                MoveRackItem(piece, index, rackFeedPath.LoadingDistance(rackPendingFirst + row - seated));
                if (!display.activeSelf) display.SetActive(true);
                continue;
            }
            float goal = rackFeedPath.SlotDistance(slot);
            if (!display.activeSelf || !slide) MoveRackItem(piece, index, goal);
            if (slide && Mathf.Abs(rackItemDistances[index] - goal) > .001f)
                rackMoves.Add((piece, index, rackItemDistances[index], goal));
            if (!display.activeSelf) display.SetActive(true);
        }
        rackAdvancing = closePickup && rackMoves.Count > 0 && isActiveAndEnabled;
        stagedDisplayIndex = RackFrontOccupied && rackGap == 0 && !rackAdvancing ? rackHead : -1;
        RefreshReadyCollider();
        if (rackMoves.Count > 0 && isActiveAndEnabled) rackMotion = StartCoroutine(SlideRackFeed());
        else
            foreach (var move in rackMoves) MoveRackItem(move.item, move.index, move.to);
    }

    Pose RackItemPose(float distance)
    {
        var turn = Quaternion.AngleAxis(rackFeedPath.YawAt(distance), Vector3.up);
        return new Pose(rackFeedFrame.position + rackFeedFrame.rotation * (rackFeedPath.PointAt(distance) + turn * rackItemOffset),
            rackFeedFrame.rotation * turn * rackItemRotation);
    }

    void MoveRackItem(Transform item, int index, float distance)
    {
        rackItemDistances[index] = distance;
        if (!item) return;
        var pose = RackItemPose(distance);
        item.SetPositionAndRotation(pose.position, pose.rotation);
    }

    void TryAdvanceRackIntake(float now)
    {
        if (!RackFeedEnabled || !isActiveAndEnabled || rackPendingCount == 0 || rackMotion != null ||
            readyReservation || rackIntakeHoldOwner || now < nextRackIntake)
            return;
        int seat = count - rackPendingCount;
        int index = (rackHead + seat) % items.Length;
        var item = items[index];
        if (!item) return;
        rackMoves.Add((item.transform, index, rackItemDistances[index], rackFeedPath.SlotDistance(seat)));
        rackIntaking = true;
        rackAdvancing = true;
        stagedDisplayIndex = -1;
        RefreshReadyCollider();
        rackMotion = StartCoroutine(SlideRackFeed());
    }

    IEnumerator SlideRackFeed()
    {
        // All moves run on changes to the queue. No idle scan or physics is used.
        float travel = 0f;
        float riderFrom = 0f, riderTo = 0f;
        bool crossing = false;
        foreach (var move in rackMoves)
        {
            travel = Mathf.Max(travel, Mathf.Abs(move.from - move.to));
            if (rackFeedPath.UsesShuttle && move.from > rackFeedPath.ShuttleOuter && move.to < rackFeedPath.ShuttleInner)
            {
                crossing = true;
                riderFrom = move.from;
                riderTo = move.to;
            }
        }
        float duration = Mathf.Max(.30f, travel / (crossing ? 1.8f : rackIntaking ? 4.1f : 2.6f));
        float previous = 0f;

        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            Advance(t);
            yield return null;
        }

        Advance(1f);
        if (crossing)
        {
            const float returnTime = .90f;
            for (float elapsed = 0f; elapsed < returnTime; elapsed += Time.deltaTime)
            {
                RackShuttleDistance = Mathf.SmoothStep(rackFeedPath.ShuttleInner, rackFeedPath.ShuttleOuter, elapsed / returnTime);
                yield return null;
            }
            RackShuttleDistance = rackFeedPath.ShuttleOuter;
        }
        rackMotion = null;
        rackMoves.Clear();
        if (rackIntaking)
        {
            rackPendingCount--;
            rackPendingFirst++;
            nextRackIntake = Time.time + .15f;
            rackIntaking = false;
        }
        rackAdvancing = false;
        stagedDisplayIndex = RackFrontOccupied && rackGap == 0 ? rackHead : -1;
        RefreshReadyCollider();

        void Advance(float t)
        {
            if (crossing)
            {
                float oldDistance = Mathf.LerpUnclamped(riderFrom, riderTo, previous);
                float newDistance = Mathf.LerpUnclamped(riderFrom, riderTo, t);
                RackShuttleDistance = Mathf.Clamp(newDistance, rackFeedPath.ShuttleInner, rackFeedPath.ShuttleOuter);
                RackShuttleBeltTravel += rackFeedPath.ShuttleRollerAdvance(oldDistance, newDistance);
            }
            RackBeltTravel += travel * (t - previous);
            previous = t;
            foreach (var move in rackMoves)
                MoveRackItem(move.item, move.index, t == 1f ? move.to : Mathf.LerpUnclamped(move.from, move.to, t));
        }
    }
}

/// <summary>Shared arc-length path for the visible conveyor strip and its moving stock.</summary>
internal sealed class RackFeedPath
{
    const float SweepStep = .025f;
    const float DefaultSeparation = .026f;
    internal const float DoorTurnRadius = .80f;
    internal const int MaxDoorDelivery = 3;
    readonly List<Vector3> points = new();
    readonly List<float> distances = new();
    readonly List<float> yaws = new();
    readonly List<float> slots = new();
    readonly List<float> loading = new();
    readonly float halfWidth, halfDepth, stockSeparation;

    public float Length => distances[distances.Count - 1];
    public float IntakeStraightStart { get; private set; }
    public int LoadingCount => loading.Count;
    float LastLoadingDistance => loading[LoadingCount - 1];
    public int SeatCount => slots.Count;
    public bool IsValid { get; }
    public bool UsesShuttle { get; }
    public float ShuttleLength { get; }
    public float ShuttleInner { get; }
    public float ShuttleOuter { get; }
    const float ShuttleSeam = .014f;
    public float InnerDeckEnd => ShuttleInner - ShuttleLength * .5f - ShuttleSeam;
    public float OuterDeckStart => ShuttleOuter + ShuttleLength * .5f + ShuttleSeam;

    public RackFeedPath(float side, float turnDepth, float endZ, Vector2 size, int capacity,
        float radius = DoorTurnRadius, bool rotateParts = true, int maxLoading = MaxDoorDelivery, float stockGap = 0f)
    {
        halfWidth = size.x * .5f;
        halfDepth = size.y * .5f;
        stockSeparation = Mathf.Max(DefaultSeparation, stockGap);
        Add(Vector3.zero);
        if (turnDepth <= .04f || endZ <= -turnDepth || radius <= 0f) return;
        Add(new Vector3(0f, 0f, -turnDepth));
        for (int i = 1; i <= 40; i++)
        {
            float angle = Mathf.PI * (i / 40f);
            Add(new Vector3(side * radius * (1f - Mathf.Cos(angle)), 0f, -turnDepth - radius * Mathf.Sin(angle)),
                rotateParts ? -side * angle * Mathf.Rad2Deg : 0f);
        }
        float turnEnd = Length;
        float laneX = 2f * radius;
        Add(new Vector3(side * laneX, 0f, endZ), rotateParts ? -side * 180f : 0f);
        IsValid = FitLoading(turnEnd, maxLoading);
        if (IsValid) FitSeats(capacity,
            SweepStep, turnDepth + .15f, turnDepth + .20f, turnDepth + .25f, turnDepth + .30f,
            turnEnd - .50f, turnEnd - .40f, turnEnd - .30f, turnEnd - .20f, turnEnd - .10f, turnEnd);
    }

    public RackFeedPath(float side, float shuttleDepth, float endZ, Vector2 size,
        float laneSpacing, float shuttleLength, float stockGap, int capacity, float forkEntryLength)
    {
        UsesShuttle = true;
        ShuttleLength = shuttleLength;
        halfWidth = size.x * .5f;
        halfDepth = size.y * .5f;
        stockSeparation = Mathf.Max(DefaultSeparation, stockGap);
        Add(Vector3.zero);
        if (capacity < 2 || shuttleDepth <= shuttleLength * .5f || laneSpacing < size.x + stockSeparation ||
            shuttleLength <= size.y || endZ + shuttleDepth < shuttleLength) return;

        Add(new Vector3(0f, 0f, -shuttleDepth));
        ShuttleInner = Length;
        Add(new Vector3(side * laneSpacing, 0f, -shuttleDepth));
        ShuttleOuter = Length;
        Add(new Vector3(side * laneSpacing, 0f, endZ));
        if (!FitLoading(OuterDeckStart, 1)) return;

        const float forkTipClearance = .024f;
        float pitch = size.y + stockSeparation + .05f;
        float firstOuter = OuterDeckStart + halfDepth + stockSeparation;
        float innerLimit = InnerDeckEnd - halfDepth - stockSeparation;
        float outerLimit = Length - forkEntryLength - forkTipClearance - halfDepth;
        IsValid = FitShuttleSeats(capacity, pitch, firstOuter, innerLimit, outerLimit);
    }

    bool FitShuttleSeats(int capacity, float pitch, float firstOuter, float innerLimit, float outerLimit)
    {
        var moving = new float[capacity - 1];
        // Keep each lane contiguous and try the splits from closest to balanced outward.
        // With one junction and no seat on it, one move at most can use the shuttle on each advance.
        var splits = new List<int>();
        for (int inner = 1; inner < capacity; inner++)
        {
            if ((inner - 1) * pitch <= innerLimit &&
                firstOuter + (capacity - inner - 1) * pitch <= outerLimit)
                splits.Add(inner);
        }
        splits.Sort((a, b) => Mathf.Abs(2 * a - capacity).CompareTo(Mathf.Abs(2 * b - capacity)));
        foreach (int inner in splits)
        {
            slots.Clear();
            for (int i = 0; i < inner; i++) slots.Add(i * pitch);
            for (int i = inner; i < capacity; i++) slots.Add(firstOuter + (i - inner) * pitch);
            if (!SafeAdvance(moving)) continue;
            bool replenishable = true;
            for (int i = 0; i < capacity; i++)
                if (!CanUnload(i, 1))
                {
                    replenishable = false;
                    break;
                }
            if (replenishable) return true;
        }
        slots.Clear();
        return false;
    }

    public float ShuttleRollerAdvance(float from, float to)
    {
        float reach = ShuttleLength * .5f + halfDepth;
        float board = Mathf.Clamp(from, ShuttleOuter, ShuttleOuter + reach) -
            Mathf.Clamp(to, ShuttleOuter, ShuttleOuter + reach);
        float discharge = Mathf.Clamp(from, ShuttleInner - reach, ShuttleInner) -
            Mathf.Clamp(to, ShuttleInner - reach, ShuttleInner);
        return board - discharge;
    }

    bool FitLoading(float straightStart, int maxLoading)
    {
        float outer = Length - Mathf.Max(.16f, halfDepth + .018f);
        float pitch = halfDepth * 2f + Mathf.Max(.084f, stockSeparation);
        for (int i = maxLoading - 1; i >= 0; i--)
        {
            float distance = outer - i * pitch;
            if (distance - halfDepth >= straightStart) loading.Add(distance);
        }
        if (LoadingCount == 0) return false;
        IntakeStraightStart = loading[0] - halfDepth;
        return true;
    }

    void FitSeats(int capacity, params float[] startingGaps)
    {
        // A tight turn can accept an early second panel yet block every later advance.
        // Try several starting gaps around the turn, then retain the fullest safe queue.
        var best = new List<float>();
        var positions = new float[capacity];
        foreach (float start in startingGaps)
        {
            slots.Clear();
            slots.Add(0f);
            for (float proposed = start; slots.Count < capacity; proposed += SweepStep)
            {
                float distance = Mathf.Min(proposed, LastLoadingDistance);
                int seat = slots.Count;
                if (SafeIntake(seat, distance, LoadingCount - 1))
                {
                    slots.Add(distance);
                    if (!SafeAdvance(positions)) slots.RemoveAt(seat);
                }
                if (distance >= LastLoadingDistance) break;
            }
            if (slots.Count > best.Count)
            {
                best.Clear();
                best.AddRange(slots);
            }
            if (best.Count == capacity) break;
        }
        slots.Clear();
        slots.AddRange(best);
    }

    bool SafeAdvance(float[] distance)
    {
        int movingCount = SeatCount - 1;
        float longest = 0f;
        for (int i = 0; i < movingCount; i++) longest = Mathf.Max(longest, slots[i + 1] - slots[i]);
        int samples = Mathf.Max(1, Mathf.CeilToInt(longest / SweepStep));
        for (int frame = 0; frame <= samples; frame++)
        {
            float t = frame / (float)samples;
            for (int i = 0; i < movingCount; i++) distance[i] = Mathf.Lerp(slots[i + 1], slots[i], t);
            for (int i = 0; i < movingCount; i++)
                for (int j = i + 1; j < movingCount; j++)
                    if (!Separated(distance[i], distance[j])) return false;
        }
        return true;
    }

    bool SafeIntake(int seat, float destination, int loadingIndex)
    {
        float from = loading[loadingIndex];
        if (destination > from) return false;
        for (int earlier = 0; earlier < seat; earlier++)
            if (!Separated(destination, slots[earlier])) return false;
        int steps = Mathf.Max(1, Mathf.CeilToInt((from - destination) / SweepStep));
        for (int i = 0; i < steps; i++)
        {
            float distance = Mathf.Lerp(from, destination, i / (float)steps);
            for (int earlier = 0; earlier < seat; earlier++)
                if (!Separated(distance, slots[earlier])) return false;
            for (int waiting = loadingIndex + 1; waiting < LoadingCount; waiting++)
                if (!Separated(distance, loading[waiting])) return false;
        }
        return true;
    }

    public bool CanUnload(int seated, int quantity)
    {
        int first = LoadingCount - quantity;
        if (quantity <= 0 || first < 0 || seated + quantity > SeatCount) return false;
        for (int i = 0; i < quantity; i++)
            if (!SafeIntake(seated + i, slots[seated + i], first + i)) return false;
        return true;
    }

    bool Separated(float a, float b)
    {
        var delta = PointAt(a) - PointAt(b);
        float first = YawAt(a) * Mathf.Deg2Rad;
        float second = YawAt(b) * Mathf.Deg2Rad;
        return Separated(delta, first, second, halfWidth, halfDepth, stockSeparation);
    }

    bool Separated(Vector3 delta, float first, float second, float otherHalfWidth, float otherHalfDepth, float separation)
    {
        if (Mathf.Abs(first) + Mathf.Abs(second) < .0001f)
            return Mathf.Abs(delta.x) >= halfWidth + otherHalfWidth + separation ||
                Mathf.Abs(delta.z) >= halfDepth + otherHalfDepth + separation;
        return Along(first) || Along(first + Mathf.PI * .5f) || Along(second) || Along(second + Mathf.PI * .5f);

        bool Along(float axis)
        {
            float distance = Mathf.Abs(delta.x * Mathf.Cos(axis) - delta.z * Mathf.Sin(axis));
            float extent = Mathf.Abs(Mathf.Cos(axis - first)) * halfWidth +
                Mathf.Abs(Mathf.Sin(axis - first)) * halfDepth +
                Mathf.Abs(Mathf.Cos(axis - second)) * otherHalfWidth +
                Mathf.Abs(Mathf.Sin(axis - second)) * otherHalfDepth;
            return distance >= extent + separation;
        }
    }

    public bool IntersectsStockSweep(Vector3 center, Vector3 extents)
    {
        int segments = Mathf.Max(1, Mathf.CeilToInt(LastLoadingDistance / SweepStep));
        for (int i = 0; i <= segments; i++)
        {
            float distance = LastLoadingDistance * i / segments;
            if (!Separated(PointAt(distance) - center, YawAt(distance) * Mathf.Deg2Rad,
                0f, extents.x, extents.z, DefaultSeparation))
                return true;
        }
        return false;
    }

    public bool FitsBetween(float first, float second)
    {
        float min = Mathf.Min(first, second), max = Mathf.Max(first, second);
        int segments = Mathf.Max(1, Mathf.CeilToInt(LastLoadingDistance / SweepStep));
        for (int i = 0; i <= segments; i++)
        {
            float distance = LastLoadingDistance * i / segments;
            float angle = YawAt(distance) * Mathf.Deg2Rad;
            float halfX = Mathf.Abs(Mathf.Cos(angle)) * halfWidth + Mathf.Abs(Mathf.Sin(angle)) * halfDepth;
            float x = PointAt(distance).x;
            if (x - halfX < min || x + halfX > max) return false;
        }
        return true;
    }

    void Add(Vector3 point, float yaw = 0f)
    {
        distances.Add(points.Count == 0 ? 0f : Length + Vector3.Distance(points[points.Count - 1], point));
        points.Add(point);
        yaws.Add(yaw);
    }

    public float SlotDistance(int index) => slots[index];
    public float LoadingDistance(int index) => loading[index];

    public float YawAt(float distance)
    {
        if (distance <= 0f) return yaws[0];
        if (distance >= Length) return yaws[yaws.Count - 1];
        int next = distances.BinarySearch(distance);
        if (next >= 0) return yaws[next];
        next = ~next;
        return Mathf.Lerp(yaws[next - 1], yaws[next],
            (distance - distances[next - 1]) / (distances[next] - distances[next - 1]));
    }

    public Vector3 PointAt(float distance)
    {
        if (distance <= 0f) return points[0];
        if (distance >= Length) return points[points.Count - 1];
        int next = distances.BinarySearch(distance);
        if (next >= 0) return points[next];
        next = ~next;
        float portion = (distance - distances[next - 1]) / (distances[next] - distances[next - 1]);
        return Vector3.LerpUnclamped(points[next - 1], points[next], portion);
    }

    public Vector3 DirectionAt(float distance) =>
        (PointAt(distance + .025f) - PointAt(distance - .025f)).normalized;
}

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Drives the local character through the same tool, stock, hold and strike actions as a player.</summary>
public sealed class FirstProductionAutoOperator : MonoBehaviour
{
    FirstProductionLoop loop;
    FactoryPlayerController actor;
    PlayerAssemblyInteractor hands;
    NavMeshPath path;
    readonly Vector3[] corners = new Vector3[64];
    bool previousFirstPerson;
    public string Failure { get; private set; }
    Vector3 Eye => actor.transform.position + Vector3.up * 1.62f;

    public void Begin(FirstProductionLoop owner)
    {
        if (actor != null) return;
        path ??= new NavMeshPath();
        loop = owner;
        actor = owner.player;
        hands = actor.interactor;
        previousFirstPerson = actor.FirstPerson;
        actor.SetFirstPerson(true);
        actor.AutoDriving = true;
        Failure = null;
    }

    public void Cancel()
    {
        if (actor == null) return;
        loop.AutoSprayTarget = null;
        loop.AutoSpraySurface = null;
        hands.AutoHolding = false;
        hands.AutoStrikePoint = null;
        hands.AutoStrikePart = null;
        hands.AdvanceHeldAttachment(false, 0);
        actor.AutoDriving = false;
        actor.AutoMove = Vector2.zero;
        actor.AutoMoveTarget = null;
        actor.AutoJump = false;
        actor.SetFirstPerson(previousFirstPerson);
        actor = null;
        hands = null;
        loop = null;
    }

    public void Face(Vector3 point)
    {
        Vector3 delta = point - Eye;
        if (delta.sqrMagnitude > .0001f) actor.AimAuto(delta);
    }

    public IEnumerator Approach(FirstProductionLoop owner, Vector3 destination, float range)
    {
        Begin(owner);
        Failure = null;
        yield return WalkTo(destination, range);
        if (Failure == null) Face(destination);
    }

    public IEnumerator WalkTo(Vector3 destination, float tolerance = .5f)
        => WalkTo(destination, tolerance, float.PositiveInfinity);

    IEnumerator WalkTo(Vector3 destination, float tolerance, float deadline)
    {
        actor.AutoMove = Vector2.zero;
        actor.AutoMoveTarget = null;
        Vector3 start = actor.transform.position;
        destination.y = start.y;
        if (FlatDistance(start, destination) <= tolerance) yield break;
        int n = 0;
        if (NavMesh.SamplePosition(start, out var a, 2.5f, NavMesh.AllAreas)
            && NavMesh.SamplePosition(destination, out var b, 1.6f, NavMesh.AllAreas)
            && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
            n = path.GetCornersNonAlloc(corners);

        for (int i = 1; i < n - 1; i++)
        {
            yield return WalkAisle(corners[i], .10f, deadline);
            if (Failure != null) yield break;
        }
        yield return WalkAisle(destination, tolerance, deadline);
    }

    // The baked path covers the factory architecture. Moving forklifts and stocked fixtures can
    // still occupy an aisle. Route the capsule around their current footprint before retrying.
    IEnumerator WalkAisle(Vector3 destination, float tolerance, float deadline)
    {
        for (int attempt=0; attempt<4; attempt++)
        {
            Failure=null;
            yield return WalkSegment(destination,tolerance,deadline);
            if (Failure == null || !float.IsPositiveInfinity(deadline)) yield break;
            Vector3 here = actor.transform.position;
            Vector3 direction = Vector3.ProjectOnPlane(destination-here,Vector3.up).normalized;
            var ray = new Ray(here+Vector3.up*.8f, direction);
            var hits = Physics.SphereCastAll(ray,.30f,2f,~((1<<2)|(1<<10)),QueryTriggerInteraction.Ignore);
            Collider obstacle = null;
            float first = float.PositiveInfinity;
            foreach (var hit in hits)
            {
                if (hit.collider.transform.IsChildOf(actor.transform) || hit.normal.y > .5f || hit.distance >= first) continue;
                first = hit.distance;
                obstacle = hit.collider;
            }
            if (!obstacle) yield break;
            Bounds box = obstacle.bounds;
            Vector3 low = box.min - Vector3.one * .58f, high = box.max + Vector3.one * .58f;
            bool alongX = Mathf.Abs(direction.x)>Mathf.Abs(direction.z);
            float near = alongX ? (direction.x>0?low.x:high.x) : (direction.z>0?low.z:high.z);
            float far = alongX ? (direction.x>0?high.x:low.x) : (direction.z>0?high.z:low.z);
            float side = alongX ? (here.z>box.center.z?high.z:low.z) : (here.x>box.center.x?high.x:low.x);
            if (attempt%2==1) side = alongX ? low.z+high.z-side : low.x+high.x-side;
            Vector3 entry = alongX ? new Vector3(near,here.y,side) : new Vector3(side,here.y,near);
            Vector3 exit = alongX ? new Vector3(far,here.y,side) : new Vector3(side,here.y,far);
            Failure=null;
            yield return WalkSegment(entry,.22f,deadline);
            if (Failure != null) continue;
            yield return WalkSegment(exit,.22f,deadline);
            if (Failure != null) continue;
        }
    }

    static float FlatDistance(Vector3 a, Vector3 b)
        => Vector3.ProjectOnPlane(a - b, Vector3.up).magnitude;

    IEnumerator WalkSegment(Vector3 destination, float tolerance, float deadline = float.PositiveInfinity)
    {
        float stalled = 0, best = float.PositiveInfinity;
        try
        {
            while (actor != null)
            {
                Vector3 heading = Vector3.ProjectOnPlane(destination - actor.transform.position, Vector3.up);
                float distance = heading.magnitude;
                if (distance <= tolerance) break;
                if (Time.time >= deadline)
                {
                    Failure = "세척 위치 이동 시간 초과";
                    break;
                }
                if (distance < best - .04f) { best = distance; stalled = 0f; }
                else stalled += Time.deltaTime;
                if (stalled > 2.2f)
                {
                    var hits = Physics.SphereCastAll(new Ray(actor.transform.position + Vector3.up * .8f, heading.normalized),
                        .30f, 2f, ~((1 << 2) | (1 << 10)), QueryTriggerInteraction.Ignore);
                    Collider nearest = null;
                    float distanceToObstacle = float.PositiveInfinity;
                    foreach (var hit in hits)
                        if (!hit.collider.transform.IsChildOf(actor.transform) && hit.normal.y <= .5f && hit.distance < distanceToObstacle)
                        { nearest = hit.collider; distanceToObstacle = hit.distance; }
                    Failure = "이동 경로 막힘 · 목적 " + destination.ToString("F1") + " · 현재 " +
                        actor.transform.position.ToString("F1") + " · 장애물 " + (nearest ? nearest.name : "확인 불가");
                    break;
                }
                actor.AimAuto(heading);
                actor.AutoMoveTarget = destination;
                actor.AutoMove = Vector2.up * Mathf.Clamp01((distance - tolerance * .45f) /
                    Mathf.Max(.15f, actor.settings.playerWalkSpeed * Time.deltaTime));
                yield return null;
            }
        }
        finally
        {
            if (actor != null) { actor.AutoMove = Vector2.zero; actor.AutoMoveTarget = null; }
        }
    }

    // Vehicles are dynamic obstacles and are not carved into the pedestrian navigation mesh.
    IEnumerator WalkBeside(CarController car, Vector3 goal, float tolerance, float deadline = float.PositiveInfinity)
    {
        Transform basis = car.transform;
        var trigger = car.GetComponent<BoxCollider>();
        float rx = trigger.size.x * .5f + .43f, rz = trigger.size.z * .5f + .43f;
        Vector3 a = basis.InverseTransformPoint(actor.transform.position);
        Vector3 b = basis.InverseTransformPoint(goal);
        a.y = b.y = 0;
        var box = new Bounds(Vector3.zero, new Vector3(rx * 2, 10, rz * 2));
        Vector3 Safe(Vector3 p)
        {
            if (Mathf.Abs(p.x) < rx && Mathf.Abs(p.z) < rz)
            {
                if (rx - Mathf.Abs(p.x) < rz - Mathf.Abs(p.z)) p.x = p.x >= 0 ? rx + .06f : -rx - .06f;
                else p.z = p.z >= 0 ? rz + .06f : -rz - .06f;
            }
            return p;
        }
        bool Crosses(Vector3 start, Vector3 end)
        {
            Vector3 delta = end - start;
            return delta.sqrMagnitude > .001f && box.IntersectRay(new Ray(start, delta.normalized), out float hit)
                && hit < delta.magnitude - .01f;
        }
        Vector3 sa = Safe(a), sb = Safe(b);
        if (sa != a)
        {
            yield return WalkTo(basis.TransformPoint(sa), .12f, deadline);
            if (Failure != null) yield break;
        }
        if (Crosses(sa, sb))
        {
            var ring = new[] {new Vector3(-rx-.15f,0,-rz-.15f),new Vector3(rx+.15f,0,-rz-.15f),
                new Vector3(rx+.15f,0,rz+.15f),new Vector3(-rx-.15f,0,rz+.15f)};
            float best = float.PositiveInfinity;
            int first = -1, last = -1;
            for (int i=0;i<4;i++) for (int j=0;j<4;j++)
            {
                if (Crosses(sa,ring[i]) || Crosses(ring[i],ring[j]) || Crosses(ring[j],sb)) continue;
                float length = Vector3.Distance(sa,ring[i])+Vector3.Distance(ring[i],ring[j])+Vector3.Distance(ring[j],sb);
                if (length < best) {best=length; first=i; last=j;}
            }
            if (first>=0)
            {
                yield return WalkTo(basis.TransformPoint(ring[first]), .19f, deadline);
                if (Failure != null) yield break;
                if (first!=last) yield return WalkTo(basis.TransformPoint(ring[last]), .19f, deadline);
                if (Failure != null) yield break;
            }
        }
        if (sb != b)
        {
            // A target inside the car is approached from the nearest capsule-clear edge.
            // Do not walk back into the chassis after reaching that safe position.
            yield return WalkTo(basis.TransformPoint(sb), Mathf.Min(.17f, tolerance), deadline);
            yield break;
        }
        yield return WalkTo(goal, tolerance, deadline);
    }

    public IEnumerator Wash(FirstProductionLoop owner, CarController car)
    {
        Begin(owner);
        Failure = null;
        var wash = car.GetComponent<VehicleWashSurface>();
        if (wash == null || !owner.SetWashTool(true)) { Failure = "분사건 준비 불가"; yield break; }
        loop.AutoSpraySurface = wash;
        wash.RefreshAutoApproaches(actor.GetComponent<CharacterController>());
        int cursor = 0, pass = 0, stalePasses = 0;
        const int stalePassLimit = 6;
        const int finishingStalePassLimit = 12;
        bool foundFinishingStand = false;
        Dictionary<int, List<(Vector3 feet, bool jump)>> finishingStands = null;
        List<Vector3> failedFinishingRoutes = null;
        float sweepCoverage = wash.Coverage;
        while (car && car.gameObject.activeInHierarchy && !wash.IsClean)
        {
            int sample = wash.NextDirtySample(cursor, out var point, out var stand, out bool jump);
            if (sample < 0) { Failure = "세척할 외판을 찾지 못했습니다"; break; }
            if (sample < cursor || cursor == wash.SampleCount)
            {
                pass++;
                stalePasses = wash.Coverage > sweepCoverage + .000001f ? 0 : stalePasses + 1;
                sweepCoverage = wash.Coverage;
                // A sweep may find a new physical approach without immediately
                // washing the patch. Keep searching while it finds new stances.
                bool continueFinishingSearch = foundFinishingStand && stalePasses < finishingStalePassLimit;
                foundFinishingStand = false;
                if (stalePasses >= stalePassLimit && !continueFinishingSearch)
                {
                    if (wash.TryFinishIsolatedWashTexel(sample)) break;
#if UNITY_EDITOR
                    string tried = finishingStands != null && finishingStands.TryGetValue(sample, out var attempted)
                        ? $" distinctStands={attempted.Count} lastStand={attempted[attempted.Count - 1].feet.ToString("F2")}"
                        : "";
                    Debug.LogWarning($"WASH_FINAL_RETRY sample={sample + 1}/{wash.SampleCount} " +
                        $"clean={wash.SampleWashAmount(sample):F3} coverage={wash.Coverage:F5} " +
                        $"target={point.ToString("F2")} preparedStand={stand.ToString("F2")} " +
                        $"actor={actor.transform.position.ToString("F2")} pass={pass}" + tried, this);
#endif
                    Failure = "외판 접근 및 분사 위치 확인 필요";
                    break;
                }
            }
            bool finishing = wash.Coverage >= .985f;
            List<(Vector3 feet, bool jump)> triedStands = null;
            loop.AutoSprayTarget = null;
            if (finishing)
            {
                finishingStands ??= new Dictionary<int, List<(Vector3 feet, bool jump)>>();
                failedFinishingRoutes ??= new List<Vector3>();
                if (!finishingStands.TryGetValue(sample, out triedStands))
                {
                    triedStands = new List<(Vector3 feet, bool jump)>(6);
                    finishingStands.Add(sample, triedStands);
                }
                Vector3 feet = actor.transform.position;
                if (wash.FinishingWashApproach(sample, feet, triedStands, failedFinishingRoutes, out stand, out jump))
                {
                    foundFinishingStand = true;
                    float distance = FlatDistance(feet, stand);
                    if (distance > .13f)
                    {
                        float deadline = Time.time + FinishWashWalkSeconds(distance);
                        yield return WalkBeside(car, stand, .13f, deadline);
                        // WalkBeside can stop outside a car envelope even if that
                        // resolves to a different spot than the requested stance.
                        if (Failure != null || FlatDistance(actor.transform.position, stand) > .22f)
                        {
                            failedFinishingRoutes.Add(stand);
                            jump = false;
                        }
                    }
                }
                else jump = (triedStands.Count & 1) != 0;
            }
            else
            {
                if (pass > 0 && wash.AlternateWashApproach(sample,pass,out var alternate,out bool needsJump))
                { stand = alternate; jump = needsJump; }
                yield return WalkBeside(car, stand, pass == 0 ? .20f : .32f);
            }
            bool standReached = Failure == null;
            // A hand-held jet can still reach from the nearest accessible point. Revisit the
            // patch from another angle on the next sweep if it remains dirty.
            Failure = null;
            Vector3 sprayFeet = actor.transform.position;
            float previousAmount = wash.SampleWashAmount(sample);
            yield return AimWashTarget(wash, sample, point, point, jump, UseShortWashProbe(pass, wash.Coverage));
            if (finishing)
            {
                // A partially washed cell has just proved this physical angle.
                // Repeat it while it keeps working before trying another route.
                for (int repeat = 0; repeat < 2; repeat++)
                {
                    float amount = wash.SampleWashAmount(sample);
                    if (amount >= 1f || amount <= previousAmount) break;
                    previousAmount = amount;
                    yield return AimWashTarget(wash, sample, point, point, jump, false);
                }
                if (wash.SampleWashAmount(sample) <= previousAmount) triedStands.Add((sprayFeet, jump));
            }
            // Keep spraying neighbouring parts of the same panel from the stance we
            // just reached. The regular pass still owns routing and stalled retries.
            if (!finishing && standReached && !jump && wash.SampleWashAmount(sample) > previousAmount)
            {
                int nearby = sample;
                for (int extra = 0; extra < 5 && !wash.IsClean; extra++)
                {
                    nearby = wash.NearbyDirtySample(actor.transform.position, Eye, point, nearby, out var nextPoint);
                    if (nearby < 0) break;
                    previousAmount = wash.SampleWashAmount(nearby);
                    yield return AimWashTarget(wash, nearby, point, nextPoint, false, UseShortWashProbe(pass, wash.Coverage));
                    point = nextPoint;
                    if (wash.SampleWashAmount(nearby) <= previousAmount) break;
                }
            }
            loop.AutoSprayTarget = null;
            cursor = sample + 1;
        }
        loop.AutoSprayTarget = null;
        loop.AutoSpraySurface = null;
    }

    static bool UseShortWashProbe(int pass, float coverage) => pass == 0 && coverage < .985f;
    static float FinishWashWalkSeconds(float distance) => Mathf.Clamp(.85f + distance * .46f, .85f, 3f);

    IEnumerator AimWashTarget(VehicleWashSurface wash, int sample, Vector3 aim, Vector3 target, bool jump, bool quickProbe)
    {
        if (jump) actor.AutoJump = true;
        float until = Time.time + (jump ? .96f : .55f);
        float lastChange = Time.time;
        float amount = wash.SampleWashAmount(sample);
        int aimedFrames = 0;
        while (Time.time < until && amount < 1f)
        {
            float current = wash.SampleWashAmount(sample);
            if (current >= 1f) break;
            if (current > amount)
            {
                amount = current;
                lastChange = Time.time;
            }
            if (aim != target)
            {
                aim = Vector3.MoveTowards(aim, target, 7f * Time.deltaTime);
                lastChange = Time.time;
            }
            else if (!jump && quickProbe && ++aimedFrames >= 4 && Time.time - lastChange >= .18f) break;
            Face(aim);
            loop.AutoSprayTarget = aim;
            yield return null;
        }
    }

    bool PickupStand(Bounds slot, out Vector3 stand)
    {
        Vector3 center = slot.center;
        stand = center;
        Vector3 here = actor.transform.position;
        if (!NavMesh.SamplePosition(here, out var start, 2.5f, NavMesh.AllAreas)) return false;
        float best = float.PositiveInfinity;
        for (int i = 0; i < 16; i++)
        {
            float angle = i * Mathf.PI / 8f;
            var candidate = center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * 1.35f;
            // Washing can finish mid-jump; search on the sampled walking surface.
            candidate.y = start.position.y;
            if (!NavMesh.SamplePosition(candidate, out var spot, .45f, NavMesh.AllAreas)) continue;
            var point = spot.position;
            if (Physics.CheckCapsule(point + Vector3.up * .36f, point + Vector3.up * 1.45f, .30f,
                ~((1 << 2) | (1 << 6) | (1 << 9) | (1 << 10)), QueryTriggerInteraction.Ignore)) continue;
            Vector3 reach = point + Vector3.up * 1.1f;
            Vector3 pickup = slot.ClosestPoint(reach);
            if (Vector3.Distance(reach,pickup) > hands.interactionRange ||
                !FactoryPlayerController.StaticInteractionPathClear(reach,pickup)) continue;
            if (!NavMesh.CalculatePath(start.position, point, NavMesh.AllAreas, path)
                || path.status != NavMeshPathStatus.PathComplete) continue;
            int n = path.GetCornersNonAlloc(corners);
            float distance = 0;
            for (int j = 1; j < n; j++) distance += Vector3.Distance(corners[j-1], corners[j]);
            if (distance >= best) continue;
            best = distance;
            stand = point;
        }
        return !float.IsPositiveInfinity(best);
    }

    const float EngineWaypointTolerance = .012f;

    // Offsets from the main factory's engine station in the vehicle's forward/right axes.
    // Use the service aisle between its guard openings and round the adjacent console.
    static readonly Vector2[] EngineServiceAisle =
    {
        new(-3.1945f, 1.45f),
        new(-1.4045f, 1.45f),
        new(-1.4045f, 4.45f),
        new(4.9555f, 4.45f),
        new(4.9555f, 3.586f),
        new(5.3555f, 3.078f)
    };

    IEnumerator WalkToEngine(CarController car, Transform station, Vector3 destination)
    {
        var walker = actor.GetComponent<CharacterController>();
        var here = actor.transform.position;
        destination.y = here.y;

        if (ClearSegment(here, destination))
        {
            yield return WalkSegment(destination, EngineWaypointTolerance);
            yield break;
        }

        var waypoints = new Vector3[EngineServiceAisle.Length + 1];
        for (int i = 0; i < EngineServiceAisle.Length; i++)
        {
            var offset = EngineServiceAisle[i];
            var point = station.position + car.transform.forward * offset.x + car.transform.right * offset.y;
            point.y = here.y;
            waypoints[i] = point;
        }
        waypoints[waypoints.Length - 1] = destination;

        // Check the complete route before moving. The live CharacterController
        // retains collision and stepping while following every leg.
        for (int i = 0; i < waypoints.Length; i++)
        {
            if (ClearSegment(i == 0 ? here : waypoints[i - 1], waypoints[i])) continue;
            Failure = "엔진 작업 통로 막힘 · 목적 " + waypoints[i].ToString("F1");
            yield break;
        }
        foreach (var waypoint in waypoints)
        {
            yield return WalkSegment(waypoint, EngineWaypointTolerance);
            if (Failure != null) yield break;
        }

        bool ClearSegment(Vector3 from, Vector3 to)
        {
            const int solids = (1 << 0) | (1 << CarBodyCollision.CarBodyLayer);
            float radius = walker.radius + EngineWaypointTolerance;
            var bottom = Vector3.up * (radius + Mathf.Max(.07f, walker.stepOffset - .02f));
            var top = Vector3.up * (walker.height - radius);
            if (Physics.CheckCapsule(to + bottom, to + top, radius, solids, QueryTriggerInteraction.Ignore))
                return false;
            var heading = to - from;
            float length = heading.magnitude;
            return length <= .001f || !Physics.CapsuleCast(from + bottom, from + top, radius,
                heading / length, length, solids, QueryTriggerInteraction.Ignore);
        }
    }

    public IEnumerator Work(FirstProductionLoop owner, CarController car, int index)
    {
        Begin(owner);
        Failure = null;
        var process = owner.progression.processes[index];
        var stacks = process.humanStation != null ? process.humanStation.partStacks : process.wheel?.humanPartStacks;
        owner.SetWashTool(false);
        var parts = car.GetComponentsInChildren<AssemblyPart>(true);
        foreach (var type in process.parts)
        foreach (var part in parts)
        {
            if (part.myType != type || part.IsAssembled) continue;
            PartStack stock = stacks == null ? null : System.Array.Find(stacks, s => s != null && s.partType == type);
            if (stock == null) { Failure = "대기 슬롯 없음 · " + PlayerAssemblyInteractor.PartLabel(type); yield break; }
            Vector3 side = Vector3.Dot(stock.ReadyBounds.center-car.transform.position,car.transform.right) >= 0 ? car.transform.right : -car.transform.right;
            if (!part.IsPlayerAttached && part.currentWork <= 0 && hands.HeldPart == null)
            {
                Vector3 center = stock.ReadyBounds.center;
                // Target the slot from the player's side. The bulk-stock collider often sits directly behind it.
                if (!PickupStand(stock.ReadyBounds, out var stand)) { Failure = "집기 슬롯 접근 통로 없음"; yield break; }
                yield return WalkTo(stand, .18f);
                if (Failure != null) yield break;
                Face(center);
                yield return new WaitForSeconds(.35f);
                if (!hands.TryTake(stock)) { Failure = "슬롯에서 집기 실패 · " + PlayerAssemblyInteractor.PartLabel(type); yield break; }
            }
            Vector3 target = hands.AttachmentAimPoint(part);
            Vector3 local = car.transform.InverseTransformPoint(target);
            if (Mathf.Abs(local.x) > .35f) side = local.x > 0 ? car.transform.right : -car.transform.right;
            if (Mathf.Abs(local.z)>1.8f && Mathf.Abs(local.x)<.6f) side = local.z > 0 ? car.transform.forward : -car.transform.forward;
            bool engine = type == PartType.Engine_22 && process.humanStation &&
                owner.gameObject.scene.name == FactoryStationCells.MainFactoryScene;
            if (engine) side = car.transform.forward;
            var approach = hands.AttachmentBounds(part).ClosestPoint(target + side * 5f) + side * .65f;
            if (engine) yield return WalkToEngine(car, process.humanStation.transform, approach);
            else yield return WalkBeside(car, approach, .32f);
            if (Failure != null && FlatDistance(actor.transform.position,target) > 1.65f) yield break;
            Failure = null;
            Face(target);
            yield return new WaitForSeconds(.32f);
            if (!part.IsPlayerAttached && part.currentWork <= 0)
            {
                hands.AutoHolding = true;
                if (!hands.TryAttach(car)) { hands.AutoHolding=false; Failure = "부착 위치 조준 실패 · " + PlayerAssemblyInteractor.PartLabel(type); yield break; }
                while (hands.IsAttaching) { Face(target); yield return null; }
                hands.AutoHolding = false;
                if (!part.IsPlayerAttached) { Failure = "부착 중단 · " + PlayerAssemblyInteractor.PartLabel(type); yield break; }
            }
            // Stand squarely at the exposed edge so both arm length and tool length can reach.
            target = hands.AttachmentAimPoint(part);
            var edge = hands.AttachmentBounds(part).ClosestPoint(target + side * 4f);
            yield return WalkSegment(edge + side * .45f - Vector3.Cross(Vector3.up,-side) * .15f, .065f);
            // The chassis may stop the capsule before the ideal stance. Try the physical swing
            // from the closest reachable point, then adjust along the body if it misses.
            Failure = null;
            int misses = 0;
            while (!part.IsAssembled && part.CanPlayerRepair)
            {
                float before = part.currentWork;
                if (hands.AimAtStrikeSurface(part, target, out var contact)) Face(contact);
                else Face(target);
                if (!hands.TrySwingHammer()) { Failure = "망치 사용 불가"; yield break; }
                while (hands.IsSwinging) yield return null;
                if (part.currentWork > before) misses = 0;
                else if (++misses >= 4) { Failure = "망치 접촉 실패 · " + PlayerAssemblyInteractor.PartLabel(type); yield break; }
                else
                {
                    // Probe alternate shoulder alignments on a broad panel before giving up.
                    float shift = misses % 2 == 0 ? -.16f : .16f;
                    Vector3 lateral = Vector3.Cross(Vector3.up,-side);
                    target = hands.AttachmentAimPoint(part) + lateral * shift;
                    yield return WalkSegment(edge + side * .43f + lateral * (shift-.15f), .075f);
                    Failure = null;
                }
            }
        }
    }

    public IEnumerator RequestCar(FirstProductionLoop owner)
    {
        Begin(owner);
        hands.AutoStrikePoint = null;
        hands.AutoStrikePart = null;
        Failure = null;
        owner.SetWashTool(false);
        int accepted = owner.spawner.TotalManualRequestsAccepted;
        int stamped = owner.AcceptedVehicles;
        var line = PrototypeLineController.Current;
        if (!line || !line.infeedConsole) { Failure = "차량 투입 콘솔 없음"; yield break; }
        var b = line.infeedConsole.bounds;
        Vector3 target = b.center;
        Vector3 near = target + Vector3.back * (b.extents.z + .13f) - Vector3.right * .15f;
        yield return WalkTo(near, .085f);
        if (Failure != null) yield break;
        target = line.infeedConsole.ClosestPoint(actor.transform.position + Vector3.up * 1.25f);
        hands.AutoStrikePoint = target;
        Face(target);
        yield return new WaitForSeconds(.35f);
        for (int i=0;i<3 && owner.spawner.TotalManualRequestsAccepted == accepted && owner.AcceptedVehicles == stamped && owner.spawner.PendingCount == 0;i++)
        {
            if (!hands.TrySwingHammer()) break;
            while (hands.IsSwinging) yield return null;
        }
        if (owner.spawner.TotalManualRequestsAccepted == accepted && owner.AcceptedVehicles == stamped && owner.spawner.PendingCount == 0) Failure = "차량 투입 콘솔 망치 접촉 실패";
    }
}

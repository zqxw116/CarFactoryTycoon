using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// A level world-space pivot keeps the registered FBX's import axes out of gameplay coordinates.
internal sealed class FactoryLiftRig
{
    public Transform Body { get; }
    public Transform Fork { get; }
    public float Floor => Body.position.y;
    public Vector3 Support => Fork.position;
    public int Trips { get; set; }
    readonly WheelVisual[] wheels;

    sealed class WheelVisual
    {
        public readonly Transform Pivot;
        public readonly Vector3 Position;
        public readonly bool Rear;
        readonly Quaternion rest;
        readonly Vector3 axle, up;
        readonly float radius;
        float roll;

        public WheelVisual(Transform body, Transform pivot, bool rear, float radius)
        {
            Pivot = pivot;
            Position = body.InverseTransformPoint(pivot.position);
            Rear = rear;
            this.radius = radius;
            rest = pivot.localRotation;
            axle = pivot.parent.InverseTransformDirection(body.right);
            up = pivot.parent.InverseTransformDirection(body.up);
        }

        public void Turn(float travel, float steering)
        {
            roll = Mathf.Repeat(roll + travel * Mathf.Rad2Deg / radius, 360f);
            Pivot.localRotation = Quaternion.AngleAxis(Rear ? steering : 0f, up)
                * Quaternion.AngleAxis(roll, axle) * rest;
        }
    }
    readonly Collider[] obstacles = new Collider[64];
    readonly RaycastHit[] groundHits = new RaycastHit[16];
    Transform cargo;
    bool cargoIsWarehouseBox;
    Bounds cargoBounds;
    string legacyObstruction;
    public string Obstruction { get => navigation != null ? navigation.Obstruction : legacyObstruction; private set => legacyObstruction=value; }
    public float Travelled { get; private set; }
    public float LastSteering { get; private set; }
    readonly Vector3 restFork;
    ForkliftRigNavigation navigation;
    ForkliftMastSupport mastSupport;
    bool legacyLiftReached;
    public float CurrentLiftHeight => Fork.localPosition.y-restFork.y;
    public bool LastLiftReached => navigation != null ? navigation.LastLiftReached : legacyLiftReached;
    public bool HasActivePath => navigation!=null && navigation.HasActivePath;
    public Vector3? CurrentDriveTarget => navigation!=null ? navigation.CurrentDriveTarget : null;
    public bool IsDocking => navigation!=null && navigation.IsDocking;
    public bool DriveReverse => navigation!=null && navigation.DriveReverse;
    public void ConfigureNavigation(ForkliftLaneNetwork network,ForkliftTrafficCoordinator traffic,int priority=0)
    {
        if(!network || !traffic)throw new System.ArgumentException("Lane network and traffic coordinator are required");
        navigation?.Dispose();
        if(mastSupport==null)
        {
            Renderer fixedMast=null,movingMast=null;
            foreach(var renderer in Body.GetComponentsInChildren<Renderer>(true))
            {
                if(!renderer || !renderer.enabled || !renderer.gameObject.activeInHierarchy)continue;
                if(renderer.name=="tripo_part_1" && !renderer.transform.IsChildOf(Fork))
                { if(fixedMast)throw new System.InvalidOperationException("Ambiguous fixed mast");fixedMast=renderer; }
                if(renderer.name=="tripo_part_8" && renderer.transform.IsChildOf(Fork))
                { if(movingMast)throw new System.InvalidOperationException("Ambiguous moving mast");movingMast=renderer; }
            }
            mastSupport=ForkliftMastSupport.Install(Body,Fork,fixedMast,movingMast,CurrentLiftHeight);
            mastSupport.SetHeight(CurrentLiftHeight);
        }
        navigation=new ForkliftRigNavigation(Body,Fork,frontAxle,restFork,()=>cargo,()=>cargo?cargoBounds:(Bounds?)null,()=>cargoIsWarehouseBox,()=>Floor,Move,network,traffic,priority,mastSupport);
        navigation.RefreshFootprint();
    }
    public ForkliftReachability EvaluateReachability(Vector3 target,bool reverse=false,Vector3? facing=null)
        => navigation!=null?navigation.EvaluateReachability(target,reverse,facing):ForkliftReachability.BlockedOrUnknown;
    internal ForkliftNavigationRuntime.PlanningRequest BeginReachability(Vector3 target, bool reverse, Vector3? facing)
        => navigation?.BeginReachability(target, reverse, facing);
    public bool EvaluateLiftClearance(float targetMeters) => navigation!=null && navigation.EvaluateLiftClearance(targetMeters);
    internal bool CanTransferAtRack(Vector3 approach, Vector3 dock, Vector3 facing, float lift, Collider pickup, out string obstruction)
    {
        obstruction = "Forklift rack navigation is unavailable";
        return navigation != null && navigation.CanTransferAtRack(approach, dock, facing, lift, pickup, out obstruction);
    }
    public bool TryClaimBay(Vector3 target,Vector3 facing)=>navigation!=null && navigation.TryClaimBay(target,facing);
    public void MarkBayArrived(Vector3 target){if(navigation!=null)navigation.MarkBayArrived(target);}
    public void ReleaseBayClaims(){if(navigation!=null)navigation.ReleaseBayClaims();}
    public void RetainBayClaim(Vector3 target){if(navigation!=null)navigation.RetainBayClaim(target);}
    public void SetPickupContact(Collider target) { if(navigation!=null)navigation.SetPickupContact(target); }
    public void SetProductionPickupAnchors(Vector3 road,Vector3 approach,Vector3 dock,Vector3 facing)
    { if(navigation!=null)navigation.SetProductionPickupAnchors(road,approach,dock,facing); }
    public IEnumerator DriveDock(Vector3 target,bool reverse,Vector3 facing)
    {
        if(navigation!=null){yield return navigation.Drive(target,reverse,facing,true);yield break;}
        yield return Drive(target,reverse,facing);
    }
    public void SetProductionReturnAnchors(Vector3 east,Vector3 road,Vector3 transition,Vector3 clear,Vector3 inside) { if(navigation!=null)navigation.SetProductionReturnAnchors(east,road,transition,clear,inside); }
    public void ClearProductionPickupAnchors() { if(navigation!=null)navigation.ClearProductionPickupAnchors(); }
    internal IEnumerator ReverseAisleExit(float spineX) => navigation.ReverseAisleExit(spineX);
    internal ForkliftNavigationRuntime.PlanningRequest PrepareAisleEgress(Vector3 target, Vector3 facing)
        => navigation.PrepareAisleEgress(target, facing);
    internal IEnumerator FollowAisleEgress(Vector3 target, Vector3 facing, ForkliftNavigationRuntime.PlanningRequest path)
        => navigation.Drive(target, false, facing, preparedPath: path);
    public void ClearPickupContact() { if(navigation!=null)navigation.ClearPickupContact(); }
    public void CancelDrive() { if(navigation!=null)navigation.CancelDrive(); }
    readonly NavMeshPath path = new NavMeshPath();
    readonly Vector3[] corners = new Vector3[96];
    readonly Vector3 frontAxle;
    const float Speed = 3.2f;
    const float Wheelbase = 1.83f;
    // Shared authored road datum: main factory floor and the external concrete aprons.
    // The visual model's Floor property is a different (higher) chassis pivot.
    const float DriveSurfaceHeight = -.41f;

    public FactoryLiftRig(Transform art, Transform model, Transform obstacle)
    {
        var parts = model.GetComponentsInChildren<Renderer>();
        var blades = new List<Renderer>(2);
        var tires = new List<Transform>(3);
        foreach (var part in parts)
        {
            if (part.name.Contains("Lift_mast_1A") || part.name.Contains("Lift_mast_1B")) blades.Add(part);
            if (part.name.Contains("Lift_tire_")) tires.Add(part.transform);
        }
        Vector3 center = (blades[0].bounds.center + blades[1].bounds.center) * .5f;
        Vector3 ahead = Vector3.ProjectOnPlane(center - model.position, Vector3.up).normalized;
        Body = new GameObject(model.name + "_Drive").transform;
        Body.SetParent(art, false);
        Body.SetPositionAndRotation(model.position, Quaternion.LookRotation(ahead));
        model.SetParent(Body, true);
        var carriage = new GameObject("ForkCarriage").transform;
        carriage.SetParent(Body, false);
        center.y = blades[0].bounds.min.y + .12f;
        carriage.position = center;
        // The exported receiving lift has separate blades, the supply lift has a common lift parent.
        foreach (var part in parts)
            if (part.name.Contains("Lift_mast_1") || part.name.Contains("Lift_mirror_2"))
                part.transform.SetParent(carriage, true);
        Fork = carriage;
        Fork.position += Vector3.up * (Floor + .14f - Fork.position.y);
        restFork = Fork.localPosition;
        // Keep the surveyed navigation datum at the legacy front axle. Its
        // single wheel marker still defines the axle centre for routing.
        float frontZ = 0f;
        int frontCount = 0;
        foreach (var tire in tires)
        {
            if (!tire.name.Contains("tire_F")) continue;
            frontZ += Body.InverseTransformPoint(tire.position).z;
            frontCount++;
        }
        frontAxle = new Vector3(0, 0, frontCount > 0 ? frontZ / frontCount : 0);
        wheels = BindWheels(model, tires);
        if (obstacle != null)
        {
            obstacle.SetParent(Body, true);
            var original = obstacle.GetComponent<BoxCollider>();
            Bounds physicalBody = default;
            bool hasBody = false;
            foreach (var renderer in Body.GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.transform.IsChildOf(Fork)) continue;
                var matrix = Body.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
                var bounds = renderer.localBounds;
                for (int i=0;i<8;i++)
                {
                    var corner = bounds.center + Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                    var point = matrix.MultiplyPoint3x4(corner);
                    if(!hasBody){physicalBody=new Bounds(point,Vector3.zero);hasBody=true;}else physicalBody.Encapsulate(point);
                }
            }
            if (original && hasBody)
            {
                // Preserve the oversized original; the replacement encloses every visible
                // chassis/mast renderer plus 5cm per side. Fork geometry is swept separately.
                original.enabled=false;
                var nav = obstacle.GetComponent<NavMeshObstacle>(); if(nav)nav.enabled=false;
                var proxy=new GameObject("ForkliftBodyCollider");proxy.layer=obstacle.gameObject.layer;proxy.transform.SetParent(Body,false);
                var box=proxy.AddComponent<BoxCollider>();box.center=physicalBody.center;box.size=physicalBody.size+Vector3.one*.10f;
            }
            else Debug.LogError("Forklift body proxy retained: visible body geometry missing");
        }
    }

    public IEnumerator Lift(float meters)
    {
        if(navigation!=null){yield return navigation.Lift(meters);yield break;}
        legacyLiftReached=false;
        Vector3 target = restFork + Vector3.up * meters;
        while ((Fork.localPosition - target).sqrMagnitude > .000001f)
        {
            Fork.localPosition = Vector3.MoveTowards(Fork.localPosition, target, Time.deltaTime * 1.5f);
            yield return null;
        }
        legacyLiftReached=true;
    }

    public void Carry(Transform item, Bounds localBounds, bool warehouseBox = false)
    {
        cargo = item;
        cargoIsWarehouseBox = item && warehouseBox;
        cargoBounds = localBounds;
        if(navigation!=null)navigation.ClearPickupContact();
    }

    public void ReleaseCargo() { cargo = null;cargoIsWarehouseBox=false;if(navigation!=null)navigation.RefreshFootprint(); }

    public IEnumerator Drive(Vector3 target, bool reverse = false, Vector3? facing = null)
    {
        if(navigation!=null){yield return navigation.Drive(target,reverse,facing);yield break;}
        target.y = Floor;
        Vector3 chord = Vector3.ProjectOnPlane(target - Body.position, Vector3.up);
        Vector3 heading = facing.HasValue ? Vector3.ProjectOnPlane(facing.Value, Vector3.up) : chord * (reverse ? -1f : 1f);
        if (heading.sqrMagnitude < .000001f) heading = Body.forward;
        heading.Normalize();
        var goalRotation = Quaternion.LookRotation(heading);
        if (chord.magnitude < .001f && Quaternion.Angle(Body.rotation, goalRotation) < .05f) yield break;

        float radius = cargo ? 3.2f : 1.8f;
        var start = RoutePose(Body.position, Body.rotation, reverse);
        var goal = RoutePose(target, goalRotation, reverse);
        var routes = FactoryLiftRouteSolver.Build(start, goal, radius);
        routes.AddRange(FactoryLiftRouteSolver.Build(start, goal, radius * 1.35f));
        routes.Sort((a, b) => a.Length.CompareTo(b.Length));
        // Bound the swept displacement of the furthest chassis/load corner, not only
        // the axle. The same samples validate planning and each running frame.
        float reach = frontAxle.magnitude + 2f;
        if (cargo != null)
            reach = Mathf.Max(reach, Vector3.Distance(Body.position, cargo.TransformPoint(cargoBounds.center))
                + Vector3.Scale(cargoBounds.extents, cargo.lossyScale).magnitude + frontAxle.magnitude);
        float sampleStep = .12f / (1f + reach / radius);
        FactoryLiftRouteSolver.Route route = null;
        float waiting = 0f;
        bool warned = false;
        while (route == null)
        {
            string reason = null;
            foreach (var candidate in routes)
            {
                bool clear = true;
                int count = Mathf.Max(1, Mathf.CeilToInt((float)candidate.Length / sampleStep));
                for (int i = 1; i <= count; i++)
                {
                    RoutePoint(candidate.Sample(candidate.Length * i / count), reverse, out var point, out var rotation);
                    if (!SupportedPose(point, rotation) || !ClearPose(point, rotation)) { clear = false; if (reason == null) reason = Obstruction; break; }
                }
                if (clear) { route = candidate; break; }
            }
            if (route != null) break;
            Obstruction = "회전 경로 대기 · " + (reason ?? "목표 위치/방향 확인 필요");
            waiting += .5f;
            if (!warned && waiting >= 5f)
            {
                Debug.LogWarning($"{Body.name}: {Obstruction}, 목표 {target}, 후진 {reverse}");
                warned = true;
            }
            yield return new WaitForSeconds(.5f);
        }

        double travelled = 0;
        waiting = 0f;
        warned = false;
        Obstruction = null;
        while (travelled < route.Length)
        {
            // Capping a long frame also keeps yaw below the signed-angle ambiguity.
            double nextDistance = System.Math.Min(route.Length, travelled + Mathf.Min(.5f, (cargo ? Speed * .7f : Speed) * Time.deltaTime));
            int count = Mathf.Max(1, Mathf.CeilToInt((float)(nextDistance - travelled) / sampleStep));
            bool clear = true;
            Vector3 next = Body.position;
            Quaternion rotation = Body.rotation;
            for (int i = 1; i <= count; i++)
            {
                RoutePoint(route.Sample(travelled + (nextDistance - travelled) * i / count), reverse, out next, out rotation);
                if (!SupportedPose(next, rotation) || !ClearPose(next, rotation)) { clear = false; break; }
            }
            if (!clear)
            {
                waiting += .2f;
                if (!warned && waiting >= 5f)
                {
                    Debug.LogWarning($"{Body.name}: 주행 통로 대기 · {Obstruction}, 목표 {target}");
                    warned = true;
                }
                yield return new WaitForSeconds(.2f);
                continue;
            }
            Obstruction = null;
            waiting = 0f;
            Move(next, rotation, reverse);
            travelled = nextDistance;
            yield return null;
        }
    }

    // Explicit general-road route: fixed front axle follows X, a tangent turn, then Z.
    // A missing/blocked path remains pending; callers must never treat it as arrival.
    public IEnumerator DriveAxis(Vector3 target, Vector3 facing)
    {
        if(navigation!=null){yield return navigation.Drive(target,false,facing);yield break;}
        target.y = Floor;
        var direction = Vector3.ProjectOnPlane(facing, Vector3.up).normalized;
        if (direction.sqrMagnitude < .99f) { Obstruction = "축 경로 목표 방향 없음"; while (true) yield return new WaitForSeconds(.5f); }
        var goalRotation = Quaternion.LookRotation(direction);
        var anchor = Body.TransformPoint(frontAxle);
        var goalAnchor = target + goalRotation * frontAxle;
        var start = new ForkliftAxisRoute.Pose(anchor.x, anchor.z, System.Math.Atan2(Body.forward.x, Body.forward.z));
        float radius = cargo ? 3.2f : 1.8f;
        var route = ForkliftAxisRoute.Build(start, goalAnchor.x, goalAnchor.z, radius);
        if (route != null)
        {
            var end = route.Sample(route.Length);
            var endDirection = new Vector3((float)System.Math.Sin(end.Heading), 0, (float)System.Math.Cos(end.Heading));
            if (Vector3.Angle(endDirection, direction) > .05f) route = null;
        }
        if (route == null) { Obstruction = "축 경로 없음 · 목표 위치/방향 확인"; while (true) yield return new WaitForSeconds(.5f); }

        float reach = frontAxle.magnitude + 2f;
        if (cargo != null)
            reach = Mathf.Max(reach, Vector3.Distance(Body.position, cargo.TransformPoint(cargoBounds.center))
                + Vector3.Scale(cargoBounds.extents, cargo.lossyScale).magnitude + frontAxle.magnitude);
        float sampleStep = .12f / (1f + reach / radius);
        bool warned = false; float waiting = 0f;
        while (true)
        {
            bool clear = true;
            int count = Mathf.Max(1, Mathf.CeilToInt((float)route.Length / sampleStep));
            for (int i = 1; i <= count; i++)
            {
                AxisPoint(route.Sample(route.Length * i / count), out var point, out var rotation);
                if (!SupportedPose(point, rotation) || !ClearPose(point, rotation)) { clear = false; break; }
            }
            if (clear) break;
            waiting += .5f; if (!warned && waiting >= 5f) { Debug.LogWarning($"{Body.name}: 축 경로 대기 · {Obstruction}, 목표 {target}"); warned = true; }
            yield return new WaitForSeconds(.5f);
        }
        double travelled = 0; waiting = 0; warned = false; Obstruction = null;
        while (travelled < route.Length)
        {
            double nextDistance = System.Math.Min(route.Length, travelled + Mathf.Min(.5f, (cargo ? Speed * .7f : Speed) * Time.deltaTime));
            int count = Mathf.Max(1, Mathf.CeilToInt((float)(nextDistance - travelled) / sampleStep));
            bool clear = true; Vector3 next = Body.position; Quaternion rotation = Body.rotation;
            for (int i = 1; i <= count; i++)
            {
                AxisPoint(route.Sample(travelled + (nextDistance - travelled) * i / count), out next, out rotation);
                if (!SupportedPose(next, rotation) || !ClearPose(next, rotation)) { clear = false; break; }
            }
            if (!clear)
            {
                waiting += .2f; if (!warned && waiting >= 5f) { Debug.LogWarning($"{Body.name}: 축 주행 대기 · {Obstruction}, 목표 {target}"); warned = true; }
                yield return new WaitForSeconds(.2f); continue;
            }
            Obstruction = null; waiting = 0; Move(next, rotation, false); travelled = nextDistance; yield return null;
        }
    }

    void AxisPoint(ForkliftAxisRoute.Pose pose, out Vector3 point, out Quaternion rotation)
    {
        rotation = Quaternion.Euler(0, (float)(pose.Heading * Mathf.Rad2Deg), 0);
        point = new Vector3((float)pose.X, Floor, (float)pose.Z) - rotation * frontAxle;
    }

    FactoryLiftRouteSolver.Pose RoutePose(Vector3 position, Quaternion rotation, bool reverse)
    {
        Vector3 axle = position + rotation * frontAxle;
        Vector3 forward = rotation * Vector3.forward * (reverse ? -1f : 1f);
        return new FactoryLiftRouteSolver.Pose(axle.x, axle.z, System.Math.Atan2(forward.z, forward.x));
    }

    void RoutePoint(FactoryLiftRouteSolver.Pose pose, bool reverse, out Vector3 point, out Quaternion rotation)
    {
        Vector3 forward = new Vector3((float)System.Math.Cos(pose.Heading), 0, (float)System.Math.Sin(pose.Heading));
        rotation = Quaternion.LookRotation(forward * (reverse ? -1f : 1f));
        point = new Vector3((float)pose.X, Floor, (float)pose.Z) - rotation * frontAxle;
    }

    bool SupportedPose(Vector3 point, Quaternion rotation)
    {
        // Check every tire's footprint, so a collision-free loop cannot drive off an apron.
        if (wheels.Length == 0) { Obstruction = "바퀴 지지점 없음"; return false; }
        foreach (var wheel in wheels)
        {
            Vector3 origin = point + rotation * wheel.Position;
            origin.y = DriveSurfaceHeight + .55f;
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits, .85f,
                ~((1 << 2) | (1 << 6) | (1 << 9)), QueryTriggerInteraction.Ignore);
            bool supported = false;
            for (int i = 0; i < count; i++)
            {
                var hit = groundHits[i];
                if (hit.transform.IsChildOf(Body) || (cargo != null && hit.transform.IsChildOf(cargo))) continue;
                if (hit.normal.y >= .85f && Mathf.Abs(hit.point.y - DriveSurfaceHeight) <= .25f)
                { supported = true; break; }
            }
            if (!supported) { Obstruction = "바퀴 아래 운행 노면 없음"; return false; }
        }
        return true;
    }

    WheelVisual[] BindWheels(Transform model, List<Transform> legacyTires)
    {
        var meshWheels = new MeshFilter[4];
        foreach (var mesh in model.GetComponentsInChildren<MeshFilter>())
        {
            if (!mesh.sharedMesh || !mesh.TryGetComponent<Renderer>(out var renderer) || !renderer.enabled) continue;
            int index;
            switch (mesh.name)
            {
                case "tripo_part_2": index = 0; break;
                case "tripo_part_3": index = 1; break;
                case "tripo_part_4": index = 2; break;
                case "tripo_part_6": index = 3; break;
                default: continue;
            }
            if (legacyTires.Contains(mesh.transform.parent)) meshWheels[index] = mesh;
        }

        // Older source models still use their original visible wheel transforms.
        if (System.Array.Exists(meshWheels, mesh => !mesh))
        {
            var legacy = new WheelVisual[legacyTires.Count];
            for (int i = 0; i < legacy.Length; i++)
            {
                var tire = legacyTires[i];
                bool rear = !tire.name.Contains("tire_F");
                legacy[i] = new WheelVisual(Body, tire, rear, rear ? .29f : .36f);
            }
            return legacy;
        }

        var visual = new WheelVisual[meshWheels.Length];
        for (int i = 0; i < visual.Length; i++)
        {
            var wheel = meshWheels[i];
            var bounds = wheel.sharedMesh.bounds;
            // In the optimized wheel meshes, local Y is the axle. Place a
            // chassis-aligned pivot at the measured tire centre before reparenting.
            var pivot = new GameObject("WheelPivot_" + wheel.name).transform;
            pivot.SetParent(Body, false);
            pivot.position = wheel.transform.TransformPoint(bounds.center);
            float radius = Mathf.Max(
                wheel.transform.TransformVector(Vector3.right * bounds.extents.x).magnitude,
                wheel.transform.TransformVector(Vector3.forward * bounds.extents.z).magnitude);
            wheel.transform.SetParent(pivot, true);
            visual[i] = new WheelVisual(Body, pivot, i >= 2, Mathf.Max(.01f, radius));
        }
        return visual;
    }

    void Move(Vector3 point, Quaternion rotation, bool reverse)
    {
        float distance = Vector3.Distance(Body.position, point);
        float direction = reverse ? -1f : 1f;
        float yaw = Vector3.SignedAngle(Body.forward, rotation * Vector3.forward, Vector3.up) * Mathf.Deg2Rad;
        float axleChord = Vector3.Distance(Body.TransformPoint(frontAxle), point + rotation * frontAxle);
        float axleTravel = Mathf.Abs(yaw) > .0001f ? axleChord * Mathf.Abs(yaw) / (2f * Mathf.Sin(Mathf.Abs(yaw) * .5f)) : axleChord;
        float curvature = yaw / Mathf.Max(.001f, axleTravel) * (reverse ? -1f : 1f);
        float steer = (float)ForkliftDriveMath.RearWheelDegreesForCurvature(curvature, Wheelbase);
        LastSteering = Mathf.Clamp(steer, -55f, 55f);
        foreach (var wheel in wheels)
        {
            var old = Body.TransformPoint(wheel.Position);
            var next = point + rotation * wheel.Position;
            wheel.Turn(Vector3.Distance(old, next) * direction, LastSteering);
        }
        Travelled += distance;
        Body.SetPositionAndRotation(point, rotation);
    }

    bool ClearPose(Vector3 position, Quaternion rotation)
    {
        // The lower chassis and mast use the supplied collision geometry. Fork blades enter below the dolly.
        if (!ClearBox(position + rotation * new Vector3(0, 1.15f, -.1f), new Vector3(.72f, .85f, 1.35f), rotation)) return false;
        if (cargo == null) return true;
        var local = Body.InverseTransformPoint(cargo.TransformPoint(cargoBounds.center));
        var relative = Quaternion.Inverse(Body.rotation) * cargo.rotation;
        var size = Vector3.Scale(cargoBounds.extents, cargo.lossyScale);
        return ClearBox(position + rotation * local, size, rotation * relative);
    }

    bool ClearBox(Vector3 center, Vector3 half, Quaternion rotation)
    {
        int count = Physics.OverlapBoxNonAlloc(center, half, obstacles, rotation, ~((1 << 2) | (1 << 6) | (1 << 9)), QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var hit = obstacles[i];
            if (hit.transform.IsChildOf(Body) || (cargo != null && hit.transform.IsChildOf(cargo))) continue;
            // Floor and low conveyor decks are below the loaded hull.
            if (hit.bounds.max.y <= Floor + .18f) continue;
            Obstruction = hit.name;
            return false;
        }
        return true;
    }

    public bool PlanAisle(Vector3 destination)
    {
        return NavMesh.SamplePosition(Body.position, out var from, 2f, NavMesh.AllAreas)
            && NavMesh.SamplePosition(destination, out var to, 1.6f, NavMesh.AllAreas)
            && NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path)
            && path.status == NavMeshPathStatus.PathComplete;
    }

    public IEnumerator DriveAisle(Vector3 destination, Vector3? facing = null, bool reverse = false)
    {
        while (!PlanAisle(destination)) { Obstruction = "통로 연결 대기"; yield return new WaitForSeconds(.25f); }
        int n = path.GetCornersNonAlloc(corners);
        // Round each navigation corner before it is reached, so headings never pivot while stopped.
        for (int i = 1; i < n - 1; i++)
        {
            var corner = corners[i]; corner.y = Floor;
            var after = corners[i + 1]; after.y = Floor;
            var incoming = corner - Body.position;
            var outgoing = after - corner;
            float trim = Mathf.Min(cargo ? 4.5f : 2f, Mathf.Min(incoming.magnitude, outgoing.magnitude) * .4f);
            if (trim < .05f) continue;
            var entry = corner - incoming.normalized * trim;
            var exit = corner + outgoing.normalized * trim;
            yield return Drive(entry, reverse, incoming.normalized * (reverse ? -1f : 1f));
            yield return Drive(exit, reverse, outgoing.normalized * (reverse ? -1f : 1f));
        }
        yield return Drive(destination, reverse, facing);
    }
}










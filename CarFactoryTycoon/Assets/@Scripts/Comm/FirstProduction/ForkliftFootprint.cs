using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Conservative 3D body, fork, and cargo boxes in the vehicle frame.</summary>
public sealed class ForkliftFootprint
{
    readonly Transform owner, cargo;
    readonly Collider pickupContact;
    readonly PhysicsScene physicsScene;
    readonly HashSet<Collider> floorColliders;
    readonly List<Bounds> boxes = new List<Bounds>();
    readonly List<float> liftFactor = new List<float>();
    readonly List<bool> bladeContact = new List<bool>();
    readonly Collider[] hits = new Collider[128];
    float maxRadius;
    Bounds planningBounds;
    Dictionary<Collider, bool> planPassThrough;

    // Classifications stay fixed within one planning slice. The overlap poses,
    // doors, pickup contact and lift checks stay live.
    internal void BeginPlanning()
    {
        planPassThrough ??= new Dictionary<Collider, bool>();
    }

    internal void EndPlanning() => planPassThrough = null;

    bool PassThrough(Collider hit, IReadOnlyList<Transform> planningFleet)
    {
        if (planPassThrough != null && planPassThrough.TryGetValue(hit, out bool pass)) return pass;
        bool ignored = floorColliders.Contains(hit) || hit.transform.IsChildOf(owner) ||
            (cargo && hit.transform.IsChildOf(cargo)) || hit.TryGetComponent<FactoryPlayerSafetyBarrier>(out _) ||
            (hit.isTrigger && hit.TryGetComponent<ForkliftNonBlockingSensor>(out _));
        if (!ignored && planningFleet != null)
        {
            var hitTransform = hit.transform;
            for (int i = 0; i < planningFleet.Count; i++)
            {
                var member = planningFleet[i];
                if (!member || !hitTransform.IsChildOf(member)) continue;
                ignored = true;
                break;
            }
        }
        if (planPassThrough != null) planPassThrough[hit] = ignored;
        return ignored;
    }

    void CacheFootprintBounds()
    {
        maxRadius = 0f;
        var minimum = Vector3.positiveInfinity;
        var maximum = Vector3.negativeInfinity;
        foreach (var box in boxes)
        {
            maxRadius = Mathf.Max(maxRadius, box.center.magnitude + box.extents.magnitude);
            var half = Vector3.Max(box.extents, Vector3.one * .005f);
            minimum = Vector3.Min(minimum, box.center - half);
            maximum = Vector3.Max(maximum, box.center + half);
        }
        planningBounds.SetMinMax(minimum, maximum);
    }
    public IReadOnlyList<Bounds> LocalBoxes => boxes;
    // Payload is the final box only when cargo exists; compare actual captured
    // owner-frame dimensions, not prefab names or untransformed mesh bounds.
    public bool CargoFitsWithinBody
    {
        get
        {
            if(!cargo || boxes.Count<2)return false;
            var body=boxes[0].size;var payload=boxes[boxes.Count-1].size;
            return payload.x<=body.x && payload.y<=body.y && payload.z<=body.z;
        }
    }

    public List<Bounds> WorldAabbs(Vector3 position, Quaternion rotation)
    {
        var result=new List<Bounds>(boxes.Count);
        var matrix = Matrix4x4.TRS(position, rotation, Vector3.one);
        foreach(var box in boxes)
        {
            Bounds world=new Bounds();bool has=false;
            Encapsulate(box,matrix,ref world,ref has);result.Add(world);
        }
        return result;
    }

    // Bound every intermediate corner, including rotation between drive samples.
    internal List<Bounds> WorldMotionSweepAabbs(Vector3 start, Quaternion startRotation,
        Vector3 end, Quaternion endRotation)
    {
        var sweep = WorldAabbs(start, startRotation);
        var destination = Matrix4x4.TRS(end, endRotation, Vector3.one);
        float turn = 2f * Mathf.Sin(Quaternion.Angle(startRotation, endRotation) * Mathf.Deg2Rad * .5f);
        for (int i = 0; i < sweep.Count; i++)
        {
            var bounds = sweep[i];
            bool initialized = true;
            Encapsulate(boxes[i], destination, ref bounds, ref initialized);
            bounds.Expand(2f * turn * (boxes[i].center.magnitude + boxes[i].extents.magnitude));
            sweep[i] = bounds;
        }
        return sweep;
    }

    internal void ShiftLift(float delta)
    {
        for (int i = 0; i < boxes.Count; i++)
        {
            var box = boxes[i];
            box.center += Vector3.up * (delta * liftFactor[i]);
            boxes[i] = box;
        }
        CacheFootprintBounds();
    }

    // Conservative world-space bounds cover the full vertical movement of fork and cargo.
    public List<Bounds> WorldLiftSweepAabbs(Vector3 position, Quaternion rotation, float deltaMeters)
    {
        var result = new List<Bounds>(boxes.Count);
        var matrix = Matrix4x4.TRS(position, rotation, Vector3.one);
        for (int i = 0; i < boxes.Count; i++)
        {
            Bounds world = new Bounds(); bool has = false;
            var box = boxes[i]; Encapsulate(box, matrix, ref world, ref has);
            if (liftFactor[i] != 0f) { box.center += Vector3.up * (deltaMeters*liftFactor[i]); Encapsulate(box, matrix, ref world, ref has); }
            world.Expand(.01f); result.Add(world);
        }
        return result;
    }
    ForkliftFootprint(Transform owner, Transform cargo, IEnumerable<Collider> explicitFloor, Collider pickupContact)
    {
        this.owner=owner;this.cargo=cargo;this.pickupContact=pickupContact;physicsScene=owner.gameObject.scene.GetPhysicsScene();
        floorColliders=new HashSet<Collider>(explicitFloor ?? Array.Empty<Collider>());
        foreach(var floor in floorColliders)if(!floor || !floor.GetComponent<ForkliftDrivableFloor>())throw new ArgumentException("Every exempt floor needs an explicit floor marker");
    }

    public static ForkliftFootprint Capture(Transform owner, Transform fork, Transform cargo, Bounds? cargoLocalBounds, IEnumerable<Collider> explicitFloor, Collider pickupContact = null)
    {
        if(!owner || !fork)throw new ArgumentException("Vehicle root and fork are required");
        if(!UnitScale(owner))throw new InvalidOperationException("Vehicle root must have unit world scale");
        if(Vector3.Dot(owner.up,Vector3.up)<.9999f)throw new InvalidOperationException("Vehicle root must remain level");
        var result=new ForkliftFootprint(owner,cargo,explicitFloor,pickupContact);
        Bounds bodyBounds=new Bounds();bool hasBody=false;
        var forkBoxes=new List<Bounds>();var forkBlades=new List<bool>();
        foreach(var r in owner.GetComponentsInChildren<Renderer>(true))
        {
            if(!r || !r.enabled || !r.gameObject.activeInHierarchy || (cargo && r.transform.IsChildOf(cargo)) || r.GetComponent<ForkliftMastRail>())continue;
            var local=r.localBounds;var matrix=owner.worldToLocalMatrix*r.transform.localToWorldMatrix;
            if(r.transform.IsChildOf(fork))
            {
                var partition=r.GetComponent<ForkliftForkGeometry>();
                if(partition && partition.IsValid(r))
                {
                    foreach(var item in partition.parts)
                    {
                        Bounds part=new Bounds();bool has=false;Encapsulate(item.localBounds,matrix,ref part,ref has);
                        if(has){forkBoxes.Add(part);forkBlades.Add(item.bladeOnly);}
                    }
                }
                else
                {
                    Bounds part=new Bounds();bool has=false;Encapsulate(local,matrix,ref part,ref has);
                    if(has){forkBoxes.Add(part);forkBlades.Add(false);}
                }
            }
            else Encapsulate(local,matrix,ref bodyBounds,ref hasBody);
        }
        foreach(var c in owner.GetComponentsInChildren<Collider>(true))
        {
            if(!c || !c.enabled || c.isTrigger || !c.gameObject.activeInHierarchy || (cargo && c.transform.IsChildOf(cargo)) || c.GetComponent<ForkliftMastRail>())continue;
            var box=c as BoxCollider;var mesh=c as MeshCollider;Bounds local;Matrix4x4 matrix;
            if(box){local=new Bounds(box.center,box.size);matrix=owner.worldToLocalMatrix*box.transform.localToWorldMatrix;}
            else if(mesh && mesh.sharedMesh){local=mesh.sharedMesh.bounds;matrix=owner.worldToLocalMatrix*mesh.transform.localToWorldMatrix;}
            else {local=c.bounds;matrix=owner.worldToLocalMatrix;}
            if(c.transform.IsChildOf(fork))
            {
                Bounds part=new Bounds();bool has=false;Encapsulate(local,matrix,ref part,ref has);
                if(has){forkBoxes.Add(part);forkBlades.Add(IsBlade(c.transform,fork));}
            }
            else Encapsulate(local,matrix,ref bodyBounds,ref hasBody);
        }
        if(!hasBody || forkBoxes.Count==0)throw new InvalidOperationException("Visible body or fork geometry missing; cannot plan safely");
        result.boxes.Add(bodyBounds);result.liftFactor.Add(0f);result.bladeContact.Add(false);
        for(int i=0;i<forkBoxes.Count;i++) {result.boxes.Add(forkBoxes[i]);result.liftFactor.Add(1f);result.bladeContact.Add(forkBlades[i]);}
        foreach(var rail in owner.GetComponentsInChildren<ForkliftMastRail>(true))
        {
            if(!rail || !rail.gameObject.activeInHierarchy)continue;
            var collider=rail.GetComponent<BoxCollider>();
            var renderer=rail.GetComponent<Renderer>();
            if(!collider || !collider.enabled || !renderer || !renderer.enabled)throw new InvalidOperationException("Mast rail geometry missing");
            Bounds part=new Bounds();bool has=false;
            Encapsulate(new Bounds(collider.center,collider.size),owner.worldToLocalMatrix*collider.transform.localToWorldMatrix,ref part,ref has);
            Encapsulate(renderer.localBounds,owner.worldToLocalMatrix*renderer.transform.localToWorldMatrix,ref part,ref has);
            if(!has)throw new InvalidOperationException("Mast rail bounds missing");
            result.boxes.Add(part);result.liftFactor.Add(.5f);result.bladeContact.Add(false);
        }
        if(cargo)
        {
            Bounds payload=new Bounds();bool hasPayload=false;
            if(cargoLocalBounds.HasValue)Encapsulate(cargoLocalBounds.Value,owner.worldToLocalMatrix*cargo.localToWorldMatrix,ref payload,ref hasPayload);
            else foreach(var r in cargo.GetComponentsInChildren<Renderer>(true))
                if(r && r.enabled && r.gameObject.activeInHierarchy)Encapsulate(r.localBounds,owner.worldToLocalMatrix*r.transform.localToWorldMatrix,ref payload,ref hasPayload);
            if(!hasPayload)throw new InvalidOperationException("Cargo bounds missing; cannot plan safely");
            result.boxes.Add(payload);result.liftFactor.Add(1f);result.bladeContact.Add(false);
        }
        result.CacheFootprintBounds();
        return result;
    }

    // Optimized part5 combines connected blade/carriage geometry under a misleading
    // disabled legacy blade parent. No renderer is contact-exempt until a measured
    // blade-only collider/geometry component has been explicitly identified.
    static bool IsBlade(Transform t,Transform fork) { return false; }
    static void Encapsulate(Bounds source, Matrix4x4 matrix, ref Bounds output, ref bool has)
    {
        for(int i=0;i<8;i++)
        {
            var point=source.center+Vector3.Scale(source.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
            point=matrix.MultiplyPoint3x4(point);if(!has){output=new Bounds(point,Vector3.zero);has=true;}else output.Encapsulate(point);
        }
    }

    static bool UnitScale(Transform t) => (t.lossyScale-Vector3.one).sqrMagnitude < .000001f;
    public bool ClearPose(Vector3 position, Quaternion rotation, float padding, out string obstruction, ISet<Collider> openableForPlanning = null, IReadOnlyList<Transform> dynamicFleetForPlanning = null)
    { return ClearPoseAtLift(position,rotation,padding,0,out obstruction,openableForPlanning,dynamicFleetForPlanning); }

    bool ClearPoseAtLift(Vector3 position, Quaternion rotation, float padding, float liftOffset, out string obstruction, ISet<Collider> openableForPlanning, IReadOnlyList<Transform> dynamicFleetForPlanning, bool risingCargo = false, float cargoStartMinY = float.NegativeInfinity)
    {
        obstruction=null;
        if(!owner || !UnitScale(owner)){obstruction="Vehicle root scale changed";return false;}
        if (planPassThrough != null && liftOffset == 0f && !risingCargo &&
            PlanningPoseIsClear(position, rotation, padding, openableForPlanning, dynamicFleetForPlanning))
            return true;
        for(int boxIndex=0;boxIndex<boxes.Count;boxIndex++)
        {
            var box=boxes[boxIndex];if(liftFactor[boxIndex]!=0f)box.center+=Vector3.up*(liftOffset*liftFactor[boxIndex]);
            var half=box.extents+Vector3.one*Mathf.Max(0,padding);
            half=Vector3.Max(half,Vector3.one*.005f);
            int count=physicsScene.OverlapBox(position+rotation*box.center,half,hits,rotation,~0,QueryTriggerInteraction.Collide);
            if(count>=hits.Length){obstruction="Collision query saturated";return false;}
            for(int i=0;i<count;i++)
            {
                var hit = hits[i];
                if (!hit) continue;
                if ((openableForPlanning != null && openableForPlanning.Contains(hit)) ||
                    PassThrough(hit, dynamicFleetForPlanning)) continue;
                // Only the cargo on a positive lift may separate from a collider wholly
                // below its original, uninflated world-space bottom. Body and fork never use this.
                if(risingCargo && cargo && boxIndex==boxes.Count-1 && hit.bounds.max.y<=cargoStartMinY+.0001f)continue;
                if(bladeContact[boxIndex] && pickupContact && hit==pickupContact)continue;
                obstruction=hit.name;return false;
            }
        }
        return true;
    }

    bool PlanningPoseIsClear(Vector3 position, Quaternion rotation, float padding, ISet<Collider> openable,
        IReadOnlyList<Transform> planningFleet)
    {
        if (boxes.Count < 2 || !(padding >= 0f && padding <= .25f) ||
            !(Mathf.Abs(Quaternion.Dot(rotation, rotation) - 1f) <= .000001f))
            return false;

        // The outer box shares the exact queries' local axes. Its clamped union plus
        // padding encloses every exact OBB, with extra room for world-space rounding.
        float rounding = Mathf.Max(1f, Mathf.Max(position.magnitude, maxRadius)) * .00001f;
        var center = position + rotation * planningBounds.center;
        var half = planningBounds.extents + Vector3.one * (padding + rounding);
        if (!(center.sqrMagnitude < float.PositiveInfinity && half.sqrMagnitude < float.PositiveInfinity))
            return false;

        int count = physicsScene.OverlapBox(center, half, hits, rotation, ~0, QueryTriggerInteraction.Collide);
        if (count >= hits.Length) return false;
        for (int i = 0; i < count; i++)
        {
            var hit = hits[i];
            if (hit && (openable == null || !openable.Contains(hit)) && !PassThrough(hit, planningFleet))
                return false;
        }
        return true;
    }

    // Conservative sweep: inflation bounds every corner's translation and rotation within each substep.
    public bool ClearMotion(Vector3 from, Quaternion fromRotation, Vector3 to, Quaternion toRotation, out string obstruction, ISet<Collider> openableForPlanning = null, IReadOnlyList<Transform> dynamicFleetForPlanning = null, bool preciseDock = false)
    {
        float largest = maxRadius;
        float angle=Quaternion.Angle(fromRotation,toRotation)*Mathf.Deg2Rad;
        float totalBound=Vector3.Distance(from,to)+2*largest*Mathf.Sin(angle*.5f);
        float maxSubstep=preciseDock ? .01f : .04f;
        float margin=preciseDock ? .0051f : .005f;
        int steps=Mathf.Max(1,Mathf.CeilToInt(totalBound/maxSubstep));
        for(int i=0;i<steps;i++)
        {
            float a=(float)i/steps,b=(float)(i+1)/steps;
            Vector3 p=Vector3.Lerp(from,to,a),q=Vector3.Lerp(from,to,b);
            Quaternion r=Quaternion.Slerp(fromRotation,toRotation,a),s=Quaternion.Slerp(fromRotation,toRotation,b);
            float segmentAngle=Quaternion.Angle(r,s)*Mathf.Deg2Rad;
            float padding=Vector3.Distance(p,q)+2*largest*Mathf.Sin(segmentAngle*.5f)+margin;
            if(!ClearPose(p,r,padding,out obstruction,openableForPlanning,dynamicFleetForPlanning))return false;
        }
        return ClearPose(to,toRotation,margin,out obstruction,openableForPlanning,dynamicFleetForPlanning);
    }

    /// <summary>Check body plus the entire fork and attached payload sweep before changing lift height.</summary>
    public bool ClearLift(Vector3 position, Quaternion rotation, float deltaMeters, out string obstruction)
    {
        int steps=Mathf.Max(1,Mathf.CeilToInt(Mathf.Abs(deltaMeters)/.04f));
        float padding=Mathf.Abs(deltaMeters)/steps+.005f;
        bool risingCargo=cargo && deltaMeters>0f;
        float cargoStartMinY=float.NegativeInfinity;
        if(risingCargo)
        {
            Bounds world=new Bounds();bool has=false;
            Encapsulate(boxes[boxes.Count-1],Matrix4x4.TRS(position,rotation,Vector3.one),ref world,ref has);
            if(!has){obstruction="Cargo bounds missing";return false;}
            cargoStartMinY=world.min.y;
        }
        for(int i=0;i<steps;i++)
            if(!ClearPoseAtLift(position,rotation,padding,deltaMeters*i/steps,out obstruction,null,null,risingCargo,cargoStartMinY))return false;
        return ClearPoseAtLift(position,rotation,.005f,deltaMeters,out obstruction,null,null,risingCargo,cargoStartMinY);
    }

    // The reservation remains held until every body/fork/payload box has left the exact corridor volume.
    public bool Occupies(Collider corridor, Vector3 position, Quaternion rotation, float padding=0f)
    {
        if(!corridor || !corridor.enabled || !corridor.gameObject.activeInHierarchy || !owner || !UnitScale(owner))return true;
        var matrix = Matrix4x4.TRS(position, rotation, Vector3.one);
        var corridorBounds = corridor.bounds;
        foreach(var box in boxes)
        {
            var half=Vector3.Max(box.extents+Vector3.one*Mathf.Max(0f,padding),Vector3.one*.005f);
            Vector3 center = position + rotation * box.center;
            if ((corridorBounds.ClosestPoint(center) - center).sqrMagnitude > half.sqrMagnitude + .0001f) continue;
            int count=physicsScene.OverlapBox(center,half,hits,rotation,~0,QueryTriggerInteraction.Collide);
            if(count>=hits.Length)return true;
            for(int i=0;i<count;i++)if(hits[i]==corridor)return true;
        }
        return false;
    }

    // Same conservative corner-motion bound and margins as ClearMotion.
    public bool OccupiesMotion(Collider corridor,Vector3 from,Quaternion fromRotation,Vector3 to,Quaternion toRotation,bool preciseDock=false)
    {
        // Fail closed before the broadphase, just as Occupies does.
        if(!corridor || !corridor.enabled || !corridor.gameObject.activeInHierarchy || !owner || !UnitScale(owner))return true;
        float largest = maxRadius;
        float angle=Quaternion.Angle(fromRotation,toRotation)*Mathf.Deg2Rad;
        float totalBound=Vector3.Distance(from,to)+2*largest*Mathf.Sin(angle*.5f);
        float maxSubstep=preciseDock?.01f:.04f, margin=preciseDock?.0051f:.005f;
        // A sphere of radius `largest` encloses every captured box under every
        // rotation. The centre moves along this segment; the extra term bounds
        // each substep's local-axis inflation in world space (sqrt(3) maximum).
        // Only an entirely disjoint volume may skip the original OBB queries.
        float radius=largest+1.732051f*(totalBound+margin)+.005f;
        var delta=to-from;
        var broad=new Bounds((from+to)*.5f,new Vector3(Mathf.Abs(delta.x),Mathf.Abs(delta.y),Mathf.Abs(delta.z))+Vector3.one*(2f*radius));
        if(!broad.Intersects(corridor.bounds))return false;
        int steps=Mathf.Max(1,Mathf.CeilToInt(totalBound/maxSubstep));
        for(int i=0;i<steps;i++)
        {
            float a=(float)i/steps,b=(float)(i+1)/steps;
            Vector3 p=Vector3.Lerp(from,to,a),q=Vector3.Lerp(from,to,b);
            Quaternion r=Quaternion.Slerp(fromRotation,toRotation,a),s=Quaternion.Slerp(fromRotation,toRotation,b);
            float segmentAngle=Quaternion.Angle(r,s)*Mathf.Deg2Rad;
            float padding=Vector3.Distance(p,q)+2*largest*Mathf.Sin(segmentAngle*.5f)+margin;
            if(Occupies(corridor,p,r,padding))return true;
        }
        return Occupies(corridor,to,toRotation,margin);
    }
}










using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public class RoboticArmIK : MonoBehaviour
{
    [System.Serializable]
    public class BasicJoint
    {
        public string jointName;
        public Transform bone;
        public Vector3 rotationAxis;

        [Header("모터 스펙 (도/초)")]
        public float baseSpeed = 180f; // 1초에 회전할 수 있는 최대 각도

        [Header("각도 제한 (Limits)")]
        public bool useLimits = false;
        public float minAngle = -45f;
        public float maxAngle = 45f;

        [Header("수평 유지 (Palletizing)")]
        public bool keepLevel = false;

        [HideInInspector] public Quaternion zeroRotation;
        [HideInInspector] public float currentAngle = 0f;
        [HideInInspector] public Vector3 initialLocalSky;
    }

    [Header("타겟 타입")]
    public PartType targetPartType;

    [Header("핵심 타겟")]
    public Transform target;
    public Transform endEffector;
    internal Transform SolverPivot { get; set; }
    Transform TrackingPoint => SolverPivot ? SolverPivot : endEffector;

    [Header("순수 관절 리스트")]
    public BasicJoint[] joints;

    [Header("타이쿤 시스템 (속도 보정)")]
    [Tooltip("유저 업그레이드 수치 (1.0 = 기본속도, 2.0 = 2배 빠름)")]
    public float trackingMultiplier = 1.0f;

    [Header("연산 설정")]
    [Range(1, 10)]
    public int iterations = 5;

    public void SetTarget(Transform _transform) => target = _transform;
    public void SetEndEffect(Transform _transform) => endEffector = _transform;

    /// <summary>
    /// 팔의 뿌리 위치(basePos)와 최대 도달 반경(maxReach)을 계산해 반환한다.
    /// maxReach = 관절 간 거리 합 + 마지막 관절→엔드이펙터 거리.
    /// 관절/엔드이펙터가 미설정이면 false.
    /// </summary>
    public bool TryGetReach(out Vector3 basePos, out float maxReach)
    {
        basePos = transform.position;
        maxReach = 0f;
        if (joints == null || joints.Length == 0 || endEffector == null || joints[0].bone == null)
            return false;

        float total = 0f;
        for (int i = 0; i < joints.Length - 1; i++)
            if (joints[i].bone != null && joints[i + 1].bone != null)
                total += Vector3.Distance(joints[i].bone.position, joints[i + 1].bone.position);
        total += Vector3.Distance(joints[joints.Length - 1].bone.position, endEffector.position);

        basePos = joints[0].bone.position;
        maxReach = total;
        return true;
    }

    [ContextMenu("★ [PM 추천] 순수 IK + 완벽 각도 제한 세팅")]
    public void AutoSetupBasic()
    {
        string[] targetNames = { "Rig_Arm_2", "Rig_Arm_3", "Rig_Arm_4", "Rig_Arm_5" };
        Vector3[] mechanicalAxes = { Vector3.up, Vector3.forward, Vector3.forward, Vector3.forward };

        bool[] useLimits = { false, true, true, true };
        float[] minAngles = { -360f, 0f, -150f, 130f };
        float[] maxAngles = { 360f, 90f, -50f, 180f };

        joints = new BasicJoint[4];
        Transform[] allChildren = GetComponentsInChildren<Transform>(true);

        for (int i = 0; i < targetNames.Length; i++)
        {
            foreach (Transform child in allChildren)
            {
                if (child.name == targetNames[i])
                {
                    joints[i] = new BasicJoint
                    {
                        jointName = child.name,
                        bone = child,
                        rotationAxis = mechanicalAxes[i],
                        baseSpeed = 150f, // 기본 모터 속도 세팅
                        useLimits = useLimits[i],
                        minAngle = minAngles[i],
                        maxAngle = maxAngles[i],
                        keepLevel = (child.name == "Rig_Arm_5")
                    };
                    break;
                }
            }
        }

        foreach (Transform child in allChildren)
        {
            if (child.name == "Rig_End") SetEndEffect(child);
            if (child.name == "IK Target") SetTarget(child); ;
        }

        Debug.Log("[RoboticArmIK] 각도 제한 및 모터 속도(Base Speed) 세팅이 완료되었습니다!");
    }

    private bool jointsInitialized = false; // Start()에서 zeroRotation 세팅 완료 여부 (시뮬레이션 가드)
    float[] restAngles, dockAngles;
    Vector3 dockGoal;
    float nextDockPlan;

    void Start()
    {
        restAngles=new float[joints.Length];
        int index=0;
        foreach (var joint in joints)
        {
            if (joint.bone != null)
            {
                Vector3 euler = joint.bone.localEulerAngles;
                float startAngle = 0f;

                if (Mathf.Abs(joint.rotationAxis.x) > 0.5f) startAngle = euler.x;
                else if (Mathf.Abs(joint.rotationAxis.y) > 0.5f) startAngle = euler.y;
                else if (Mathf.Abs(joint.rotationAxis.z) > 0.5f) startAngle = euler.z;

                if (startAngle > 180f) startAngle -= 360f;

                joint.currentAngle = startAngle;
                joint.zeroRotation = joint.bone.localRotation * Quaternion.Inverse(Quaternion.AngleAxis(startAngle, joint.rotationAxis));

                joint.initialLocalSky = joint.bone.InverseTransformDirection(Vector3.up);
                joint.initialLocalSky = Vector3.ProjectOnPlane(joint.initialLocalSky, joint.rotationAxis).normalized;
            }
            restAngles[index++]=joint.currentAngle;
        }
        jointsInitialized = true;
    }

    int solvedFrame = -1;
    Vector3 previousTarget;
    bool hasPreviousTarget;
    internal bool AuthoringPoseMode { get; set; }

    internal bool IsAtAuthoredPose(Vector3 targetAngles)
    {
        if (!jointsInitialized || joints.Length != 3) return false;
        for (int i = 0; i < 3; i++)
            if (Mathf.Abs(joints[i].currentAngle - targetAngles[i]) > .05f) return false;
        return true;
    }

    internal bool MoveToAuthoredPose(Vector3 targetAngles, float degreesPerSecond)
    {
        if (!jointsInitialized || joints.Length != 3) return false;
        if (solvedFrame == Time.frameCount) return IsAtAuthoredPose(targetAngles);
        solvedFrame = Time.frameCount;
        float seconds = 0f;
        for (int i = 0; i < 3; i++)
            seconds = Mathf.Max(seconds, Mathf.Abs(joints[i].currentAngle - targetAngles[i]) /
                Mathf.Min(degreesPerSecond, joints[i].baseSpeed));
        float step = seconds <= Time.deltaTime ? 1f : Time.deltaTime / seconds;
        for (int i = 0; i < 3; i++)
            SetJointAngle(i, Mathf.Lerp(joints[i].currentAngle, targetAngles[i], step));
        return step >= 1f;
    }

    internal Pose EvaluateAuthoredPose(Transform point, Vector3 angles)
    {
        var saved = new Vector3(joints[0].currentAngle, joints[1].currentAngle, joints[2].currentAngle);
        for (int i = 0; i < 3; i++) SetJointAngle(i, angles[i]);
        var pose = new Pose(point.position, point.rotation);
        for (int i = 0; i < 3; i++) SetJointAngle(i, saved[i]);
        return pose;
    }

    void LateUpdate() => TrackTargetNow();
    /// <summary>Evaluate before contact tests; LateUpdate cannot advance motors a second time.</summary>
    public void TrackTargetNow() => TrackTargetNow(1f);

    public void TrackTargetNow(float motorRate) => TrackTargetNow(motorRate,false);

    internal void TrackTargetNow(float motorRate,bool stableDock)
    {
        if(AuthoringPoseMode || !jointsInitialized || target==null || endEffector==null || joints.Length==0 || solvedFrame==Time.frameCount)return;
        solvedFrame=Time.frameCount;
        var destination=target.position;
        if(!hasPreviousTarget){previousTarget=destination;hasPreviousTarget=true;}
        if (!stableDock || (dockGoal-destination).sqrMagnitude>.0016f) dockAngles=null;
        if (dockAngles!=null)
        {
            for (int j=0;j<joints.Length;j++)
            {
                var joint=joints[j];
                SetJointAngle(j,Mathf.MoveTowards(joint.currentAngle,dockAngles[j],
                    joint.baseSpeed*trackingMultiplier*motorRate*Time.deltaTime));
            }
            previousTarget=destination;
            return;
        }
        float dt=Mathf.Max(0f,Time.deltaTime) * motorRate;
        int steps=Mathf.Clamp(Mathf.CeilToInt(dt/(1f/60f)),1,32);
        for(int i=1;i<=steps;i++)SolveStep(Vector3.Lerp(previousTarget,destination,(float)i/steps),dt/steps);
        if (stableDock && Time.time>=nextDockPlan && (destination-previousTarget).sqrMagnitude<.000025f &&
            (destination-TrackingPoint.position).sqrMagnitude>.0016f)
        {
            nextDockPlan=Time.time+1.25f;
            dockAngles=PlanDockBend(destination);
            dockGoal=destination;
        }
        previousTarget=destination;
    }
    void OnEnable(){solvedFrame=-1;hasPreviousTarget=false;dockAngles=null;nextDockPlan=0f;}

    void SetJointAngle(int index,float angle)
    {
        var joint=joints[index];
        joint.currentAngle=angle;
        if (joint.bone) joint.bone.localRotation=joint.zeroRotation*Quaternion.AngleAxis(angle,joint.rotationAxis);
    }

    // Alternate elbow bends are evaluated off-pose. Only the closest reachable
    // bend is returned, and the live arm approaches it at its real motor rates.
    float[] PlanDockBend(Vector3 goal)
    {
        var current=new float[joints.Length];
        for(int j=0;j<current.Length;j++) current[j]=joints[j].currentAngle;
        var proposed=new float[current.Length];
        float[] best=null;
        float lowestCost=float.PositiveInfinity;
        try
        {
            foreach (float bend in new[]{-1f,0f,.23f,.5f,.77f})
            {
                for(int j=0;j<joints.Length;j++)
                {
                    var joint=joints[j];
                    float seed=bend<0f?current[j]:restAngles[j];
                    if(bend>0f && j>0 && joint.useLimits && !joint.keepLevel)
                        seed=Mathf.Lerp(joint.minAngle,joint.maxAngle,j % 2==0?bend:1f-bend);
                    SetJointAngle(j,joint.useLimits?Mathf.Clamp(seed,joint.minAngle,joint.maxAngle):seed);
                }
                var foot=joints[0];
                if(foot.bone && !foot.useLimits)
                {
                    var arm=Vector3.ProjectOnPlane(foot.bone.InverseTransformPoint(TrackingPoint.position),foot.rotationAxis);
                    var wanted=Vector3.ProjectOnPlane(foot.bone.InverseTransformPoint(goal),foot.rotationAxis);
                    if(arm.sqrMagnitude>.001f && wanted.sqrMagnitude>.001f)
                        SetJointAngle(0,foot.currentAngle+Vector3.SignedAngle(arm,wanted,foot.rotationAxis));
                }
                for(int step=0;step<70;step++) SolveStep(goal,.045f);
                if((TrackingPoint.position-goal).sqrMagnitude>.000841f) continue;
                float cost=0f;
                for(int j=0;j<joints.Length;j++)
                {
                    var joint=joints[j];
                    float movement=joint.useLimits ? joint.currentAngle-current[j] : Mathf.DeltaAngle(current[j],joint.currentAngle);
                    proposed[j]=current[j]+movement;
                    cost+=Mathf.Abs(movement)/Mathf.Max(1f,joint.baseSpeed);
                }
                if(cost>=lowestCost) continue;
                lowestCost=cost;
                best??=new float[current.Length];
                System.Array.Copy(proposed,best,proposed.Length);
            }
        }
        finally
        {
            for(int j=0;j<current.Length;j++) SetJointAngle(j,current[j]);
        }
        return best;
    }


    /// <summary>
    /// CCD IK 1프레임 분량을 계산해 관절 트랜스폼에 적용한다.
    /// LateUpdate(실제 추적)와 SimulateTrajectory(미래 경로 시뮬레이션)가 공용으로 사용.
    /// </summary>
    public void SolveStep(Vector3 targetPos, float deltaTime)
    {
        for (int i = 0; i < iterations; i++)
        {
            for (int j = joints.Length - 1; j >= 0; j--)
            {
                BasicJoint joint = joints[j];
                Transform bone = joint.bone;
                Vector3 axis = joint.rotationAxis;

                if (bone == null) continue;

                // 이번 반복에서 이 관절이 회전할 수 있는 최대 각도
                // baseSpeed(초당 회전 속도) * trackingMultiplier(속도 보정 계수) * Time.deltaTime(프레임 시간) * iterations(반복 횟수만큼 나눠서 한 번의 회전량을 줄임)
                float maxStep = (joint.baseSpeed * trackingMultiplier * deltaTime) / iterations;

                // 수평 유지용 관절 처리
                if (joint.keepLevel)
                {
                    // 월드 기준 위쪽(Vector3.up)이 현재 bone의 로컬 기준으로 어느 방향인지 변환
                    Vector3 currentLocalSky = bone.InverseTransformDirection(Vector3.up);

                    // 회전축(axis) 방향 성분을 제거해서 axis에 수직인 평면 위의 방향만 남김
                    // 제어할 수 없는 방향을 제거하고, 이 관절이 실제로 회전해서 맞출 수 있는 방향만 남기는 코드
                    currentLocalSky = Vector3.ProjectOnPlane(currentLocalSky, axis).normalized;

                    // 투영 결과가 너무 작으면 방향 계산이 불안정하므로 제외
                    if (currentLocalSky.sqrMagnitude > 0.001f && joint.initialLocalSky.sqrMagnitude > 0.001f)
                    {
                        // 초기 수평 기준 방향과 현재 수평 방향의 차이 각도를 구함
                        // axis를 기준으로 시계/반시계 방향까지 포함해서 signed angle 계산
                        float angle = Vector3.SignedAngle(joint.initialLocalSky, currentLocalSky, axis);

                        // 한 프레임/한 반복에서 너무 많이 회전하지 않도록 속도 제한
                        angle = Mathf.Clamp(angle, -maxStep, maxStep);

                        // 제한된 보정 각도를 현재 관절 각도에 누적
                        joint.currentAngle += angle;

                        // 관절 각도 제한을 사용하는 경우 min/max 범위 안으로 제한
                        if (joint.useLimits)
                            joint.currentAngle = Mathf.Clamp(joint.currentAngle, joint.minAngle, joint.maxAngle);

                        // 초기 회전값을 기준으로 axis 방향 회전만 적용
                        bone.localRotation = joint.zeroRotation * Quaternion.AngleAxis(joint.currentAngle, axis);
                    }

                    // keepLevel 관절은 여기서 처리 끝
                    continue;
                }

                // 2. 일반 IK 추적 모드

                // endEffector와 target의 월드 위치를 현재 관절 bone 기준 로컬 위치로 변환
                Vector3 localEffector = bone.InverseTransformPoint(TrackingPoint.position);
                Vector3 localTarget = bone.InverseTransformPoint(targetPos);

                // 관절 회전축(axis) 방향 성분은 제거하고,
                // 이 관절이 실제로 회전해서 맞출 수 있는 평면 위 방향만 남김
                Vector3 projEffector = Vector3.ProjectOnPlane(localEffector, axis).normalized;
                Vector3 projTarget = Vector3.ProjectOnPlane(localTarget, axis).normalized;

                // 투영된 방향이 유효할 때만 각도 계산
                if (projEffector.sqrMagnitude > 0.001f && projTarget.sqrMagnitude > 0.001f)
                {
                    // 현재 endEffector 방향에서 target 방향으로 가기 위해
                    // axis 기준으로 몇 도 회전해야 하는지 계산
                    float angle = Vector3.SignedAngle(projEffector, projTarget, axis);

                    // 관절 제한이 있을 때,
                    // 최단 회전 방향이 제한 밖으로 나가면 반대 방향으로 돌아갈 수 있는지 확인
                    if (joint.useLimits)
                    {
                        float desired = joint.currentAngle + angle;

                        if (desired < joint.minAngle || desired > joint.maxAngle)
                        {
                            // 같은 목표 방향을 향하는 반대 회전 경로
                            float altAngle = angle > 0f ? angle - 360f : angle + 360f;
                            float altDesired = joint.currentAngle + altAngle;

                            // 반대 경로가 제한 범위 안이면 그 방향으로 회전
                            if (altDesired >= joint.minAngle && altDesired <= joint.maxAngle)
                                angle = altAngle;
                        }
                    }

                    // 이번 반복에서 회전 가능한 최대 각도만큼만 적용
                    angle = Mathf.Clamp(angle, -maxStep, maxStep);

                    // 현재 관절 각도에 회전량 누적
                    joint.currentAngle += angle;

                    // 최종 관절 각도를 제한 범위 안으로 보정
                    if (joint.useLimits)
                    {
                        joint.currentAngle = Mathf.Clamp(joint.currentAngle, joint.minAngle, joint.maxAngle);
                    }

                    // 초기 회전값 기준으로 axis 방향 currentAngle만큼 회전 적용
                    bone.localRotation = joint.zeroRotation * Quaternion.AngleAxis(joint.currentAngle, axis);
                }
            }
        }
    }

    /// <summary>
    /// 현재 자세에서 출발해 미래 프레임을 시뮬레이션하고 팔끝(endEffector) 경로를 path에 담는다.
    /// 실제 추적과 동일한 SolveStep을 관절 트랜스폼에 직접 돌린 뒤 원상복구하므로
    /// 속도 제한·리밋·keepLevel까지 포함한 '진짜 그리게 될 경로'가 나온다.
    /// targetAt(step) = 각 스텝의 타겟 위치(움직이는 가상 타겟 시뮬레이션용). 플레이 중에만 유효.
    /// </summary>
    public void SimulateTrajectory(System.Func<int, Vector3> targetAt, float deltaTime, int steps, List<Vector3> path)
    {
        path.Clear();
        if (!jointsInitialized || endEffector == null || joints == null || joints.Length == 0) return;

        // 관절 상태 스냅샷 (시뮬레이션이 실제 트랜스폼을 돌리므로 끝나면 복구)
        int n = joints.Length;
        float[] savedAngles = new float[n];
        Quaternion[] savedRots = new Quaternion[n];
        for (int i = 0; i < n; i++)
        {
            savedAngles[i] = joints[i].currentAngle;
            savedRots[i] = joints[i].bone != null ? joints[i].bone.localRotation : Quaternion.identity;
        }

        path.Add(endEffector.position);
        for (int s = 0; s < steps; s++)
        {
            SolveStep(targetAt(s), deltaTime);
            path.Add(endEffector.position);
        }

        // 원상복구
        for (int i = 0; i < n; i++)
        {
            joints[i].currentAngle = savedAngles[i];
            if (joints[i].bone != null) joints[i].bone.localRotation = savedRots[i];
        }
    }
    #if UNITY_EDITOR

    [SerializeField, Tooltip("Show detailed joint angle diagnostics while this arm is selected. Maximum reach is always shown on selection.")]
    private bool drawDebugGizmos;

    private void OnDrawGizmosSelected()
    {
        if (joints == null || joints.Length == 0 || endEffector == null) return;

        // 1. 전체 최대 사거리 계산 및 표시 (구체)
        if (!TryGetReach(out Vector3 basePos, out float totalLength)) return;

        // 최대 사거리 구체 그리기
        Gizmos.color = new Color(0, 1, 1, 0.2f); // 반투명한 사이언 색상
        Gizmos.DrawWireSphere(basePos, totalLength);

        if (!drawDebugGizmos) return;
        
        // 2. 각 관절별 가동 범위 표시 (Arc)
        foreach (var joint in joints)
        {
            if (joint.bone == null) continue;

            // 관절 위치에 작은 구체 표시
            Gizmos.color = Color.yellow;
            Gizmos.DrawSphere(joint.bone.position, 0.05f);

            if (joint.useLimits)
            {
                // 부모의 회전값을 고려한 월드 좌표 기준 축 계산
                Vector3 worldAxis = joint.bone.TransformDirection(joint.rotationAxis);
                
                // 가동 범위의 중심이 되는 '정면' 벡터 계산 (zeroRotation 기준)
                // 여기서는 간단하게 본의 Forward 방향을 기준으로 표시합니다.
                Vector3 forward = joint.bone.parent != null ? joint.bone.parent.forward : Vector3.forward;
                Vector3 fromVector = Quaternion.AngleAxis(joint.minAngle, worldAxis) * forward;

                Handles.color = new Color(1, 0.92f, 0.016f, 0.3f); // 노란색 호
                Handles.DrawSolidArc(
                    joint.bone.position, 
                    worldAxis, 
                    fromVector, 
                    joint.maxAngle - joint.minAngle, 
                    0.3f // 호의 반지름
                );

                // 최소/최대 각도 선 표시
                Handles.color = Color.red;
                Vector3 minVec = Quaternion.AngleAxis(joint.minAngle, worldAxis) * forward;
                Vector3 maxVec = Quaternion.AngleAxis(joint.maxAngle, worldAxis) * forward;
                Handles.DrawLine(joint.bone.position, joint.bone.position + minVec * 0.4f);
                Handles.DrawLine(joint.bone.position, joint.bone.position + maxVec * 0.4f);
            }
        }
    }
#endif
}

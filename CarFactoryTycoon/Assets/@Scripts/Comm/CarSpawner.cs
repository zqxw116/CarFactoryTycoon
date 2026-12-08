using UnityEngine;
using UnityEngine.Splines;
using Unity.Mathematics;
using System;

public class CarSpawner : MonoBehaviour
{
    public enum RequestFeedback { Idle, Accepted, Full, Blocked, Exiting }
    [Header("생성 설정")]
    public float spawnInterval = 15f;

    [Header("공정 라인(경로) 연결")]
    [Tooltip("비워두면 씬에서 'MainSpline' 이름의 오브젝트를 자동으로 찾습니다.")]
    public SplineContainer mainLineSpline;
    public float globalLineSpeed = 1.5f;

    [Header("기즈모 (차량 생성 위치 표시)")]
    [Tooltip("대략적인 차량 크기 (X=폭, Y=높이, Z=길이)")]
    public Vector3 carSize = new Vector3(2f, 1.5f, 4.5f);

    private const string MainSplineName = "MainSpline";
    private float timer = 0f;
    [Header("Prototype manual supply")]
    public bool manualInput;
    [Min(1)] public int queueCapacity = 5;
    [Min(0f)] public float manualPreparationSeconds = .8f;
    public int PendingCount { get; private set; }
    public int TotalManualRequestsAccepted { get; private set; }
    public RequestFeedback LastRequestFeedback { get; private set; }
    public event Action<RequestFeedback> RequestFeedbackChanged;
    private float preparationRemaining;
    internal FactoryV46Production v46;

    private void SetRequestFeedback(RequestFeedback value)
    {
        LastRequestFeedback = value;
        RequestFeedbackChanged?.Invoke(value);
    }

    public bool RequestVehicle() => QueueVehicle(true);

    public bool RequestAutomaticVehicle() => QueueVehicle(false);

    bool QueueVehicle(bool manual)
    {
        if (!manualInput || PrototypeDayCycle.SettlementOpen) return false;
        if (PendingCount >= Mathf.Max(1, queueCapacity))
        {
            if (manual) SetRequestFeedback(RequestFeedback.Full);
            return false;
        }
        PendingCount++;
        if (manual) TotalManualRequestsAccepted++;
        if (PendingCount == 1) preparationRemaining = Mathf.Max(0f, manualPreparationSeconds);
        SetRequestFeedback(RequestFeedback.Accepted);
        return true;
    }

    private float SpeedMultiplier =>
        UpgradeManager.Instance != null ? UpgradeManager.Instance.lineSpeedMultiplier : 1f;

    private void Awake()
    {
        ResolveSpline();
        timer = spawnInterval;
    }

    /// <summary>인스펙터에 연결돼 있지 않으면 씬에서 'MainSpline'을 찾는다.</summary>
    private void ResolveSpline()
    {
        if (mainLineSpline != null) return;

        GameObject go = GameObject.Find(MainSplineName);
        if (go != null) go.TryGetComponent(out mainLineSpline);

        if (mainLineSpline == null)
            Debug.LogWarning($"[CarSpawner] '{MainSplineName}' 스플라인을 찾지 못했습니다.");
    }

    private void Update()
    {
        if (PrototypeDayCycle.SettlementOpen) return;
        // 라인 속도 배율이 높을수록 생성도 빨라짐
        if (manualInput)
        {
            if (PendingCount > 0)
            {
                preparationRemaining -= Time.deltaTime;
                if (preparationRemaining <= 0f)
                {
                    if (SpawnCar())
                    {
                        PendingCount--;
                        preparationRemaining = PendingCount > 0 ? Mathf.Max(0f, manualPreparationSeconds) : 0f;
                        SetRequestFeedback(RequestFeedback.Exiting);
                    }
                    else SetRequestFeedback(RequestFeedback.Blocked);
                }
            }
            return;
        }
        timer += Time.deltaTime * SpeedMultiplier;

        if (timer >= spawnInterval)
        {
            // 스폰 실패(출발 자리에 차가 밀려 있음) 시 타이머를 유지 — 자리가 나면 즉시 스폰된다.
            // 큐가 스포너까지 차면 생산이 자연히 멈추는 것이 정체의 최종 비용.
            if (SpawnCar()) timer = 0f;
        }
    }

    /// <summary>차량을 스폰한다. 출발 지점이 정체로 막혀 있으면 스폰하지 않고 false를 반환.</summary>
    public bool SpawnCar()
    {
        if (mainLineSpline == null || CarPool.Instance == null) return false;

        // 스포너 위치에서 가장 가까운 스플라인 지점(진행도)을 출발점으로 사용
        if (v46 != null && v46.InfeedBusy) return false;
        float startProgress = v46 != null ? v46.IncomingProgress : GetNearestProgress();

        // 스폰 가드: 출발 지점 앞 minGap 안에 차량이 있으면 보류 (겹침 방지)
        if (LineTrafficManager.Instance != null && !LineTrafficManager.Instance.CanSpawnAt(startProgress))
            return false;

        CarController car = CarPool.Instance.Get();
        if (car == null) return false;

        car.SetPath(mainLineSpline, (manualInput ? globalLineSpeed : globalLineSpeed * SpeedMultiplier), startProgress);
        if(FirstProductionLoop.Current!=null&&FirstProductionLoop.Current.Owns(this))FirstProductionLoop.Current.Stamp(car);
        else if (ProductionProgression.Current != null) ProductionProgression.Current.Stamp(car);
        if (v46 != null) v46.Receive(car);
        return true;
    }

    /// <summary>스포너 위치에 가장 가까운 스플라인 위의 진행도(0~1)를 반환.</summary>
    private float GetNearestProgress()
    {
        // GetNearestPoint는 스플라인 로컬 좌표 기준이므로 월드 위치를 로컬로 변환
        float3 localPoint = mainLineSpline.transform.InverseTransformPoint(transform.position);
        SplineUtility.GetNearestPoint(mainLineSpline.Spline, localPoint, out _, out float t);
        return Mathf.Clamp01(t);
    }

    // 실제 출발 지점(스포너에서 가장 가까운 스플라인 점)에 차량 크기 박스로 표시.
    private void OnDrawGizmosSelected()
    {
        SplineContainer spline = mainLineSpline;
        if (spline == null)
        {
            GameObject go = GameObject.Find(MainSplineName);
            if (go != null) go.TryGetComponent(out spline);
        }

        Vector3 pos = transform.position;
        Quaternion rot = transform.rotation;

        if (spline != null)
        {
            float3 localPoint = spline.transform.InverseTransformPoint(transform.position);
            SplineUtility.GetNearestPoint(spline.Spline, localPoint, out _, out float t);
            spline.Evaluate(Mathf.Clamp01(t), out float3 wp, out float3 wt, out float3 wu);
            pos = (Vector3)wp;
            if (((Vector3)wt).sqrMagnitude > 0.0001f)
                rot = Quaternion.LookRotation((Vector3)wt, (Vector3)wu);

            // 스포너 → 실제 출발 지점 연결선
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(transform.position, pos);
        }

        Matrix4x4 old = Gizmos.matrix;
        Gizmos.matrix = Matrix4x4.TRS(pos + rot * new Vector3(0f, carSize.y * 0.5f, 0f), rot, Vector3.one);
        Gizmos.color = new Color(0f, 1f, 1f, 0.9f);
        Gizmos.DrawWireCube(Vector3.zero, carSize);
        Gizmos.matrix = old;
    }
}

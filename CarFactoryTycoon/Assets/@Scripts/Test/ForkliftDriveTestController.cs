using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Independent, level-ground forklift handling test; no factory transport or load simulation.</summary>
public sealed class ForkliftDriveTestController : MonoBehaviour
{
    public enum SteeringAxle { Rear, Front }
    public SteeringAxle steeringAxle = SteeringAxle.Rear;
    public Rigidbody body;
    public Transform frontLeft, frontRight, rearLeft, rearRight;
    public Camera followCamera;
    public Vector3 frontAxleLocal, rearAxleLocal;
    public Vector3 hullCenter = new Vector3(0, 1.1f, 0);
    public Vector3 hullHalfExtents = new Vector3(.78f, 1f, 1.65f);
    public float wheelbase = 1.83f, frontRadius = .36f, rearRadius = .29f;
    public float maxForward = 3.2f, maxReverse = 2.2f, acceleration = 2.3f, braking = 4f;
    public float maxSteering = 55f, steeringSpeed = 110f;
    public float cameraDistance = 8f, cameraHeight = 1.2f, lookSensitivity = .18f;
    float throttle, steerInput, speed, steer, frontRoll, rearRoll;
    float cameraYaw = 35f, cameraPitch = 22f;
    Vector3 startPosition;
    Quaternion startRotation;
    Quaternion[] wheelRest;
    bool blocked;
    [System.NonSerialized] public bool routeDriving;

    void Awake()
    {
        if (!body) body = GetComponent<Rigidbody>();
        startPosition = transform.position; startRotation = transform.rotation;
        wheelRest = new[] { frontLeft.localRotation, frontRight.localRotation, rearLeft.localRotation, rearRight.localRotation };
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
    }

    static bool GameFocused()
    {
#if UNITY_EDITOR
        return UnityEditor.EditorWindow.focusedWindow != null && UnityEditor.EditorWindow.focusedWindow.GetType().Name == "GameView";
#else
        return Application.isFocused;
#endif
    }

    void Update()
    {
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        var keyboard = Keyboard.current;
        if (!GameFocused() || keyboard == null) { throttle = steerInput = 0; return; }
        throttle = (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0);
        steerInput = (keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0);
        var route = GetComponent<ForkliftAxisTestDriver>();
        if (route && route.HasAutomation && (throttle != 0 || steerInput != 0 || keyboard.rKey.wasPressedThisFrame))
            route.Cancel("Manual control");
        if (keyboard.rKey.wasPressedThisFrame) ResetPose();
        var mouse = Mouse.current;
        if (mouse != null && mouse.rightButton.isPressed && FactoryPointerInside())
        {
            var delta = mouse.delta.ReadValue();
            cameraYaw += delta.x * lookSensitivity;
            cameraPitch = Mathf.Clamp(cameraPitch - delta.y * lookSensitivity, 8, 75);
        }
    }

    static bool FactoryPointerInside()
    {
#if UNITY_EDITOR
        return UnityEditor.EditorWindow.mouseOverWindow != null && UnityEditor.EditorWindow.mouseOverWindow.GetType().Name == "GameView";
#else
        if (Mouse.current == null) return false;
        var p = Mouse.current.position.ReadValue(); return p.x >= 0 && p.y >= 0 && p.x < Screen.width && p.y < Screen.height;
#endif
    }

    void FixedUpdate()
    {
        if (routeDriving) return;
        float dt = Time.fixedDeltaTime;
        float target = throttle > 0 ? maxForward : throttle < 0 ? -maxReverse : 0;
        float rate = throttle == 0 || (speed * target < 0) ? braking : acceleration;
        speed = Mathf.MoveTowards(speed, target, rate * dt);
        float targetWheelAngle = (float)ForkliftDriveMath.WheelSteeringDegrees(steerInput, maxSteering, steeringAxle == SteeringAxle.Rear);
        steer = Mathf.MoveTowards(steer, targetWheelAngle, steeringSpeed * dt);
        float distance = speed * dt;
        float yaw = (float)ForkliftDriveMath.YawRadians(distance, wheelbase, steer, steeringAxle == SteeringAxle.Rear) * Mathf.Rad2Deg;
        int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(distance) / .04f), Mathf.CeilToInt(Mathf.Abs(yaw) / 2f));
        Vector3 position = body.position; Quaternion rotation = body.rotation; float travelled = 0;
        blocked = false;
        for (int i = 0; i < steps; i++)
        {
            float stepDistance = distance / steps, stepYaw = yaw / steps;
            Vector3 fixedAxle = steeringAxle == SteeringAxle.Rear ? frontAxleLocal : rearAxleLocal;
            Vector3 anchor = position + rotation * fixedAxle;
            Quaternion nextRotation = Quaternion.AngleAxis(stepYaw, Vector3.up) * rotation;
            Vector3 nextAnchor = anchor + Quaternion.AngleAxis(stepYaw * .5f, Vector3.up) * (rotation * Vector3.forward) * stepDistance;
            Vector3 nextPosition = nextAnchor - nextRotation * fixedAxle;
            if (!ClearStep(position, rotation, nextPosition, nextRotation)) { blocked = true; speed = 0; break; }
            position = nextPosition; rotation = nextRotation; travelled += stepDistance;
        }
        body.MovePosition(position); body.MoveRotation(rotation);
        RotateWheels(travelled, steer);
    }

    void RotateWheels(float travelled, float wheelAngle)
    {
        frontRoll += travelled / Mathf.Max(.01f, frontRadius) * Mathf.Rad2Deg;
        rearRoll += travelled / Mathf.Max(.01f, rearRadius) * Mathf.Rad2Deg;
        SetWheel(frontLeft, wheelRest[0], steeringAxle == SteeringAxle.Front ? wheelAngle : 0, frontRoll);
        SetWheel(frontRight, wheelRest[1], steeringAxle == SteeringAxle.Front ? wheelAngle : 0, frontRoll);
        SetWheel(rearLeft, wheelRest[2], steeringAxle == SteeringAxle.Rear ? wheelAngle : 0, rearRoll);
        SetWheel(rearRight, wheelRest[3], steeringAxle == SteeringAxle.Rear ? wheelAngle : 0, rearRoll);
    }

    public bool ApplyRouteStep(Vector3 fromPosition, Quaternion fromRotation, Vector3 nextPosition, Quaternion nextRotation, float distance, float curvature)
    {
        float wheelAngle = (float)ForkliftDriveMath.RearWheelDegreesForCurvature(curvature, wheelbase);
        if (steeringAxle != SteeringAxle.Rear || Mathf.Abs(wheelAngle) > maxSteering + .01f || !ClearStep(fromPosition, fromRotation, nextPosition, nextRotation))
        { blocked = true; speed = 0; return false; }
        blocked = false; steer = wheelAngle; speed = distance / Mathf.Max(Time.fixedDeltaTime, .0001f);
        body.MovePosition(nextPosition); body.MoveRotation(nextRotation); RotateWheels(distance, wheelAngle); return true;
    }
    public void EndRoute() { routeDriving = false; speed = 0; steer = 0; RotateWheels(0,0); }

    void SetWheel(Transform wheel, Quaternion rest, float steering, float roll)
    { wheel.localRotation = Quaternion.AngleAxis(steering, Vector3.up) * Quaternion.AngleAxis(roll, Vector3.right) * rest; }

    bool ClearStep(Vector3 from, Quaternion fromRotation, Vector3 to, Quaternion toRotation)
    {
        var center = from + fromRotation * hullCenter;
        var nextCenter = to + toRotation * hullCenter;
        var delta = nextCenter - center;
        if (delta.sqrMagnitude > .00000001f)
            foreach (var hit in Physics.BoxCastAll(center, hullHalfExtents, delta.normalized, fromRotation, delta.magnitude, ~0, QueryTriggerInteraction.Ignore))
                if (IsObstacle(hit.collider)) return false;
        foreach (var hit in Physics.OverlapBox(nextCenter, hullHalfExtents, toRotation, ~0, QueryTriggerInteraction.Ignore))
            if (IsObstacle(hit)) return false;
        return true;
    }

    bool IsObstacle(Collider hit) => hit && !hit.transform.IsChildOf(transform) && hit.bounds.max.y > startPosition.y + .12f;

    void ResetPose()
    {
        speed = steer = frontRoll = rearRoll = 0; blocked = false;
        body.position = startPosition; body.rotation = startRotation;
        Physics.SyncTransforms();
    }

    void LateUpdate()
    {
        if (!followCamera) return;
        var look = Quaternion.Euler(cameraPitch, cameraYaw, 0);
        Vector3 focus = transform.position + Vector3.up * cameraHeight;
        followCamera.transform.SetPositionAndRotation(focus - look * Vector3.forward * cameraDistance, look);
    }

    void OnGUI()
    {
        GUI.Box(new Rect(12, 12, 320, 100), "Forklift drive test");
        GUI.Label(new Rect(24, 37, 300, 22), "W/S: forward / reverse    A/D: steer");
        GUI.Label(new Rect(24, 59, 300, 22), "Right mouse: look    R: reset");
        GUI.Label(new Rect(24, 81, 300, 22), string.Format("Speed {0:0.0} m/s   Wheel {1:0}°{2}", speed, steer, blocked ? "   BLOCKED" : ""));
    }

    void OnDisable() { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
}

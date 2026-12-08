using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

/// <summary>An independent output camera. The operator's Cinemachine and aiming transforms keep updating.</summary>
[DefaultExecutionOrder(500)]
public sealed class FirstProductionAutoCamera : MonoBehaviour
{
    FirstProductionAutoRun run;
    FactoryPlayerController player;
    Camera source, observer;
    bool sourceEnabled, bodyRevealed, listenerEnabled;
    AudioListener sourceListener;
    Vector3 framingCenter;
    bool framed;
    bool overview;

    public void Follow(FirstProductionAutoRun session, FactoryPlayerController actor)
    {
        run = session;
        player = actor;
        overview = session.IsScenario;
        source = actor.viewCamera;
        if (source == null) { enabled = false; return; }
        var output = new GameObject("ProcessAutoCamera");
        output.SetActive(false);
        output.transform.SetParent(transform, false);
        observer = output.AddComponent<Camera>();
        observer.CopyFrom(source);
        observer.enabled = true;
        observer.orthographic = false;
        observer.fieldOfView = 46f;
        observer.targetTexture = null;
        if (source.TryGetComponent<UniversalAdditionalCameraData>(out var pipeline))
        {
            var data = observer.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = pipeline.renderPostProcessing;
            data.volumeLayerMask = pipeline.volumeLayerMask;
            data.antialiasing = pipeline.antialiasing;
            data.renderShadows = pipeline.renderShadows;
        }
        output.tag = source.tag;
        sourceEnabled = source.enabled;
        source.enabled = false;
        sourceListener = source.GetComponent<AudioListener>();
        listenerEnabled = sourceListener != null && sourceListener.enabled;
        if (listenerEnabled)
        {
            sourceListener.enabled = false;
            output.AddComponent<AudioListener>();
        }
        RenderPipelineManager.beginCameraRendering += RevealOperator;
        RenderPipelineManager.endCameraRendering += RestoreOperator;
        Frame();
        output.SetActive(true);
    }

    void LateUpdate()
    {
        if (run == null || !run.Running || player == null)
        {
            enabled = false;
            Destroy(this);
            return;
        }
        if (run.IsScenario && Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame)
        {
            overview = !overview;
            framed = false;
        }
        Frame();
    }

    void Frame()
    {
        if (overview)
        {
            var position = new Vector3(35.5f, 7.8f, 5.7f);
            var targetPoint = new Vector3(47f, 1.8f, 24.7f);
            observer.orthographic = true;
            observer.orthographicSize = 11.5f;
            observer.transform.SetPositionAndRotation(position, Quaternion.LookRotation(targetPoint - position));
            return;
        }
        observer.orthographic = false;
        observer.fieldOfView = 46f;
        var target = run.Focus;
        Vector3 action = target != null && target.gameObject.activeInHierarchy ? target.position : player.transform.position;
        var actor = player.transform.position;
        // Keep an operator working beside a vehicle in shot without dragging the frame back across the factory.
        if ((actor - action).sqrMagnitude < 36f) action = Vector3.Lerp(action, actor, .32f);
        action += Vector3.up * .85f;
        if (!framed || Vector3.SqrMagnitude(action - framingCenter) > 225f)
            framingCenter = action;
        else
            framingCenter = Vector3.Lerp(framingCenter, action, 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime));
        framed = true;
        // The v29 roof cuts away for high cameras. Keep vehicles framed even outside the dispatch door.
        Vector3 offset = new Vector3(4f, 12.4f, -6f);
        observer.transform.SetPositionAndRotation(framingCenter + offset, Quaternion.LookRotation(-offset));
    }

    void RevealOperator(ScriptableRenderContext context, Camera camera)
    {
        if (camera != observer || player == null || !player.FirstPerson || player.MapMode) return;
        player.SetFirstPersonBodyHidden(false);
        bodyRevealed = true;
    }

    void RestoreOperator(ScriptableRenderContext context, Camera camera)
    {
        if (camera != observer) return;
        RestoreBody();
    }

    void RestoreBody()
    {
        if (bodyRevealed && player != null) player.SetFirstPersonBodyHidden(player.FirstPerson && !player.MapMode);
        bodyRevealed = false;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= RevealOperator;
        RenderPipelineManager.endCameraRendering -= RestoreOperator;
        RestoreBody();
        if (observer != null)
        {
            observer.gameObject.SetActive(false);
            Destroy(observer.gameObject);
            if (source != null) source.enabled = sourceEnabled;
            if (sourceListener != null) sourceListener.enabled = listenerEnabled;
        }
    }
}

using UnityEngine;
using UnityEngine.Rendering;
using System;
using System.Collections.Generic;

/// <summary>Scene-authored presentation for the main factory. The production loop owns the floor, line and progression.</summary>
[ExecuteAlways]
public sealed class FactoryInteriorArt : MonoBehaviour
{
    public FactoryExpansion building;
    public Transform dispatchDoor;
    public GameObject[] rows;
    public GameObject waterBooth, driveFrame, driveDeck, scanner, intermediateScanner;
    public Renderer[] cutaway;
    public float cutawayHeight = 11f;
    bool hidden;

    void OnEnable()
    {
        FactoryProcessGuards.Install(this);
        RenderPipelineManager.beginCameraRendering += BeginCamera;
        RenderPipelineManager.endCameraRendering += EndCamera;
        if (Application.isPlaying && building != null)
        {
            FactoryDispatchShutter.Install(this);
            building.BoundsChanged += ShowOpenedRows;
            ShowOpenedRows(building.ActiveBounds);
        }
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeginCamera;
        RenderPipelineManager.endCameraRendering -= EndCamera;
        if (building != null) building.BoundsChanged -= ShowOpenedRows;
        SetCutaway(false);
        FactoryProcessGuards.Restore(this);
    }

    void BeginCamera(ScriptableRenderContext context, Camera camera)
    {
        if (camera.cameraType == CameraType.Preview || camera.cameraType == CameraType.Reflection) return;
        SetCutaway(camera.transform.position.y > cutawayHeight && camera.transform.forward.y < -.2f);
    }

    void EndCamera(ScriptableRenderContext context, Camera camera) => SetCutaway(false);

    void SetCutaway(bool value)
    {
        if (hidden == value || cutaway == null) return;
        hidden = value;
        foreach (var renderer in cutaway)
            if (renderer != null) renderer.forceRenderingOff = value;
    }

    void ShowOpenedRows(Bounds bounds)
    {
        if (building.progression == null || building.progression.processes.Length == 0) return;
        int index = Mathf.Clamp(building.VisiblePrefix - 1, 0, building.progression.processes.Length - 1);
        int unlockedRow = building.progression.processes[index].row;
        for (int i = 0; i < rows.Length; i++)
            if (rows[i] != null) rows[i].SetActive(i <= unlockedRow);
        FactoryProcessGuards.Install(this);
        bool fullLine = index == building.progression.processes.Length - 1;
        if (TryGetComponent<FactoryV46Production>(out var v46) && v46.finishing)
            v46.finishing.SetActive(fullLine);
        foreach (var fixture in new[] {waterBooth, driveFrame, driveDeck, scanner})
            if (fixture != null) fixture.SetActive(fullLine);
    }

    // The source models face west along Blender row five. Place their authored center
    // on the live spline and retain the exact geometry transform relative to that center.
    public Transform PlaceInspection(GameObject group, Vector3 sourceCenter, Transform station)
    {
        if (group == null) return null;
        var tangent = Vector3.ProjectOnPlane(station.forward, Vector3.up).normalized;
        var basis = Quaternion.AngleAxis(Vector3.SignedAngle(Vector3.left,tangent,Vector3.up),Vector3.up);
        var t = group.transform;
        t.SetPositionAndRotation(station.position + Vector3.down * .405f + basis * (t.position - sourceCenter), basis * t.rotation);
        group.SetActive(true);
        return t;
    }

    Transform[] tread;
    Vector3[] treadPositions;
    Quaternion[] treadRotations;
    Transform treadSpace;
    float pitch, phase, direction;

    public void PrepareTread(Transform deck, Transform station)
    {
        var indices=new SortedDictionary<int,Transform>();
        foreach(var part in deck.GetComponentsInChildren<Transform>(true))
        {
            const string name="Moving_tread";
            if(!part.name.StartsWith(name,StringComparison.Ordinal) || part.GetComponent<MeshFilter>()==null) continue;
            string suffix=part.name.Substring(name.Length).TrimStart('.', '_');
            int dot=suffix.IndexOf('.');
            if(dot>=0)suffix=suffix.Substring(0,dot);
            int id=int.TryParse(suffix,out int n)?n:0;
            indices[id]=part;
        }
        if(indices.Count<4)return;
        treadSpace=deck;
        tread=new List<Transform>(indices.Values).ToArray();
        treadPositions=new Vector3[tread.Length];
        treadRotations=new Quaternion[tread.Length];
        int highest=0;
        for(int i=0;i<tread.Length;i++)
        {
            treadPositions[i]=deck.InverseTransformPoint(tread[i].position);
            treadRotations[i]=Quaternion.Inverse(deck.rotation)*tread[i].rotation;
            if(tread[i].position.y>tread[highest].position.y)highest=i;
        }
        Vector3 topStep=tread[(highest+1)%tread.Length].position-tread[highest].position;
        pitch=Mathf.Max(.1f,topStep.magnitude);
        // The upper belt runs back underneath the wheels as the car faces forward.
        direction=Vector3.Dot(topStep,station.forward)>0f?-1f:1f;
    }

    public void AdvanceTread(float lift)
    {
        if(tread==null || lift<=0f)return;
        phase=Mathf.Repeat(phase+direction*Time.deltaTime*5f*lift/pitch,tread.Length);
        int offset=Mathf.FloorToInt(phase);
        float fraction=phase-offset;
        for(int i=0;i<tread.Length;i++)
        {
            int a=(i+offset)%tread.Length,b=(a+1)%tread.Length;
            tread[i].SetPositionAndRotation(treadSpace.TransformPoint(Vector3.Lerp(treadPositions[a],treadPositions[b],fraction)),
                treadSpace.rotation*Quaternion.Slerp(treadRotations[a],treadRotations[b],fraction));
        }
    }
}

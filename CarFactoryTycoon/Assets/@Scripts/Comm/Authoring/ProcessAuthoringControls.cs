using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Compact authoring dock for the process test scene.</summary>
[DefaultExecutionOrder(300)]
public sealed class ProcessAuthoringControls : MonoBehaviour
{
    const string ResourcePath = "ProcessAuthoring/";
    ProcessAuthoringPreview preview;
    Font interfaceFont;
    VisualElement dock;
    ScrollView panel;
    Label title;
    VisualElement tools;
    Button visibility;
    Button toolsToggle;
    DropdownField process;
    DropdownField vehicle;
    Button worker;
    Button robot;
    Button run;
    Button pause;
    Button stop;
    Button repeat;
    Button retry;
    Button resetStock;
    Button idle;
    Button slower;
    Button faster;
    Label speed;
    Label status;
    Label results;
#if UNITY_EDITOR
    Button forkliftDispatch;
    Label forkliftStatus;
#endif
    bool shown = true;
    bool toolsShown;
    int completed = -1, failed = -1;
    float lastSpeed = -1;

    void Start()
    {
        preview = GetComponent<ProcessAuthoringPreview>();
        var settings = Resources.Load<PanelSettings>(ResourcePath + "Panel");
        var styles = Resources.Load<StyleSheet>(ResourcePath + "Controls");
        if (!preview || !preview.enabled || !settings || !styles)
            return;

        HideFactoryHud<ProductionGrowthUI>();
        HideFactoryHud<FuelUpgradeUI>();
        var document = gameObject.AddComponent<UIDocument>();
        document.panelSettings = settings;
        var root = document.rootVisualElement;
        root.pickingMode = PickingMode.Ignore;
        root.AddToClassList("authoring-ui");
        root.styleSheets.Add(styles);
        interfaceFont = Font.CreateDynamicFontFromOSFont(
            new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Arial" }, 16);
        if (interfaceFont)
            root.style.unityFontDefinition = FontDefinition.FromFont(interfaceFont);

        var viewport = new VisualElement { name = "authoring-viewport", pickingMode = PickingMode.Ignore };
        viewport.StretchToParentSize();
        root.Add(viewport);

        var rail = AddContainer(root, "authoring-left-rail");
        BuildVehicleChoice(AddContainer(rail, "authoring-vehicle-dock", "authoring-vehicle-dock", PickingMode.Position));
        dock = AddContainer(rail, "authoring-dock", "authoring-dock", PickingMode.Position);
        var header = AddContainer(dock, "authoring-header");
        title = AddLabel(header, "공정 테스트", "authoring-title");
        visibility = AddButton(header, "접기", TogglePanel, "authoring-visibility");
        visibility.name = "authoring-toggle";
        visibility.tooltip = "공정 조작 접기";

        panel = new ScrollView
        {
            name = "authoring-controls",
            horizontalScrollerVisibility = ScrollerVisibility.Hidden
        };
        panel.AddToClassList("authoring-body");
        dock.Add(panel);

        BuildNavigation();
        BuildPlayback();
        AddContainer(panel, "authoring-edit-tools", "authoring-edit-tools");
        AddContainer(panel, "authoring-placement-host", "authoring-placement-host");
        AddContainer(panel, "authoring-details-host", "authoring-details-host");
        BuildPlaybackOptions();

        Refresh();
    }

    void BuildNavigation()
    {
        var navigation = AddContainer(panel, "authoring-navigation");

        var profile = preview.progression.authoringProfile;
        var names = new List<string>();
        foreach (var item in profile.processes)
            names.Add(item.displayName);
        if (preview.fuelStation)
            names.Add("주유");
        process = AddChoice(navigation, "공정", names, preview.selectedProcess, "authoring-process");
        process.RegisterValueChangedCallback(_ => Select(process.index, preview.robotMode, preview.selectedVehicle));

        var actors = AddContainer(navigation, "authoring-row");
        AddLabel(actors, "담당", "authoring-field-label");
        worker = AddButton(actors, "작업자", () => Select(preview.selectedProcess, false, preview.selectedVehicle));
        robot = AddButton(actors, "로봇팔", () => Select(preview.selectedProcess, true, preview.selectedVehicle));
    }

    void BuildVehicleChoice(VisualElement parent)
    {
        var names = new List<string>();
        foreach (var item in preview.progression.authoringProfile.vehicles)
            names.Add(item.displayName);
        vehicle = AddChoice(parent, "차종", names, preview.selectedVehicle, "authoring-vehicle");
        vehicle.RegisterValueChangedCallback(_ => Select(preview.selectedProcess, preview.robotMode, vehicle.index));
    }

    void BuildPlayback()
    {
        var bottom = AddContainer(panel, "authoring-bottom");
        var summary = AddContainer(bottom, "authoring-summary");
        status = AddLabel(summary, "", "authoring-status");
        results = AddLabel(summary, "", "authoring-results");

        var playback = AddContainer(bottom, "authoring-row");
        run = AddButton(playback, "1회 실행", preview.PlayOnce, "authoring-primary");
        run.name = "authoring-run";
        pause = AddButton(playback, "일시정지", () => preview.Pause(!preview.Paused), "authoring-pause");
        pause.name = "authoring-pause";
        stop = AddButton(playback, "정지", () => { preview.autoRun = false; preview.Stop(); });
        stop.name = "authoring-stop";
        stop.tooltip = "현재 실행, 자동 반복 또는 지게차 배차 정지";

#if UNITY_EDITOR
        var dispatch = AddContainer(bottom, "authoring-row");
        dispatch.style.marginTop = 4;
        dispatch.style.alignItems = Align.Center;
        forkliftDispatch = AddButton(dispatch, "지게차 배차", preview.DispatchForklift);
        forkliftDispatch.name = "authoring-forklift-dispatch";
        forkliftStatus = AddLabel(dispatch, "", "authoring-detail-caption");
        forkliftStatus.name = "authoring-forklift-status";
#endif
    }

    void BuildPlaybackOptions()
    {
        var options = AddContainer(panel, "authoring-options");
        toolsToggle = AddButton(options, "실행 옵션", ToggleTools, "authoring-disclosure");
        toolsToggle.name = "authoring-tools-toggle";
        toolsToggle.tooltip = "반복, 속도, 대기 자세, 재시도, 재고 복원";

        tools = AddContainer(options, "authoring-tools");
        tools.style.display = DisplayStyle.None;
        var tempo = AddContainer(tools, "authoring-row");
        repeat = AddButton(tempo, "반복 끔", () => preview.autoRun = !preview.autoRun);
        slower = AddButton(tempo, "−", () => ChangeSpeed(-1), "authoring-step");
        slower.tooltip = "실행 속도 낮추기";
        speed = AddLabel(tempo, "", "authoring-speed");
        speed.tooltip = "실행 속도";
        faster = AddButton(tempo, "+", () => ChangeSpeed(1), "authoring-step");
        faster.tooltip = "실행 속도 높이기";

        var actions = AddContainer(tools, "authoring-row");
        idle = AddButton(actions, "대기 자세", preview.IdleAtStation);
        retry = AddButton(actions, "재시도", preview.Retry);
        resetStock = AddButton(actions, "재고 복원", preview.RestoreStock);
    }

    void HideFactoryHud<T>() where T : MonoBehaviour
    {
        foreach (var hud in FindObjectsByType<T>(FindObjectsSortMode.None))
            if (hud.gameObject.scene == gameObject.scene)
                hud.gameObject.SetActive(false);
    }

    void Update()
    {
        if (panel != null)
            Refresh();
    }

    void Select(int nextProcess, bool useRobot, int nextVehicle)
    {
        if (nextProcess < 0 || nextVehicle < 0 || preview.ActiveAttempt)
            return;
        if (preview.selectedProcess != nextProcess || preview.selectedVehicle != nextVehicle || preview.robotMode != useRobot)
            preview.Select(nextProcess, useRobot, nextVehicle);
    }

    void ChangeSpeed(int direction)
    {
        preview.SetSpeed(ProcessAuthoringProfile.StepSpeed(preview.speed, direction));
    }

    void TogglePanel()
    {
        shown = !shown;
        panel.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
        title.style.display = panel.style.display;
        dock.EnableInClassList("authoring-collapsed", !shown);
        visibility.text = shown ? "접기" : "공정 조작 열기";
        visibility.tooltip = shown ? "공정 조작 접기" : "공정 조작 열기";
        if (shown)
            Refresh();
    }

    void ToggleTools()
    {
        toolsShown = !toolsShown;
        tools.style.display = toolsShown ? DisplayStyle.Flex : DisplayStyle.None;
        toolsToggle.text = toolsShown ? "실행 옵션 접기" : "실행 옵션";
        toolsToggle.EnableInClassList("authoring-selected", toolsShown);
    }

    void Refresh()
    {
        bool active = preview.ActiveAttempt;
        bool hasCar = preview.Car;
        bool dispatchActive = false;
#if UNITY_EDITOR
        dispatchActive = preview.ForkliftDispatchActive;
        forkliftDispatch.SetEnabled(preview.CanDispatchForklift);
        string dispatchText = preview.ForkliftNeedsVacancy && !dispatchActive ? "1개 사용 후 배차" : "지게차 배차";
        if (forkliftDispatch.text != dispatchText)
            forkliftDispatch.text = dispatchText;
        string dispatchStatus = preview.ForkliftStatus;
        if (forkliftStatus.text != dispatchStatus)
        {
            forkliftStatus.text = dispatchStatus;
            forkliftStatus.style.display = string.IsNullOrEmpty(dispatchStatus) ? DisplayStyle.None : DisplayStyle.Flex;
        }
#endif
        SyncChoice(process, preview.selectedProcess);
        SyncChoice(vehicle, preview.selectedVehicle);
        process.SetEnabled(!active);
        vehicle.SetEnabled(!active);
        worker.SetEnabled(!active);
        robot.SetEnabled(!active);
        worker.EnableInClassList("authoring-selected", !preview.robotMode);
        robot.EnableInClassList("authoring-selected", preview.robotMode);
        run.SetEnabled(hasCar && !active && !dispatchActive);
        run.text = preview.autoRun ? "반복 실행" : "1회 실행";
        pause.SetEnabled(active);
        pause.text = preview.Paused ? "재개" : "일시정지";
        stop.SetEnabled(active || dispatchActive);
        repeat.text = preview.autoRun ? "반복 켬" : "반복 끔";
        repeat.EnableInClassList("authoring-selected", preview.autoRun);
        idle.SetEnabled(hasCar);
        retry.SetEnabled(hasCar && !dispatchActive);
        resetStock.SetEnabled(!active && !dispatchActive && !preview.FuelMode);
        slower.SetEnabled(preview.speed > .101f);
        faster.SetEnabled(preview.speed < 19.999f);
        if (status.text != preview.Status)
            status.text = preview.Status;
        status.EnableInClassList("authoring-active", active);
        if (lastSpeed != preview.speed)
        {
            lastSpeed = preview.speed;
            speed.text = $"{lastSpeed:0.#}배";
        }
        if (completed != preview.CompletedRuns || failed != preview.FailedRuns)
        {
            completed = preview.CompletedRuns;
            failed = preview.FailedRuns;
            results.text = $"완료 {completed}회   미완료 {failed}회";
        }
    }

    static void SyncChoice(DropdownField field, int index)
    {
        if (index >= 0 && index < field.choices.Count && field.index != index)
            field.SetValueWithoutNotify(field.choices[index]);
    }

    static DropdownField AddChoice(VisualElement parent, string label, List<string> choices, int index, string styleClass)
    {
        var group = AddContainer(parent, "authoring-field-group");
        group.AddToClassList(styleClass);
        AddLabel(group, label, "authoring-field-label");
        var field = new DropdownField(choices, index) { name = styleClass };
        field.tooltip = label;
        field.AddToClassList("authoring-choice");
        group.Add(field);
        return field;
    }

    static VisualElement AddContainer(VisualElement parent, string styleClass, string name = null,
        PickingMode pickingMode = PickingMode.Ignore)
    {
        var element = new VisualElement { pickingMode = pickingMode };
        if (name != null)
            element.name = name;
        element.AddToClassList(styleClass);
        parent.Add(element);
        return element;
    }

    static Label AddLabel(VisualElement parent, string text, string styleClass)
    {
        var element = new Label(text) { pickingMode = PickingMode.Ignore };
        element.AddToClassList(styleClass);
        parent.Add(element);
        return element;
    }

    static Button AddButton(VisualElement parent, string text, System.Action action, string styleClass = null)
    {
        var element = new Button(action) { text = text };
        element.AddToClassList("authoring-button");
        if (styleClass != null)
            element.AddToClassList(styleClass);
        parent.Add(element);
        return element;
    }

    void OnDestroy()
    {
        if (interfaceFont)
            Destroy(interfaceFont);
    }
}

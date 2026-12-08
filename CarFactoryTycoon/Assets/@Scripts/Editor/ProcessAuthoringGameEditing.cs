#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Binding = ProcessAuthoringSceneEditing.Binding;

public sealed partial class ProcessAuthoringWindow
{
    static GameEditing gameEditing;
    static double nextGameEditingSearch;
    bool gameOnlyWindow;

    [InitializeOnLoadMethod]
    static void InstallGameEditing()
    {
        EditorApplication.update += UpdateGameEditing;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.ExitingPlayMode) return;
            CloseGameEditing();
            nextGameEditingSearch = 0;
        };
        AssemblyReloadEvents.beforeAssemblyReload += CloseGameEditing;
    }

    static void UpdateGameEditing()
    {
        if (!EditorApplication.isPlaying) return;
        if (gameEditing != null)
        {
            if (gameEditing.Attached)
            {
                gameEditing.Update();
                return;
            }
            CloseGameEditing();
        }
        if (EditorApplication.timeSinceStartup < nextGameEditingSearch) return;
        nextGameEditingSearch = EditorApplication.timeSinceStartup + .25;
        var preview = Object.FindFirstObjectByType<ProcessAuthoringPreview>();
        if (!preview || !preview.enabled || !preview.UsesV46Models ||
            preview.gameObject.scene.path != ProcessAuthoringSceneSetup.ScenePath ||
            !preview.TryGetComponent<UIDocument>(out var document) || !document.panelSettings) return;
        var root = document.rootVisualElement;
        var tools = root?.Q("authoring-edit-tools");
        var viewport = root?.Q("authoring-viewport");
        if (tools != null && viewport != null && root.Q("authoring-controls") != null)
            gameEditing = new GameEditing(preview, tools, viewport, document.panelSettings.referenceResolution.y);
    }

    static void CloseGameEditing()
    {
        gameEditing?.Dispose();
        gameEditing = null;
    }

    // Use the existing draft owner, also when the Workbench has never been shown.
    static ProcessAuthoringWindow GameWorkbench()
    {
        var existing = Resources.FindObjectsOfTypeAll<ProcessAuthoringWindow>();
        if (existing.Length > 0) return existing[0];
        var workbench = CreateInstance<ProcessAuthoringWindow>();
        workbench.titleContent = new GUIContent("공정 편집");
        workbench.gameOnlyWindow = true;
        return workbench;
    }

    sealed partial class GameEditing
    {
        readonly ProcessAuthoringPreview preview;
        readonly ProcessAuthoringCamera inspection;
        readonly int placementReferenceHeight;
        readonly VisualElement tools, viewport, surface, toolbar, dock, vehicleDock, details, targetList;
        readonly Button toggle, save, focus;
        readonly List<PlacementCard> placementCards = new();
        readonly Label state;
        readonly List<Binding> bindings = new();
        readonly List<Label> markerLabels = new();
        readonly List<float> markerLabelWidths = new();
        readonly List<Vector3> markerPositions = new();
        readonly List<(Binding binding, Renderer renderer)> renderers = new();
        readonly List<Rect> markerRects = new();
        readonly Dictionary<Binding, Transform> visualTargets = new();
        ProcessAuthoringWindow owner;
        ProcessAuthoringSceneEditing bound;
        Camera Camera => inspection && inspection.view ? inspection.view : UnityEngine.Camera.main;
        Binding selected
        {
            get
            {
                if (!owner || bound == null || bound != owner.sceneEditing ||
                    owner.targetIndex < 0 || owner.targetIndex >= bound.bindings.Count) return null;
                var binding = bound.bindings[owner.targetIndex];
                return bindings.Contains(binding) ? binding : null;
            }
        }
        bool placement, focusAfterOpeningPlacement;
        int cardsProcess = -1, cardsVehicle = -1;
        bool cardsRobot;
        Rect positionedPlacement;
        int pointerId = -1;
        Binding dragged;
        Transform visualTarget;
        Vector3 firstPosition, firstVisualPosition, lastPosition, dragAxis;
        Vector2 firstPointer, previousPointer;
        float firstAxisOffset, panDepth;
        bool changed, panning, hasOverlayCamera;
        Matrix4x4 overlayView, overlayProjection;
        Rect overlayViewport, overlayCameraRect, overlayDock, overlayPlacementDock;
        Binding overlaySelection;
        int stagedProcess, stagedVehicle;
        bool stagedRobot;
        bool CanEdit => placement && preview && !preview.ActiveAttempt && owner && owner.draft &&
            owner.sceneEditing != null && owner.sceneEditing == bound;
        bool EditingGesture => dragged != null || stockGestureActive;
        bool PlacementFieldsEnabled => ShowPlacement && MatchingPreview && pointerId < 0;
        bool ShowPlacement => CanEdit && viewport.resolvedStyle.display != DisplayStyle.None;
        bool MatchingPreview => owner && preview.selectedProcess == owner.processIndex &&
            preview.robotMode == owner.robot && preview.selectedVehicle == owner.vehicleIndex;
        public bool Attached => preview && preview.isActiveAndEnabled && tools.panel != null && viewport.panel == tools.panel;
        public bool IsDragging(ProcessAuthoringWindow workbench) => owner == workbench && EditingGesture;

        public GameEditing(ProcessAuthoringPreview preview, VisualElement tools, VisualElement viewport,
            int placementReferenceHeight)
        {
            this.preview = preview;
            this.tools = tools;
            this.viewport = viewport;
            this.placementReferenceHeight = placementReferenceHeight;
            var root = tools.panel.visualTree;
            dock = root.Q("authoring-dock");
            vehicleDock = root.Q("authoring-vehicle-dock");
            inspection = preview.GetComponent<ProcessAuthoringCamera>();
            if (inspection) inspection.AllowsLookInput = AllowsCameraLook;
            toggle = AddButton(tools, "authoring-edit-toggle", "배치 편집", Toggle);
            save = AddButton(tools, "authoring-edit-save", "저장", Save);
            save.tooltip = "공정 설정 저장";

            surface = new VisualElement { name = "authoring-edit-surface", focusable = true, tabIndex = -1 };
            surface.StretchToParentSize();
            surface.style.overflow = Overflow.Hidden;
            surface.generateVisualContent += DrawPlacement;
            surface.RegisterCallback<PointerDownEvent>(OnPointerDown);
            surface.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            surface.RegisterCallback<PointerUpEvent>(OnPointerUp);
            surface.RegisterCallback<PointerCaptureOutEvent>(evt =>
            {
                if (evt.pointerId == pointerId) EndGesture(false);
            });
            surface.RegisterCallback<PointerCancelEvent>(evt =>
            {
                if (evt.pointerId == pointerId) EndGesture(false);
            });
            surface.RegisterCallback<PointerLeaveEvent>(_ => SetHoverAxis(Vector3.zero));
            surface.RegisterCallback<WheelEvent>(OnWheel);
            surface.RegisterCallback<KeyDownEvent>(OnKeyDown);
            InstallSelectionOutline();
            viewport.Add(surface);

            toolbar = new VisualElement { name = "authoring-placement-tools" };
            toolbar.AddToClassList("authoring-placement-tools");
            toolbar.style.display = DisplayStyle.None;
            viewport.parent.Add(toolbar);

            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("authoring-placement-header");
            toolbar.Add(row);
            var targetsTitle = new Label("배치 대상") { pickingMode = PickingMode.Ignore };
            targetsTitle.AddToClassList("authoring-placement-title");
            row.Add(targetsTitle);
            var actions = new VisualElement { pickingMode = PickingMode.Ignore };
            actions.AddToClassList("authoring-placement-actions");
            row.Add(actions);
            focus = AddButton(actions, "authoring-edit-focus", "공정 보기", FocusStation);
            focus.tooltip = "카메라에 현재 공정과 정차 차량 담기";
            var close = AddButton(actions, "authoring-placement-close", "닫기", Toggle);
            close.tooltip = "배치 편집 닫기";
            state = new Label { name = "authoring-edit-state", pickingMode = PickingMode.Ignore };
            state.AddToClassList("authoring-placement-position");
            toolbar.Add(state);
            targetList = new VisualElement { name = "authoring-edit-targets", pickingMode = PickingMode.Ignore };
            targetList.AddToClassList("authoring-placement-targets");
            toolbar.Add(targetList);

            var detailsHost = root.Q("authoring-details-host");
            if (detailsHost != null)
            {
                details = new VisualElement { name = "authoring-details-content", pickingMode = PickingMode.Ignore };
                detailsHost.Add(details);
                BuildDetails(details);
            }
            Update();
        }

        partial void BuildDetails(VisualElement host);
        partial void RefreshDetails();
        partial void DrawDetails(Painter2D paint, Camera camera);
        partial void DisposeDetails();
        partial void RebuildContactBindings();
        partial void ResolveContactRenderer(ref Renderer renderer);
        partial void BuildStockFields(Binding item, VisualElement host);
        partial void RefreshStockFields();
        partial void ClearStockFields();

        static Button AddButton(VisualElement container, string name, string caption, System.Action action)
        {
            var button = new Button(action) { name = name, text = caption };
            button.AddToClassList("authoring-button");
            container.Add(button);
            return button;
        }

        void Toggle()
        {
            EndGesture(false);
            if (placement)
            {
                placement = false;
                Update();
                return;
            }
            if (preview.ActiveAttempt) return;
            owner = GameWorkbench();
            if (!owner.draft) return;
            placement = true;
            RememberPlacementSelection();
            if (!preview.Idle) preview.IdleAtStation();
            owner.EditorTick();
            focusAfterOpeningPlacement = true;
            Update();
        }

        void Save()
        {
            if (owner && owner.dirty && !preview.ActiveAttempt && !EditingGesture)
                owner.Save();
        }

        public void Dispose()
        {
            placement = false;
            EndGesture(false);
            ClearStockFields();
            DisposeDetails();
            DisposeSelectionOutline();
            if (inspection) inspection.AllowsLookInput = null;
            toggle.RemoveFromHierarchy();
            save.RemoveFromHierarchy();
            surface.RemoveFromHierarchy();
            toolbar.RemoveFromHierarchy();
            details?.RemoveFromHierarchy();
            if (owner && owner.gameOnlyWindow)
            {
                owner.BackupDraft();
                DestroyImmediate(owner);
            }
        }

        public void Update()
        {
            if (!owner) placement = false;
            if (pointerId >= 0 && (!IsGameFocused() ||
                (EditingGesture && (!ShowPlacement || !MatchingPreview))))
                EndGesture(false);
            if (placement && !preview.ActiveAttempt && (stagedProcess != preview.selectedProcess ||
                stagedVehicle != preview.selectedVehicle || stagedRobot != preview.robotMode))
            {
                RememberPlacementSelection();
                if (!preview.Idle) preview.IdleAtStation();
                owner.EditorTick();
            }
            if (placement && owner.sceneEditing != bound)
                Rebuild();

            toggle.EnableInClassList("authoring-selected", placement);
            toggle.SetEnabled(placement || !preview.ActiveAttempt);
            save.SetEnabled(owner && owner.dirty && !preview.ActiveAttempt && !EditingGesture);
            SetText(save, owner && owner.dirty ? "저장 *" : "저장");
            bool showPanel = placement && viewport.resolvedStyle.display != DisplayStyle.None;
            toolbar.style.display = showPanel ? DisplayStyle.Flex : DisplayStyle.None;
            if (showPanel)
            {
                focus.SetEnabled(PlacementFieldsEnabled);
                var caption = CanEdit ? "" : "정지 후 배치할 수 있습니다";
                state.style.display = caption.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                if (state.text != caption) state.text = caption;
                RefreshPlacementCards();
                RefreshStockFields();
                PositionPlacementPanel();
            }
            else focusAfterOpeningPlacement = false;
            RefreshOverlay();
            RefreshDetails();
            FocusIfPlacementObscuresSelection();
        }

        void PositionPlacementPanel()
        {
            var area = surface.contentRect;
            if (!float.IsFinite(area.width) || !float.IsFinite(area.height) || area.width <= 0f || area.height <= 0f) return;

            const float gutter = 10f;
            var main = VisibleDockRect();
            int count = placementCards.Count;
            int columns = count >= 15 ? 4 : count >= 9 ? 3 : count >= 2 ? 2 : 1;
            float width = 284f * columns + 18f;
            ArrangePlacementCards(columns, width);

            float height = toolbar.layout.height;
            if (!float.IsFinite(height)) height = 0f;
            // The reference canvas sets the dock arrangement. PanelSettings scales it to fit the Game view.
            bool below = main.yMax + height + 2f * gutter <= placementReferenceHeight;
            float left = below ? area.xMin + gutter : area.xMax - width - gutter;
            float top = below ? main.yMax + gutter : area.yMin + gutter;
            var bounds = new Rect(left, top, width, height);
            if (bounds == positionedPlacement) return;
            positionedPlacement = bounds;
            toolbar.style.left = left;
            toolbar.style.top = top;
            toolbar.style.width = width;
        }

        void FocusIfPlacementObscuresSelection()
        {
            if (!focusAfterOpeningPlacement) return;
            var camera = Camera;
            var panel = VisibleRect(toolbar);
            if (!camera || panel.width <= 0f || panel.height <= 0f) return;
            focusAfterOpeningPlacement = false;
            var main = VisibleDockRect();
            foreach (var item in bindings)
            {
                if (!item.target || !Project(camera, item.target.position, out var point, out _) ||
                    (!panel.Contains(point) && !main.Contains(point))) continue;
                FocusStation();
                break;
            }
        }

        void RememberPlacementSelection()
        {
            stagedProcess = preview.selectedProcess;
            stagedVehicle = preview.selectedVehicle;
            stagedRobot = preview.robotMode;
        }

        static void SetText(Button button, string caption)
        {
            if (button.text != caption) button.text = caption;
        }

        void RefreshOverlay()
        {
            var camera = Camera;
            bool visible = ShowPlacement && MatchingPreview && camera;
            if (!visible || !MatchingPreview || overlaySelection != selected) outlineImage.image = null;
            if (!visible)
            {
                if (!hasOverlayCamera) return;
                hasOverlayCamera = false;
                foreach (var label in markerLabels) label.style.display = DisplayStyle.None;
                HideDistanceLabels();
                surface.MarkDirtyRepaint();
                return;
            }

            var view = camera.worldToCameraMatrix;
            var projection = camera.projectionMatrix;
            var area = surface.contentRect;
            var controls = VisibleDockRect();
            var placementBounds = VisibleRect(toolbar);
            var item = selected;
            bool refresh = !hasOverlayCamera || overlayView != view || overlayProjection != projection ||
                overlayViewport != area || overlayCameraRect != camera.rect || overlayDock != controls ||
                overlayPlacementDock != placementBounds || overlaySelection != item;
            hasOverlayCamera = true;
            overlayView = view;
            overlayProjection = projection;
            overlayViewport = area;
            overlayCameraRect = camera.rect;
            overlayDock = controls;
            overlayPlacementDock = placementBounds;
            overlaySelection = item;
            for (int i = 0; i < bindings.Count; i++)
            {
                var position = bindings[i].target ? bindings[i].target.position : Vector3.positiveInfinity;
                if (markerPositions[i].Equals(position)) continue;
                markerPositions[i] = position;
                refresh = true;
            }
            if (!refresh) return;
            RefreshGroundLayout(camera);
            UpdateMarkerLabels();
            surface.MarkDirtyRepaint();
        }

        Rect VisibleDockRect()
        {
            var process = VisibleRect(dock);
            var vehicle = VisibleRect(vehicleDock);
            if (process.width <= 0f) return vehicle;
            if (vehicle.width <= 0f) return process;
            return Rect.MinMaxRect(Mathf.Min(vehicle.xMin, process.xMin), Mathf.Min(vehicle.yMin, process.yMin),
                Mathf.Max(vehicle.xMax, process.xMax), Mathf.Max(vehicle.yMax, process.yMax));
        }

        Rect VisibleRect(VisualElement element)
        {
            var local = surface.contentRect;
            if (element == null || element.resolvedStyle.display == DisplayStyle.None ||
                !float.IsFinite(element.worldBound.width) || !surface.worldBound.Overlaps(element.worldBound))
                return default;
            var rect = surface.WorldToLocal(element.worldBound);
            return Rect.MinMaxRect(Mathf.Max(local.xMin, rect.xMin), Mathf.Max(local.yMin, rect.yMin),
                Mathf.Min(local.xMax, rect.xMax), Mathf.Min(local.yMax, rect.yMax));
        }

        bool OverlapsEditingDocks(Rect rect) => overlayDock.Overlaps(rect) || overlayPlacementDock.Overlaps(rect);

        void Rebuild()
        {
            var priorSelection = cardsProcess == preview.selectedProcess && cardsVehicle == preview.selectedVehicle &&
                cardsRobot == preview.robotMode ? overlaySelection : null;
            bound = owner.sceneEditing;
            RebuildContactBindings();
            bindings.Clear();
            renderers.Clear();
            foreach (var label in markerLabels)
                label.RemoveFromHierarchy();
            markerLabels.Clear();
            markerLabelWidths.Clear();
            markerPositions.Clear();
            visualTargets.Clear();
            hasOverlayCamera = false;
            if (bound != null)
                foreach (var item in bound.bindings)
                {
                    if (!item.target) continue;
                    if (!VisibleAsPlacementTarget(item)) continue;
                    bindings.Add(item);
                    markerLabels.Add(NewMarkerLabel(item.label));
                    markerLabelWidths.Add(0f);
                    markerPositions.Add(Vector3.positiveInfinity);
                    var visible = item.selectionTarget ? item.selectionTarget : item.target;
                    if (item.role == "Pickup" && item.stock != null)
                    {
                        foreach (var stock in bound.bindings)
                            if (stock.role == "Stock" && stock.stock == item.stock && stock.target &&
                                stock.target.TryGetComponent<PartStack>(out var stack) && stack.ReadyDisplay)
                            {
                                visible = stack.ReadyDisplay.transform;
                                break;
                            }
                    }
                    if (item.role == "Stop" && preview.Idle && preview.Car)
                        visible = preview.Car.transform;
                    if (visible != item.target && !visible.IsChildOf(item.target))
                        visualTargets[item] = visible;
                    AddRenderers(item, visible);
                }
            if (priorSelection?.role == InstallRole && ResolvePlacementBinding(priorSelection) is { } install)
            {
                owner.targetIndex = bound.bindings.IndexOf(install);
                owner.UpdateBindingContext(install);
            }
            RebuildPlacementCards();
            RefreshGuideContext();
            RebuildGroundGuideContext();
        }

        static bool VisibleAsPlacementTarget(Binding item)
        {
            if (!item.target) return false;
            // The V46 hardware datum is retained for old drafts. Its original platform is hidden.
            if (item.role != "Hardware") return true;
            foreach (var renderer in item.target.GetComponentsInChildren<Renderer>(true))
                if (renderer.enabled && !renderer.forceRenderingOff && renderer.gameObject.activeInHierarchy)
                    return true;
            return false;
        }

        void AddRenderers(Binding item, Transform root)
        {
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)
                    renderers.Add((item, renderer));
        }

        void SelectBinding(Binding item)
        {
            owner.targetIndex = bound.bindings.IndexOf(item);
            owner.UpdateBindingContext(item);
            owner.Repaint();
            SceneView.RepaintAll();
            RefreshOverlay();
        }

        void FocusStation()
        {
            var camera = Camera;
            if (!camera || bindings.Count == 0) return;
            var points = new List<Vector3>();
            foreach (var item in bindings)
            {
                if (!item.target) continue;
                points.Add(item.target.position);
                if (item.role == "Stock" && item.target.TryGetComponent<PartStack>(out var stock) &&
                    stock.TryGetRackDelivery(out var dock, out var load))
                {
                    points.Add(dock);
                    points.Add(load + Vector3.up * stock.PackedWorldSize.y);
                }
            }
            AddStationFocusPoints(points);
            if (preview.Car && preview.Idle)
            {
                var carBounds = new Bounds(preview.Car.transform.position, Vector3.zero);
                foreach (var renderer in preview.Car.GetComponentsInChildren<Renderer>())
                    if (renderer.enabled && !renderer.forceRenderingOff && (renderer is MeshRenderer || renderer is SkinnedMeshRenderer))
                        carBounds.Encapsulate(renderer.bounds);
                for (int x = -1; x <= 1; x += 2)
                    for (int y = -1; y <= 1; y += 2)
                        for (int z = -1; z <= 1; z += 2)
                            points.Add(carBounds.center + Vector3.Scale(carBounds.extents, new Vector3(x, y, z)));
            }
            FocusWorldPoints(points);
        }

        void FocusWorldPoints(List<Vector3> points)
        {
            var camera = Camera;
            var area = surface.contentRect;
            if (!camera || points.Count == 0 || !float.IsFinite(area.width) || !float.IsFinite(area.height) ||
                area.width <= 0f || area.height <= 0f) return;
            var rect = camera.rect;
            if (rect.width <= 0f || rect.height <= 0f) return;
            var cameraArea = new Rect(area.width * rect.x, area.height * (1f - rect.yMax),
                area.width * rect.width, area.height * rect.height);
            var spaces = new List<Rect>();
            SplitFocusArea(cameraArea, VisibleDockRect(), spaces);
            var visible = new List<Rect>();
            var panel = VisibleRect(toolbar);
            foreach (var space in spaces) SplitFocusArea(space, panel, visible);
            var open = cameraArea;
            float openSize = 0f;
            foreach (var space in visible)
            {
                float size = space.width * space.height;
                if (space.width < 60f || space.height < 60f || size <= openSize) continue;
                open = space;
                openSize = size;
            }

            var bounds = new Bounds(points[0], Vector3.zero);
            foreach (var point in points) bounds.Encapsulate(point);
            Vector3 center = bounds.center;
            Vector3 offset = -camera.transform.forward;
            offset.y = Mathf.Max(offset.y, .28f);
            var rotation = Quaternion.LookRotation(-offset, Vector3.up);
            var inverse = Quaternion.Inverse(rotation);
            float marginX = Mathf.Min(14f, open.width * .12f);
            float marginY = Mathf.Min(28f, open.height * .12f);
            float horizontalMin = 2f * (open.xMin - cameraArea.xMin + marginX) / cameraArea.width - 1f;
            float horizontalMax = 2f * (open.xMax - cameraArea.xMin - marginX) / cameraArea.width - 1f;
            float verticalMin = 1f - 2f * (open.yMax - cameraArea.yMin - marginY) / cameraArea.height;
            float verticalMax = 1f - 2f * (open.yMin - cameraArea.yMin + marginY) / cameraArea.height;
            float horizontalCenter = (horizontalMin + horizontalMax) * .5f;
            float verticalCenter = (verticalMin + verticalMax) * .5f;
            float verticalTangent = Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad);
            float horizontalTangent = verticalTangent * camera.aspect;
            float horizontalHalfWidth = (horizontalMax - horizontalMin) * .5f * horizontalTangent;
            float verticalHalfHeight = (verticalMax - verticalMin) * .5f * verticalTangent;
            float distance = 5f;
            foreach (var point in points)
            {
                var local = inverse * (point - center);
                distance = Mathf.Max(distance, (local.x - horizontalMax * horizontalTangent * local.z) / horizontalHalfWidth);
                distance = Mathf.Max(distance, (horizontalMin * horizontalTangent * local.z - local.x) / horizontalHalfWidth);
                distance = Mathf.Max(distance, (local.y - verticalMax * verticalTangent * local.z) / verticalHalfHeight);
                distance = Mathf.Max(distance, (verticalMin * verticalTangent * local.z - local.y) / verticalHalfHeight);
            }
            var position = center - rotation * new Vector3(horizontalCenter * distance * horizontalTangent,
                verticalCenter * distance * verticalTangent, distance);
            camera.transform.SetPositionAndRotation(position, rotation);
            Update();
        }

        static void SplitFocusArea(Rect area, Rect obstruction, List<Rect> open)
        {
            if (obstruction.width <= 0 || obstruction.height <= 0 || !area.Overlaps(obstruction))
            {
                open.Add(area);
                return;
            }
            if (obstruction.xMin > area.xMin)
                open.Add(Rect.MinMaxRect(area.xMin, area.yMin, obstruction.xMin, area.yMax));
            if (obstruction.xMax < area.xMax)
                open.Add(Rect.MinMaxRect(obstruction.xMax, area.yMin, area.xMax, area.yMax));
            if (obstruction.yMin > area.yMin)
                open.Add(Rect.MinMaxRect(area.xMin, area.yMin, area.xMax, obstruction.yMin));
            if (obstruction.yMax < area.yMax)
                open.Add(Rect.MinMaxRect(area.xMin, obstruction.yMax, area.xMax, area.yMax));
        }

        bool AllowsCameraLook()
        {
            var mouse = Mouse.current;
            if (pointerId >= 0 || mouse == null || mouse.leftButton.isPressed || surface.panel == null) return false;
            var position = mouse.position.ReadValue();
            position.y = Screen.height - position.y;
            var panelPoint = RuntimePanelUtils.ScreenToPanel(surface.panel, position);
            return surface.panel.Pick(panelPoint) == surface;
        }

        static bool IsGameFocused() => EditorWindow.focusedWindow?.GetType().Name == "GameView";

        void OnKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode != KeyCode.Escape || pointerId < 0) return;
            EndGesture(false);
            evt.StopPropagation();
        }

        void OnPointerDown(PointerDownEvent evt)
        {
            if (evt.button != 0 || pointerId >= 0 || Mouse.current?.rightButton.isPressed == true) return;
            FinishPlacementInput();
            var pointer = surface.WorldToLocal(evt.position);
            var camera = Camera;
            if (!camera || !TryRay(camera, pointer, out var ray)) return;
            var item = ShowPlacement && MatchingPreview ? selected : null;
            bool stockGesture = item?.role == "Stock" && TryBeginStockGesture(camera, pointer, ray);
            if (!stockGesture && item?.target && !StockOverridesDefaultAxis(item) &&
                TryPickAxis(camera, item, pointer, out var axis) &&
                TryAxisOffset(ray, item.target.position, axis, out firstAxisOffset))
            {
                dragged = item;
                dragAxis = axis;
                firstPosition = lastPosition = item.target.position;
                visualTargets.TryGetValue(item, out visualTarget);
                if (visualTarget) firstVisualPosition = visualTarget.position;
                changed = false;
            }
            else if (!stockGesture)
            {
                item = ShowPlacement && MatchingPreview ? Pick(camera, pointer, ray) : null;
                if (item != null)
                {
                    SelectBinding(item);
                    evt.StopPropagation();
                    return;
                }
                panning = true;
                panDepth = NavigationDepth(camera);
            }
            firstPointer = previousPointer = pointer;
            pointerId = evt.pointerId;
            surface.Focus();
            surface.CapturePointer(pointerId);
            evt.StopPropagation();
        }

        void OnPointerMove(PointerMoveEvent evt)
        {
            if (evt.pointerId != pointerId)
            {
                UpdateAxisHover(surface.WorldToLocal(evt.position));
                return;
            }
            evt.StopPropagation();
            if ((evt.pressedButtons & 1) == 0)
            {
                EndGesture(false);
                return;
            }
            var camera = Camera;
            var pointer = surface.WorldToLocal(evt.position);
            if (!camera || !TryRay(camera, pointer, out var ray, allowOutside: true)) return;
            if (UpdateStockGesture(evt, pointer, ray)) return;
            if (panning)
            {
                if (TryRay(camera, previousPointer, out var prior, allowOutside: true))
                {
                    var forward = camera.transform.forward;
                    var plane = new Plane(forward, camera.transform.position + forward * panDepth);
                    if (plane.Raycast(prior, out float oldDistance) && plane.Raycast(ray, out float newDistance))
                        camera.transform.position += prior.GetPoint(oldDistance) - ray.GetPoint(newDistance);
                }
                previousPointer = pointer;
                RefreshOverlay();
                return;
            }
            if (dragged == null || !ShowPlacement || !MatchingPreview || !dragged.target)
            {
                EndGesture(false);
                return;
            }
            if (!TryAxisOffset(ray, firstPosition, dragAxis, out var axisOffset)) return;
            float movement = (pointer - firstPointer).sqrMagnitude >= 9f ? axisOffset - firstAxisOffset : 0f;
            if (evt.shiftKey) movement = Mathf.Round(movement * 10f) * .1f;
            lastPosition = firstPosition + dragAxis * movement;
            if (dragged.role == "Stop")
            {
                if (Mathf.Abs(movement) < .000001f) lastPosition = firstPosition;
                else
                {
                    var local = PoseAt(dragged, lastPosition).position;
                    float limit = preview.progression.prototypeSettings.workZoneMeters - .1f;
                    lastPosition = dragged.frame.position + dragAxis * Mathf.Clamp(local.z, .1f, limit);
                }
            }
            var delta = lastPosition - firstPosition;
            changed = delta.sqrMagnitude >= .000001f;
            dragged.target.position = lastPosition;
            if (visualTarget) visualTarget.position = firstVisualPosition + delta;
            RefreshOverlay();
        }

        void OnPointerUp(PointerUpEvent evt)
        {
            if (evt.button != 0 || evt.pointerId != pointerId) return;
            EndGesture(ShowPlacement && MatchingPreview);
            evt.StopPropagation();
        }

        void OnWheel(WheelEvent evt)
        {
            var camera = Camera;
            if (pointerId >= 0 || !camera || Mathf.Abs(evt.delta.y) < .01f) return;
            var pointer = surface.WorldToLocal(evt.mousePosition);
            if (!TryRay(camera, pointer, out _)) return;
            // UI Toolkit reports 360 delta units for one Input System wheel step in this project.
            float steps = Mathf.Clamp(evt.delta.y / 360f, -3f, 3f);
            float scale = Mathf.Exp(steps * .16f);
            if (camera.orthographic)
                camera.orthographicSize = Mathf.Clamp(camera.orthographicSize * scale, .25f, 120f);
            else
            {
                float depth = NavigationDepth(camera);
                float remaining = Mathf.Clamp(depth * scale, .35f, 120f);
                camera.transform.position += camera.transform.forward * (depth - remaining);
            }
            RefreshOverlay();
            evt.StopPropagation();
        }

        float NavigationDepth(Camera camera)
        {
            Vector3 point;
            if (ShowPlacement && selected?.target)
                point = selected.target.position;
            else if (preview.Car)
                point = preview.Car.transform.position;
            else
                return 7f;
            float depth = Vector3.Dot(camera.transform.forward, point - camera.transform.position);
            return depth > 0f ? Mathf.Clamp(depth, .35f, 120f) : 7f;
        }

        void EndGesture(bool apply)
        {
            if (pointerId < 0) return;
            var item = dragged;
            dragged = null;
            panning = false;
            if (item?.target) item.target.position = firstPosition;
            if (visualTarget) visualTarget.position = firstVisualPosition;
            visualTarget = null;
            int captured = pointerId;
            pointerId = -1;
            if (surface.HasPointerCapture(captured)) surface.ReleasePointer(captured);
            EndStockGesture(apply);
            if (apply && changed && item?.target && owner && owner.sceneEditing == bound && MatchingPreview)
            {
                Undo.IncrementCurrentGroup();
                Undo.RegisterCompleteObjectUndo(owner.draft, "Move Process Layout");
                item.Pose = PoseAt(item, lastPosition);
                owner.Changed();
            }
            RefreshOverlay();
            surface.MarkDirtyRepaint();
        }

        static AuthoringPose PoseAt(Binding item, Vector3 position)
        {
            var pose = item.Pose;
            pose.position = Quaternion.Inverse(item.frame.rotation) * (position - item.frame.position)
                            - Vector3.right * (item.side * item.distance) - item.positionOffset;
            return pose;
        }

        static bool TryAxisOffset(Ray ray, Vector3 point, Vector3 axis, out float offsetOnAxis)
        {
            // Closest point between the pointer ray and the translation axis.
            offsetOnAxis = 0f;
            float parallel = Vector3.Dot(ray.direction, axis);
            float denominator = 1f - parallel * parallel;
            if (denominator < .006f) return false;
            var offset = ray.origin - point;
            float projected = Vector3.Dot(offset, axis);
            float alongRay = (parallel * projected - Vector3.Dot(ray.direction, offset)) / denominator;
            if (alongRay < 0f) return false;
            offsetOnAxis = projected + parallel * alongRay;
            return true;
        }

        bool TryRay(Camera camera, Vector2 pointer, out Ray ray, bool allowOutside = false)
        {
            ray = default;
            if (surface.layout.width <= 0 || surface.layout.height <= 0) return false;
            var screen = new Vector2(pointer.x / surface.layout.width, 1 - pointer.y / surface.layout.height);
            var rect = camera.rect;
            if (rect.width <= 0 || rect.height <= 0) return false;
            var view = new Vector2((screen.x - rect.x) / rect.width, (screen.y - rect.y) / rect.height);
            if (!allowOutside && (view.x < 0 || view.x > 1 || view.y < 0 || view.y > 1)) return false;
            ray = camera.ViewportPointToRay(view);
            return true;
        }

        Binding Pick(Camera camera, Vector2 pointer, Ray ray)
        {
            for (int i = 0; i < markerLabels.Count; i++)
                if (markerLabels[i].resolvedStyle.display == DisplayStyle.Flex &&
                    markerLabels[i].worldBound.Contains(surface.LocalToWorld(pointer)))
                    return bindings[i];

            Binding pick = null;
            float closest = 10 * 10, depth = float.PositiveInfinity;
            // The projected markers remain reachable even when their scene targets have no geometry.
            foreach (var item in bindings)
            {
                if (!item.target || !Project(camera, item.target.position, out var at, out var z)) continue;
                var squared = (at - pointer).sqrMagnitude;
                if (squared > closest || (Mathf.Approximately(squared, closest) && z >= depth)) continue;
                pick = item;
                closest = squared;
                depth = z;
            }
            if (pick != null) return pick;

            foreach (var (item, source) in renderers)
            {
                var renderer = source;
                ResolveContactRenderer(ref renderer);
                if (!IsVisibleRenderer(camera, renderer) || !renderer.bounds.IntersectRay(ray)) continue;
                var inverse = renderer.worldToLocalMatrix;
                var localRay = new Ray(inverse.MultiplyPoint3x4(ray.origin), inverse.MultiplyVector(ray.direction));
                if (!renderer.localBounds.IntersectRay(localRay, out var localHit)) continue;
                var worldHit = renderer.localToWorldMatrix.MultiplyPoint3x4(localRay.GetPoint(localHit));
                float distance = Vector3.Dot(worldHit - ray.origin, ray.direction);
                if (distance < 0f || distance > depth || (distance == depth && item.role != "Pickup")) continue;
                depth = distance;
                pick = item;
            }
            return pick;
        }

        static bool IsVisibleRenderer(Camera camera, Renderer renderer) =>
            renderer && renderer.enabled && !renderer.forceRenderingOff && renderer.gameObject.activeInHierarchy &&
            (camera.cullingMask & (1 << renderer.gameObject.layer)) != 0;

        bool Project(Camera camera, Vector3 world, out Vector2 at, out float depth)
        {
            var view = camera.WorldToViewportPoint(world);
            depth = view.z;
            var rect = camera.rect;
            at = new Vector2((rect.x + view.x * rect.width) * surface.layout.width,
                (1 - rect.y - view.y * rect.height) * surface.layout.height);
            return depth > camera.nearClipPlane && depth < camera.farClipPlane;
        }
    }
}
#endif

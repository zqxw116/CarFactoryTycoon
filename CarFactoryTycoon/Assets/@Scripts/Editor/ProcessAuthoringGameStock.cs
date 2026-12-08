#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Binding = ProcessAuthoringSceneEditing.Binding;

public sealed partial class ProcessAuthoringWindow
{
    sealed partial class GameEditing
    {
        enum StockHandle { Start, End, Control1, Control2, MoveExample, RotateExample }

        static readonly string[] StockHandleLabels =
            { "시작점", "끝점", "시작 제어점", "도착 제어점", "대표 이동", "대표 회전" };
        static readonly string[] StockHandleNames =
            { "start", "end", "control-1", "control-2", "move-example", "rotate-example" };
        static readonly string[] StockAxes = { "X", "Y", "Z" };
        static readonly Color StockPathColor = new(1f, .78f, .37f, .9f);
        static readonly Color StockSlotColor = new(.3f, .98f, .67f, .60f);
        readonly List<Action> refreshStockCards = new();
        Binding stockGestureBinding;
        Transform stockHandleTarget, stockGestureExample;
        StockHandle stockHandle, stockGestureHandle;
        Vector3 stockGestureOrigin, stockGesturePosition, stockGestureAxis, stockGestureRadial;
        Quaternion stockGestureOriginalRotation, stockGestureRotation;
        float stockGestureAxisOffset;
        bool stockGestureActive => stockGestureBinding != null;

        partial void BuildStockFields(Binding item, VisualElement host)
        {
            if (item.stock == null || !item.target || !item.target.TryGetComponent<PartStack>(out _)) return;
            if (refreshStockCards.Count == 0) surface.generateVisualContent += DrawStockPlacement;

            var stockTool = new VisualElement { name = "authoring-stock-tool" };
            stockTool.AddToClassList("authoring-stock-tool");
            host.Add(stockTool);

            var enable = AddButton(stockTool, "authoring-stock-enable", "월드 기준 재고 배치 시작", () =>
            {
                EditStock(item, "Enable World Stock Packing", (binding, stack) =>
                {
                    if (binding.stock.packing?.enabled == true) return null;
                    return () => owner.BeginWorldPacking(stack, binding.stock, binding.frame);
                });
            });

            var legacy = StockNote(stockTool, "기존 재고 배치", "authoring-stock-legacy");
            Action<Binding, PartStack> refreshAlways = null;
            var actions = StockButtonRow(stockTool);
            AddButton(actions, "authoring-stock-focus", "재고 보기", () =>
            {
                if (!PlacementFieldsEnabled || !ResolveStock(item, out var binding, out var stack)) return;
                SelectBinding(binding);
                var points = new List<Vector3> { stack.transform.position };
                if (stack.HasWorldPacking)
                    for (int i = 0; i < stack.Capacity; i++) points.Add(stack.PackedSlotWorld(i));
                if (stack.InventoryExample)
                    foreach (var renderer in stack.InventoryExample.GetComponentsInChildren<Renderer>())
                        if (renderer.enabled && !renderer.forceRenderingOff)
                        {
                            points.Add(renderer.bounds.min);
                            points.Add(renderer.bounds.max);
                        }
                FocusWorldPoints(points);
            });

            AddStockVector(stockTool, item, "부품 월드 회전 (°)", "item-rotation",
                (binding, stack) => stockGestureBinding == binding && stockGestureHandle == StockHandle.RotateExample
                    ? stockGestureRotation.eulerAngles : stack.GetTopSlotWorldRot().eulerAngles,
                (binding, value) =>
                {
                    var frame = binding.stock.packing?.enabled == true ? binding.frame
                        : new Pose(Vector3.zero, binding.target.rotation);
                    binding.stock.itemEuler = PackingLocalEuler(value, frame);
                }, ref refreshAlways, angular: true, allowLegacy: true);

            var form = new VisualElement { name = "authoring-stock-packed-fields" };
            stockTool.Add(form);
            Action<Binding, PartStack> refresh = null;
            var follow = AddStockToggle(form, item, "집기 슬롯도 같은 방향", "follow-slot",
                binding => binding.stock.followInventoryRotation,
                (binding, value) => binding.stock.followInventoryRotation = value, ref refresh);
            var slot = AddStockVector(form, item, "슬롯 별도 월드 회전 (°)", "slot-rotation",
                (binding, _) => PackingWorldEuler(binding.stock.pickup.euler, binding.frame),
                (binding, value) => binding.stock.pickup.euler = PackingLocalEuler(value, binding.frame), ref refresh,
                angular: true);
            refresh += (_, _) => SetStockVisible(slot.parent, !follow.value);

            StockHeading(form, "행 · 열 · 높이");
            var counts = new VisualElement { pickingMode = PickingMode.Ignore };
            counts.AddToClassList("authoring-stock-counts");
            form.Add(counts);
            AddStockCount(counts, item, "높이 개수", "layers", (cfg, capacity) => Mathf.Clamp(cfg.layers, 1, capacity),
                (cfg, capacity, value) =>
                {
                    int layers = Mathf.Clamp(value, 1, capacity);
                    return cfg.layers != layers ? () => cfg.layers = layers : null;
                }, ref refresh);
            AddStockCount(counts, item, "행 개수", "rows", (cfg, capacity) => PackingRows(capacity, cfg),
                (cfg, capacity, value) =>
                {
                    int columns = PackingColumnsForRows(capacity, Mathf.Clamp(value, 1, capacity), cfg.layers);
                    return cfg.columns != columns ? () => cfg.columns = columns : null;
                }, ref refresh);
            AddStockCount(counts, item, "한 행의 열 개수", "columns", (cfg, capacity) => Mathf.Clamp(cfg.columns, 1, capacity),
                (cfg, capacity, value) =>
                {
                    int columns = Mathf.Clamp(value, 1, capacity);
                    return cfg.columns != columns ? () => cfg.columns = columns : null;
                }, ref refresh);
            var summary = StockNote(form, "", "authoring-stock-capacity");
            var size = StockNote(form, "", "authoring-stock-size");
            refresh += (binding, stack) =>
            {
                var cfg = binding.stock.packing;
                SetStockText(summary, $"총 {stack.Capacity}개 · 높이 {cfg.layers} · 행 {PackingRows(stack.Capacity, cfg)} · 최대 열 {cfg.columns}");
                var bounds = stack.PackedWorldSize;
                SetStockText(size, $"부품 월드 크기 X {bounds.x:F3}  Y {bounds.y:F3}  Z {bounds.z:F3} m");
            };
            StockNote(form, "총 수량 중 한 개는 집기 슬롯에 놓이고, 남은 부품은 위층부터 사용합니다.");

            var spacing = new DropdownField("간격 측정", new List<string>
                { "부품 실제 크기 + 빈 간격", "중심 간격 직접 지정" }, 0)
                { name = "authoring-stock-spacing" };
            spacing.AddToClassList("authoring-stock-option");
            form.Add(spacing);
            spacing.RegisterValueChangedCallback(evt =>
                EditStock(item, "Change Stock Spacing Mode", (binding, __) =>
                {
                    var cfg = binding.stock.packing;
                    bool center = evt.newValue == spacing.choices[1];
                    return cfg?.enabled == true && cfg.centerSpacing != center ? () => cfg.centerSpacing = center : null;
                }));
            var gap = AddStockVector(form, item, "빈 간격 (m)", "gap", (binding, _) => binding.stock.packing.gap,
                (binding, value) => binding.stock.packing.gap = value, ref refresh,
                axisMeaning: new[] { "X · 열 간격", "Y · 행 간격", "Z · 높이 간격" });
            var gapLabel = gap.parent.Q<Label>(className: "authoring-value-label");
            refresh += (binding, _) =>
            {
                bool center = binding.stock.packing.centerSpacing;
                var choice = spacing.choices[center ? 1 : 0];
                if (spacing.value != choice) spacing.SetValueWithoutNotify(choice);
                if (gapLabel != null) SetStockText(gapLabel, center ? "중심 간격 (m)" : "빈 간격 (m)");
            };
            AddStockOffset(form, item, "전체 월드 오프셋 (m)", "offset", cfg => cfg.offset,
                (cfg, value) => cfg.offset = value, ref refresh);
            AddStockOffset(form, item, "행마다 더할 오프셋 (m)", "row-offset", cfg => cfg.rowOffset,
                (cfg, value) => cfg.rowOffset = value, ref refresh);
            AddStockOffset(form, item, "층마다 더할 오프셋 (m)", "layer-offset", cfg => cfg.layerOffset,
                (cfg, value) => cfg.layerOffset = value, ref refresh);

            StockHeading(form, "시작 · 끝 · 경로");
            StockNote(form, "끝점은 방향과 곡선을 정합니다. 개수와 간격에 따라 재고가 끝점을 넘을 수 있습니다.");
            AddStockPoint(form, item, StockHandle.Start, ref refresh);
            AddStockPoint(form, item, StockHandle.End, ref refresh);
            var curve = AddStockToggle(form, item, "베지에 경로 사용", "curve",
                binding => binding.stock.packing.curve, (binding, value) => SetPackingCurve(binding.stock, value), ref refresh);
            var control1 = AddStockPoint(form, item, StockHandle.Control1, ref refresh);
            var control2 = AddStockPoint(form, item, StockHandle.Control2, ref refresh);

            StockHeading(form, "Game 뷰 조작");
            var handles = StockButtonRow(form);
            var handleButtons = new Button[StockHandleNames.Length];
            for (int index = 0; index < handleButtons.Length; index++)
            {
                var mode = (StockHandle)index;
                handleButtons[index] = AddButton(handles, "authoring-stock-handle-" + StockHandleNames[index],
                    StockHandleLabels[index], () => ChooseStockHandle(item, mode));
            }
            StockNote(form, "점을 선택해 화살표를 끌거나 대표 부품의 회전 고리를 끌어 편집합니다.");
            refresh += (binding, stack) =>
            {
                SetStockVisible(control1.parent, curve.value);
                SetStockVisible(control2.parent, curve.value);
                SetStockVisible(handleButtons[(int)StockHandle.Control1], curve.value);
                SetStockVisible(handleButtons[(int)StockHandle.Control2], curve.value);
                SetStockVisible(handleButtons[(int)StockHandle.MoveExample], stack.InventoryExample);
                SetStockVisible(handleButtons[(int)StockHandle.RotateExample], stack.InventoryExample);
                for (int index = 0; index < handleButtons.Length; index++)
                    handleButtons[index].EnableInClassList("authoring-selected",
                        selected == binding && ResolveStockHandle(binding) == (StockHandle)index);
            };

            refreshStockCards.Add(() =>
            {
                if (!ResolveStock(item, out var binding, out var stack)) return;
                bool active = binding.stock.packing?.enabled == true;
                SetStockVisible(enable, !active);
                SetStockVisible(legacy, !active);
                SetStockVisible(form, active);
                refreshAlways(binding, stack);
                if (active)
                    refresh(binding, stack);
                else
                {
                    var placement = stack.HasWorldPacking ? "카세트 보관" : "기존 배치";
                    SetStockText(legacy, $"{placement} · 총 {stack.Capacity}개");
                }
            });
        }

        partial void RefreshStockFields()
        {
            foreach (var refresh in refreshStockCards) refresh();
        }

        partial void ClearStockFields()
        {
            refreshStockCards.Clear();
            surface.generateVisualContent -= DrawStockPlacement;
        }

        static void StockHeading(VisualElement container, string title)
        {
            var heading = new Label(title) { pickingMode = PickingMode.Ignore };
            heading.AddToClassList("authoring-stock-section");
            container.Add(heading);
        }

        static Label StockNote(VisualElement container, string text, string name = null)
        {
            var note = new Label(text) { name = name, pickingMode = PickingMode.Ignore };
            note.AddToClassList("authoring-stock-note");
            note.style.whiteSpace = WhiteSpace.Normal;
            container.Add(note);
            return note;
        }

        static VisualElement StockButtonRow(VisualElement container)
        {
            var row = new VisualElement();
            row.AddToClassList("authoring-stock-actions");
            container.Add(row);
            return row;
        }

        static void SetStockText(Label label, string value)
        {
            if (label.text != value) label.text = value;
        }

        static void SetStockVisible(VisualElement element, bool visible)
        {
            var display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (element.style.display.value != display) element.style.display = display;
        }

        bool ResolveStock(Binding item, out Binding binding, out PartStack stack)
        {
            binding = ResolvePlacementBinding(item);
            stack = null;
            return binding?.stock != null && binding.target && binding.target.TryGetComponent(out stack);
        }

        void EditStock(Binding item, string undoLabel, Func<Binding, PartStack, Action> prepare)
        {
            if (!PlacementFieldsEnabled || !ResolveStock(item, out var binding, out var stack)) return;
            var edit = prepare(binding, stack);
            if (edit == null) return;
            Undo.IncrementCurrentGroup();
            Undo.RegisterCompleteObjectUndo(owner.draft, undoLabel);
            edit();
            owner.Changed();
            surface.MarkDirtyRepaint();
        }

        VisualElement AddStockVector(VisualElement host, Binding item, string title, string name,
            Func<Binding, PartStack, Vector3> read, Action<Binding, Vector3> write,
            ref Action<Binding, PartStack> refresh, bool angular = false, string[] axisMeaning = null, bool allowLegacy = false)
        {
            var row = AddPlacementValueRow(host, title);
            row.name = "authoring-stock-" + name;
            var fields = new FloatField[3];
            for (int axis = 0; axis < 3; axis++)
            {
                int index = axis;
                fields[index] = AddPlacementField(row, StockAxes[index], axisMeaning?[index] ?? title + " " + StockAxes[index], value =>
                    EditStock(item, "Edit World Stock Packing", (binding, stack) =>
                    {
                        if (!allowLegacy && binding.stock.packing?.enabled != true) return null;
                        var next = read(binding, stack);
                        float delta = angular ? Mathf.DeltaAngle(next[index], value) : value - next[index];
                        if (Mathf.Abs(delta) <= .00001f) return null;
                        next[index] = value;
                        return () => write(binding, next);
                    }));
                fields[index].name = row.name + "-" + StockAxes[index].ToLowerInvariant();
            }
            refresh += (binding, stack) =>
            {
                var current = read(binding, stack);
                for (int index = 0; index < 3; index++) SyncPlacementField(fields[index], current[index]);
            };
            return row;
        }

        Toggle AddStockToggle(VisualElement host, Binding item, string label, string name, Func<Binding, bool> read,
            Action<Binding, bool> write, ref Action<Binding, PartStack> refresh)
        {
            var field = new Toggle(label) { name = "authoring-stock-" + name };
            field.AddToClassList("authoring-stock-option");
            host.Add(field);
            field.RegisterValueChangedCallback(evt =>
                EditStock(item, "Edit World Stock Packing", (binding, _) =>
                    binding.stock.packing?.enabled == true && read(binding) != evt.newValue ?
                        () => write(binding, evt.newValue) : null));
            refresh += (binding, _) =>
            {
                bool value = read(binding);
                if (field.value != value) field.SetValueWithoutNotify(value);
            };
            return field;
        }

        void AddStockCount(VisualElement host, Binding item, string label, string name,
            Func<ProcessStockPacking, int, int> read, Func<ProcessStockPacking, int, int, Action> change,
            ref Action<Binding, PartStack> refresh)
        {
            var row = AddPlacementValueRow(host, label);
            var field = new IntegerField { name = "authoring-stock-" + name, isDelayed = true, tooltip = label };
            field.AddToClassList("authoring-stock-count");
            row.Add(field);
            field.RegisterValueChangedCallback(evt => EditStock(item, "Edit Stock Packing Counts", (binding, stock) =>
                binding.stock.packing?.enabled == true ? change(binding.stock.packing, Mathf.Max(1, stock.Capacity), evt.newValue) : null));
            refresh += (binding, stock) =>
            {
                if (field.panel?.focusController?.focusedElement is VisualElement focus && (focus == field || field.Contains(focus)))
                    return;
                int value = read(binding.stock.packing, Mathf.Max(1, stock.Capacity));
                if (field.value != value) field.SetValueWithoutNotify(value);
            };
        }

        VisualElement AddStockPoint(VisualElement host, Binding item, StockHandle handle, ref Action<Binding, PartStack> refresh)
        {
            return AddStockVector(host, item, StockHandleLabels[(int)handle] + " 월드 위치 (m)",
                StockHandleNames[(int)handle],
                (binding, _) => StockPointPosition(binding, handle),
                (binding, value) => SetStockPoint(binding, handle, value), ref refresh);
        }

        void AddStockOffset(VisualElement host, Binding item, string title, string name, Func<ProcessStockPacking, Vector3> read,
            Action<ProcessStockPacking, Vector3> write, ref Action<Binding, PartStack> refresh)
        {
            AddStockVector(host, item, title, name, (binding, _) => binding.frame.rotation * read(binding.stock.packing),
                (binding, value) => write(binding.stock.packing, Quaternion.Inverse(binding.frame.rotation) * value), ref refresh);
        }

        void ChooseStockHandle(Binding item, StockHandle handle)
        {
            if (!PlacementFieldsEnabled || !ResolveStock(item, out var binding, out _)) return;
            SelectBinding(binding);
            stockHandleTarget = binding.target;
            stockHandle = handle;
            SetHoverAxis(Vector3.zero);
            RefreshStockFields();
            surface.MarkDirtyRepaint();
        }

        StockHandle ResolveStockHandle(Binding item)
        {
            var cfg = item.stock?.packing;
            if (cfg?.enabled != true || stockHandleTarget != item.target) return StockHandle.Start;
            if (!cfg.curve && (stockHandle == StockHandle.Control1 || stockHandle == StockHandle.Control2))
                return StockHandle.Start;
            if (stockHandle == StockHandle.MoveExample || stockHandle == StockHandle.RotateExample)
                if (!item.target.TryGetComponent<PartStack>(out var stack) || !stack.InventoryExample)
                    return StockHandle.Start;
            return stockHandle;
        }

        Vector3 StockPointPosition(Binding item, StockHandle handle)
        {
            if (stockGestureBinding == item && stockGestureHandle == handle) return stockGesturePosition;
            if (handle == StockHandle.Start) return item.target.position;
            var cfg = item.stock.packing;
            var stored = handle == StockHandle.End ? cfg.end : handle == StockHandle.Control1 ? cfg.control1 : cfg.control2;
            return owner.PackingWorld(stored, item.stock, item.frame);
        }

        void SetStockPoint(Binding item, StockHandle handle, Vector3 world)
        {
            Vector3 stored = owner.PackingLocal(world, item.stock, item.frame);
            var cfg = item.stock.packing;
            switch (handle)
            {
                case StockHandle.Start: item.stock.inventory.position = stored; break;
                case StockHandle.End: cfg.end = stored; break;
                case StockHandle.Control1: cfg.control1 = stored; break;
                case StockHandle.Control2: cfg.control2 = stored; break;
            }
        }

        Vector3 StockHandlePosition(Binding item)
        {
            if (item.role != "Stock") return item.target.position;
            var handle = ResolveStockHandle(item);
            if (handle == StockHandle.MoveExample || handle == StockHandle.RotateExample)
                return item.target.GetComponent<PartStack>().InventoryExample.position;
            return StockPointPosition(item, handle);
        }

        bool StockUsesRotationHandle(Binding item) => item.role == "Stock" &&
            ResolveStockHandle(item) == StockHandle.RotateExample;

        bool StockOverridesDefaultAxis(Binding item) => item.role == "Stock" &&
            ResolveStockHandle(item) != StockHandle.Start;

        bool TryBeginStockGesture(Camera camera, Vector2 pointer, Ray ray)
        {
            var item = selected;
            if (item == null || !item.target) return false;
            var handle = ResolveStockHandle(item);
            if (handle == StockHandle.Start) return false;
            var origin = StockHandlePosition(item);
            Vector3 axis, radial = default;
            float axisOffset = 0f;
            if (handle == StockHandle.RotateExample)
            {
                if (!TryPickStockRotation(camera, origin, pointer, ray, out axis, out radial)) return false;
            }
            else if (!TryPickAxis(camera, item, pointer, out axis) || !TryAxisOffset(ray, origin, axis, out axisOffset))
                return false;

            stockGestureBinding = item;
            stockGestureHandle = handle;
            stockGestureOrigin = stockGesturePosition = origin;
            stockGestureAxis = axis;
            stockGestureAxisOffset = axisOffset;
            stockGestureRadial = radial;
            SetHoverAxis(axis);
            if (handle == StockHandle.MoveExample || handle == StockHandle.RotateExample)
            {
                stockGestureExample = item.target.GetComponent<PartStack>().InventoryExample;
                stockGestureOriginalRotation = stockGestureRotation = stockGestureExample.rotation;
            }
            surface.MarkDirtyRepaint();
            return true;
        }

        bool UpdateStockGesture(PointerMoveEvent evt, Vector2 pointer, Ray ray)
        {
            if (!stockGestureActive) return false;
            if (!ShowPlacement || !MatchingPreview || selected != stockGestureBinding)
            {
                EndGesture(false);
                return true;
            }

            bool moved = (pointer - firstPointer).sqrMagnitude >= 9f;
            if (stockGestureHandle == StockHandle.RotateExample)
            {
                if (!TryStockRadial(ray, stockGestureOrigin, stockGestureAxis, out var radial)) return true;
                float angle = moved ? Vector3.SignedAngle(stockGestureRadial, radial, stockGestureAxis) : 0f;
                if (evt.shiftKey) angle = Mathf.Round(angle / 15f) * 15f;
                stockGestureRotation = Quaternion.AngleAxis(angle, stockGestureAxis) * stockGestureOriginalRotation;
                if (stockGestureExample) stockGestureExample.rotation = stockGestureRotation;
            }
            else
            {
                if (!TryAxisOffset(ray, stockGestureOrigin, stockGestureAxis, out var offset)) return true;
                float meters = moved ? offset - stockGestureAxisOffset : 0f;
                if (evt.shiftKey) meters = Mathf.Round(meters * 10f) * .1f;
                stockGesturePosition = stockGestureOrigin + stockGestureAxis * meters;
                if (stockGestureExample) stockGestureExample.position = stockGesturePosition;
            }
            surface.MarkDirtyRepaint();
            return true;
        }

        void EndStockGesture(bool apply)
        {
            if (!stockGestureActive) return;
            var item = stockGestureBinding;
            stockGestureBinding = null;
            if (stockGestureExample)
                stockGestureExample.SetPositionAndRotation(stockGestureOrigin, stockGestureOriginalRotation);
            stockGestureExample = null;
            SetHoverAxis(Vector3.zero);
            surface.MarkDirtyRepaint();
            if (!apply || !owner || !owner.draft || owner.sceneEditing != bound || !MatchingPreview ||
                selected != item || item.stock.packing?.enabled != true) return;

            Vector3 translation = stockGesturePosition - stockGestureOrigin;
            Action edit;
            if (stockGestureHandle == StockHandle.RotateExample)
            {
                if (Quaternion.Angle(stockGestureRotation, stockGestureOriginalRotation) < .01f) return;
                edit = () => item.stock.itemEuler = (Quaternion.Inverse(item.frame.rotation) * stockGestureRotation).eulerAngles;
            }
            else
            {
                if (translation.sqrMagnitude < .000001f) return;
                if (stockGestureHandle == StockHandle.MoveExample)
                    edit = () => item.stock.packing.offset += Quaternion.Inverse(item.frame.rotation) * translation;
                else
                    edit = () => SetStockPoint(item, stockGestureHandle, stockGesturePosition);
            }
            Undo.IncrementCurrentGroup();
            Undo.RegisterCompleteObjectUndo(owner.draft, "Move Stock Packing Handle");
            edit();
            owner.Changed();
        }

        void DrawStockPlacement(MeshGenerationContext context)
        {
            var camera = Camera;
            if (!ShowPlacement || !MatchingPreview || !camera ||
                selected is not { role: "Stock" } item || item.stock?.packing?.enabled != true ||
                !item.target || !item.target.TryGetComponent<PartStack>(out var stack)) return;

            var paint = context.painter2D;
            var start = StockPointPosition(item, StockHandle.Start);
            var end = StockPointPosition(item, StockHandle.End);
            if (item.stock.packing.curve)
            {
                var control1 = StockPointPosition(item, StockHandle.Control1);
                var control2 = StockPointPosition(item, StockHandle.Control2);
                DrawStockSegment(paint, camera, start, control1, StockSlotColor, 1f);
                DrawStockSegment(paint, camera, end, control2, StockSlotColor, 1f);
                var previous = start;
                const int steps = 24;
                for (int point = 1; point <= steps; point++)
                {
                    var current = StockPackingGeometry.Curve(start, control1, control2, end, point / (float)steps);
                    DrawStockSegment(paint, camera, previous, current, StockPathColor, 1.75f);
                    previous = current;
                }
                DrawStockDot(paint, camera, control1, StockSlotColor);
                DrawStockDot(paint, camera, control2, StockSlotColor);
            }
            else
                DrawStockSegment(paint, camera, start, end, StockPathColor, 1.75f);
            DrawStockDot(paint, camera, end, StockPathColor);

            if (stack.HasWorldPacking)
                for (int index = 0; index < stack.Capacity; index++)
                    DrawStockDot(paint, camera, stack.PackedSlotWorld(index), StockSlotColor, 2f);

            var handle = ResolveStockHandle(item);
            if (handle == StockHandle.Start) return;
            var position = StockHandlePosition(item);
            DrawStockDot(paint, camera, position, SelectionColor, 5.5f);
            if (handle == StockHandle.RotateExample)
                DrawStockRotation(paint, camera, position);
        }

        void DrawStockDot(Painter2D paint, Camera camera, Vector3 world, Color color, float size = 4f)
        {
            if (Project(camera, world, out var point, out _) && surface.contentRect.Contains(point))
                DrawMarker(paint, point, size, color);
        }

        void DrawStockSegment(Painter2D paint, Camera camera, Vector3 a, Vector3 b, Color color, float width)
        {
            if (!Project(camera, a, out var from, out _) || !Project(camera, b, out var to, out _)) return;
            paint.BeginPath();
            paint.MoveTo(from);
            paint.LineTo(to);
            Stroke(paint, color, width);
        }

        bool StockRingRadius(Camera camera, Vector3 origin, out float radius)
        {
            radius = 0;
            if (!Project(camera, origin, out var point, out float depth) || !surface.contentRect.Contains(point))
                return false;
            float halfHeight = camera.orthographic ? camera.orthographicSize
                : depth * Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad);
            radius = 84f * halfHeight / (surface.layout.height * camera.rect.height);
            return float.IsFinite(radius) && radius > 0f;
        }

        static Vector3 StockRingPoint(Vector3 origin, Vector3 u, Vector3 v, float radius, int segment)
        {
            const int segments = 32;
            float angle = segment * (2f * Mathf.PI / segments);
            return origin + radius * (u * Mathf.Cos(angle) + v * Mathf.Sin(angle));
        }

        static void StockRingBasis(Vector3 axis, out Vector3 u, out Vector3 v)
        {
            u = Vector3.Cross(axis, axis == Vector3.up ? Vector3.forward : Vector3.up);
            v = Vector3.Cross(axis, u);
        }

        static bool TryStockRadial(Ray ray, Vector3 origin, Vector3 axis, out Vector3 radial)
        {
            radial = Vector3.zero;
            var plane = new Plane(axis, origin);
            if (Mathf.Abs(Vector3.Dot(ray.direction, axis)) < .05f || !plane.Raycast(ray, out float distance))
                return false;
            radial = ray.GetPoint(distance) - origin;
            return radial.sqrMagnitude > .000001f;
        }

        bool TryPickStockRotation(Camera camera, Vector3 origin, Vector2 pointer, Ray ray, out Vector3 picked, out Vector3 radial)
        {
            picked = radial = default;
            if (!StockRingRadius(camera, origin, out float radius)) return false;
            float closest = 8f * 8f;
            for (int index = 0; index < 3; index++)
            {
                var axis = index == 0 ? Vector3.right : index == 1 ? Vector3.up : Vector3.forward;
                if (!TryStockRadial(ray, origin, axis, out var candidate)) continue;
                StockRingBasis(axis, out var u, out var v);
                var a = StockRingPoint(origin, u, v, radius, 0);
                for (int segment = 1; segment <= 32; segment++)
                {
                    var b = StockRingPoint(origin, u, v, radius, segment);
                    if (Project(camera, a, out var from, out _) && Project(camera, b, out var to, out _))
                    {
                        var delta = to - from;
                        if (delta.sqrMagnitude > .001f)
                        {
                            float fraction = Mathf.Clamp01(Vector2.Dot(pointer - from, delta) / delta.sqrMagnitude);
                            float distance = (pointer - (from + delta * fraction)).sqrMagnitude;
                            if (distance < closest)
                            {
                                closest = distance;
                                picked = axis;
                                radial = candidate;
                            }
                        }
                    }
                    a = b;
                }
            }
            return picked != Vector3.zero;
        }

        void DrawStockRotation(Painter2D paint, Camera camera, Vector3 origin)
        {
            if (!StockRingRadius(camera, origin, out float radius)) return;
            for (int index = 0; index < 3; index++)
            {
                var axis = index == 0 ? Vector3.right : index == 1 ? Vector3.up : Vector3.forward;
                var color = index == 0 ? WorldX : index == 1 ? WorldY : WorldZ;
                StockRingBasis(axis, out var u, out var v);
                var a = StockRingPoint(origin, u, v, radius, 0);
                for (int segment = 1; segment <= 32; segment++)
                {
                    var b = StockRingPoint(origin, u, v, radius, segment);
                    DrawStockSegment(paint, camera, a, b, color, stockGestureActive && stockGestureAxis == axis ? 3f : 1.75f);
                    a = b;
                }
            }
        }
    }
}
#endif

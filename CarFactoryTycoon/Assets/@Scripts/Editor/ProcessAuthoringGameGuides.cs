#if UNITY_EDITOR
using System;
using Binding = ProcessAuthoringSceneEditing.Binding;
using UnityEngine;
using UnityEngine.UIElements;

public sealed partial class ProcessAuthoringWindow
{
    sealed partial class GameEditing
    {
        static readonly Color Ink = new(.03f, .06f, .10f, .94f);
        static readonly Color SelectionColor = new(.38f, 1f, .87f);
        static readonly Color FetchColor = new(.39f, .89f, 1f);
        static readonly Color ApproachColor = new(1f, .78f, .34f);
        static readonly Color WorkColor = new(1f, .52f, .77f);
        static readonly Color CarryColor = new(.78f, .61f, 1f);
        static readonly Color WorldX = new(1f, .45f, .35f);
        static readonly Color WorldY = new(.58f, 1f, .46f);
        static readonly Color WorldZ = new(.43f, .71f, 1f);
        Vector3 hoverAxis;
        AssemblyPart[] guideParts = Array.Empty<AssemblyPart>();
        PrototypeProcessCrew guideCrew;

        void RefreshGuideContext()
        {
            guideParts = preview.Car ? preview.Car.GetComponentsInChildren<AssemblyPart>(true) : Array.Empty<AssemblyPart>();
            guideCrew = null;
            if (preview.FuelMode) return;
            foreach (var crew in preview.progression.GetComponents<PrototypeProcessCrew>())
                if (crew.processIndex == owner.processIndex)
                {
                    guideCrew = crew;
                    break;
                }
        }

        Label NewMarkerLabel(string caption)
        {
            var label = new Label(caption) { pickingMode = PickingMode.Ignore };
            label.style.position = Position.Absolute;
            label.style.backgroundColor = Ink;
            label.style.fontSize = 12;
            label.style.paddingLeft = label.style.paddingRight = 5;
            label.style.paddingTop = label.style.paddingBottom = 2;
            label.style.marginLeft = label.style.marginRight = 0;
            label.style.marginTop = label.style.marginBottom = 0;
            label.style.borderTopLeftRadius = label.style.borderTopRightRadius = 3;
            label.style.borderBottomLeftRadius = label.style.borderBottomRightRadius = 3;
            surface.Add(label);
            return label;
        }

        void UpdateMarkerLabels()
        {
            var camera = Camera;
            if (!camera) return;
            markerRects.Clear();
            var selection = selected;
            int selectedIndex = bindings.IndexOf(selection);
            if (selectedIndex >= 0) PlaceMarkerLabel(camera, selectedIndex, true);
            UpdateDistanceLabels(camera);
            for (int i = 0; i < markerLabels.Count; i++)
                if (i != selectedIndex) PlaceMarkerLabel(camera, i, false);
        }

        void PlaceMarkerLabel(Camera camera, int index, bool active)
        {
            var item = bindings[index];
            var label = markerLabels[index];
            if (!item.target || !Project(camera, item.target.position, out var point, out _) ||
                !surface.contentRect.Contains(point))
            {
                label.style.display = DisplayStyle.None;
                return;
            }

            float width = markerLabelWidths[index];
            if (width <= 0f)
            {
                width = label.MeasureTextSize(label.text, 0, VisualElement.MeasureMode.Undefined,
                    0, VisualElement.MeasureMode.Undefined).x + 12f;
                if (!float.IsFinite(width)) return;
                markerLabelWidths[index] = width;
            }
            const float labelHeight = 19;
            var rect = new Rect(Mathf.Clamp(point.x + 10, 2, Mathf.Max(2, surface.layout.width - width - 2)),
                Mathf.Max(2, point.y - 25), width, labelHeight);
            for (int row = 0; row < 4; row++, rect.y += labelHeight + 2)
            {
                if (rect.yMax > surface.layout.height - 2) break;
                bool overlaps = OverlapsEditingDocks(rect);
                foreach (var other in markerRects)
                    if (other.Overlaps(rect))
                    {
                        overlaps = true;
                        break;
                    }
                if (overlaps) continue;
                markerRects.Add(rect);
                label.style.left = rect.x;
                label.style.top = rect.y;
                label.style.color = active ? SelectionColor : PlacementMarkerColor(item.role);
                label.style.unityFontStyleAndWeight = active ? FontStyle.Bold : FontStyle.Normal;
                label.style.display = DisplayStyle.Flex;
                return;
            }
            label.style.display = DisplayStyle.None;
        }

        void DrawPlacement(MeshGenerationContext context)
        {
            var camera = Camera;
            if (!camera) return;
            var paint = context.painter2D;
            bool showPlacement = ShowPlacement && MatchingPreview;
            if (showPlacement)
            {
                DrawGroundLayout(paint, camera);
                DrawGuides(paint, camera);
            }
            DrawDetails(paint, camera);
            if (!showPlacement) return;
            var selection = selected;
            foreach (var item in bindings)
            {
                if (!item.target || !Project(camera, item.target.position, out var at, out _) ||
                    !surface.contentRect.Contains(at)) continue;
                var color = item == selection ? SelectionColor : PlacementMarkerColor(item.role);
                DrawMarker(paint, at, item == selection ? 6f : 4.5f, color);
            }
            if (selection?.target && !StockUsesRotationHandle(selection)) DrawAxes(paint, camera, selection);
        }

        static Color PlacementMarkerColor(string role) =>
            role == "Install" ? CarryColor : ProcessAuthoringMarkers.ColorFor(role);

        static void DrawMarker(Painter2D paint, Vector2 at, float size, Color color)
        {
            paint.BeginPath();
            paint.MoveTo(at + Vector2.up * size);
            paint.LineTo(at + Vector2.right * size);
            paint.LineTo(at + Vector2.down * size);
            paint.LineTo(at + Vector2.left * size);
            paint.ClosePath();
            paint.fillColor = color;
            paint.Fill();
            paint.strokeColor = Ink;
            paint.lineWidth = 1.75f;
            paint.Stroke();
        }

        static int AxisCount(Binding item) => item.role == "Stop" ? 1 : 3;

        static Vector3 AxisDirection(Binding item, int index)
        {
            if (item.role == "Stop") return item.frame.rotation * Vector3.forward;
            return index == 0 ? Vector3.right : index == 1 ? Vector3.up : Vector3.forward;
        }

        bool TryAxisSegment(Camera camera, Binding item, Vector3 axis, out Vector2 from, out Vector2 to)
        {
            to = default;
            var world = StockHandlePosition(item);
            if (!Project(camera, world, out from, out float depth) || !surface.contentRect.Contains(from))
                return false;
            float halfHeight = camera.orthographic ? camera.orthographicSize
                : depth * Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad);
            float size = 112f * halfHeight / (surface.layout.height * camera.rect.height);
            return Project(camera, world + axis * size, out to, out _) &&
                (to - from).sqrMagnitude >= 13f * 13f;
        }

        bool TryPickAxis(Camera camera, Binding item, Vector2 pointer, out Vector3 axis)
        {
            axis = default;
            float closest = 8f * 8f;
            int count = AxisCount(item);
            for (int i = 0; i < count; i++)
            {
                var direction = AxisDirection(item, i);
                if (!TryAxisSegment(camera, item, direction, out var from, out var to)) continue;
                var delta = to - from;
                float length = delta.magnitude;
                if ((pointer - from).sqrMagnitude < 9f * 9f) continue;
                float fraction = Mathf.Clamp(Vector2.Dot(pointer - from, delta) / delta.sqrMagnitude, 9f / length, 1f);
                float sq = (pointer - (from + delta * fraction)).sqrMagnitude;
                if (sq > closest) continue;
                closest = sq;
                axis = direction;
            }
            return axis.sqrMagnitude > 0f;
        }

        void UpdateAxisHover(Vector2 pointer)
        {
            var item = selected;
            var camera = Camera;
            SetHoverAxis(ShowPlacement && item?.target && camera &&
                TryPickAxis(camera, item, pointer, out var axis) ? axis : Vector3.zero);
        }

        void SetHoverAxis(Vector3 axis)
        {
            if (hoverAxis == axis) return;
            hoverAxis = axis;
            surface.MarkDirtyRepaint();
        }

        void DrawAxes(Painter2D paint, Camera camera, Binding item)
        {
            int count = AxisCount(item);
            for (int i = 0; i < count; i++)
            {
                var direction = AxisDirection(item, i);
                if (!TryAxisSegment(camera, item, direction, out var from, out var to)) continue;
                bool editing = dragged == item ? direction == dragAxis : direction == hoverAxis;
                var color = count == 1 ? FetchColor : i == 0 ? WorldX : i == 1 ? WorldY : WorldZ;
                var along = (to - from).normalized;
                var cross = new Vector2(-along.y, along.x);
                Vector2 baseOfHead = to - along * 9f;
                paint.BeginPath();
                paint.MoveTo(from + along * 6f);
                paint.LineTo(baseOfHead);
                Stroke(paint, color, editing ? 3f : 2f);

                paint.BeginPath();
                paint.MoveTo(to);
                paint.LineTo(baseOfHead + cross * 4.5f);
                paint.LineTo(baseOfHead - cross * 4.5f);
                paint.ClosePath();
                paint.fillColor = color;
                paint.Fill();
                paint.strokeColor = Ink;
                paint.lineWidth = 1f;
                paint.Stroke();
            }
        }

        void DrawGuides(Painter2D paint, Camera camera)
        {
            if (!owner || preview.FuelMode || owner.processIndex >= owner.draft.processes.Count) return;
            var record = owner.draft.processes[owner.processIndex];
            var role = preview.robotMode ? ProcessActorKind.Robot : ProcessActorKind.Worker;
            ProcessActorLayout actor = null;
            int index = 0;
            foreach (var candidate in record.actors)
                if (candidate.kind == role && index++ == owner.actorIndex)
                {
                    actor = candidate;
                    break;
                }
            if (actor == null) return;
            var entry = preview.progression.processes[owner.processIndex];
            var frame = ProcessAuthoringLayout.Frame(preview.progression, entry);
            var stock = record.stocks.Count == 0 ? null : record.stocks[Mathf.Clamp(owner.stockIndex, 0, record.stocks.Count - 1)];
            if (preview.robotMode && stock?.part != actor.part)
                stock = record.stocks.Find(value => value.part == actor.part);
            var partType = stock?.part ?? (preview.robotMode ? actor.part : PartType.None);
            var car = preview.Car;
            var vehicle = car ? owner.draft.FindVehicle(car.authoringVehicleId) : null;
            ProcessVehicleOverride tuning = null;
            if (vehicle != null)
                foreach (var item in vehicle.overrides)
                    if (item.processId == record.id && item.actorId == actor.id &&
                        (item.part == PartType.None || item.part == partType))
                    {
                        tuning = item;
                        if (item.part == partType) break;
                    }

            Vector3 Position(AuthoringPose pose, int side) =>
                ProcessAuthoringLayout.WithDistance(pose, side, owner.draft.actorDistance).WorldPosition(frame);
            Vector3 Point(string key, Vector3 fallback)
            {
                foreach (var item in bindings)
                {
                    if (item.role != key || !item.target) continue;
                    if (item.actor == actor || item.stock != null && item.stock == stock)
                        return item.target.position;
                }
                return fallback;
            }

            var pickup = stock != null
                ? Point("Pickup", Position(stock.pickup, stock.side))
                : Position(preview.robotMode ? actor.robotPickup : actor.home, actor.side);
            Vector3? attachment = null;
            if (car)
                foreach (var part in guideParts)
                    if (part && part.myType == partType)
                    {
                        float progress = guideCrew ? guideCrew.PreviewStopProgress(car) : car.pathProgress;
                        var parked = ProcessAuthoringLayout.FrameAt(preview.progression.mainSpline, progress);
                        attachment = parked.position + parked.rotation * Quaternion.Inverse(car.transform.rotation)
                            * (part.AttachmentWorldPosition - car.transform.position);
                        break;
                    }
            if (preview.robotMode)
            {
                var rest = Point("Rest", Position(actor.robotRest, actor.side));
                DrawPath(paint, camera, frame.rotation, rest, pickup, null, FetchColor);
                if (attachment.HasValue)
                    DrawPath(paint, camera, frame.rotation, pickup, attachment.Value, null, CarryColor);
                return;
            }
            var home = Point("Home", Position(actor.home, actor.side));
            var wait = tuning?.overrideWait == true ? Position(tuning.assemblyWait, actor.side)
                : Point("Wait", Position(actor.assemblyWait, actor.side));
            bool hasWork = actor.hasWorkPose || tuning?.overrideWork == true;
            var work = tuning?.overrideWork == true ? Position(tuning.workPose, actor.side)
                : Point("Work", Position(actor.workPose, actor.side));
            var fetch = tuning?.overridePaths == true ? tuning.fetchPath : actor.fetchPath;
            var approach = tuning?.overridePaths == true ? tuning.approachPath : actor.approachPath;
            var walk = tuning?.overridePaths == true ? tuning.walkPath : actor.walkPath;
            var carry = tuning?.overridePaths == true ? tuning.carryPath : actor.carryPath;
            var floorPickup = new Vector3(pickup.x, home.y, pickup.z);
            DrawPath(paint, camera, frame.rotation, home, floorPickup, fetch, FetchColor);
            DrawPath(paint, camera, frame.rotation, floorPickup, wait, approach, ApproachColor);
            if (hasWork)
                DrawPath(paint, camera, frame.rotation, wait, work, walk, WorkColor);
            if (attachment.HasValue)
                DrawPath(paint, camera, frame.rotation, (hasWork ? work : wait) + Vector3.up, attachment.Value, carry, CarryColor);
        }

        void DrawPath(Painter2D paint, Camera camera, Quaternion rotation, Vector3 from, Vector3 to,
            AuthoringCurve curve, Color color)
        {
            if ((from - to).sqrMagnitude < .0001f) return;
            bool curved = curve?.enabled == true;
            var lift = Vector3.up * .035f;
            from += lift;
            to += lift;
            int segments = curved ? 24 : Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(from, to) * 8f), 6, 48);
            bool previousVisible = Project(camera, from, out var previous, out _);
            paint.BeginPath();
            bool drawing = false;
            for (int i = 1; i <= segments; i++)
            {
                float t = i / (float)segments;
                var world = curved ? ProcessAuthoringPath.Evaluate(curve, rotation, from, to, t) : Vector3.Lerp(from, to, t);
                bool visible = Project(camera, world, out var point, out _);
                if (visible && previousVisible && (curved || i % 2 == 1) &&
                    (surface.contentRect.Contains(point) || surface.contentRect.Contains(previous)))
                {
                    if (!drawing) paint.MoveTo(previous);
                    paint.LineTo(point);
                    drawing = true;
                }
                else drawing = false;
                previous = point;
                previousVisible = visible;
            }
            Stroke(paint, color, curved ? 2.1f : 1.6f);
        }

        static void Stroke(Painter2D paint, Color color, float width)
        {
            paint.strokeColor = Ink;
            paint.lineWidth = width + 2f;
            paint.Stroke();
            paint.strokeColor = color;
            paint.lineWidth = width;
            paint.Stroke();
        }
    }
}
#endif

#if UNITY_EDITOR
using System.Collections.Generic;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Binding = ProcessAuthoringSceneEditing.Binding;

public sealed partial class ProcessAuthoringWindow
{
    sealed partial class GameEditing
    {
        static readonly Color StationFootprint = new(.65f, .90f, .91f, .8f);
        static readonly Color SafetyFootplate = new(1f, .80f, .42f, .9f);
        static readonly Color EdgeDistance = new(.94f, .96f, .81f);
        readonly List<(Pose frame, Bounds bounds, Color color, bool selected)> objectFootprints = new();
        readonly List<(Vector3 from, Vector3 to)> edgeMeasurements = new();
        readonly List<Label> distanceLabels = new();
        readonly List<(Transform bar, Bounds rectangle)> guideFeet = new();
        readonly Dictionary<Mesh, Vector3[]> guideMeshVertices = new();
        readonly Dictionary<RoboticArmIK, Renderer[]> baseRenderers = new();
        MeshRenderer[] controlRenderers = System.Array.Empty<MeshRenderer>();
        Transform belt;
        Vector3[] beltVertices = System.Array.Empty<Vector3>();
        int[] beltTriangles = System.Array.Empty<int>();
        Pose beltFrame, stationFrame;
        Renderer[] carFootprintRenderers = System.Array.Empty<Renderer>();
        Bounds fixedStationBounds, stationBounds;
        bool hasFixedStationBounds, hasStationBounds, hasFloor;
        float floorY;

        void RebuildGroundGuideContext()
        {
            guideFeet.Clear();
            controlRenderers = System.Array.Empty<MeshRenderer>();
            hasFixedStationBounds = false;
            hasStationBounds = false;
            var sceneGeometry = preview.transform.Find("V46 line and floor");
            var slab = sceneGeometry ? sceneGeometry.Find("Production slab") : null;
            var floor = slab ? slab.GetComponent<Renderer>() : null;
            hasFloor = floor;
            if (hasFloor) floorY = floor.bounds.max.y + .012f;
            CacheBelt(sceneGeometry ? sceneGeometry.Find("Production belt") : null);
            if (!hasFloor || preview.FuelMode || owner.processIndex < 0 ||
                owner.processIndex >= preview.processRoots.Length) return;

            var process = preview.processRoots[owner.processIndex];
            var entry = preview.progression.processes[owner.processIndex];
            stationFrame = ProcessAuthoringLayout.Frame(preview.progression, entry);
            var toStation = Matrix4x4.TRS(stationFrame.position, stationFrame.rotation, Vector3.one).inverse;
            var guides = process.transform.Find("V46 production equipment/" + FactoryStationCells.GuideGroup);
            if (guides)
                foreach (Transform bar in guides)
                {
                    var mesh = bar.GetComponentInChildren<MeshFilter>();
                    if (!mesh || !mesh.sharedMesh) continue;
                    if (mesh.TryGetComponent<Renderer>(out var renderer))
                        AddFootprintBounds(renderer.localBounds, toStation * renderer.localToWorldMatrix,
                            ref fixedStationBounds, ref hasFixedStationBounds);
                    AddGuideFeet(bar, mesh);
                }
            if (FactoryStationCells.HasControl(entry))
            {
                var control = entry.hiringPost.Find(FactoryStationCells.ControlVisual);
                controlRenderers = control.GetComponentsInChildren<MeshRenderer>();
            }
            carFootprintRenderers = preview.Car
                ? preview.Car.GetComponentsInChildren<Renderer>(true) : System.Array.Empty<Renderer>();
        }

        void CacheBelt(Transform source)
        {
            if (belt == source) return;
            belt = source;
            beltVertices = System.Array.Empty<Vector3>();
            beltTriangles = System.Array.Empty<int>();
            if (!belt || !belt.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh ||
                !filter.sharedMesh.isReadable) return;

            var forward = Vector3.ProjectOnPlane(belt.forward, Vector3.up);
            beltFrame = new Pose(belt.position, Quaternion.LookRotation(forward, Vector3.up));
            var toBelt = Matrix4x4.TRS(beltFrame.position, beltFrame.rotation, Vector3.one).inverse *
                belt.localToWorldMatrix;
            beltVertices = filter.sharedMesh.vertices;
            for (int i = 0; i < beltVertices.Length; i++)
                beltVertices[i] = toBelt.MultiplyPoint3x4(beltVertices[i]);
            beltTriangles = filter.sharedMesh.triangles;
        }

        void AddGuideFeet(Transform bar, MeshFilter filter)
        {
            var mesh = filter.sharedMesh;
            if (!guideMeshVertices.TryGetValue(mesh, out var source))
            {
                // These FBX meshes keep Read/Write disabled in the importer.
                using var data = MeshUtility.AcquireReadOnlyMeshData(mesh);
                using var vertices = new NativeArray<Vector3>(data[0].vertexCount, Allocator.Temp);
                data[0].GetVertices(vertices);
                source = vertices.ToArray();
                guideMeshVertices.Add(mesh, source);
            }

            // Both feet are in the same mesh. Use their outer edges as one U-bar footprint.
            var toBar = bar.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            float bottom = float.PositiveInfinity;
            foreach (var vertex in source) bottom = Mathf.Min(bottom, toBar.MultiplyPoint3x4(vertex).y);
            var rectangle = default(Bounds);
            bool found = false;
            foreach (var vertex in source)
            {
                var point = toBar.MultiplyPoint3x4(vertex);
                if (point.y <= bottom + .002f)
                    IncludePoint(new Vector3(point.x, 0f, point.z), ref rectangle, ref found);
            }
            if (found && rectangle.size.x > .01f && rectangle.size.z > .01f)
                guideFeet.Add((bar, rectangle));
        }

        void RefreshGroundLayout(Camera camera)
        {
            objectFootprints.Clear();
            edgeMeasurements.Clear();
            stationBounds = fixedStationBounds;
            hasStationBounds = hasFixedStationBounds;
            if (!hasFloor || preview.FuelMode) return;

            var toStation = Matrix4x4.TRS(stationFrame.position, stationFrame.rotation, Vector3.one).inverse;
            var selection = selected;
            var selectedPart = selection?.actor?.part ?? selection?.stock?.part ?? PartType.None;
            foreach (var binding in bindings)
            {
                if (binding.role == "Actor")
                {
                    var position = ActorBase(binding);
                    IncludePoint(toStation.MultiplyPoint3x4(position), ref stationBounds, ref hasStationBounds);
                    if (TryMeasureEdge(position, out var from, out var to)) edgeMeasurements.Add((from, to));
                }

                if (binding.role != "Stop" && binding.role != "Stock" && binding.role != "Actor" && binding.role != "Control") continue;
                if (!TryFootprint(binding, camera, out var pose, out var bounds)) continue;
                AddFootprintBounds(bounds, toStation * Matrix4x4.TRS(pose.position, pose.rotation, Vector3.one),
                    ref stationBounds, ref hasStationBounds);

                // Keep the individual rectangles scoped to the selected part on a shared station.
                var part = binding.actor?.part ?? binding.stock?.part ?? PartType.None;
                if (selectedPart != PartType.None && part != PartType.None && selectedPart != part) continue;
                bool highlighted = selection == binding || binding.stock != null && binding.stock == selection?.stock ||
                    binding.actor != null && binding.actor == selection?.actor;
                Color color = binding.role == "Stop" ? new Color(.62f, .84f, 1f) :
                    binding.role == "Stock" ? new Color(1f, .79f, .47f) :
                    binding.role == "Control" ? new Color(.82f, .78f, 1f) : new Color(.65f, .92f, .81f);
                color.a = highlighted ? .90f : .60f;
                objectFootprints.Add((pose, bounds, color, highlighted));
            }
        }

        Vector3 ActorBase(Binding binding)
        {
            // The worker's editable initial stance and the arm's actual pedestal share the ground datum.
            var position = binding.target.position;
            if (binding.selectionTarget && binding.selectionTarget.TryGetComponent<StationController>(out var station)
                && station.robotArm)
            {
                var pedestal = station.robotArm.transform.Find(FactoryStationCells.PedestalName);
                var renderer = pedestal ? pedestal.GetComponentInChildren<Renderer>() : null;
                if (renderer) position = renderer.bounds.center;
            }
            position.y = floorY;
            return position;
        }

        bool TryMeasureEdge(Vector3 position, out Vector3 from, out Vector3 to)
        {
            from = position;
            to = position;
            if (beltTriangles.Length == 0) return false;
            var local = Quaternion.Inverse(beltFrame.rotation) * (position - beltFrame.position);
            if (!TryBeltCrossSection(beltVertices, beltTriangles, local.z, out float left, out float right))
                return false;
            local.x = Mathf.Abs(local.x - left) <= Mathf.Abs(local.x - right) ? left : right;
            to = beltFrame.position + beltFrame.rotation * local;
            return true;
        }

        static bool TryBeltCrossSection(Vector3[] vertices, int[] triangles, float along, out float left, out float right)
        {
            float min = float.PositiveInfinity, max = float.NegativeInfinity;
            // Intersect the actual belt triangles with a plane across the conveyor at the actor's station.
            for (int i = 0; i < triangles.Length; i += 3)
            {
                var a = vertices[triangles[i]];
                var b = vertices[triangles[i + 1]];
                var c = vertices[triangles[i + 2]];
                if (along < Mathf.Min(a.z, Mathf.Min(b.z, c.z)) || along > Mathf.Max(a.z, Mathf.Max(b.z, c.z)))
                    continue;
                Intersect(a, b);
                Intersect(b, c);
                Intersect(c, a);
            }
            left = min;
            right = max;
            return max > min;

            void Intersect(Vector3 a, Vector3 b)
            {
                if (along < Mathf.Min(a.z, b.z) || along > Mathf.Max(a.z, b.z)) return;
                if (a.z == b.z)
                {
                    Include(a.x);
                    Include(b.x);
                    return;
                }
                Include(Mathf.LerpUnclamped(a.x, b.x, (along - a.z) / (b.z - a.z)));
            }

            void Include(float x)
            {
                min = Mathf.Min(min, x);
                max = Mathf.Max(max, x);
            }
        }

        void AddStationFocusPoints(List<Vector3> points)
        {
            if (!hasFloor || !hasStationBounds) return;
            var min = stationBounds.min;
            var max = stationBounds.max;
            points.Add(GroundPoint(stationFrame, min.x, min.z));
            points.Add(GroundPoint(stationFrame, max.x, min.z));
            points.Add(GroundPoint(stationFrame, max.x, max.z));
            points.Add(GroundPoint(stationFrame, min.x, max.z));
        }

        Vector3 GroundPoint(Pose frame, float x, float z)
        {
            var point = frame.position + frame.rotation * new Vector3(x, 0f, z);
            point.y = floorY;
            return point;
        }

        void DrawGroundLayout(Painter2D paint, Camera camera)
        {
            if (!hasFloor) return;
            if (hasStationBounds && stationBounds.size.x > .01f && stationBounds.size.z > .01f)
            {
                var min = stationBounds.min;
                var max = stationBounds.max;
                DrawGroundQuad(paint, camera, GroundPoint(stationFrame, min.x, min.z),
                    GroundPoint(stationFrame, max.x, min.z), GroundPoint(stationFrame, max.x, max.z),
                    GroundPoint(stationFrame, min.x, max.z), StationFootprint, .055f, 1.5f);
            }

            foreach (var (frame, bounds, color, highlighted) in objectFootprints)
            {
                var min = bounds.min;
                var max = bounds.max;
                Vector3 World(float x, float z) => frame.position + frame.rotation * new Vector3(x, min.y + .012f, z);
                DrawGroundQuad(paint, camera, World(min.x, min.z), World(max.x, min.z), World(max.x, max.z),
                    World(min.x, max.z), color, highlighted ? .15f : .075f, highlighted ? 1.35f : 1f);
            }

            foreach (var (bar, rectangle) in guideFeet) DrawSafetyFoot(paint, camera, bar, rectangle);
            foreach (var (from, to) in edgeMeasurements) DrawEdgeDistance(paint, camera, from, to);
        }

        void DrawSafetyFoot(Painter2D paint, Camera camera, Transform bar, Bounds rectangle)
        {
            var min = rectangle.min;
            var max = rectangle.max;
            Vector3 Ground(float x, float z)
            {
                var world = bar.TransformPoint(new Vector3(x, 0f, z));
                world.y = floorY;
                return world;
            }
            DrawGroundQuad(paint, camera, Ground(min.x, min.z), Ground(max.x, min.z),
                Ground(max.x, max.z), Ground(min.x, max.z), SafetyFootplate, .20f, 1f);
        }

        void DrawEdgeDistance(Painter2D paint, Camera camera, Vector3 from, Vector3 to)
        {
            if (!Project(camera, from, out var a, out _) || !Project(camera, to, out var b, out _)) return;
            var offset = b - a;
            float length = offset.magnitude;
            if (length < 1f) return;
            var direction = offset / length;
            var tick = new Vector2(-direction.y, direction.x) * 4f;
            paint.BeginPath();
            for (float step = 3f; step < length - 3f; step += 6f)
            {
                paint.MoveTo(a + direction * step);
                paint.LineTo(a + direction * Mathf.Min(step + 2f, length - 2f));
            }
            paint.MoveTo(a - tick);
            paint.LineTo(a + tick);
            paint.MoveTo(b - tick);
            paint.LineTo(b + tick);
            Stroke(paint, EdgeDistance, 1.3f);
        }

        void HideDistanceLabels()
        {
            foreach (var label in distanceLabels) label.style.display = DisplayStyle.None;
        }

        void UpdateDistanceLabels(Camera camera)
        {
            HideDistanceLabels();
            for (int i = 0; i < edgeMeasurements.Count; i++)
            {
                var (from, to) = edgeMeasurements[i];
                if (!Project(camera, (from + to) * .5f, out var anchor, out _) ||
                    !surface.contentRect.Contains(anchor)) continue;
                while (distanceLabels.Count <= i)
                {
                    var created = NewMarkerLabel("");
                    created.name = "authoring-belt-distance";
                    created.style.color = EdgeDistance;
                    distanceLabels.Add(created);
                }
                var label = distanceLabels[i];
                var caption = $"{Vector3.Distance(from, to):0.00} m";
                float width = label.MeasureTextSize(caption, 0f, VisualElement.MeasureMode.Undefined,
                    0f, VisualElement.MeasureMode.Undefined).x + 12f;
                if (!float.IsFinite(width)) continue;
                var rect = new Rect(Mathf.Clamp(anchor.x - width * .5f, 2f,
                    Mathf.Max(2f, surface.layout.width - width - 2f)), anchor.y - 23f, width, 19f);
                if (!TryPlace(rect))
                {
                    rect.y = anchor.y + 5f;
                    if (!TryPlace(rect)) continue;
                }
                label.text = caption;
                label.style.left = rect.x;
                label.style.top = rect.y;
                label.style.display = DisplayStyle.Flex;
                markerRects.Add(rect);
            }

            bool TryPlace(Rect rect)
            {
                if (rect.yMin < 2f || rect.yMax > surface.layout.height - 2f || OverlapsEditingDocks(rect))
                    return false;
                foreach (var other in markerRects)
                    if (other.Overlaps(rect)) return false;
                return true;
            }
        }

        bool TryFootprint(Binding binding, Camera camera, out Pose frame, out Bounds bounds)
        {
            var rotation = binding.role == "Control" ? binding.target.rotation : binding.frame.rotation;
            var forward = Vector3.ProjectOnPlane(rotation * Vector3.forward, Vector3.up);
            if (forward.sqrMagnitude < .001f) forward = binding.frame.rotation * Vector3.forward;
            frame = new Pose(binding.target.position, Quaternion.LookRotation(forward, Vector3.up));
            var toLine = Matrix4x4.TRS(frame.position, frame.rotation, Vector3.one).inverse;
            bounds = default;
            bool found = false;
            if (binding.role == "Stop" && preview.Idle)
            {
                foreach (var renderer in carFootprintRenderers)
                    AddFootprintRenderer(renderer, camera, toLine, ref bounds, ref found);
            }
            else if (binding.role == "Control")
            {
                foreach (var renderer in controlRenderers)
                    AddFootprintRenderer(renderer, camera, toLine, ref bounds, ref found);
                var floor = frame.position;
                floor.y = floorY - .012f;
                frame.position = floor;
                var center = bounds.center;
                center.y = bounds.extents.y;
                bounds.center = center;
            }
            else if (binding.role == "Stock" && binding.target.TryGetComponent<PartStack>(out var stack))
            {
                var inventory = stack.InventoryExample;
                if (inventory)
                    for (int i = 0; i < stack.Capacity; i++)
                    {
                        var slot = Matrix4x4.TRS(stack.PackedSlotWorld(i), inventory.rotation, inventory.lossyScale);
                        AddFootprintBounds(stack.ItemLocalBounds, toLine * slot, ref bounds, ref found);
                    }
                else if (stack.TryGetComponent<BoxCollider>(out var collider))
                    AddFootprintBounds(new Bounds(collider.center, collider.size),
                        toLine * stack.transform.localToWorldMatrix, ref bounds, ref found);
                var cassette = stack.transform.Find(ProcessAuthoringDoorCassette.ObjectName);
                if (cassette && cassette.TryGetComponent<MeshRenderer>(out var rack))
                    AddFootprintRenderer(rack, camera, toLine, ref bounds, ref found);
            }
            else if (binding.role == "Actor" && binding.selectionTarget &&
                binding.selectionTarget.TryGetComponent<StationController>(out var station) &&
                station.robotArm && station.robotArm.joints?.Length > 0)
            {
                var arm = station.robotArm;
                if (!baseRenderers.TryGetValue(arm, out var candidates))
                {
                    candidates = arm.GetComponentsInChildren<Renderer>(true);
                    baseRenderers.Add(arm, candidates);
                }
                var joint = arm.joints[0]?.bone;
                if (joint)
                    foreach (var source in candidates)
                    {
                        var renderer = source;
                        ResolveContactRenderer(ref renderer);
                        if (renderer && !source.transform.IsChildOf(joint))
                            AddFootprintRenderer(renderer, camera, toLine, ref bounds, ref found);
                    }
            }
            return found && bounds.size.x > .01f && bounds.size.z > .01f;

        }

        static void AddFootprintRenderer(Renderer renderer, Camera camera, Matrix4x4 toLine, ref Bounds bounds,
            ref bool found)
        {
            if (!IsVisibleRenderer(camera, renderer) || !(renderer is MeshRenderer || renderer is SkinnedMeshRenderer))
                return;
            AddFootprintBounds(renderer.localBounds, toLine * renderer.localToWorldMatrix, ref bounds, ref found);
        }

        static void AddFootprintBounds(Bounds source, Matrix4x4 matrix, ref Bounds bounds, ref bool found)
        {
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                    {
                        var corner = source.center + Vector3.Scale(source.extents, new Vector3(x, y, z));
                        IncludePoint(matrix.MultiplyPoint3x4(corner), ref bounds, ref found);
                    }
        }

        static void IncludePoint(Vector3 point, ref Bounds bounds, ref bool found)
        {
            if (found) bounds.Encapsulate(point);
            else
            {
                bounds = new Bounds(point, Vector3.zero);
                found = true;
            }
        }

        void DrawGroundQuad(Painter2D paint, Camera camera, Vector3 a, Vector3 b, Vector3 c, Vector3 d,
            Color color, float opacity, float width)
        {
            if (!Project(camera, a, out var p0, out _) || !Project(camera, b, out var p1, out _) ||
                !Project(camera, c, out var p2, out _) || !Project(camera, d, out var p3, out _)) return;
            paint.BeginPath();
            paint.MoveTo(p0);
            paint.LineTo(p1);
            paint.LineTo(p2);
            paint.LineTo(p3);
            paint.ClosePath();
            paint.fillColor = new Color(color.r, color.g, color.b, opacity);
            paint.Fill();
            paint.strokeColor = color;
            paint.lineWidth = width;
            paint.Stroke();
        }
    }
}
#endif

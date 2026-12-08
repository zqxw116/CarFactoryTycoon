#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public sealed partial class ProcessAuthoringWindow
{
    sealed partial class GameEditing
    {
        static readonly Color DetailLive = new(.98f, .97f, .85f);
        static readonly Color DetailPickup = new(.39f, .89f, 1f);
        static readonly Color DetailInstall = new(.78f, .61f, 1f);

        const float AttachmentLabelWidth = 48f;
        const float AttachmentLabelHeight = 20f;
        static readonly string[] AttachmentPercentText = BuildAttachmentPercentText();
        readonly List<Label> attachmentLabels = new();

        Button suctionToggle;
        Label suctionAngle, suctionCaption, suctionPreview;
        bool showSuctionDetails;
        CarController detailCar;
        StationController detailRobot;
        ProcessSuctionMount detailMount;
        ProcessRecessedSuction detailPreset;
        PartStack detailStock;
        AssemblyPart detailPart;
        PrototypeProcessCrew detailCrew;
        AssemblyPart[] detailParts = Array.Empty<AssemblyPart>();
        int detailProcess = -1;

        partial void BuildDetails(VisualElement host)
        {
            if (host == null) return;
            suctionToggle = new Button(() =>
            {
                showSuctionDetails = !showSuctionDetails;
                RefreshDetails();
                surface.MarkDirtyRepaint();
            }) { name = "authoring-suction-toggle", text = "흡착판 각도" };
            suctionToggle.AddToClassList("authoring-button");
            suctionToggle.AddToClassList("authoring-disclosure");
            suctionToggle.tooltip = "실행 중인 흡착판 방향과 집기·장착 목표 방향을 표시합니다.";
            host.Add(suctionToggle);

            suctionAngle = new Label { name = "authoring-suction-angle", pickingMode = PickingMode.Ignore };
            suctionCaption = new Label { name = "authoring-suction-caption", pickingMode = PickingMode.Ignore };
            suctionAngle.AddToClassList("authoring-detail-caption");
            suctionCaption.AddToClassList("authoring-detail-caption");
            host.Add(suctionAngle);
            host.Add(suctionCaption);
            suctionPreview = new Label { name = "authoring-suction-preview", pickingMode = PickingMode.Ignore };
            suctionPreview.AddToClassList("authoring-detail-caption");
            host.Add(suctionPreview);
        }

        partial void RefreshDetails()
        {
            bool wasVisible = showSuctionDetails && detailMount;
            UpdateDetailContext();
            RefreshAttachmentProgress();
            string contact = RefreshContactPreview();
            if (suctionPreview != null)
            {
                suctionPreview.style.display = contact == null ? DisplayStyle.None : DisplayStyle.Flex;
                if (contact != null && suctionPreview.text != contact) suctionPreview.text = contact;
            }
            bool available = detailMount;
            bool visible = showSuctionDetails && available;
            if (suctionToggle != null)
            {
                suctionToggle.style.display = available ? DisplayStyle.Flex : DisplayStyle.None;
                suctionToggle.EnableInClassList("authoring-selected", visible);
                suctionAngle.style.display = suctionCaption.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                if (visible)
                {
                    Vector3 angles = contactShown ? contactArm.Angles : detailMount.flange.localEulerAngles;
                    var normal = ProcessSuctionMount.Normal(contactShown ? contactResult.rotation : detailMount.FlangeRotation);
                    float tilt = Mathf.Asin(Mathf.Clamp(normal.y, -1f, 1f)) * Mathf.Rad2Deg;
                    string reading = $"손목 기준  X {Signed(angles.x):0}°  Y {Signed(angles.y):0}°  Z {Signed(angles.z):0}°\n바닥 기준 접촉면 법선  {tilt:0}°";
                    if (suctionAngle.text != reading) suctionAngle.text = reading;
                    string caption = contactShown ? "흰색 미리보기 / 하늘색 집기 / 보라 장착" : detailPreset
                        ? "관절 프리셋 · 흰색 현재 / 하늘색 집기 / 보라 장착"
                        : "부품 접촉면 기준 · 흰색 현재 / 하늘색 집기 / 보라 장착";
                    if (suctionCaption.text != caption) suctionCaption.text = caption;
                }
            }
            if (visible || wasVisible || contactShown) surface.MarkDirtyRepaint();
        }

        static string[] BuildAttachmentPercentText()
        {
            var text = new string[100];
            for (int i = 0; i < text.Length; i++) text[i] = $"{i}%";
            return text;
        }

        void RefreshAttachmentProgress()
        {
            int visible = 0;
            var camera = preview.UsesV46Models && preview.ActiveAttempt && detailCar && detailCrew &&
                detailCrew.CurrentCar == detailCar ? Camera : null;
            if (camera)
            {
                int slot = 0;
                var controls = VisibleDockRect();
                while (detailCrew.TryGetPreviewAttachment(ref slot, out var part, out float progress))
                {
                    if (!TryAttachmentLabelPosition(camera, part, out var position)) continue;
                    var rect = new Rect(position.x - AttachmentLabelWidth * .5f,
                        position.y - AttachmentLabelHeight - 4f, AttachmentLabelWidth, AttachmentLabelHeight);
                    var area = surface.contentRect;
                    if (!area.Contains(rect.min) || !area.Contains(rect.max) || controls.Overlaps(rect)) continue;

                    if (visible == attachmentLabels.Count)
                    {
                        var added = NewMarkerLabel(string.Empty);
                        added.name = "authoring-attachment-progress";
                        added.style.width = AttachmentLabelWidth;
                        added.style.height = AttachmentLabelHeight;
                        added.style.color = new Color(.28f, 1f, .83f);
                        added.style.backgroundColor = Color.clear;
                        added.style.unityTextAlign = TextAnchor.MiddleCenter;
                        added.style.unityFontStyleAndWeight = FontStyle.Bold;
                        attachmentLabels.Add(added);
                    }
                    var label = attachmentLabels[visible++];
                    var text = AttachmentPercentText[Mathf.Clamp(Mathf.FloorToInt(progress * 100f), 0, 99)];
                    if (label.text != text) label.text = text;
                    label.style.left = rect.x;
                    label.style.top = rect.y;
                    label.style.display = DisplayStyle.Flex;
                }
            }
            for (int i = visible; i < attachmentLabels.Count; i++)
                attachmentLabels[i].style.display = DisplayStyle.None;
        }

        bool TryAttachmentLabelPosition(Camera camera, AssemblyPart part, out Vector2 position)
        {
            var bounds = default(Bounds);
            bool hasBounds = false;
            foreach (var renderer in detailCar.GetPartRenderers(part))
            {
                if (!IsVisibleRenderer(camera, renderer)) continue;
                if (hasBounds) bounds.Encapsulate(renderer.bounds);
                else bounds = renderer.bounds;
                hasBounds = true;
            }
            position = default;
            if (!hasBounds) return false;
            var top = bounds.center;
            top.y = bounds.max.y;
            return Project(camera, top, out position, out _);
        }

        static float Signed(float degrees) => Mathf.Round(Mathf.DeltaAngle(0f, degrees));

        void UpdateDetailParts()
        {
            if (detailCar == preview.Car) return;
            detailCar = preview.Car;
            detailParts = detailCar ? detailCar.GetComponentsInChildren<AssemblyPart>(true) : Array.Empty<AssemblyPart>();
        }

        void UpdateDetailContext()
        {
            UpdateDetailParts();
            detailRobot = null;
            detailMount = null;
            detailPreset = null;
            detailStock = null;
            detailPart = null;
            if (detailProcess != preview.selectedProcess)
            {
                detailProcess = preview.selectedProcess;
                detailCrew = null;
                if (!preview.FuelMode)
                    foreach (var crew in preview.progression.GetComponents<PrototypeProcessCrew>())
                        if (crew.processIndex == detailProcess)
                        {
                            detailCrew = crew;
                            break;
                        }
            }
            if (!preview.robotMode || preview.FuelMode || !detailCar) return;

            var entry = preview.progression.processes[detailProcess];
            var partType = selected?.actor?.part ?? selected?.stock?.part ?? PartType.None;
            if (entry.robots == null) return;
            foreach (var candidate in entry.robots)
            {
                if (!TryContactMount(candidate, detailCar.authoringVehicleId, out var mount) ||
                    (partType != PartType.None && candidate.targetPartType != partType)) continue;
                detailRobot = candidate;
                detailMount = mount;
                if (candidate.robotArm.TryGetComponent<ProcessRecessedSuction>(out var preset) && preset.UsesProgram)
                    detailPreset = preset;
                break;
            }
            if (!detailRobot) return;
            foreach (var part in detailParts)
                if (part && part.myType == detailRobot.targetPartType)
                {
                    detailPart = part;
                    break;
                }
            var stocks = entry.humanStation ? entry.humanStation.partStacks : entry.wheel?.humanPartStacks;
            if (stocks == null) return;
            foreach (var stock in stocks)
                if (stock && stock.partType == detailRobot.targetPartType)
                {
                    detailStock = stock;
                    break;
                }
        }

        partial void DrawDetails(Painter2D paint, Camera camera)
        {
            if (contactShown)
            {
                var color = selected?.role == InstallRole ? DetailInstall : DetailPickup;
                DrawPlate(paint, camera, contactTarget, color);
                if (showSuctionDetails) DrawPlate(paint, camera, contactResult, DetailLive);
                return;
            }

            if (!showSuctionDetails || !detailMount) return;
            DrawPlate(paint, camera, new Pose(detailMount.Pad.position, detailMount.FlangeRotation), DetailLive);
            if (detailPreset)
            {
                if (TryReadPresetPose(detailRobot.robotArm, detailMount.Pad, detailPreset.ready, out var ready))
                    DrawPlate(paint, camera, ready, DetailPickup);
                if (TryReadPresetPose(detailRobot.robotArm, detailMount.Pad, detailPreset.install, out var install))
                    DrawPlate(paint, camera, install, DetailInstall);
                return;
            }
            if (detailStock && detailStock.IsReadySlotConfigured && detailPart)
            {
                Vector3 scale = detailStock.ReadyDisplay
                    ? detailStock.ReadyDisplay.transform.lossyScale : detailPart.transform.lossyScale;
                var ready = detailStock.ReadyRotation;
                var contact = ProcessPartGrip.Contact(detailStock.ReadyPosition, ready, scale, detailMount.partContact);
                DrawPlate(paint, camera, new Pose(contact, detailMount.ToolRotation(ready, detailPart.transform.lossyScale)), DetailPickup);
            }
            if (detailPart && detailCrew)
            {
                var car = detailCar.transform;
                var dock = ProcessAuthoringLayout.FrameAt(preview.progression.mainSpline,
                    detailMount.dockProgress > 0f ? detailMount.dockProgress : detailCrew.PreviewStopProgress(detailCar));
                var deltaRotation = dock.rotation * Quaternion.Inverse(car.rotation);
                var position = dock.position + deltaRotation * (detailPart.AttachmentWorldPosition - car.position);
                var rotation = deltaRotation * detailPart.AttachmentWorldRotation;
                var scale = detailPart.transform.lossyScale;
                var contact = ProcessPartGrip.Contact(position, rotation, scale, detailMount.partContact);
                DrawPlate(paint, camera, new Pose(contact, detailMount.ToolRotation(rotation, scale)), DetailInstall);
            }
        }

        // Evaluate the preset from the current rig hierarchy without moving its live joints.
        static bool TryReadPresetPose(RoboticArmIK arm, Transform pad, Vector3 angles, out Pose pose)
        {
            pose = default;
            if (arm.joints?.Length != 3) return false;
            foreach (var joint in arm.joints)
                if (joint == null || !joint.bone || !pad.IsChildOf(joint.bone) || Quaternion.Dot(joint.zeroRotation, joint.zeroRotation) < .5f)
                    return false;
            Vector3 position = Vector3.zero;
            Quaternion rotation = Quaternion.identity;
            for (var node = pad; node; node = node.parent)
            {
                Quaternion local = node.localRotation;
                for (int i = 0; i < arm.joints.Length; i++)
                {
                    var joint = arm.joints[i];
                    if (joint.bone != node) continue;
                    local = joint.zeroRotation * Quaternion.AngleAxis(angles[i], joint.rotationAxis);
                    break;
                }
                position = node.localPosition + local * Vector3.Scale(node.localScale, position);
                rotation = local * rotation;
            }
            pose = new Pose(position, rotation);
            return true;
        }

        void DrawPlate(Painter2D paint, Camera camera, Pose pose, Color color)
        {
            var across = pose.rotation * Vector3.up * .18f;
            var down = pose.rotation * Vector3.forward * .09f;
            var p = pose.position;
            DrawDetailQuad(paint, camera, p - across - down, p + across - down, p + across + down, p - across + down, color, .07f, 1.3f);
            var normal = ProcessSuctionMount.Normal(pose.rotation);
            if (!Project(camera, p, out var start, out _) ||
                !Project(camera, p + normal * .33f, out var end, out _) ||
                (end - start).sqrMagnitude < 4f) return;
            var direction = (end - start).normalized;
            var side = new Vector2(-direction.y, direction.x);
            paint.BeginPath();
            paint.MoveTo(start);
            paint.LineTo(end);
            paint.LineTo(end - direction * 5f + side * 3f);
            paint.MoveTo(end);
            paint.LineTo(end - direction * 5f - side * 3f);
            paint.strokeColor = color;
            paint.lineWidth = 1.3f;
            paint.Stroke();
        }

        void DrawDetailQuad(Painter2D paint, Camera camera, Vector3 a, Vector3 b, Vector3 c, Vector3 d,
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

#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using Binding = ProcessAuthoringSceneEditing.Binding;

public sealed partial class ProcessAuthoringWindow
{
    sealed partial class GameEditing
    {
        const string InstallRole = "Install";
        readonly Dictionary<Binding, AssemblyPart> installBindings = new();
        ProcessAuthoringSceneEditing installOwner;
        ContactArmVisual contactArm;
        ContactVisual installVisual, presentedPickupVisual;
        Transform presentedPickupSource;
        Binding contactSelection;
        ProcessSuctionMount contactMount;
        Pose contactTarget, contactResult;
        bool contactShown;

        partial void RebuildContactBindings()
        {
            DisposeDetails();
            if (bound == null || !preview.robotMode || !preview.Idle || preview.FuelMode ||
                !preview.Car || owner.vehicleIndex < 0 || owner.vehicleIndex >= owner.draft.vehicles.Count) return;

            var entry = preview.progression.processes[preview.selectedProcess];
            if (entry.robots == null) return;
            var vehicle = owner.draft.vehicles[owner.vehicleIndex];
            var record = owner.draft.Find(entry.authoringId);
            UpdateDetailParts();
            installOwner = bound;
            foreach (var robot in entry.robots)
            {
                if (!robot) continue;
                var part = System.Array.Find(detailParts, item => item && item.myType == robot.targetPartType);
                if (!part || !part.transform.parent) continue;
                var parent = part.transform.parent;
                var localContact = TryContactMount(robot, vehicle.id, out var mount) ? mount.partContact : Vector3.zero;
                var marker = NewContactObject("Install contact").transform;

                var binding = new Binding
                {
                    label = entry.robots.Length == 1 ? "부품 장착점" : "부품 장착점 · " + part.myType,
                    role = InstallRole,
                    target = marker,
                    frame = new Pose(Vector3.zero, Quaternion.identity),
                    actor = record?.FindActor(ProcessAuthoringLayout.Key(robot)),
                    stock = record?.stocks.Find(stock => stock.part == part.myType),
                    read = () => new AuthoringPose
                    {
                        position = ProcessPartGrip.Contact(part.AttachmentWorldPosition, part.AttachmentWorldRotation,
                            part.transform.lossyScale, localContact),
                        euler = part.AttachmentWorldRotation.eulerAngles
                    },
                    write = pose =>
                    {
                        var data = vehicle.parts.Find(item => item.type == part.myType);
                        if (data == null)
                        {
                            data = new ProcessPartOverride { type = part.myType };
                            vehicle.parts.Add(data);
                        }
                        var previousRotation = part.AttachmentWorldRotation;
                        bool turned = !pose.euler.Equals(previousRotation.eulerAngles);
                        var rotation = turned ? Quaternion.Euler(pose.euler) : previousRotation;
                        var partPosition = ProcessPartGrip.RootAtContact(pose.position, rotation,
                            part.transform.lossyScale, localContact);
                        data.attachment = new AuthoringPose
                        {
                            position = parent.InverseTransformPoint(partPosition),
                            euler = turned ? (Quaternion.Inverse(parent.rotation) * rotation).eulerAngles : part.assembledRot
                        };
                        data.overridePose = true;
                    }
                };
                binding.Apply();
                installBindings.Add(binding, part);
                bound.bindings.Add(binding);
            }
        }

        partial void DisposeDetails()
        {
            ClearContactVisuals();
            foreach (var binding in installBindings.Keys)
            {
                installOwner?.bindings.Remove(binding);
                if (binding.target) DestroyImmediate(binding.target.gameObject);
            }
            installBindings.Clear();
            installOwner = null;
        }

        static bool TryContactMount(StationController robot, string vehicleId, out ProcessSuctionMount mount)
        {
            mount = null;
            return robot && robot.robotArm &&
                robot.robotArm.TryGetComponent(out mount) && mount.flange && mount.Supports(vehicleId);
        }

        string RefreshContactPreview()
        {
            var item = selected;
            bool pickup = item?.role == "Pickup";
            bool install = item?.role == InstallRole;
            if (!ShowPlacement || !MatchingPreview || !preview.Idle || preview.ActiveAttempt ||
                (!pickup && !install) || !item.target)
            {
                ClearContactVisuals();
                return null;
            }

            Pose targetPose = default;
            Pose presentedPickup = default;
            Transform pickupDisplay = null;
            bool calibrated = detailMount && detailPart;
            if (calibrated && !TryContactTarget(item, pickup, out targetPose, out presentedPickup, out pickupDisplay))
            {
                ClearContactVisuals();
                return "집기 슬롯 모델을 사용할 수 없습니다.";
            }

            if (contactSelection != item || contactMount != detailMount)
            {
                ClearContactVisuals();
                contactSelection = item;
                contactMount = detailMount;
                if (calibrated)
                {
                    Vector3? presetAngles = detailPreset ? (pickup ? detailPreset.ready : detailPreset.install) : null;
                    contactArm = ContactArmVisual.Create(detailRobot.robotArm, detailMount, presetAngles);
                }
                if (install && installBindings.TryGetValue(item, out var part) && part)
                {
                    installVisual = new ContactVisual(part.transform, "Install part preview", false);
                    installVisual.HideSource();
                }
            }

            if (installVisual != null && installBindings.TryGetValue(item, out var installPart) && installPart)
            {
                var localContact = detailMount ? detailMount.partContact : Vector3.zero;
                var rootPosition = ProcessPartGrip.RootAtContact(item.target.position, item.target.rotation,
                    installPart.transform.lossyScale, localContact);
                installVisual.Root.SetPositionAndRotation(rootPosition, item.target.rotation);
            }
            if (!calibrated) return "이 차종의 흡착면 보정 필요";
            if (contactArm == null) return "흡착판 미리보기 메시를 사용할 수 없습니다.";
            ShowPresentedPickup(pickupDisplay, presentedPickup);

            contactTarget = targetPose;
            contactResult = contactArm.Fit(targetPose);
            contactShown = true;
            float gap = Vector3.Distance(contactResult.position, targetPose.position);
            float angle = Vector3.Angle(ProcessSuctionMount.Normal(contactResult.rotation),
                ProcessSuctionMount.Normal(targetPose.rotation));
            string mode = detailPreset ? "편집 자세 · 실행은 관절 프리셋" : "편집 자세 · 충돌 미검사";
            return $"{mode}\n접촉 차이 {gap * 1000f:F0} mm / {angle:F1}°";
        }

        bool TryContactTarget(Binding item, bool pickup, out Pose pose, out Pose presentedPickup,
            out Transform pickupDisplay)
        {
            pose = default;
            presentedPickup = default;
            pickupDisplay = null;
            Vector3 scale = detailPart.transform.lossyScale;
            if (pickup)
            {
                if (!detailStock || !detailStock.IsReadySlotConfigured) return false;
                var display = detailStock.ReadyDisplay;
                var position = display ? display.transform.position : detailStock.ReadyPosition;
                var rotation = display ? display.transform.rotation : detailStock.ReadyRotation;
                if (!display && dragged == item) position += lastPosition - firstPosition;
                // IdleAtStation reapplies the unpresented slot. Match the runtime presentation on the visual copy.
                if (!detailPreset && (detailMount.turnReadyDisplay || detailMount.readyOffset != Vector3.zero))
                {
                    position += detailMount.readyOffset;
                    if (detailMount.turnReadyDisplay) rotation = Quaternion.AngleAxis(180f, Vector3.up) * rotation;
                    if (display) pickupDisplay = display.transform;
                    presentedPickup = new Pose(position, rotation);
                }
                var pickupScale = display ? display.transform.lossyScale : scale;
                pose = new Pose(ProcessPartGrip.Contact(position, rotation, pickupScale, detailMount.partContact),
                    detailMount.ToolRotation(rotation, scale));
                return true;
            }
            var desiredRotation = item.target.rotation;
            pose = new Pose(item.target.position, detailMount.ToolRotation(desiredRotation, scale));
            return true;
        }

        void ShowPresentedPickup(Transform source, Pose pose)
        {
            if (!source || source != presentedPickupSource)
            {
                ClearPresentedPickup();
                if (source)
                {
                    presentedPickupSource = source;
                    presentedPickupVisual = new ContactVisual(source, "Presented pickup part preview", true);
                    presentedPickupVisual.HideSource();
                }
            }
            if (presentedPickupVisual != null)
                presentedPickupVisual.Root.SetPositionAndRotation(pose.position, pose.rotation);
        }

        partial void ResolveContactRenderer(ref Renderer renderer)
        {
            if (contactArm != null) renderer = contactArm.Visual.RendererFor(renderer);
            if (presentedPickupVisual != null) renderer = presentedPickupVisual.RendererFor(renderer);
        }

        void ClearPresentedPickup()
        {
            presentedPickupVisual?.Dispose();
            presentedPickupVisual = null;
            presentedPickupSource = null;
        }

        void ClearContactVisuals()
        {
            contactArm?.Visual.Dispose();
            contactArm = null;
            installVisual?.Dispose();
            installVisual = null;
            ClearPresentedPickup();
            contactSelection = null;
            contactMount = null;
            if (contactShown) surface.MarkDirtyRepaint();
            contactShown = false;
        }

        static GameObject NewContactObject(string name) => new(name) { hideFlags = HideFlags.HideAndDontSave };

        // The solver and renderer reference a visual copy of the rig. The live arm keeps running its usual idle logic.
        sealed class ContactArmVisual
        {
            const float MaxWristSwing = 88f;
            readonly RoboticArmIK source, solver;
            readonly Transform flange, pad;
            readonly Quaternion wristHome;
            readonly float extension;
            Pose target, result;
            Matrix4x4 rootMatrix;
            bool solved;

            public readonly ContactVisual Visual;
            public Vector3 Angles => flange.localEulerAngles;

            public static ContactArmVisual Create(RoboticArmIK arm, ProcessSuctionMount mount, Vector3? preset)
            {
                if (arm.joints == null || arm.joints.Length != 3 ||
                    !mount.flange.TryGetComponent<SkinnedMeshRenderer>(out var ring) || !ring.sharedMesh ||
                    ring.bones.Length != 2 || !ring.bones[0] || ring.bones[1] != mount.flange) return null;
                foreach (var joint in arm.joints)
                    if (joint == null || !joint.bone || !mount.flange.IsChildOf(joint.bone) ||
                        Quaternion.Dot(joint.zeroRotation, joint.zeroRotation) < .5f) return null;
                return new ContactArmVisual(arm, mount, preset);
            }

            ContactArmVisual(RoboticArmIK arm, ProcessSuctionMount mount, Vector3? preset)
            {
                source = arm;
                Visual = new ContactVisual(arm.transform, "Suction arm preview", true);
                flange = Visual.CopyOf(mount.flange);
                pad = Visual.CopyOf(mount.Pad);
                var neutral = mount.flange.parent.Find("Neutral wrist pivot");
                extension = neutral ? mount.wristExtension : 0f;
                // The run restores the unloaded wrist to the imported rest rotation.
                var imported = UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(mount.flange);
                wristHome = imported ? imported.localRotation : mount.flange.localRotation;

                solver = Visual.Root.gameObject.AddComponent<RoboticArmIK>();
                solver.enabled = false;
                solver.iterations = arm.iterations;
                solver.trackingMultiplier = arm.trackingMultiplier;
                solver.endEffector = neutral ? Visual.CopyOf(neutral) : flange;
                solver.joints = new RoboticArmIK.BasicJoint[arm.joints.Length];
                for (int i = 0; i < solver.joints.Length; i++)
                {
                    var original = arm.joints[i];
                    solver.joints[i] = new RoboticArmIK.BasicJoint
                    {
                        bone = Visual.CopyOf(original.bone), rotationAxis = original.rotationAxis,
                        baseSpeed = original.baseSpeed, useLimits = original.useLimits,
                        minAngle = original.minAngle, maxAngle = original.maxAngle, keepLevel = original.keepLevel,
                        zeroRotation = original.zeroRotation, currentAngle = original.currentAngle,
                        initialLocalSky = original.initialLocalSky
                    };
                    SetAngle(i, preset?[i] ?? original.currentAngle);
                }
                Visual.HideSource();
            }

            public Pose Fit(Pose desired)
            {
                var matrix = source.transform.localToWorldMatrix;
                if (solved && rootMatrix == matrix && (target.position - desired.position).sqrMagnitude < 1e-10f &&
                    Quaternion.Angle(target.rotation, desired.rotation) < .01f) return result;

                Visual.SyncRoot(source.transform);
                bool first = !solved;
                rootMatrix = matrix;
                target = desired;
                Solve(desired, first ? 42 : 18);
                if (first && Vector3.Distance(pad.position, desired.position) > .035f)
                {
                    // A parked elbow can start on the far side of the target. Try another legal seed once on entry.
                    Vector3 saved = new(solver.joints[0].currentAngle, solver.joints[1].currentAngle, solver.joints[2].currentAngle);
                    float best = (pad.position - desired.position).sqrMagnitude;
                    for (int i = 1; i < solver.joints.Length; i++)
                    {
                        var joint = solver.joints[i];
                        if (joint.useLimits) SetAngle(i, (joint.minAngle + joint.maxAngle) * .5f);
                    }
                    Solve(desired, 42);
                    if ((pad.position - desired.position).sqrMagnitude > best)
                    {
                        for (int i = 0; i < solver.joints.Length; i++) SetAngle(i, saved[i]);
                        AlignFlange(desired.rotation);
                    }
                }
                result = new Pose(pad.position, flange.rotation);
                solved = true;
                return result;
            }

            void Solve(Pose desired, int steps)
            {
                for (int i = 0; i <= steps; i++)
                {
                    AlignFlange(desired.rotation);
                    if (i == steps || (pad.position - desired.position).sqrMagnitude < .000001f) return;
                    solver.SolveStep(desired.position + solver.endEffector.position - pad.position, .055f);
                }
            }

            void AlignFlange(Quaternion rotation)
            {
                var normal = ProcessSuctionMount.Normal(rotation);
                var rest = flange.parent.rotation * (wristHome * Vector3.right);
                var limited = Vector3.RotateTowards(rest, normal, MaxWristSwing * Mathf.Deg2Rad, 0f);
                flange.rotation = Quaternion.FromToRotation(normal, limited) * rotation;
                if (solver.endEffector != flange)
                    flange.position = solver.endEffector.position - flange.right * extension;
            }

            void SetAngle(int index, float angle)
            {
                var joint = solver.joints[index];
                joint.currentAngle = joint.useLimits ? Mathf.Clamp(angle, joint.minAngle, joint.maxAngle) : angle;
                joint.bone.localRotation = joint.zeroRotation * Quaternion.AngleAxis(joint.currentAngle, joint.rotationAxis);
            }
        }

        // Copy only transforms and rendering state from the existing meshes. No colliders, gameplay actors or assets are created.
        sealed class ContactVisual
        {
            readonly Dictionary<Transform, Transform> nodes = new();
            readonly Dictionary<Renderer, Renderer> meshes = new();
            readonly List<Renderer> hidden = new();
            public Transform Root { get; }

            public ContactVisual(Transform source, string name, bool visibleOnly)
            {
                Root = NewContactObject(name).transform;
                nodes.Add(source, Root);
                SyncRoot(source);
                var properties = new MaterialPropertyBlock();
                foreach (var renderer in source.GetComponentsInChildren<Renderer>(true))
                {
                    if (!renderer.enabled || renderer.forceRenderingOff ||
                        (visibleOnly && !renderer.gameObject.activeInHierarchy)) continue;

                    Renderer clone;
                    if (renderer is SkinnedMeshRenderer skin && skin.sharedMesh)
                    {
                        var bones = skin.bones;
                        bool complete = true;
                        for (int i = 0; i < bones.Length; i++)
                        {
                            if (!bones[i] || (bones[i] != source && !bones[i].IsChildOf(source)))
                            {
                                complete = false;
                                break;
                            }
                            bones[i] = CopyOf(bones[i]);
                        }
                        if (!complete) continue;
                        var skinnedCopy = CopyOf(renderer.transform).gameObject.AddComponent<SkinnedMeshRenderer>();
                        skinnedCopy.bones = bones;
                        skinnedCopy.rootBone = skin.rootBone && (skin.rootBone == source || skin.rootBone.IsChildOf(source))
                            ? CopyOf(skin.rootBone) : skinnedCopy.transform;
                        skinnedCopy.sharedMesh = skin.sharedMesh;
                        skinnedCopy.quality = skin.quality;
                        skinnedCopy.localBounds = skin.localBounds;
                        skinnedCopy.updateWhenOffscreen = true;
                        clone = skinnedCopy;
                    }
                    else if (renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh)
                    {
                        var node = CopyOf(renderer.transform).gameObject;
                        node.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                        clone = node.AddComponent<MeshRenderer>();
                    }
                    else continue;

                    clone.gameObject.layer = renderer.gameObject.layer;
                    clone.sharedMaterials = renderer.sharedMaterials;
                    clone.shadowCastingMode = renderer.shadowCastingMode;
                    clone.receiveShadows = renderer.receiveShadows;
                    clone.lightProbeUsage = renderer.lightProbeUsage;
                    clone.reflectionProbeUsage = renderer.reflectionProbeUsage;
                    clone.renderingLayerMask = renderer.renderingLayerMask;
                    renderer.GetPropertyBlock(properties);
                    if (!properties.isEmpty) clone.SetPropertyBlock(properties);
                    meshes.Add(renderer, clone);
                }
            }

            public void SyncRoot(Transform source)
            {
                Root.SetPositionAndRotation(source.position, source.rotation);
                Root.localScale = source.lossyScale;
            }

            public Transform CopyOf(Transform original)
            {
                if (nodes.TryGetValue(original, out var node)) return node;
                node = NewContactObject(original.name).transform;
                node.SetParent(CopyOf(original.parent), false);
                node.SetLocalPositionAndRotation(original.localPosition, original.localRotation);
                node.localScale = original.localScale;
                nodes.Add(original, node);
                return node;
            }

            public Renderer RendererFor(Renderer source) => source && meshes.TryGetValue(source, out var copy) ? copy : source;

            public void HideSource()
            {
                foreach (var renderer in meshes.Keys)
                {
                    if (renderer.forceRenderingOff) continue;
                    renderer.forceRenderingOff = true;
                    hidden.Add(renderer);
                }
            }

            public void Dispose()
            {
                foreach (var renderer in hidden)
                    if (renderer) renderer.forceRenderingOff = false;
                if (Root) DestroyImmediate(Root.gameObject);
            }
        }
    }
}
#endif

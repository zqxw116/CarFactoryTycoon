using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class FirstProductionLoop
{
    public bool WashToolActive {get;private set;}=true;
    public bool InvestmentOpen {get;private set;}
    internal Vector3? AutoSprayTarget;
    internal VehicleWashSurface AutoSpraySurface;
    public bool Spraying {get;private set;}
    public float TabletOpenedEnd => FullLine ? 1f : DeliveryEnd(OpenedProcesses);
    public float TabletOutletEnd => OutletPrefix == progression.processes.Length ? 1f : DeliveryEnd(OutletPrefix);
    public void ShowWashGun(bool visible) { if (gun != null) gun.SetActive(visible && (services == null || services.fuel == null || !services.fuel.PlayerFueling)); }
    GameObject gun;
    ParticleSystem water;
    Texture2D waterSplashTexture, waterMistTexture;
    Mesh waterStream;
    MeshRenderer waterStreamRenderer;
    const int MaxWaterJetsPerFrame = 12;
    const int WaterFanLanes = MaxWaterJetsPerFrame - 1;
    const int WaterFanRows = 4;
    const float WaterFanRootRadius = .012f;
    const float NozzleHeight = .095f;
    const float NozzleTip = .37f;
    static readonly Vector3 WashWristOffset = new Vector3(.18f, -.17f, .36f);
    readonly WashSprayParticle[] waterJets = new WashSprayParticle[MaxWaterJetsPerFrame];
    readonly RaycastHit[] waterObstacles = new RaycastHit[16];
    readonly Vector3[] waterVertices = new Vector3[WaterFanLanes * WaterFanRows];
    readonly Vector2[] waterUv = new Vector2[WaterFanLanes * WaterFanRows];
    readonly Color32[] waterColors = new Color32[WaterFanLanes * WaterFanRows];
    float splashCarry;
    Transform washHand;
    Vector3 palmCenter;
    Quaternion gripInHand;
    Vector3 AimDirection => player.MapMode ? player.transform.forward : player.viewCamera.transform.forward;
    Material gunMaterial, waterSplashMaterial, waterMistMaterial;
    const float InvestmentRange = 3.5f;
    int investmentProcess = -1;
    readonly RaycastHit[] investmentHits = new RaycastHit[24];
    Rect investmentRect => new Rect(PrototypeGui.Width * .5f - 220, PrototypeGui.Height * .5f - 170, 440, 340);
    public Vector3 InvestmentPosition => PostPosition(0);
    Vector3 PostPosition(int index) => progression.processes[index].hiringPost.position;
    string ProcessName(int index) => index == 0 ? "대시보드" : progression.processes[index].displayName;

    Transform VisibleInvestmentTarget()
    {
        if (gameObject.scene.name != FactoryStationCells.MainFactoryScene || !player.viewCamera) return null;
        var view = player.viewCamera.transform;
        var ray = new Ray(view.position, view.forward);
        float range = InvestmentRange + Vector3.Distance(view.position, player.transform.position);
        int hits = Physics.RaycastNonAlloc(ray, investmentHits, range, ~0, QueryTriggerInteraction.Ignore);
        float closest = float.PositiveInfinity;
        Transform seen = null;
        for (int i = 0; i < hits; i++)
        {
            var hit = investmentHits[i];
            if (!hit.collider || hit.distance >= closest || hit.transform.IsChildOf(player.transform)) continue;
            closest = hit.distance;
            seen = hit.transform;
        }
        return seen;
    }

    int NearestOpenPost()
    {
        var seen = VisibleInvestmentTarget();
        int nearest = -1;
        float minDistance = InvestmentRange * InvestmentRange;
        for (int i = 0; i < OpenedProcesses; i++)
        {
            var post = progression.processes[i].hiringPost;
            if (post == null || !post.gameObject.activeInHierarchy) continue;
            float distance = (post.position - player.transform.position).sqrMagnitude;
            if (distance > InvestmentRange * InvestmentRange) continue;
            if (seen && FactoryStationCells.HasControl(progression.processes[i]) && seen.IsChildOf(post)) return i;
            if (distance > minDistance) continue;
            nearest = i;
            minDistance = distance;
        }
        return nearest;
    }

    public string Objective
    {
        get
        {
            foreach(var e in entries)if(!e.returned&&e.car!=null&&e.car.gameObject.activeInHierarchy)
            {
                if (e.contract.isCompleteVehicle && inspection != null && e.car.pathProgress >= inspection.EntryProgress)
                {
                    if (services != null && services.fuel != null && services.fuel.CurrentCar == e.car)
                        return "출고 전 주유 · " + services.fuel.StatusText;
                    if (e.car.pathProgress >= inspection.ScanProgress) return "체결 확인 · 검사 결과에 따라 출고";
                    if (e.car.pathProgress >= inspection.RollerProgress) return "주행 검사 · 바퀴 및 체결 상태 확인 중";
                    return "수밀 검사 · 추가 체결 마감";
                }
                if(!e.wash.IsClean)return "1 분사건 · 차량 외장 전체 세척 "+Mathf.FloorToInt(e.wash.Coverage*100)+"%";
                int delegated = -1;
                for (int i = 0; i < e.contract.processCount; i++)
                {
                    var process = progression.processes[i];
                    foreach (var type in process.parts)
                        foreach (var part in e.parts)
                            if (part.myType == type && !part.IsAssembled)
                            {
                                if (process.hired)
                                {
                                    if (delegated < 0) delegated = i;
                                    continue;
                                }
                                return "2 조립 · " + ProcessName(i) + " · 슬롯에서 E로 집기 → 차량에 E 유지 → 망치 체결";
                            }
                }
                if (delegated >= 0)
                    return ProcessName(delegated) + (progression.processes[delegated].automated ? " · 로봇팔 담당" : " · 작업자 담당") + " · 체결 대기";
                return (e.contract.isCompleteVehicle ? "완성차 검사 진입 대기 · 약정 출고금 " : "대차 인수 대기 · 약정 납품금 ")+e.contract.payout+"원";
            }
            if(SuccessfulDeliveries>=2&&!FirstWorkerHired&&OpenedProcesses==1)return FactoryStationCells.HasControl(progression.processes[0])
                ? "대시보드 제어반에서 F · 작업자 고용 또는 다음 공정 해금"
                : "대시보드 현장 표지에서 F · 작업자 고용 또는 다음 공정 해금";
            return AutomaticInputPurchased ? "자동 투입 가동 · 대기 " + spawner.PendingCount + "/" + spawner.queueCapacity : "현장 투입구를 망치로 쳐서 다음 차를 요청하세요";
        }
    }
    void InitializePlayerTool()
    {
        player.SetMapMode(false);player.SetFirstPerson(true);
        var pose=ProcessAuthoringLayout.FrameAt(progression.mainSpline,WashProgress);
        var position=pose.position+pose.rotation*Vector3.right*3.4f;position.y=player.transform.position.y;
        player.Teleport(position);player.SpawnPoint=position;
        float yaw=Quaternion.LookRotation(pose.position-position).eulerAngles.y;
        player.RotateView(new Vector2(Mathf.DeltaAngle(player.ViewYaw,yaw),0));player.transform.rotation=Quaternion.Euler(0,yaw,0);
        var actor = player.bodyAnimator;
        washHand = actor != null && actor.isHuman ? actor.GetBoneTransform(HumanBodyBones.RightHand) : null;
        if (washHand == null) washHand = player.CarryAnchor;
        var index = actor != null && actor.isHuman ? actor.GetBoneTransform(HumanBodyBones.RightIndexProximal) : null;
        var little = actor != null && actor.isHuman ? actor.GetBoneTransform(HumanBodyBones.RightLittleProximal) : null;
        gun = new GameObject("WashGun");
        gun.transform.SetParent(washHand, true); // Preserve metre scale even on an imported, scaled skeleton.
        if (index != null && little != null)
        {
            var fingers = (index.position + little.position) * .5f - washHand.position;
            palmCenter = washHand.InverseTransformVector(fingers * .65f);
            var barrel = index.position - little.position;
            gripInHand = Quaternion.Inverse(washHand.rotation) * Quaternion.LookRotation(barrel, -fingers);
        }
        else gripInHand = Quaternion.Inverse(washHand.rotation) * player.transform.rotation;
        gun.transform.localPosition = palmCenter;
        gun.transform.localRotation = gripInHand;
        gunMaterial=new Material(Shader.Find("Universal Render Pipeline/Lit")){color=new Color(.08f,.28f,.38f)};
        MakeToolPart("건 본체",PrimitiveType.Cube,new Vector3(0,.08f,.04f),new Vector3(.10f,.09f,.24f));
        const float nozzleHalfLength = .12f;
        MakeToolPart("노즐",PrimitiveType.Cylinder,new Vector3(0,NozzleHeight,NozzleTip-nozzleHalfLength),
            new Vector3(.025f,nozzleHalfLength,.025f),Quaternion.Euler(90,0,0));
        MakeToolPart("손잡이",PrimitiveType.Cube,Vector3.zero,new Vector3(.065f,.16f,.07f));
        BuildWaterSpray();
#if UNITY_EDITOR
        gun.AddComponent<WashGunDebugGizmo>().Bind(this);
#endif
        SetWashTool(true);
    }

    void BuildWaterSpray()
    {
        var spray = new GameObject("WaterSpray");
        spray.transform.SetParent(gun.transform, false);
        spray.transform.localPosition = new Vector3(0f, NozzleHeight, NozzleTip);
        water = spray.AddComponent<ParticleSystem>();
        water.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = water.main;
        main.loop = true;
        main.playOnAwake = false;
        main.maxParticles = 16;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = water.emission;
        emission.enabled = false;
        var shape = water.shape;
        shape.enabled = false;

        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        waterMistTexture = BuildWaterTexture(48, 64, true);
        waterSplashTexture = BuildWaterTexture(24, 24, false);
        waterMistMaterial = BuildWaterMaterial(shader, waterMistTexture);
        waterSplashMaterial = BuildWaterMaterial(shader, waterSplashTexture);
        var renderer = spray.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = waterSplashMaterial;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;

        var stream = new GameObject("WaterStream");
        stream.transform.SetParent(spray.transform, false);
        waterStream = new Mesh { name = "Wash mist fan", hideFlags = HideFlags.DontSave };
        waterStream.MarkDynamic();
        waterStream.vertices = waterVertices;
        var indices = new int[(WaterFanLanes - 1) * (WaterFanRows - 1) * 6];
        int index = 0;
        for (int lane = 0; lane < WaterFanLanes - 1; lane++)
        {
            for (int row = 0; row < WaterFanRows - 1; row++)
            {
                int current = lane * WaterFanRows + row;
                int next = current + WaterFanRows;
                indices[index++] = current;
                indices[index++] = next;
                indices[index++] = current + 1;
                indices[index++] = current + 1;
                indices[index++] = next;
                indices[index++] = next + 1;
            }
        }
        waterStream.SetIndices(indices, MeshTopology.Triangles, 0, false);
        waterStream.bounds = new Bounds(Vector3.zero, Vector3.one * (settings.sprayRange * 2f + .2f));
        stream.AddComponent<MeshFilter>().sharedMesh = waterStream;
        waterStreamRenderer = stream.AddComponent<MeshRenderer>();
        waterStreamRenderer.sharedMaterial = waterMistMaterial;
        waterStreamRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        waterStreamRenderer.receiveShadows = false;
        waterStreamRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        waterStreamRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        waterStreamRenderer.enabled = false;
    }

    static Material BuildWaterMaterial(Shader shader, Texture2D texture)
    {
        var material = new Material(shader) { hideFlags = HideFlags.DontSave };
        material.SetTexture("_BaseMap", texture);
        material.SetColor("_BaseColor", new Color(.97f, .985f, 1f, 1f));
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        return material;
    }

    static Texture2D BuildWaterTexture(int width, int height, bool mist)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, mist, true)
        {
            name = mist ? "Wash mist density" : "Wash splash",
            wrapModeU = TextureWrapMode.Clamp,
            wrapModeV = mist ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
            filterMode = mist ? FilterMode.Trilinear : FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float u = x / (width - 1f);
            float v = mist ? (y + .5f) / height : y / (height - 1f);
            float lateral = Mathf.Abs(u * 2f - 1f);
            float density;
            if (mist)
            {
                float turbulence = WaterMistNoise(u * 7f, v * 6f, 6);
                float detail = WaterMistNoise(u * 18f, v * 14f, 14);
                float edge = lateral + Mathf.Lerp(-.07f, .05f, turbulence);
                float body = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.06f, .95f, edge));
                float feather = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, .76f, lateral));
                density = body * body * feather * (.72f + .20f * turbulence + .08f * detail);
            }
            else
            {
                float vertical = v * 2f - 1f;
                float radial = Mathf.Sqrt(lateral * lateral + vertical * vertical);
                density = 1f - Mathf.SmoothStep(0f, 1f, radial);
            }
            pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(density * 255f));
        }
        texture.SetPixels32(pixels);
        texture.Apply(mist, true);
        return texture;
    }

    static float WaterMistNoise(float x, float y, int period)
    {
        int column = Mathf.FloorToInt(x);
        int row = Mathf.FloorToInt(y);
        float u = Mathf.SmoothStep(0f, 1f, x - column);
        float v = Mathf.SmoothStep(0f, 1f, y - row);
        int next = (row + 1) % period;
        return Mathf.Lerp(
            Mathf.Lerp(WaterMistGrain(column, row), WaterMistGrain(column + 1, row), u),
            Mathf.Lerp(WaterMistGrain(column, next), WaterMistGrain(column + 1, next), u), v);
    }

    static float WaterMistGrain(int column, int row)
    {
        uint hash = (uint)(column + 1) * 374761393u + (uint)(row + 1) * 668265263u;
        hash = (hash ^ (hash >> 13)) * 1274126177u;
        return (hash & 255) / 255f;
    }

    static Vector3 WaterFanOffset(float across, Vector3 side, Vector3 normal)
    {
        float curve = .16f * Mathf.Abs(across);
        return across * (side * Mathf.Sqrt(1f - curve * curve) + normal * curve);
    }

    void PrepareWaterJets(WashSprayCone cone, Camera camera, out Vector3 side, out Vector3 normal)
    {
        Vector3 axis = cone.Ray.direction;
        Vector3 toCamera = camera.orthographic ? -camera.transform.forward : camera.transform.position - cone.Ray.origin;
        side = Vector3.Cross(axis, toCamera);
        if (side.sqrMagnitude < Mathf.Max(.000001f, toCamera.sqrMagnitude * .0002f))
            side = Vector3.Cross(water.transform.up, axis);
        side.Normalize();
        normal = Vector3.Cross(side, axis);

        float phase = Time.time * 2.4f;
        var splashOffset = .68f * (side * Mathf.Cos(phase) + normal * Mathf.Sin(phase));
        for (int i = 0; i < MaxWaterJetsPerFrame; i++)
        {
            float across = i * 2f / (WaterFanLanes - 1) - 1f;
            Vector3 offset = i < WaterFanLanes ? WaterFanOffset(across, side, normal) : splashOffset;
            Vector3 jet = (axis + offset * WashSprayCone.Slope).normalized;
            waterJets[i] = new WashSprayParticle { ray = new Ray(cone.Ray.origin, jet), distance = cone.ParticleReach(jet) };
        }
    }

    void DrawWaterSpray(WashSprayCone cone, Vector3 side, Vector3 normal, float seconds)
    {
        var worldToLocal = water.transform.worldToLocalMatrix;
        float flow = -Mathf.Repeat(Time.time * 3.4f, 1f);
        float rootRadius = Mathf.Min(cone.Radius, WaterFanRootRadius);
        splashCarry += Mathf.Min(seconds * 48f, 2f);
        int splashes = Mathf.Min((int)splashCarry, 2);
        splashCarry -= splashes;
        for (int i = 0; i < MaxWaterJetsPerFrame; i++)
        {
            var jet = waterJets[i];
            if (VehicleWashSurface.TryGetSprayBlocker(jet.ray, jet.distance, jet.hitOwner, waterObstacles, out var obstacle))
            {
                jet.distance = obstacle.distance;
                jet.hitNormal = obstacle.normal;
            }
            float travel = Mathf.Max(0f, jet.distance - .02f);
            Vector3 tip = jet.ray.GetPoint(travel);
            bool contact = jet.hitNormal.sqrMagnitude >= .5f;
            if (i < WaterFanLanes)
            {
                int vertex = i * WaterFanRows;
                float u = i / (WaterFanLanes - 1f);
                var root = WaterFanOffset(u * 2f - 1f, side, normal) * rootRadius;
                float shoulder = Mathf.Min(.18f, travel * .34f);
                float tail = travel - Mathf.Min(.14f, travel * .28f);
                float dispersal = Mathf.InverseLerp(.3f, 2.8f, tail);
                byte tailDensity = (byte)Mathf.RoundToInt(contact ? Mathf.Lerp(170f, 119f, dispersal) : Mathf.Lerp(130f, 57f, dispersal));
                bool visible = travel > .001f;
                SetWaterFanVertex(vertex, worldToLocal, jet.ray, root, u, flow, 0f, visible ? (byte)242 : (byte)0);
                SetWaterFanVertex(vertex + 1, worldToLocal, jet.ray, root, u, flow, shoulder, visible ? (byte)205 : (byte)0);
                SetWaterFanVertex(vertex + 2, worldToLocal, jet.ray, root, u, flow, tail, visible ? tailDensity : (byte)0);
                SetWaterFanVertex(vertex + 3, worldToLocal, jet.ray, root, u, flow, travel, 0);
            }

            if (travel < .02f || splashes <= 0 || !contact || (i + Time.frameCount) % 4 != 0) continue;
            if (!water.isPlaying) water.Play();
            var tangent = Vector3.ProjectOnPlane(jet.ray.direction, jet.hitNormal);
            var particle = new ParticleSystem.EmitParams
            {
                position = tip,
                velocity = jet.hitNormal * .25f + tangent * .34f,
                startLifetime = .12f,
                startSize = .05f,
                startColor = new Color(.96f, .98f, 1f, .37f)
            };
            water.Emit(particle, 1);
            splashes--;
        }
        waterStream.SetVertices(waterVertices, 0, waterVertices.Length, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
        waterStream.uv = waterUv;
        waterStream.colors32 = waterColors;
        waterStreamRenderer.enabled = true;
    }

    void SetWaterFanVertex(int vertex, Matrix4x4 worldToLocal, Ray ray, Vector3 root, float u, float flow, float distance, byte alpha)
    {
        Vector3 offset = root * Mathf.Max(0f, 1f - distance / .075f);
        waterVertices[vertex] = worldToLocal.MultiplyPoint3x4(ray.GetPoint(distance) + offset);
        waterUv[vertex] = new Vector2(u, flow + distance * 1.8f);
        waterColors[vertex] = new Color32(255, 255, 255, alpha);
    }
    public bool PoseWashGun(Animator animator)
    {
        if (!WashToolActive || gun == null || animator != player.bodyAnimator) return false;
        Vector3 forward = AimDirection;
        Quaternion aim = Quaternion.LookRotation(forward, Vector3.up);
        var shoulder = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        if (shoulder == null) return false;
        // Aim relative to the body eye rather than the third-person camera behind the actor.
        var eye = player.transform.position + Vector3.up * 1.62f;
        Vector3 wrist = eye + aim * WashWristOffset;
        var elbow = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
        if (elbow != null)
        {
            float reach = Vector3.Distance(shoulder.position, elbow.position) + Vector3.Distance(elbow.position, washHand.position);
            wrist = shoulder.position + Vector3.ClampMagnitude(wrist - shoulder.position, reach * .96f);
        }
        animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 1f);
        animator.SetIKPosition(AvatarIKGoal.RightHand, wrist);
        animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 1f);
        animator.SetIKRotation(AvatarIKGoal.RightHand, aim * Quaternion.Inverse(gripInHand));
        return true;
    }

    internal static Vector3 EstimateWashNozzle(Vector3 eye, Vector3 target, float wristReach)
    {
        var aim = Quaternion.LookRotation(target - eye, Vector3.up);
        return eye + aim * (WashWristOffset * wristReach + new Vector3(0f, NozzleHeight, NozzleTip));
    }

    void MakeToolPart(string name,PrimitiveType type,Vector3 position,Vector3 scale,Quaternion rotation=default)
    {
        var x=GameObject.CreatePrimitive(type);x.name=name;x.layer=2;x.transform.SetParent(gun.transform,false);x.transform.localPosition=position;x.transform.localScale=scale;
        x.transform.localRotation=rotation==default?Quaternion.identity:rotation;x.GetComponent<Collider>().enabled=false;x.GetComponent<Renderer>().sharedMaterial=gunMaterial;
    }
    void ReleasePlayerTool()
    {
        if(gun!=null)Destroy(gun);
        if(gunMaterial!=null)Destroy(gunMaterial);
        if(waterSplashMaterial!=null)Destroy(waterSplashMaterial);
        if(waterMistMaterial!=null)Destroy(waterMistMaterial);
        if(waterSplashTexture!=null)Destroy(waterSplashTexture);
        if(waterMistTexture!=null)Destroy(waterMistTexture);
        if(waterStream!=null)Destroy(waterStream);
    }
    public bool SetWashTool(bool wash)
    {
        if(player!=null&&player.interactor!=null&&(player.interactor.HeldPart!=null||player.interactor.IsAttaching))return false;
        WashToolActive=wash;ShowWashGun(wash);
        if(player!=null&&player.interactor!=null){player.interactor.SetHammerVisible(!wash);player.interactor.inputEnabled=!wash&&player.ControlsActive&&!InvestmentOpen;}
        return true;
    }
    public bool TryOpenInvestment()
    {
        if (!ready || player == null || player.MapMode || player.InteractionUIOpen) return false;
        return OpenAutoInvestment(NearestOpenPost());
    }
    internal bool OpenAutoInvestment(int index)
    {
        if (!ready || index < 0 || index >= OpenedProcesses || !player || player.MapMode || player.InteractionUIOpen ||
            Vector3.Distance(player.transform.position, PostPosition(index)) > InvestmentRange) return false;
        investmentProcess = index;
        InvestmentOpen=true;player.InteractionUIOpen=true;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;return true;
    }
    public void CloseInvestment(){InvestmentOpen=false;investmentProcess=-1;if(player!=null)player.InteractionUIOpen=false;}
    void TickPlayerTool()
    {
        if (player.AutoDriving)
        {
            Spraying = WashToolActive && AutoSprayTarget.HasValue && !PrototypeDayCycle.SettlementOpen;
            return;
        }
        var keyboard=Keyboard.current;
        if(InvestmentOpen)
        {
            if(Vector3.Distance(player.transform.position,PostPosition(investmentProcess))>3.8f||keyboard!=null&&(keyboard.escapeKey.wasPressedThisFrame||keyboard.fKey.wasPressedThisFrame)){CloseInvestment();return;}
            if(keyboard!=null&&keyboard.digit1Key.wasPressedThisFrame)TryStaffProcess(false);
            if(keyboard!=null&&keyboard.digit3Key.wasPressedThisFrame)TryStaffProcess(true);
            if(keyboard!=null&&keyboard.digit2Key.wasPressedThisFrame)TryUnlockNextProcess();
            if(keyboard!=null&&keyboard.digit4Key.wasPressedThisFrame)TryPurchaseAutomaticInput();
        }
        else if(player.ControlsActive&&keyboard!=null)
        {
            if(keyboard.digit1Key.wasPressedThisFrame)SetWashTool(true);
            if(keyboard.digit2Key.wasPressedThisFrame)SetWashTool(false);
            if(keyboard.fKey.wasPressedThisFrame)TryOpenInvestment();
        }
        Spraying=WashToolActive && (services == null || services.fuel == null || !services.fuel.PlayerFueling) && !InvestmentOpen&&player.ControlsActive&&Mouse.current!=null&&Mouse.current.leftButton.isPressed&&!player.PointerOverInterface;
    }

    void LateUpdate()
    {
        if (!ready || !WashToolActive || water == null) return;
        // Use the same visible muzzle and ray after the animator and the camera have moved.
        var view = player.viewCamera.transform;
        float reach = settings.sprayRange;
        var sight = new Ray(view.position, AimDirection);
        float sightDistance = reach + Vector3.Distance(view.position, washHand.position);
        Vector3 target = sight.GetPoint(sightDistance);
        if (!player.MapMode && Physics.Raycast(sight, out var hit, sightDistance, ~((1 << 2) | (1 << 10)), QueryTriggerInteraction.Ignore))
            target = hit.point;
        if (player.AutoDriving && AutoSprayTarget.HasValue) target = AutoSprayTarget.Value;
        Vector3 direction = target - gun.transform.position;
        if (direction.sqrMagnitude > .001f)
        {
            float muzzleHeight = NozzleHeight * Mathf.Abs(gun.transform.lossyScale.y);
            Vector3 axis = WashSprayCone.AimBarrel(direction, Vector3.up, player.transform.forward, muzzleHeight, out var barrelUp);
            gun.transform.rotation = Quaternion.LookRotation(axis, barrelUp);
        }
        bool emit = Spraying && !PrototypeDayCycle.SettlementOpen && !player.MapMode && water.gameObject.activeInHierarchy;
        if (!emit || Time.deltaTime <= 0f)
        {
            waterStreamRenderer.enabled = false;
            splashCarry = 0f;
            return;
        }
        var cone = new WashSprayCone(WashNozzleRay(), settings.sprayRadius, reach);
        if (cone.Radius <= 0f || cone.Range <= 0f)
        {
            waterStreamRenderer.enabled = false;
            return;
        }
        var sprayCamera = player.viewCamera.isActiveAndEnabled ? player.viewCamera : Camera.main;
        PrepareWaterJets(cone, sprayCamera ? sprayCamera : player.viewCamera, out var fanSide, out var fanNormal);
        int remainingTraces = WashSprayCone.CellTraceBudget;
        if (player.AutoDriving && AutoSpraySurface)
        {
            // Keep the same nozzle, line-of-sight and mesh hits, but query only the
            // physical car assigned to the operator instead of every warmed-up body.
            AutoSpraySurface.Spray(cone, Time.deltaTime, ref remainingTraces, waterJets, MaxWaterJetsPerFrame);
        }
        else
        {
            foreach (var e in entries)
            {
                if (e.returned || !e.car || !e.car.gameObject.activeInHierarchy || e.version != e.car.LifeVersion || !e.wash) continue;
                if (!e.wash.Spray(cone, Time.deltaTime, ref remainingTraces, waterJets, MaxWaterJetsPerFrame)) continue;
                // One cleaning target, but nearby cars may still stop the cone's outer lanes.
                remainingTraces = 0;
            }
        }
        DrawWaterSpray(cone, fanSide, fanNormal, Time.deltaTime);
    }

    Ray WashNozzleRay()
    {
        var muzzle = water.transform;
        return new Ray(muzzle.position, gun.transform.TransformVector(Vector3.forward));
    }
#if UNITY_EDITOR
    internal bool EditorPreviewWashRay(out Ray ray,out float range,out Vector3 hit,out bool blocked)
    {
        ray=default;range=0;hit=default;blocked=false;
        if(!Application.isPlaying || !ready || !WashToolActive || water==null || settings==null)return false;
        ray=WashNozzleRay();range=settings.sprayRange;
        foreach(var e in entries)
        {
            if(e.returned||e.car==null||!e.car.gameObject.activeInHierarchy||e.version!=e.car.LifeVersion||e.wash==null)continue;
            if(e.wash.DebugPreviewContact(ray,range,out hit,out blocked))return true;
        }
        return false;
    }
    internal void EditorDrawLastWashShots()
    {
        if(!Application.isPlaying || !WashToolActive)return;
        foreach(var e in entries)if(!e.returned&&e.car!=null&&e.car.gameObject.activeInHierarchy&&e.wash!=null)
            e.wash.EditorDrawLastSprayGizmos();
    }
    // Selected-loop aperture guide; the live mist and dirt also test occlusion along their rays.
    void OnDrawGizmosSelected() { EditorDrawEmissionGuide(); }
    internal void EditorDrawEmissionGuide()
    {
        if (!Application.isPlaying || !water || !settings || settings.sprayRadius <= 0f || settings.sprayRange <= 0f) return;
        var t = water.transform;
        var cone = new WashSprayCone(WashNozzleRay(), settings.sprayRadius, settings.sprayRange);
        float slope = WashSprayCone.Slope;
        float maxDepth = cone.Range / Mathf.Sqrt(1f + slope * slope);
        float shoulder = Mathf.Clamp((cone.Radius - WashSprayCone.NozzleRadius) / slope, 0f, maxDepth);
        float endDepth = Mathf.Sqrt(Mathf.Max(0f, cone.Range * cone.Range - cone.RadiusAt(shoulder) * cone.RadiusAt(shoulder)));
        Gizmos.color = Color.magenta;
        UnityEditor.Handles.color = Color.magenta;
        UnityEditor.Handles.DrawWireDisc(cone.Ray.GetPoint(endDepth), t.forward, cone.RadiusAt(shoulder));
        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.PI * .25f;
            var radial = t.right * Mathf.Cos(angle) + t.up * Mathf.Sin(angle);
            var middle = cone.Ray.GetPoint(shoulder) + radial * cone.RadiusAt(shoulder);
            Gizmos.DrawLine(t.position + radial * cone.RadiusAt(0f), middle);
            Gizmos.DrawLine(middle, cone.Ray.GetPoint(endDepth) + radial * cone.RadiusAt(shoulder));
        }
        Gizmos.DrawLine(t.position, cone.Ray.GetPoint(cone.Range));
        UnityEditor.Handles.Label(t.position, "Magenta: spray aperture. Green: surface cells washed on the last shot.");
    }
#endif

    void OnGUI()
    {
        if(!ready||player==null||player.TabletOpen||PrototypeDayCycle.SettlementOpen)return;
        using var scope=PrototypeGui.Scope();
        if (ObservingScenario) { DrawScenarioHud(); return; }
        float width = Mathf.Min(690f, PrototypeDayHUD.HeaderRect.x - 24f);
        GUI.Box(new Rect(12,40,width,118),"첫 납품 작업장 · "+EconomyManager.Instance.currentMoney+"원");
        GUI.Label(new Rect(24,67,width-24,28),Objective);
        GUI.Label(new Rect(24,96,width-24,24),"1 분사건 / 2 조립 · C 시점 · 투입구 망치 접촉 · 현재 "+OpenedProcesses+"공정" + (AutomaticInputPurchased ? " · 자동 투입" : ""));
        GUI.Label(new Rect(24,122,width-24,25),LastResult);
        if(WashToolActive&&!InvestmentOpen&&!player.MapMode)GUI.Label(new Rect(PrototypeGui.Width*.5f-8,PrototypeGui.Height*.5f-12,24,24),"+");
        if (!InvestmentOpen)
        {
            int near = NearestOpenPost();
            if (near >= 0 && !player.InteractionUIOpen)
                GUI.Label(new Rect(PrototypeGui.Width*.5f-190,PrototypeGui.Height-175,420,28),"F " + ProcessName(near) + " · 현장 투자");
            return;
        }
        var process = progression.processes[investmentProcess];
        string name = ProcessName(investmentProcess);
        int money = EconomyManager.Instance.currentMoney;
        int robotPrice = progression.prototypeSettings.robotPrice;
        GUI.Box(investmentRect, name + " · 현장 투자");
        float x=investmentRect.x+16,y=investmentRect.y+35;
        GUI.Label(new Rect(x,y,400,30),"잔액 "+money+"원 · "+(process.automated ? "로봇 가동" : process.hired ? "작업자 근무" : "직접 조립"));
        GUI.enabled=!process.hired && money >= settings.firstHireCost;
        if(GUI.Button(new Rect(x,y+34,400,42),"1 작업자 고용 · "+settings.firstHireCost+"원"))TryStaffProcess(false);
        GUI.enabled=OpenedProcesses<progression.processes.Length;
        string next = GUI.enabled
            ? "2 " + progression.processes[OpenedProcesses].displayName + " 해금 " + settings.UnlockPrice(OpenedProcesses) + "원 · 납품 " + settings.DeliveryPrice(OpenedProcesses + 1) + "원"
            : "모든 공정 해금 완료";
        GUI.enabled = GUI.enabled && money >= settings.UnlockPrice(OpenedProcesses);
        if(GUI.Button(new Rect(x,y+81,400,44),next))TryUnlockNextProcess();
        GUI.enabled = !process.automated && money >= robotPrice;
        if (GUI.Button(new Rect(x,y+131,400,42),"3 로봇팔 "+(process.hired ? "전환" : "구매")+" · "+robotPrice+"원"))
            TryStaffProcess(true);
        GUI.enabled = !AutomaticInputPurchased && money >= settings.automaticInputCost;
        string feedLabel = AutomaticInputPurchased ? "자동 투입 가동 중" : "4 자동 투입 · 공장 전체 · " + settings.automaticInputCost + "원";
        if (GUI.Button(new Rect(x,y+178,400,42),feedLabel)) TryPurchaseAutomaticInput();
        GUI.enabled=true;
        if(GUI.Button(new Rect(x,y+228,400,38),"닫기 (F / Esc)"))CloseInvestment();
    }
}

using UnityEngine;
using UnityEngine.Splines;

/// <summary>Runtime fixtures for the final conveyor, positioned in world space along its spline.</summary>
public sealed class FinalInspectionEquipment : MonoBehaviour
{
    Material steel, enamel, yellow, water, laser, pass, fail;
    ParticleSystem[] jets;
    Transform rollerBed, scanBeam;
    readonly Transform[] sprayArches = new Transform[2];
    readonly Vector3[] sprayRest = new Vector3[2];
    readonly Transform[] sourceSprayArches = new Transform[2];
    readonly Vector3[] sourceSprayRest = new Vector3[2];
    readonly Renderer[] scannerPanels = new Renderer[2];
    readonly Material[] panelRest = new Material[2];
    LineRenderer scanTrace;
    const int TraceSamples = 17;
    Renderer driveDisplay;
    Material driveRest, lampRest;
    float sprayTravel, sprayPhase, scanLength, beltPhase;
    bool sourceTread;
    readonly System.Collections.Generic.List<(Renderer renderer, int slot, Vector4 uv)> splitBelts = new();
    MaterialPropertyBlock beltBlock;
    public float DeckTop { get; private set; }
    FactoryInteriorArt driveArt;
    Renderer lamp;
    bool spraying;
    float lampUntil;

    public void Build(SplineContainer spline, float entry, float wetEnd, float roller, float bedLength, float scan, float scanEnd, FactoryInteriorArt art, bool onAuthoredLine, bool fixedBelt = false, bool sourceTransfer = false)
    {
        sourceTread=sourceTransfer;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        steel = Surface(shader, "검사대 강재", new Color(.15f, .21f, .24f));
        enamel = Surface(shader, "검사대 프레임", new Color(.13f, .42f, .46f));
        yellow = Surface(shader, "안전 황색", new Color(.93f, .62f, .09f));
        laser = Surface(shader, "스캔광", new Color(.1f, 1f, .75f), true);
        pass = Surface(shader, "검사 합격", new Color(.13f, .86f, .23f), true);
        fail = Surface(shader, "검사 불량", new Color(.96f, .16f, .05f), true);
        var sprayShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        water = Surface(sprayShader != null ? sprayShader : shader, "수밀 분사", new Color(.58f, .87f, 1f));

        var booth = Station(spline, (entry + wetEnd) * .5f, "WaterTestBooth");
        if (art != null && art.waterBooth != null)
        {
            if (!onAuthoredLine) art.PlaceInspection(art.waterBooth, new Vector3(57f, -.41f, -1f), booth);
            else art.waterBooth.SetActive(true);
        }
        float boothLength = (wetEnd - entry) * spline.CalculateLength();
        sprayTravel = boothLength * .13f;
        if (sourceTransfer && art && art.waterBooth)
        {
            foreach (Transform role in art.waterBooth.GetComponentsInChildren<Transform>(true))
            {
                if (role.name=="Water04_SprayWest") sourceSprayArches[0]=role;
                if (role.name=="Water04_SprayEast") sourceSprayArches[1]=role;
            }
        }
        jets = new ParticleSystem[8];
        for (int i = 0; i < sprayArches.Length; i++)
        {
            var gate = new GameObject("WashSprayHeader").transform;
            gate.SetParent(booth, false);
            sprayRest[i] = Vector3.forward * ((i == 0 ? -.24f : .24f) * boothLength);
            sprayArches[i] = gate;
            gate.localPosition = sprayRest[i];
            if (sourceSprayArches[i])
            {
                var source = sourceSprayArches[i];
                sourceSprayRest[i] = source.position;
                gate.position = new Vector3(source.position.x,booth.position.y,source.position.z);
                gate.SetParent(source,true);
            }
            if (!FirstProductionLoop.IsBlenderScenario(gameObject.scene.name))
            {
                for (int side = -1; side <= 1; side += 2)
                    Box(gate, "SpraySidePipe", new Vector3(side * 1.56f, 2f, 0f), new Vector3(.07f, 1.55f, .07f), steel);
                Box(gate, "SprayTopPipe", new Vector3(0f, 2.74f, 0f), new Vector3(3.19f, .08f, .08f), steel);
            }
            for (int j = 0; j < 4; j++)
            {
                float side = j % 2 == 0 ? -1f : 1f;
                bool upper = j >= 2;
                var nozzle = new Vector3(side * (upper ? .87f : 1.55f), upper ? 2.68f : 1.38f, 0f);
                var direction = new Vector3(-side * (upper ? .24f : 1f), upper ? -1f : -.38f, 0f).normalized;
                jets[i * 4 + j] = MakeJet(gate, nozzle, direction);
            }
        }

        var test = Station(spline, roller, "DriveTestConveyor");
        rollerBed = new GameObject("LiftRollerDeck").transform;
        rollerBed.SetParent(test, false);
        bool authoredBelt = art != null && art.driveFrame != null && art.driveDeck != null;
        if (authoredBelt)
        {
            var source = new Vector3(47f, -.41f, -1f);
            art.driveFrame.SetActive(true);
            art.driveDeck.SetActive(true);
            var deck = art.driveDeck.transform;
            if (!onAuthoredLine)
            {
                art.PlaceInspection(art.driveFrame, source, test);
                deck = art.PlaceInspection(art.driveDeck, source, test);
            }
            driveDisplay = ModelRenderer(art.driveFrame, "DriveTest_Console_Display");
            if (driveDisplay != null) driveRest = driveDisplay.sharedMaterial;
            if (!fixedBelt) deck.SetParent(rollerBed, true);
            else RegisterSplitBelts(deck,sourceTransfer);
            art.PrepareTread(deck, test);
            driveArt = art;
            DeckTop = float.NegativeInfinity;
            foreach (var tread in deck.GetComponentsInChildren<Renderer>(true))
                if (tread.name.StartsWith("Moving_tread", System.StringComparison.Ordinal) ||
                    sourceTransfer && tread.name.Contains("Wheel_test_belt"))
                    DeckTop = Mathf.Max(DeckTop, tread.bounds.max.y);
            if (float.IsNegativeInfinity(DeckTop)) DeckTop = test.position.y;
        }
        if (!authoredBelt)
        {
            DeckTop = test.position.y + .055f;
            for (int side = -1; side <= 1; side += 2)
                Box(rollerBed, "DriveSideSupport", new Vector3(side * 1.54f, -.11f, 0f), new Vector3(.16f, .28f, bedLength), yellow);
            int count = Mathf.Max(2, Mathf.CeilToInt(bedLength / .39f));
            for (int i = 0; i < count; i++)
            {
                var cylinder = Primitive(rollerBed, PrimitiveType.Cylinder, "DriveRoller", i % 2 == 0 ? steel : enamel);
                cylinder.localPosition = new Vector3(0f, -.08f, bedLength * ((i + .5f) / count - .5f));
                cylinder.localRotation = Quaternion.Euler(0f, 0f, 90f);
                cylinder.localScale = new Vector3(.27f, 1.48f, .27f);
            }
        }

        var scanner = Station(spline, scan, "FinalFasteningScanner");
        if (art != null && art.scanner != null)
        {
            if (!onAuthoredLine) art.PlaceInspection(art.scanner, new Vector3(39f, -.41f, -1f), scanner);
            else art.scanner.SetActive(true);
            scannerPanels[0] = ModelRenderer(art.scanner, "Tile_InspectionScan_002");
            scannerPanels[1] = ModelRenderer(art.scanner, "Tile_InspectionScan_004");
            for (int i = 0; i < scannerPanels.Length; i++)
                if (scannerPanels[i] != null) panelRest[i] = scannerPanels[i].sharedMaterial;
            lamp = ModelRenderer(art.scanner, "Tile_InspectionScan_009");
        }
        else Arch(scanner);
        scanLength = (scanEnd - scan) * 2f * spline.CalculateLength();
        scanBeam = new GameObject("FasteningScanBeam").transform;
        scanBeam.SetParent(scanner, false);
        Box(scanBeam, "TopScanBeam", Vector3.up * 2.04f, new Vector3(2.85f, .025f, .045f), laser);
        for (int side = -1; side <= 1; side += 2)
            Box(scanBeam, "SideScanBeam", new Vector3(side * 1.42f, 1.13f, 0f), new Vector3(.03f, 1.84f, .045f), laser);
        scanTrace = scanBeam.gameObject.AddComponent<LineRenderer>();
        scanTrace.sharedMaterial = laser;
        scanTrace.widthMultiplier = .027f;
        scanTrace.useWorldSpace = true;
        scanTrace.positionCount = 0;
        scanBeam.gameObject.SetActive(false);
        if (lamp == null)
            lamp = Box(scanner, "InspectionResultLamp", new Vector3(-1.68f, 3.04f, 0f),
                new Vector3(.38f, .28f, .32f), enamel).GetComponent<Renderer>();
        lampRest = lamp.sharedMaterial;

        // Contiguous player exclusion along the bends; the cars stay spline-driven.
        float length = Mathf.Max(.01f, spline.CalculateLength());
        float end = scanEnd;
        int segments = Mathf.Max(1, Mathf.CeilToInt((end - entry) * length / 3f));
        Vector3 a = spline.EvaluatePosition(entry);
        for (int i = 1; i <= segments; i++)
        {
            Vector3 b = spline.EvaluatePosition(Mathf.Lerp(entry, end, (float)i / segments));
            if ((b - a).sqrMagnitude > .001f)
            {
                var guard = new GameObject("InspectionSafetyZone").transform;
                guard.SetParent(transform, false);
                guard.SetPositionAndRotation((a + b) * .5f, Quaternion.LookRotation(b - a, Vector3.up));
                var blocker = guard.gameObject.AddComponent<BoxCollider>();
                blocker.center = Vector3.up * 1.65f;
                blocker.size = new Vector3(3.5f, 5.4f, (b - a).magnitude + .12f);
                blocker.excludeLayers = ~(1 << 10);
                if (fixedBelt) guard.gameObject.AddComponent<FactoryPlayerSafetyBarrier>();
                // Sight lines through the rails let players see each test from the aisle.
                for (int side = -1; !onAuthoredLine && side <= 1; side += 2)
                {
                    Box(guard, "SafetyRail", new Vector3(side * 1.78f, .95f, 0f),
                        new Vector3(.06f, .08f, blocker.size.z), yellow);
                    Box(guard, "SafetyRailPost", new Vector3(side * 1.78f, .34f, 0f),
                        new Vector3(.09f, 1.28f, .09f), steel);
                }
            }
            a = b;
        }
    }

    void RegisterSplitBelts(Transform deck,bool sourceTransfer)
    {
        beltBlock = new MaterialPropertyBlock();
        foreach (var renderer in deck.GetComponentsInChildren<MeshRenderer>())
        {
            var surface = renderer.sharedMaterials;
            for (int i = 0; i < surface.Length; i++)
            {
                if (!surface[i] || !surface[i].name.Contains("Scrolling packed tread") &&
                    !(sourceTransfer && renderer.name.Contains("Wheel_test_belt") && surface[i].name=="SourceMat_d56137c8399a")) continue;
                var scale = surface[i].GetTextureScale("_BaseMap");
                var offset = surface[i].GetTextureOffset("_BaseMap");
                splitBelts.Add((renderer, i, new Vector4(scale.x, scale.y, offset.x, offset.y)));
            }
        }
    }

    void ScrollSplitBelts(float lift,float metersPerSecond)
    {
        if (splitBelts.Count == 0 || lift <= 0f) return;
        // Authored V climbs along the 5.2 m top run and wraps 32 times per loop.
        // Move the visible tread in the same direction as the lower tire surface.
        const float repeatsPerMeter=32f/(10.4f+.1f*Mathf.PI);
        float rate=sourceTread?-metersPerSecond*repeatsPerMeter:2.5f*lift;
        beltPhase = Mathf.Repeat(beltPhase + Time.deltaTime * rate, 1f);
        foreach (var belt in splitBelts)
        {
            belt.renderer.GetPropertyBlock(beltBlock, belt.slot);
            beltBlock.SetVector("_BaseMap_ST", belt.uv + new Vector4(0f, 0f, 0f, beltPhase));
            belt.renderer.SetPropertyBlock(beltBlock, belt.slot);
        }
    }

    public static Renderer ModelRenderer(GameObject model, string meshName)
    {
        if (model != null)
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
                if (renderer.name == meshName || renderer.name.StartsWith(meshName + ".", System.StringComparison.Ordinal))
                    return renderer;
        return null;
    }

    static Material Surface(Shader shader, string label, Color tint, bool glow = false)
    {
        var material = new Material(shader) { name = label, color = tint };
        if (glow && material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", tint * 1.8f);
        }
        return material;
    }

    Transform Station(SplineContainer spline, float progress, string label)
    {
        var station = new GameObject(label).transform;
        station.SetParent(transform, false);
        Vector3 tangent = spline.EvaluateTangent(progress);
        station.SetPositionAndRotation(spline.EvaluatePosition(progress), Quaternion.LookRotation(tangent, Vector3.up));
        return station;
    }

    void Arch(Transform gate)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            Box(gate, "ScannerPillar", new Vector3(side * 1.68f, 1.27f, 0f),
                new Vector3(.21f, 2.92f, .28f), enamel);
            Box(gate, "ScannerAnchor", new Vector3(side * 1.68f, -.12f, 0f), new Vector3(.4f, .2f, .5f), steel);
        }
        Box(gate, "ScannerHeader", Vector3.up * 2.75f, new Vector3(3.59f, .24f, .3f), enamel);
    }

    static Transform Primitive(Transform parent, PrimitiveType shape, string label, Material material)
    {
        var go = GameObject.CreatePrimitive(shape);
        go.name = label;
        go.transform.SetParent(parent, false);
        var collider = go.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        go.GetComponent<Renderer>().sharedMaterial = material;
        return go.transform;
    }

    static Transform Box(Transform parent, string label, Vector3 at, Vector3 size, Material material)
    {
        var part = Primitive(parent, PrimitiveType.Cube, label, material);
        part.localPosition = at;
        part.localScale = size;
        return part;
    }

    ParticleSystem MakeJet(Transform gate, Vector3 nozzle, Vector3 direction)
    {
        var head = Box(gate, "WaterTestNozzle", nozzle, new Vector3(.12f, .12f, .22f), steel);
        head.localRotation = Quaternion.LookRotation(direction);
        var emitter = new GameObject("WaterJet");
        emitter.transform.SetParent(gate, false);
        emitter.transform.localPosition = nozzle + direction * .11f;
        emitter.transform.localRotation = head.localRotation;
        var jet = emitter.AddComponent<ParticleSystem>();
        jet.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = jet.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSpeed = 5.3f;
        main.startLifetime = .42f;
        main.startSize = .032f;
        main.maxParticles = 50;
        main.gravityModifier = .16f;
        var emission = jet.emission;
        emission.rateOverTime = 85f;
        var shape = jet.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.radius = .025f;
        shape.angle = 8f;
        var collision = jet.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.mode = ParticleSystemCollisionMode.Collision3D;
        collision.collidesWith = 1 << CarBodyCollision.CarBodyLayer;
        collision.enableDynamicColliders = true;
        collision.lifetimeLoss = 1f;
        collision.sendCollisionMessages = false;
        var renderer = jet.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = water;
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = .06f;
        renderer.lengthScale = 2f;
        return jet;
    }

    public void ShowResult(bool accepted)
    {
        lamp.sharedMaterial = accepted ? pass : fail;
        lampUntil = Time.time + 3f;
    }

    public void Animate(bool wet, float lift, float rise, float scanPhase, Collider scannedHull,float beltSpeed=0f)
    {
        if (wet != spraying)
        {
            spraying = wet;
            foreach (var jet in jets)
            {
                if (wet) jet.Play();
                else jet.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }
        if (wet) sprayPhase = Mathf.Repeat(sprayPhase + Time.deltaTime * 2.5f, Mathf.PI * 2f);
        for (int i = 0; i < sprayArches.Length; i++)
        {
            if (sourceSprayArches[i])
            {
                float stroke = wet ? .275f * (1f - Mathf.Cos(sprayPhase)) : 0f;
                Vector3 target = sourceSprayRest[i] + Vector3.right * (i==0 ? stroke : -stroke);
                sourceSprayArches[i].position = Vector3.MoveTowards(sourceSprayArches[i].position,target,1.5f*Time.deltaTime);
            }
            else if (wet)
                sprayArches[i].localPosition = sprayRest[i] + Vector3.forward * (Mathf.Sin(sprayPhase) * sprayTravel);
        }
        rollerBed.localPosition = Vector3.up * rise;
        if (driveDisplay != null && driveDisplay.sharedMaterial != (lift > .01f ? pass : driveRest))
            driveDisplay.sharedMaterial = lift > .01f ? pass : driveRest;
        if(driveArt!=null)driveArt.AdvanceTread(lift);
        ScrollSplitBelts(lift,beltSpeed);
        bool scanning = scanPhase >= 0f;
        if (scanBeam.gameObject.activeSelf != scanning)
        {
            scanBeam.gameObject.SetActive(scanning);
            for (int i = 0; i < scannerPanels.Length; i++)
                if (scannerPanels[i] != null) scannerPanels[i].sharedMaterial = scanning ? laser : panelRest[i];
        }
        // Sweep against conveyor travel so the frame passes from nose to tail.
        if (scanning)
        {
            scanBeam.localPosition = Vector3.forward * ((.5f - scanPhase) * scanLength * .65f);
            TraceHull(scannedHull);
        }
        if (lampUntil > 0f && Time.time >= lampUntil)
        {
            lamp.sharedMaterial = lampRest;
            lampUntil = 0f;
        }
    }

    void TraceHull(Collider hull)
    {
        if (hull == null)
        {
            scanTrace.positionCount = 0;
            return;
        }
        // Cast a fan through the scanner plane. Returning hits outline this car, including
        // its sloped ends; no stripe appears in the air before or after the car crosses.
        var center = scanBeam.position;
        center.y = hull.bounds.center.y;
        float radius = hull.bounds.extents.magnitude + .5f;
        int count = 0;
        scanTrace.positionCount = TraceSamples;
        for (int i = 0; i < TraceSamples; i++)
        {
            float angle = Mathf.PI * i / (TraceSamples - 1);
            Vector3 outward = scanBeam.right * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle);
            if (hull.Raycast(new Ray(center + outward * radius, -outward), out RaycastHit hit, radius * 2f))
                scanTrace.SetPosition(count++, hit.point + hit.normal * .018f);
        }
        scanTrace.positionCount = count;
    }

    void OnDestroy()
    {
        if (lamp != null) lamp.sharedMaterial = lampRest;
        if (driveDisplay != null) driveDisplay.sharedMaterial = driveRest;
        for (int i = 0; i < scannerPanels.Length; i++)
            if (scannerPanels[i] != null) scannerPanels[i].sharedMaterial = panelRest[i];
        foreach (var material in new[] { steel, enamel, yellow, water, laser, pass, fail })
            if (material != null) Destroy(material);
    }
}

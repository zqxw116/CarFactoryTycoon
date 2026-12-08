using UnityEngine;

/// <summary>One reusable copy of the authored final scanner follows the active intermediate outlet.</summary>
public sealed class ProductionDispatchInspection : MonoBehaviour
{
    ProductionDispatch owner;
    Renderer[] panels;
    Renderer lamp;
    Transform beam;
    Material scanMaterial, readyMaterial, passMaterial, failMaterial;

    public static ProductionDispatchInspection Create(FactoryInteriorArt art, Transform parent)
    {
        if (art == null || art.scanner == null) return null;
        var root = new GameObject("SharedDispatchInspection");
        root.transform.SetParent(parent, false);
        var fixture = root.AddComponent<ProductionDispatchInspection>();
        var source = art.intermediateScanner ? art.intermediateScanner : art.scanner;
        var deck = FinalInspectionEquipment.ModelRenderer(source, "Tile_InspectionScan_000");
        Vector3 center = deck != null ? deck.bounds.center : new Vector3(39f, -.405f, -1f);
        center.y = art.building != null && art.building.floor != null ? art.building.floor.transform.position.y : -.405f;
        var modelSpace = new GameObject("DispatchInspectionModel").transform;
        modelSpace.position = center;
        var model = Instantiate(source, modelSpace, true);
        model.name = source.name;
        model.SetActive(true);
        modelSpace.SetParent(root.transform, false);
        modelSpace.localPosition = Vector3.down * .405f;
        modelSpace.localRotation = Quaternion.FromToRotation(Vector3.left, Vector3.forward);
        fixture.panels = new[] {
            FinalInspectionEquipment.ModelRenderer(model, "Tile_InspectionScan_002"),
            FinalInspectionEquipment.ModelRenderer(model, "Tile_InspectionScan_004")
        };
        fixture.lamp = FinalInspectionEquipment.ModelRenderer(model, "Tile_InspectionScan_009");
        fixture.scanMaterial = fixture.Surface("체결 검사 스캔광", new Color(.1f, 1f, .75f));
        fixture.readyMaterial = fixture.Surface("체결 검사 대기", new Color(.2f, .8f, 1f));
        fixture.passMaterial = fixture.Surface("체결 검사 합격", new Color(.15f, 1f, .35f));
        fixture.failMaterial = fixture.Surface("체결 검사 불합격", new Color(1f, .12f, .08f));
        fixture.beam = new GameObject("BodyFasteningScanBeam").transform;
        fixture.beam.SetParent(root.transform, false);
        var strip = fixture.beam.gameObject.AddComponent<LineRenderer>();
        strip.sharedMaterial = fixture.scanMaterial;
        strip.widthMultiplier = .035f;
        strip.useWorldSpace = false;
        strip.positionCount = 4;
        strip.SetPositions(new[] { new Vector3(-1.42f,.15f,0), new Vector3(-1.42f,2.25f,0),
            new Vector3(1.42f,2.25f,0), new Vector3(1.42f,.15f,0) });
        fixture.beam.gameObject.SetActive(false);
        root.SetActive(false);
        return fixture;
    }

    Material Surface(string label, Color color)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        var material = new Material(shader) { name = label, color = color };
        if (material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * 1.5f);
        }
        return material;
    }

    public void Attach(ProductionDispatch outlet)
    {
        owner = outlet;
        transform.SetParent(outlet.transform, false);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        gameObject.SetActive(true);
        Show(outlet, null, -1f, null);
    }

    public void Show(ProductionDispatch outlet, CarController car, float scan, bool? accepted)
    {
        if (owner != outlet) return;
        bool scanning = car != null && scan >= 0f;
        beam.gameObject.SetActive(scanning);
        if (scanning)
        {
            float half = car.TryGetComponent<BoxCollider>(out var bounds) ? bounds.size.z * .5f : 2.55f;
            beam.SetPositionAndRotation(car.transform.position + car.transform.forward * Mathf.Lerp(-half, half, scan), car.transform.rotation);
        }
        Material signal = accepted.HasValue ? accepted.Value ? passMaterial : failMaterial : readyMaterial;
        foreach (var panel in panels) if (panel != null) panel.sharedMaterial = scanning ? scanMaterial : signal;
        if (lamp != null) lamp.sharedMaterial = signal;
    }

    void OnDestroy()
    {
        foreach (var material in new[] { scanMaterial, readyMaterial, passMaterial, failMaterial })
            if (material != null) Destroy(material);
    }
}

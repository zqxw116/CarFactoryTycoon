using UnityEngine;
using System.Linq;

/// <summary>Raises the fitted v29 shutter while any released vehicle is on the exit route.</summary>
public sealed class FactoryDispatchShutter : MonoBehaviour
{
    public Transform leaf;
    public Vector3 closedCenter;
    public float lift;
    [Min(.1f)] public float speed = 3.5f;
    float raised;
    int holds;
    readonly Collider[] occupants = new Collider[48];
    bool Occupied()
    {
        if(leaf==null)return false;
        var c=leaf.GetComponent<BoxCollider>(); if(c==null)return false;
        Vector3 center=transform.TransformPoint(closedCenter);
        var half=Vector3.Scale(c.size*.5f,leaf.lossyScale)+new Vector3(.1f,.1f,1.2f);
        int count=Physics.OverlapBoxNonAlloc(center,half,occupants,leaf.rotation,~0,QueryTriggerInteraction.Ignore);
        if (count >= occupants.Length) return true;
        for (int i = 0; i < count; i++)
            if (IsTraffic(occupants[i])) return true;
        return false;
    }

    internal static bool IsTraffic(Collider hit)
    {
        if (!hit) return false;
        if (hit is CharacterController || (hit.attachedRigidbody && !hit.attachedRigidbody.isKinematic)) return true;
        if (hit.GetComponentInParent<CarController>() ||
            hit.GetComponentInParent<FactoryPlayerController>() ||
            hit.GetComponentInParent<SupplyWorker>()) return true;
        for (var parent = hit.transform; parent; parent = parent.parent)
            if (parent.name.StartsWith("Forklift_", System.StringComparison.Ordinal)) return true;
        return false;
    }

    public void Hold() => holds++;
    public void ReleaseHold() { if(holds>0) holds--; }
    public bool IsOpen => raised >= lift;

    // Also supports registered v29 scenes saved before the door assembly existed.
    public static FactoryDispatchShutter Install(FactoryInteriorArt art)
    {
        Transform door = art.dispatchDoor;
        if (!door) return null;
        if (door.TryGetComponent<FactoryDispatchShutter>(out var existing)) return existing;
        var pieces = art.GetComponentsInChildren<MeshRenderer>(true);
        var guide = pieces.FirstOrDefault(r => r.name == "Outfeed_Door_Guide.002");
        var sheet = pieces.FirstOrDefault(r => r.name == "Dock_Shutter.002");
        var ribs = pieces.FirstOrDefault(r => r.name == "Tile_WarehouseProps_090");
        if (!guide || !sheet || !ribs) return null;
        float width = 2f * (door.position.x - guide.bounds.max.x);
        float height = guide.bounds.max.y - door.position.y;
        var leaf = new GameObject("OutboundShutterLeaf").transform;
        leaf.SetParent(door, false);
        leaf.localPosition = Vector3.up * (height * .5f);
        var model = new GameObject("v29 dock shutter").transform;
        model.SetParent(leaf, false);
        model.localRotation = Quaternion.Euler(0, 180f, 0);
        model.localScale = new Vector3(width / sheet.bounds.size.x, height / sheet.bounds.size.y, 1f);
        foreach (var source in new[] { sheet, ribs })
        {
            var part = new GameObject(source.name).transform;
            part.SetParent(model, false);
            part.localPosition = source.transform.position - sheet.bounds.center;
            part.localRotation = source.transform.rotation;
            part.localScale = source.transform.lossyScale;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterials = source.sharedMaterials;
        }
        leaf.gameObject.AddComponent<BoxCollider>().size = new Vector3(width, height, .14f);
        var shutter = door.gameObject.AddComponent<FactoryDispatchShutter>();
        shutter.leaf = leaf;
        shutter.closedCenter = leaf.localPosition;
        shutter.lift = height;
        return shutter;
    }

    public void Move(bool requested, float deltaTime)
    {
        if (leaf == null) return;
        float next = Mathf.MoveTowards(raised, (requested || holds > 0 || Occupied()) ? lift : 0f, speed * deltaTime);
        if (next == raised) return;
        raised = next;
        leaf.localPosition = closedCenter + Vector3.up * raised;
    }

    public void CloseImmediately()
    {
        holds = 0;
        raised = 0f;
        if (leaf != null) leaf.localPosition = closedCenter;
    }
}

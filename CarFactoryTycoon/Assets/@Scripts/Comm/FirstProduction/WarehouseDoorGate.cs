using UnityEngine;
// Exposes the exact runtime shutter collider to the planner. Movement still waits for the open door.
internal sealed class WarehouseDoorGate : MonoBehaviour, IForkliftOpenableGate
{
    FactoryReceivingYard.Door door;
    Collider[] colliders;
    internal void Initialize(FactoryReceivingYard.Door value)
    {
        door=value;
        var collider=door != null && door.inset ? door.inset.GetComponent<Collider>() : null;
        colliders=collider ? new[]{collider} : new Collider[0];
    }
    public bool CanOpen => door != null && door.shutter && door.inset && colliders != null && colliders.Length==1;
    public Collider[] GateColliders => colliders;
}

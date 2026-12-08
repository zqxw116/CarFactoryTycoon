using UnityEngine;
using UnityEngine.AI;

/// <summary>Reserves unfinished production bays while keeping the east warehouse aisle open.</summary>
public sealed class FactoryProductionFence : MonoBehaviour
{
    // Reserve the end-on forklift approach, loaded reverse and turning apron.
    // 11m loaded retreat plus room for the crosswise vehicle to turn before the boundary.
    public const float DeliveryClearance = 15f;
    const float RowClearance = 12f;
    FactoryExpansion building;
    FenceArea futureRows;
    FenceArea remainingBay;

    public void Initialize(FactoryExpansion expansion)
    {
        building = expansion;
        var steel = building.walls[0].GetComponent<Renderer>().sharedMaterial;
        var yellow = building.wallCaps[0].GetComponent<Renderer>().sharedMaterial;
        futureRows = new FenceArea(transform, "LockedProductionRows", steel, yellow);
        remainingBay = new FenceArea(transform, "LockedWorkArea", steel, yellow);
    }

    int FirstInRow(int index)
    {
        var entries = building.progression.processes;
        while (index > 0 && entries[index - 1].row == entries[index].row) index--;
        return index;
    }

    public float RowEdge(int index)
    {
        int first = FirstInRow(index);
        var p = building.progression;
        return p.mainSpline.EvaluatePosition(p.processes[first].gateProgress).z - RowClearance;
    }

    public void SetOpenArea(int prefix, Vector3 outlet, float aisleX)
    {
        var p = building.progression;
        var bounds = building.ActiveBounds;
        float west = bounds.min.x;
        float east = Mathf.Clamp(aisleX, west, bounds.max.x);
        int last = prefix - 1;
        int first = FirstInRow(last);
        float south = Mathf.Clamp(Mathf.Min(RowEdge(last), outlet.z - DeliveryClearance), bounds.min.z, bounds.max.z);
        float rowZ = p.mainSpline.EvaluatePosition(p.processes[first].gateProgress).z;
        float previousZ = first == 0 ? rowZ : p.mainSpline.EvaluatePosition(p.processes[FirstInRow(first - 1)].gateProgress).z;
        float north = first == 0 ? bounds.max.z : (previousZ + rowZ) * .5f;
        int nextRow = last + 1;
        while (nextRow < p.processes.Length && p.processes[nextRow].row == p.processes[last].row) nextRow++;
        float baySouth = nextRow < p.processes.Length
            ? (rowZ + p.mainSpline.EvaluatePosition(p.processes[nextRow].gateProgress).z) * .5f
            : rowZ - (previousZ - rowZ) * .5f;
        // Unbuilt cells occupy their own row, not the forklift apron below it.
        baySouth = Mathf.Max(south, baySouth);
        float floorY = building.floor.transform.position.y;
        bool complete = prefix == p.processes.Length;
        futureRows.Place(west, east, bounds.min.z, south, floorY, !complete);

        // The first bay runs west. Read each row's authored spline direction for the return bays.
        bool travelsEast = p.mainSpline.EvaluateTangent(p.processes[first].gateProgress).x > 0;
        float edge = Mathf.Clamp(outlet.x + (travelsEast ? DeliveryClearance : -DeliveryClearance), west, east);
        bool hasNextInRow = !complete && p.processes[prefix].row == p.processes[last].row;
        remainingBay.Place(travelsEast ? edge : west, travelsEast ? east : edge, baySouth, north, floorY, hasNextInRow);
    }

    sealed class FenceArea
    {
        readonly Transform root;
        readonly NavMeshObstacle obstacle;
        readonly Transform[] panels = new Transform[4];
        const float Height = 2.5f;

        public FenceArea(Transform parent, string name, Material steel, Material yellow)
        {
            root = new GameObject(name).transform;
            root.SetParent(parent, false);
            obstacle = root.gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = false;
            for (int i = 0; i < panels.Length; i++)
            {
                var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                panel.name = "SafetyFence";
                panels[i] = panel.transform;
                panels[i].SetParent(root, false);
                panel.GetComponent<Renderer>().sharedMaterial = steel;
                var cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cap.name = "SafetyStripe";
                cap.transform.SetParent(panels[i], false);
                cap.transform.localPosition = Vector3.up * .42f;
                cap.transform.localScale = new Vector3(1.005f, .09f, 1.015f);
                cap.GetComponent<Renderer>().sharedMaterial = yellow;
                cap.GetComponent<Collider>().enabled = false;
            }
        }

        public void Place(float west, float east, float south, float north, float floorY, bool visible)
        {
            float width = east - west;
            float depth = north - south;
            root.gameObject.SetActive(visible && width > .2f && depth > .2f);
            if (!root.gameObject.activeSelf) return;
            root.position = new Vector3((west + east) * .5f, floorY + Height * .5f, (north + south) * .5f);
            obstacle.size = new Vector3(width, Height, depth);
            for (int i = 0; i < panels.Length; i++)
            {
                bool across = i < 2;
                panels[i].localPosition = across
                    ? Vector3.forward * ((i == 0 ? -.5f : .5f) * depth)
                    : Vector3.right * ((i == 2 ? -.5f : .5f) * width);
                panels[i].localScale = across ? new Vector3(width, Height, .12f) : new Vector3(.12f, Height, depth);
            }
        }
    }
}

using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Splines;

public sealed partial class FactoryV46Production
{
    enum NorthDeckPhase { EmptyBelow, Supplying, Ready, Transferring }

    static readonly Quaternion NorthDollyFacing = Quaternion.LookRotation(Vector3.left);
    const float NorthDeckExitMargin = .025f;

    NorthDeckPhase northDeckPhase;
    Coroutine northDollySupply;
    GameObject stagedNorthDolly;
    Vector3 northDeckBottom, northDeckTop, northLineEntry, northLineDirection;
    float northDeckExit;

    void StartNorthDollySupply()
    {
        if (northDollySupply != null) return;
        northLineEntry = (Vector3)assembly.EvaluatePosition(IncomingProgress);
        northDeckBottom = loadingTable.position;
        northDeckTop = northDeckBottom + Vector3.up * (feedTop.position.y - northLineEntry.y);
        var tangent = (Vector3)assembly.EvaluateTangent(IncomingProgress);
        northLineDirection = Vector3.ProjectOnPlane(tangent, Vector3.up).normalized;
        northDeckExit = loadingTable.GetComponentsInChildren<MeshRenderer>()
            .Max(part => NorthEdge(part.bounds, northLineDirection, 1f)) + NorthDeckExitMargin;

        stagedNorthDolly = new GameObject("North supply · staged empty dolly");
        stagedNorthDolly.transform.SetParent(transform, true);
        stagedNorthDolly.transform.rotation = NorthDollyFacing;
        foreach (var source in new[] { dollyPlate, dollyRaised })
        {
            var part = Instantiate(source.gameObject, stagedNorthDolly.transform);
            part.transform.SetLocalPositionAndRotation(Vector3.zero, source.rotation);
            part.transform.localScale = source.lossyScale;
            foreach (var contact in part.GetComponentsInChildren<Collider>(true)) contact.enabled = false;
            part.SetActive(true);
        }
        stagedNorthDolly.SetActive(false);
        northDeckPhase = NorthDeckPhase.EmptyBelow;
        northDollySupply = StartCoroutine(KeepNorthDollyReady());
    }

    IEnumerator KeepNorthDollyReady()
    {
        while (true)
        {
            while (northDeckPhase != NorthDeckPhase.EmptyBelow) yield return null;
            northDeckPhase = NorthDeckPhase.Supplying;
            // Both hoist carriages are mechanically restricted to their own vertical axes.
            yield return Animate(northDeckBottom, northDeckTop, HoistSpeed, (p, _) => loadingTable.position = p);

            var sideLow = sideSupplyShutter.ParkedTablePosition;
            var dollyLow = sideStart.position + sideLow - sideSupplyShutter.LoadedTablePosition;
            var dollyHigh = new Vector3(dollyLow.x, feedTop.position.y, dollyLow.z);
            var sideHigh = sideLow + Vector3.up * (dollyHigh.y - dollyLow.y);
            var shuttleHome = upperShuttle.position;
            stagedNorthDolly.transform.position = dollyLow;
            stagedNorthDolly.SetActive(true);
            yield return AnimateFraction(.35f, sideSupplyShutter.SetOpening);
            yield return Animate(dollyLow, dollyHigh, HoistSpeed, (p, amount) =>
            {
                stagedNorthDolly.transform.position = p;
                sideLift.position = Vector3.Lerp(sideLow, sideHigh, amount);
            });
            yield return Animate(dollyHigh, feedTop.position, HangerSpeed, (p, _) =>
            {
                stagedNorthDolly.transform.position = p;
                upperShuttle.position = shuttleHome + p - dollyHigh;
            });
            yield return Animate(upperShuttle.position, shuttleHome, HangerSpeed, (p, _) => upperShuttle.position = p);
            yield return Animate(sideHigh, sideLow, HoistSpeed, (p, _) => sideLift.position = p);
            yield return AnimateFraction(.35f, t => sideSupplyShutter.SetOpening(1f - t));
            northDeckPhase = NorthDeckPhase.Ready;
        }
    }

    IEnumerator ReceiveFromNorthDock(CarController car)
    {
        int life = feedLife;
        var dolly = car.Dolly;
        if (dolly)
        {
            dolly.DetachInPlace();
            dolly.gameObject.SetActive(false);
        }
        var dockDistance = LoadLeadingHanger(car);
        while (Live(car, life) && northDeckPhase != NorthDeckPhase.Ready) yield return null;
        var dock = feedTop.position;
        int head = loadedHead;
        if (Live(car, life))
        {
            yield return MoveHangers(dockDistance, car);
            yield return Animate(dock + Vector3.up * NorthLiftStroke, dock, 1.05f, (p, _) =>
            {
                northSlides[head].Lift(p.y - dock.y);
                if (Live(car, life)) car.transform.SetPositionAndRotation(p, NorthDollyFacing);
            });
        }
        if (!Live(car, life))
        {
            northSlides[head].Lift(NorthLiftStroke);
            PoseHangers(null);
            feedCar = null;
            feeding = null;
            yield break;
        }

        northDeckPhase = NorthDeckPhase.Transferring;
        if (dolly)
        {
            dolly.MoveDetachedTo(dock, NorthDollyFacing);
            dolly.Reattach();
            dolly.gameObject.SetActive(true);
        }
        stagedNorthDolly.SetActive(false);
        yield return new WaitForSeconds(.16f);
        yield return AnimateFraction(.4f, t => SetNorthJaw(head, t));
        yield return Animate(Vector3.zero, Vector3.up * NorthLiftStroke, 1.35f, (p, _) => northSlides[head].Lift(p.y));

        yield return Animate(northDeckTop, northDeckBottom, HoistSpeed, (p, amount) =>
        {
            loadingTable.position = p;
            if (Live(car, life))
                car.transform.SetPositionAndRotation(Vector3.Lerp(dock, northLineEntry, amount), NorthDollyFacing);
        });
        if (Live(car, life))
        {
            car.SetProgress(IncomingProgress);
            car.isMoving = true;
        }
        yield return AnimateFraction(.4f, t => SetNorthJaw(head, 1f - t));
        yield return MoveHangers(railDistance + NorthDockExitTravel, null);

        // Use the trailing edge of the physical shell and its attached dolly, including overhang.
        // The traffic manager remains the sole owner of motion along the conveyor.
        var load = Live(car, life) ? car.GetComponentsInChildren<MeshRenderer>() : System.Array.Empty<MeshRenderer>();
        while (Live(car, life) && load.Any(part => part && part.enabled && part.gameObject.activeInHierarchy &&
            NorthEdge(part.bounds, northLineDirection, -1f) < northDeckExit))
            yield return null;

        feedCar = null;
        feeding = null;
        northDeckPhase = NorthDeckPhase.EmptyBelow;
    }

    static float NorthEdge(Bounds bounds, Vector3 direction, float sign)
        => Vector3.Dot(bounds.center, direction) + sign *
            (Mathf.Abs(direction.x) * bounds.extents.x + Mathf.Abs(direction.z) * bounds.extents.z);

    void StopNorthDollySupply()
    {
        if (northDollySupply == null) return;
        StopCoroutine(northDollySupply);
        northDollySupply = null;
        loadingTable.position = northDeckBottom;
        if (stagedNorthDolly) Destroy(stagedNorthDolly);
    }
}

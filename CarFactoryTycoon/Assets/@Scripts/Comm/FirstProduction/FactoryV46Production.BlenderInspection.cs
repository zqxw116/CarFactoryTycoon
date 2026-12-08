using System.Collections;
using System.Linq;
using UnityEngine;

public sealed partial class FactoryV46Production
{
    const float JawSlide = .42f;
    const float NorthLiftStroke = .32f;
    const float NorthDockExitTravel = 1.6f;
    const float BeltTravel = .23f;

    bool SourceTransfer => FirstProductionLoop.IsBlenderScenario(gameObject.scene.name);
    Transform wheelBench;
    Vector3 wheelBenchRest, hangerBenchRest, supportBenchRest, receiverBenchRest, receiverBenchPark;
    Vector3 nearBenchJawRest, farBenchJawRest, benchSlideAxis;
    float receiverClearProgress;
    Transform railTruck;
    float railTruckY;
    HangerStage benchOuter, benchMiddle;
    NorthSlide[] northSlides;

    struct HangerStage
    {
        readonly Transform part;
        readonly Vector3 rest, vertical;

        internal HangerStage(Transform part)
        {
            this.part = part;
            rest = part.localPosition;
            vertical = part.parent.InverseTransformVector(Vector3.up);
        }

        internal void Move(float meters) => part.localPosition = rest + vertical * meters;
    }

    sealed class NorthSlide
    {
        readonly Transform near, far;
        readonly Vector3 nearHome, farHome, across, vertical;
        readonly HangerStage yoke, middle, ram;
        internal float Elevation { get; private set; } = NorthLiftStroke;
        float opening;

        internal NorthSlide(Transform head, Transform near, Transform far)
        {
            this.near = near;
            this.far = far;
            nearHome = near.localPosition;
            farHome = far.localPosition;
            across = head.InverseTransformVector((near.position - far.position).normalized);
            vertical = head.InverseTransformVector(Vector3.up);
            yoke = new HangerStage(MechanismPart(head, "North_slide_guides"));
            middle = new HangerStage(MechanismPart(head, "North_lift_middle"));
            ram = new HangerStage(MechanismPart(head, "North_lift_ram"));
        }

        internal void Open(float amount)
        {
            opening = amount;
            MoveJaws();
        }

        internal void Lift(float meters)
        {
            Elevation = meters;
            yoke.Move(meters);
            middle.Move(meters * .5f);
            ram.Move(meters);
            MoveJaws();
        }

        void MoveJaws()
        {
            var elevation = vertical * Elevation;
            var slide = across * (opening * JawSlide);
            near.localPosition = nearHome + elevation + slide;
            far.localPosition = farHome + elevation - slide;
        }
    }

    static Transform MechanismPart(Transform parent,string name) =>
        parent.GetComponentsInChildren<Transform>(true)
            .Single(t=>t.name.EndsWith("_" + name, System.StringComparison.Ordinal));

    void ConfigureSourceTransfer(FactoryInteriorArt art)
    {
        wheelBench = art.driveDeck.transform;
        wheelBenchRest = wheelBench.position;
        hangerBenchRest = testHanger.position;
        supportBenchRest = chassisSupport.position;
        receiverBenchRest = receiver03Shutter && receiver03Shutter.IsBound ? receiver03Shutter.LoadedTablePosition : riseCarrier.position;
        receiverBenchPark = receiver03Shutter && receiver03Shutter.IsBound
            ? receiver03Shutter.ParkedTablePosition : receiverBenchRest - Vector3.up * CarrierDepth;
        nearBenchJawRest = testHangerNearJaw.localPosition;
        farBenchJawRest = testHangerFarJaw.localPosition;
        benchSlideAxis = testHanger.InverseTransformVector(Vector3.forward);
        railTruck = testHanger.Find("TestHanger_GuideTruck");
        var lift = testHanger.Find("TestHanger_LiftLink");
        railTruckY = railTruck.position.y;
        benchOuter = new HangerStage(MechanismPart(lift, "Test_lift_outer"));
        benchMiddle = new HangerStage(MechanismPart(lift, "Test_lift_middle"));
        receiverClearProgress=Mathf.Clamp(FindProgress(testTrack,dollyRise.position+Vector3.left*5f),riseAt,rejectAt);
        SetReceiverHanger(entry.position+Vector3.up*.48f);
        riseCarrier.position = receiverBenchPark;
        SetSourceReceiver(0f);
        if (!return01Shutter || !return01Shutter.IsBound || !receiver03Shutter || !receiver03Shutter.IsBound ||
            testHangerNearJaw.parent != testHanger ||
            testHangerFarJaw.parent != testHanger)
            Debug.LogError("Blender transfer requires the installed Return01 and Receiver03 shutters and paired hanger pivots.", this);
    }

    void SetReceiverJaw(float open)
    {
        var slide = benchSlideAxis * (open * JawSlide);
        testHangerNearJaw.localPosition = nearBenchJawRest + slide;
        testHangerFarJaw.localPosition = farBenchJawRest - slide;
    }

    void SetReceiverHanger(Vector3 vehiclePose)
    {
        testHanger.position = hangerBenchRest + vehiclePose - entry.position;
        Vector3 truckPosition = railTruck.position;
        truckPosition.y = railTruckY;
        railTruck.position = truckPosition;

        float elevation = testHanger.position.y - hangerBenchRest.y;
        benchOuter.Move(-elevation);
        benchMiddle.Move(-elevation * .5f);
    }

    void SetSourceEntrance(float opening)
    {
        if (return01Shutter && return01Shutter.IsBound) return01Shutter.SetOpening(opening);
    }

    void SetSourceReceiver(float opening)
    {
        if (receiver03Shutter && receiver03Shutter.IsBound) receiver03Shutter.SetOpening(opening);

    }

    IEnumerator InspectSourceWheelBench(CarController car, ProductionContract contract, CarDolly dolly,
        Vector3 entryRest, Vector3 riseRest)
    {
        var facing = Quaternion.LookRotation(Vector3.left);
        var pickup = entry.position;
        var center = (Vector3)testTrack.EvaluatePosition(splitAt);
        var delivery = dollyRise.position;
        var below = receiverBenchPark - riseRest;
        int life = testLife;

        yield return AnimateFraction(.45f, SetSourceEntrance);
        yield return Animate(entryCarrier.position,entryRest,HoistSpeed,(p,_) => entryCarrier.position=p);
        yield return Animate(car.transform.position,pickup,TestSpeed,(p,_) =>
        {
            if (Live(car,life)) car.transform.SetPositionAndRotation(p,facing);
        });
        if (!Live(car,life)) { ResetSourceTransfer(car); yield break; }

        var raisedPickup = pickup + Vector3.up * .48f;
        yield return AnimateFraction(.38f,SetReceiverJaw);
        yield return Animate(raisedPickup,pickup,1.35f,(p,_) => SetReceiverHanger(p));
        yield return AnimateFraction(.38f,t => SetReceiverJaw(1f-t));
        if (dolly) dolly.DetachInPlace();

        // The raised tread is the actual tire support. Incomplete wheel sets stay
        // on the chassis datum heads. They still go through the fault scanner.
        float tire = LowestTireOffset(car);
        int wheels = inspection.PrepareSourceWheelTest(car,contract,splitAt);
        float deckTop = inspection.SourceDeckTop + BeltTravel;
        float seatY = wheels > 0 ? Mathf.Max(center.y,deckTop - tire) : center.y;
        if (wheels == 4) seatY = deckTop - tire;
        var seat = new Vector3(center.x,seatY,center.z);
        float travelY = Mathf.Max(raisedPickup.y,seat.y+.20f);
        var carriedPickup = new Vector3(pickup.x,travelY,pickup.z);
        var carriedCenter = new Vector3(center.x,travelY,center.z);
        var carriedDelivery = new Vector3(delivery.x,travelY,delivery.z);

        void Carry(Vector3 p)
        {
            SetReceiverHanger(p);
            if (Live(car,life)) car.transform.SetPositionAndRotation(p,facing);
        }

        yield return Animate(pickup,carriedPickup,1.45f,(p,_) => Carry(p));
        yield return Animate(pickup,pickup+below,HoistSpeed,(p,_) =>
        {
            if (dolly) dolly.MoveDetachedTo(p,facing);
            entryCarrier.position=entryRest+p-pickup;
        });
        yield return Animate(carriedPickup,carriedCenter,TestSpeed,(p,t) =>
        {
            Carry(p);
            if (dolly) dolly.MoveDetachedTo(Vector3.Lerp(pickup+below,delivery+below,t),facing);
        });
        yield return Animate(entryCarrier.position,entryCarrierPark,HoistSpeed,(p,_) => entryCarrier.position=p);
        yield return AnimateFraction(.45f,t => SetSourceEntrance(1f-t));
        yield return AnimateFraction(.42f,t =>
        {
            wheelBench.position = wheelBenchRest + Vector3.up * (BeltTravel*t);
            if (wheels < 4) chassisSupport.position = supportBenchRest + Vector3.up * ((seat.y-center.y)*t);
        });
        yield return Animate(carriedCenter,seat,1.05f,(p,_) => Carry(p));
        yield return AnimateFraction(.38f,SetReceiverJaw);
        var testClearance=seat+Vector3.up*.30f;
        yield return Animate(seat,testClearance,1.2f,(p,_) => SetReceiverHanger(p));

        float until=Time.time+1.65f;
        while (Time.time<until && Live(car,life))
        {
            inspection.SpinSourceWheels(car, true);
            yield return null;
        }
        inspection.SpinSourceWheels(car,false);
        if (!Live(car,life)) { ResetSourceTransfer(car); yield break; }
        yield return Animate(testClearance,seat,1.2f,(p,_) => SetReceiverHanger(p));
        yield return AnimateFraction(.38f,t => SetReceiverJaw(1f-t));
        yield return Animate(seat,carriedCenter,1.45f,(p,_) => Carry(p));
        yield return AnimateFraction(.42f,t =>
        {
            wheelBench.position=wheelBenchRest+Vector3.up*(BeltTravel*(1f-t));
            if (wheels<4) chassisSupport.position=supportBenchRest+Vector3.up*((seat.y-center.y)*(1f-t));
            SetSourceReceiver(t);
        });
        yield return Animate(carriedCenter,carriedDelivery,TestSpeed,(p,_) => Carry(p));
        yield return Animate(delivery+below,delivery,HoistSpeed,(p,_) =>
        {
            if (dolly) dolly.MoveDetachedTo(p,facing);
            riseCarrier.position=riseRest+p-delivery;
        });
        yield return Animate(carriedDelivery,delivery,1.05f,(p,_) => Carry(p));
        if (Live(car,life) && dolly) dolly.Reattach();
        yield return AnimateFraction(.38f,SetReceiverJaw);
        yield return Animate(delivery,delivery+Vector3.up*.32f,1.45f,(p,_) => SetReceiverHanger(p));
        yield return Animate(delivery+Vector3.up*.32f,raisedPickup,HangerSpeed,(p,_) => SetReceiverHanger(p));
        SetReceiverJaw(0f);
        yield return MoveAlongTest(car,contract,riseAt,receiverClearProgress);
        yield return Animate(riseCarrier.position,receiverBenchPark,HoistSpeed,(p,_) => riseCarrier.position=p);
        yield return AnimateFraction(.35f,t => SetSourceReceiver(1f-t));
    }

    void ResetSourceTransfer(CarController car)
    {
        if (!wheelBench) return;
        inspection.SpinSourceWheels(car,false);
        wheelBench.position=wheelBenchRest;
        chassisSupport.position=supportBenchRest;
        riseCarrier.position = receiverBenchPark;
        SetSourceReceiver(0f);
        SetSourceEntrance(0f);
        SetReceiverHanger(entry.position+Vector3.up*.48f);
        SetReceiverJaw(0f);

    }
}

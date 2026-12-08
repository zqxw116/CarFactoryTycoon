using UnityEngine;

/// <summary>Three distinct impacts share feedback while the existing humanoid/robot rig supplies the motion.</summary>
public sealed class PrototypeAssemblyEffects : MonoBehaviour
{
    public AssemblyPart WorkingPart;
    public Vector3? WorkContact { get; set; }
    public bool AimWristAtWorkContact { get; set; }
    public bool AlignHammerShaft { get; set; }
    public int PulseCount { get; private set; }
    bool robot, configured;
    Animator animator;
    Transform tool;
    Quaternion rest;
    BoxCollider hammerHead;

    bool hammerRunning;



    public bool HammerRunning => hammerRunning;
    public void BeginHammerSwing()
    {
        if (robot || hammerRunning || WorkingPart == null || hammerHead == null || !WorkerHammerAnimation.Play(animator)) return;
        hammerRunning = true;
    }
    public void EndHammerSwing() { hammerRunning=false; WorkerHammerAnimation.Stop(animator); }
    float pulse;
    Vector3 lastPoint;
    ParticleSystem particles;
    Material material, particlesMaterial;
    public void Configure(bool robotMode)
    {
        if(configured)return;configured=true;robot=robotMode;
        animator=GetComponentInChildren<Animator>();
        if(robot||animator==null||!animator.isHuman)return;
        var ik=animator.GetComponent<PrototypeCrewHandIK>();if(ik==null)ik=animator.gameObject.AddComponent<PrototypeCrewHandIK>();ik.effects=this;
        var hand=animator.GetBoneTransform(HumanBodyBones.RightHand);
        if(hand==null)return;
        tool=new GameObject("CrewHammer").transform;tool.SetParent(hand,false);
        float shaftWidth=WorkerHammerAnimation.CalibrateGrip(animator,tool);rest=tool.localRotation;
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(shader!=null){material=new Material(shader);material.color=new Color(.3f,.32f,.34f);}
        Piece("Handle",new Vector3(0,.10f,0),new Vector3(shaftWidth,.3f,shaftWidth));
        Piece("CrewHammerHead",new Vector3(0,WorkerHammerAnimation.HeadDistance,0),new Vector3(.21f,.1f,.09f));
    }
    void Piece(string name,Vector3 p,Vector3 size)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(tool,false);
        go.transform.localPosition=p;go.transform.localScale=size;
        var collider=go.GetComponent<Collider>();collider.enabled=false;
        if(name=="CrewHammerHead")hammerHead=collider as BoxCollider;else Destroy(collider);
        if(material!=null)go.GetComponent<Renderer>().sharedMaterial=material;
    }
    public void Pulse(Vector3 point,bool complete)
    {
        PulseCount++;pulse=1f;lastPoint=point;
        PrototypeWorkAudio.PlayWorkPulse(point,complete,false,robot);
        if(particles==null)
        {
            particles=new GameObject("CrewImpact").AddComponent<ParticleSystem>();particles.transform.SetParent(transform,false);
            particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=particles.main;main.loop=false;main.playOnAwake=false;main.startLifetime=new ParticleSystem.MinMaxCurve(.24f,.48f);main.startSpeed=new ParticleSystem.MinMaxCurve(2.8f,5.2f);main.startSize=new ParticleSystem.MinMaxCurve(.045f,.085f);main.gravityModifier=.65f;main.maxParticles=96;main.simulationSpace=ParticleSystemSimulationSpace.World;
            var emission=particles.emission;emission.enabled=false;var shape=particles.shape;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=.015f;
            var shader=Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if(shader!=null){particlesMaterial=new Material(shader);particles.GetComponent<ParticleSystemRenderer>().sharedMaterial=particlesMaterial;}
        }
        particles.transform.position=point;var settings=particles.main;settings.startColor=complete?new Color(.5f,1f,1f):new Color(1f,.7f,.15f);
        particles.Emit(complete?36:22);
    }
    void LateUpdate()
    {
        pulse=Mathf.MoveTowards(pulse,0,Time.deltaTime*5);
        if(tool!=null)tool.localRotation=rest;
        if(hammerRunning && AlignHammerShaft && WorkContact is Vector3 strike && hammerHead!=null)
        {
            // The visible hammer keeps its calibrated grip as the animated hand turns toward the edge.
            var hand=animator.GetBoneTransform(HumanBodyBones.RightHand);
            var shaft=hammerHead.transform.position-hand.position;
            var desired=strike-hand.position;
            if(shaft.sqrMagnitude>.0001f && desired.sqrMagnitude>.0001f)
            {
                var correction=Quaternion.FromToRotation(shaft,desired);
                float turnLimit=WorkingPart!=null && WorkingPart.myGroup==PartGroup.Wheel ? 140f : 95f;
                hand.rotation=Quaternion.RotateTowards(Quaternion.identity,correction,turnLimit*SwingAim(animator))*hand.rotation;
            }
        }
        if(hammerRunning && WorkingPart==null)EndHammerSwing();
    }
    public void ApplyHandIK(Animator actor)
    {
        if(robot || (WorkingPart==null && pulse<=0))return;
        Vector3 point=WorkContact ?? (WorkingPart!=null?WorkingPart.AttachmentWorldPosition:lastPoint);
        if(!hammerRunning)return;
        var hand=actor.GetBoneTransform(HumanBodyBones.RightHand);
        if (hammerHead==null || hand==null) return;
        var gripToHead=hammerHead.transform.position-hand.position;
        float aim=SwingAim(actor);
        var toContact=point-hand.position;
        if(AlignHammerShaft)
        {
            var wrist=point-toContact.normalized*gripToHead.magnitude;
            actor.SetIKPositionWeight(AvatarIKGoal.RightHand,aim);
            actor.SetIKRotationWeight(AvatarIKGoal.RightHand,0f);
            actor.SetIKPosition(AvatarIKGoal.RightHand,WorkerHammerAnimation.Aim(actor,
                HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand,wrist,.6f));
            return;
        }
        var wristCorrection=AimWristAtWorkContact?Quaternion.RotateTowards(Quaternion.identity,
            Quaternion.FromToRotation(gripToHead,toContact),65f):Quaternion.identity;
        var desiredGrip=point-wristCorrection*gripToHead;
        actor.SetIKPositionWeight(AvatarIKGoal.RightHand,aim);
        actor.SetIKRotationWeight(AvatarIKGoal.RightHand,AimWristAtWorkContact?aim:0f);
        if(AimWristAtWorkContact)actor.SetIKRotation(AvatarIKGoal.RightHand,wristCorrection*actor.GetIKRotation(AvatarIKGoal.RightHand));
        actor.SetIKPosition(AvatarIKGoal.RightHand,WorkerHammerAnimation.Aim(actor,
            HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand,desiredGrip,.6f));
    }

    static float SwingAim(Animator actor)
    {
        int layer=actor.GetLayerIndex("Hammer");
        float motion=layer>=0?actor.GetCurrentAnimatorStateInfo(layer).normalizedTime:0f;
        return Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.22f,.77f,motion));
    }

    void OnDisable(){hammerRunning=false;WorkerHammerAnimation.Stop(animator);}
    void OnDestroy(){if(material!=null)Destroy(material);if(particlesMaterial!=null)Destroy(particlesMaterial);}
}



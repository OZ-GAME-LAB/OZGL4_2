using System.Collections.Generic;
using UnityEngine;
using OZGL4.Monsters;

// 루시아 전용 이동, 발 접지, 기사 연출. 위치는 클립 진행률로 계산한다.
[RequireComponent(typeof(Animator))]
public sealed class LuciaMovement : MonoBehaviour
{
    public KnightVeilMotion veil;
    public Terrain ground;
    public float groundOffset=.02f;
    public Vector2 contactHeight;
    public float reach = 1.72f;
    public AnimationCurve thrust = Curve((0,0),(.215f,-.14f),(.307f,-.24f),(.394f,.15f),(.457f,.12f),(.66f,-.06f),(1,0));
    public AnimationCurve cut = Curve((0,0),(.289f,-.13f),(.437f,-.22f),(.574f,.23f),(.653f,.12f),(.735f,-.052f),(1,0));
    public AnimationCurve draw = Curve((0,0),(.17f,.114f),(.31f,.032f),(.485f,-.185f),(.531f,-.177f),(.59f,.036f),(.69f,-.06f),(.94f,0));
    public AnimationCurve spell = Curve((0,0),(.164f,-.09f),(.31f,-.16f),(.46f,.05f),(.558f,.194f),(.68f,.144f),(.93f,0));
    public AnimationCurve sway = Curve((0,0),(.19f,-.085f),(.4f,.104f),(.586f,.13f),(.9f,0));
    public AnimationCurve vanish = Curve((0,0),(.155f,.16f),(.37f,1),(.58f,1),(.835f,.093f),(.965f,0));
    // 검의 밝기와 발 디딤은 기존 찌르기 클립의 박자를 따른다.
    static readonly AnimationCurve ThrustVeil = new(
        new Keyframe(0,0,0,0),new Keyframe(.207f,.39f,2.75f,2.75f),
        new Keyframe(.43f,1,0,0),new Keyframe(.545f,1,0,0),
        new Keyframe(.79f,.37f,-2.50f,-2.50f),new Keyframe(.992f,0,0,0));
    static readonly Color VeilTint = new(.68f,.54f,.86f);

    static AnimationCurve Curve(params (float t, float value)[] points)
    {
        var c=new AnimationCurve();
        foreach (var point in points) c.AddKey(new Keyframe(point.t,point.value));
        return c;
    }

    public AnimationCurve[] bootClearance;
    public AnimationCurve blessing=Curve((0,0),(.18f,-.023f),(.32f,-.046f),(.49f,.021f),(.64f,.016f),(.81f,-.009f),(1,0));
    public AnimationCurve volley = Curve((0,0),(.28f,-.035f),(.456f,-.116f),(.57f,.082f),(.655f,-.033f),(.747f,.015f),(.96f,0));
    public AnimationCurve charm = Curve((0,0),(.18f,-.073f),(.388f,.161f),(.48f,.132f),(.696f,-.034f),(.955f,0));
    Transform spine,chest,hips;
    Quaternion spineInput,chestInput;
    bool leaning;
    float previousStep;
    // 동작이 바뀔 때 직전 자세의 각속도를 잠시 이어 간다. 양발과 손가락은 애니메이터에 맡긴다.
    sealed class FollowThrough
    {
        readonly Transform bone;
        Quaternion prior,current,start,lead;
        bool sampled;
        public readonly bool arm, distal;
        public FollowThrough(Animator animator,HumanBodyBones id)
        {
            bone=animator.GetBoneTransform(id);
            distal=id is HumanBodyBones.LeftLowerArm or HumanBodyBones.RightLowerArm
                or HumanBodyBones.LeftHand or HumanBodyBones.RightHand;
            arm=distal || id is HumanBodyBones.LeftShoulder or HumanBodyBones.RightShoulder
                or HumanBodyBones.LeftUpperArm or HumanBodyBones.RightUpperArm;
        }
        public void Sample(bool begin,float previous,float time,float length,float carry,bool drawBow)
        {
            if(!bone)return;
            var raw=bone.localRotation;
            if(!sampled){sampled=true;prior=current=raw;}
            if(begin)
            {
                start=current;
                var velocity=Quaternion.Inverse(prior)*current;
                lead=Quaternion.RotateTowards(Quaternion.identity,
                    Quaternion.SlerpUnclamped(Quaternion.identity,velocity,.042f/Mathf.Max(.008f,previous)),7f);
            }
            if(time<length)
            {
                float u=time/length;
                var source=start*Quaternion.SlerpUnclamped(Quaternion.identity,lead,1-Mathf.Exp(-u*3.7f));
                // 활은 원본 클립의 초반 가속이 커서 처음부터 회전량을 나눠 받는다.
                float follow=drawBow?u*(2-u):Mathf.SmoothStep(0,1,u);
                raw=Quaternion.Slerp(source,raw,follow);
            }
            // 휴머노이드가 계산한 다리와 루트는 건드리지 않고 팔의 회전만 잠시 늦춘다.
            if(carry>0)raw=Quaternion.Slerp(raw,current,carry);
            bone.localRotation=raw;
            prior=current;current=raw;
        }
    }
    FollowThrough[] joints;
    float blendTime,blendLength;
    void Update()=>RestoreLean();
    void RestoreLean()
    {
        // 애니메이터가 새 자세를 쓰기 전에 직전 프레임에 더한 기울기만 되돌린다.
        if(!leaning)return;
        if(spine)spine.localRotation=spineInput;
        if(chest)chest.localRotation=chestInput;
        leaning=false;
    }
    static float Pulse(float t,float a,float b,float c)=>Smooth(a,b,t)*(1-Smooth(b,c,t));

    // 원본의 힘을 모으는 구간에만 관성을 남기고 명중·발사 전에는 원래 포즈까지 따라잡는다.
    static float ArmCarry(int kind,float t,bool wrist)
    {
        return kind switch
        {
            0 => .58f*Pulse(t,.037f,.168f,.30f)+.46f*Pulse(t,.30f,.346f,.386f)
                 +.36f*Pulse(t,.61f,.75f,.94f),
            1 => .38f*Pulse(t,0,.104f,.27f)+.48f*Pulse(t,.39f,.491f,.532f)
                 +(wrist?.16f:.36f)*Pulse(t,.536f,.592f,.673f)+.35f*Pulse(t,.78f,.9f,1),
            2 => .35f*Pulse(t,0,.11f,.25f)+.34f*Pulse(t,.416f,.48f,.521f)
                 +(wrist?.54f:.25f)*Pulse(t,.528f,.581f,.69f)+.39f*Pulse(t,.76f,.884f,1),
            _ => 0
        };
    }

    float settleAfterHit;

    float Recovery(int kind,float dt)
    {
        if(kind!=-1 || !body || !Application.isPlaying)return settleAfterHit=0;
        var pose=body.GetCurrentAnimatorStateInfo(0);
        if(pose.IsName("Base Layer.Hit") || pose.IsName("Base Layer.GuardHit"))
        {
            // 반격을 받는 박자는 유지하고 몸을 일으킬 때 목과 어깨가 한꺼번에 펴지지 않게 한다.
            settleAfterHit=.105f*Smooth(.62f,.85f,pose.normalizedTime);
        }
        else if(pose.IsName("Base Layer.Idle"))settleAfterHit=Mathf.Max(0,settleAfterHit-dt);
        else settleAfterHit=0;
        return Smooth(0,.10f,settleAfterHit);
    }

    void Follow(int k,float t,float dt)
    {
        bool change=lastKind!=-2 && k!=lastKind;
        if(change)
        {
            blendLength=k<0?.108f:k==0 || k==3?.064f:.081f;
            // 활을 들어 올릴 때 상체의 회전과 팔이 펴지는 순간을 나눈다.
            if(k==1)blendLength=.174f;
            blendTime=0;
        }
        else blendTime+=dt;
        float Carry(bool wrist) => Application.isPlaying && dt>0
            ? Mathf.Pow(ArmCarry(k,t,wrist),dt*60) : 0;
        float arm=Carry(false),tip=Carry(true);
        float spineCarry=0,settling=Recovery(k,dt);
        if(settling>0)
        {
            spineCarry=Mathf.Pow(.65f,dt*60)*settling;
            arm=Mathf.Pow(.56f,dt*60)*settling;
            tip=Mathf.Pow(.48f,dt*60)*settling;
        }
        foreach(var joint in joints)
        {
            float settle=k==1 && joint.arm?.194f:blendLength;
            joint.Sample(change,previousStep,blendTime,settle,joint.distal?tip:joint.arm?arm:spineCarry,k==1);
        }
        previousStep=dt;
        if(k<0 || !spine || !chest)return;
        float pitch=0,yaw=0,roll=0;
        switch(k)
        {
            case 0:
                pitch=-2.6f*Pulse(t,.18f,.302f,.39f)+3.7f*Pulse(t,.30f,.418f,.61f);
                yaw=-3.3f*Pulse(t,.26f,.408f,.59f);
                break;
            case 3:
                yaw=-4*Pulse(t,.21f,.42f,.569f)+5.5f*Pulse(t,.49f,.635f,.792f);
                roll=-2.7f*Pulse(t,.436f,.604f,.76f);
                break;
            case 1:
            case 4:
                float release=k==1?.535f:.55f;
                pitch=1.8f*Pulse(t,.32f,release,.61f)-3.3f*Pulse(t,release,release+.055f,.737f)+.8f*Pulse(t,.66f,.762f,.91f);
                yaw=(k==1?-1f:1f)*2.8f*Pulse(t,release,.621f,.8f);
                break;
            case 2:
                yaw=-3*Pulse(t,.095f,.256f,.44f)+4.8f*Pulse(t,.415f,.606f,.842f);
                roll=2.5f*Pulse(t,.42f,.57f,.825f);
                break;
            case LuciaMagic.BuffKind:
                pitch=2.2f*Pulse(t,.025f,.23f,.38f)-3.6f*Pulse(t,.28f,.464f,.696f)+1.1f*Pulse(t,.562f,.73f,.93f);
                yaw=-2.9f*Pulse(t,.11f,.308f,.52f)+2.1f*Pulse(t,.38f,.57f,.845f);
                break;
            case 5:
                pitch=-2*Pulse(t,.053f,.21f,.344f)+3.2f*Pulse(t,.23f,.409f,.65f);
                roll=-2.7f*Pulse(t,.296f,.537f,.862f);
                break;
        }
        spineInput=spine.localRotation;chestInput=chest.localRotation;
        var turn=transform.rotation*Quaternion.Euler(pitch,yaw,roll)*Quaternion.Inverse(transform.rotation);
        spine.rotation=Quaternion.Slerp(Quaternion.identity,turn,.56f)*spine.rotation;
        chest.rotation=Quaternion.Slerp(Quaternion.identity,turn,.44f)*chest.rotation;
        leaning=true;
    }


    public const int Fall=-3, StandUp=-4, Dodge=-5;
    public AnimationCurve fallTravel=Curve((0,0),(.15f,.43f),(.48f,.84f),(.79f,1),(1,1));
    public AnimationCurve riseTravel=Curve((0,0),(.29f,.024f),(.54f,.59f),(.76f,1),(1,1));
    [Min(0)] public float knockbackDistance=1.38f;
    Vector3 fallOrigin,fallAxis;
    float setback;
    bool onBack;

    // 밑창에서 실제로 가장 낮아지는 정점만 사용한다. 런타임에는 메시를 굽지 않는다.
    [System.Serializable]
    public struct SolePoint
    {
        public Transform a,b,c,d;
        public Vector3 p0,p1,p2,p3;
        public Vector4 weights;
        public Vector3 World()
        {
            var p=a.TransformPoint(p0)*weights.x;
            if(weights.y>0)p+=b.TransformPoint(p1)*weights.y;
            if(weights.z>0)p+=c.TransformPoint(p2)*weights.z;
            if(weights.w>0)p+=d.TransformPoint(p3)*weights.w;
            return p;
        }
    }
    public SolePoint[] leftSole,rightSole;

    float Gap(SolePoint[] points)
    {
        var low=points[0].World();
        for(int i=1;i<points.Length;i++)
        {
            var p=points[i].World();
            if(p.y<low.y)low=p;
        }
        return low.y-Height(low)-.0015f;
    }

    // 피격 시의 방향과 기준점을 한 번만 저장한다. 누운 동안 이동량은 그대로 유지한다.
    Vector3 Reaction(int kind,float t)
    {
        if(!onBack)
        {
            onBack=true;
            fallOrigin=home;
            fallAxis=Vector3.ProjectOnPlane(transform.forward,Vector3.up).normalized;
            setback=0;
        }
        if(kind==Fall)
            setback=Mathf.Max(setback,knockbackDistance*Mathf.Clamp01(fallTravel.Evaluate(t)));
        float fraction=kind==Fall?1:1-Mathf.Clamp01(riseTravel.Evaluate(t));
        return fallOrigin-fallAxis*(setback*fraction);
    }

    // 1은 지면을 짚는 자세, 0은 공중이나 등으로 구르는 자세다.
    float Contact(int kind,float t)
    {
        if(kind==Fall)return 1-Smooth(.042f,.059f,t);
        if(kind==StandUp)return Smooth(.664f,.68f,t);
        if(kind==Dodge)return 1-Smooth(.15f,.193f,t)*(1-Smooth(.435f,.493f,t));
        return 1;
    }

    bool HasSoles=>leftSole!=null && leftSole.Length>0 && rightSole!=null && rightSole.Length>0;
    void Seat(float support,out float l,out float r)
    {
        l=Gap(leftSole);
        r=Gap(rightSole);
        float nearest=Mathf.Min(l,r);
        // 이륙과 착지 도중에는 지면을 통과한 만큼만 올리고, 떠 있는 발을 당기지 않는다.
        float shift=nearest<0 ? Mathf.Min(-nearest,.155f) : -Mathf.Min(nearest,.064f)*support;
        transform.position+=Vector3.up*shift;
        l+=shift;
        r+=shift;
    }


    Vector3 home;
#if MAGICACLOTH2
    Vector3 lastRenderedPosition;
    MagicaCloth2.MagicaCloth[] attachments;
#endif
    bool bound, obscured;
    int lastKind=-2;

    readonly List<(SkinnedMeshRenderer skin, Material[] original, Material[] fade)> skins=new();
    readonly Dictionary<Material,Material> veilMaterials=new();
    ParticleSystem outgoing,incoming;
    Material smokeOut,smokeIn;
    Leg left,right;
    Animator body;
    PlayerAttackMotion motor;

    static float Smooth(float a,float b,float v) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,v));

    public void Initialize()
    {
        if (bound) return;
        home=transform.position;
#if MAGICACLOTH2
        lastRenderedPosition=home;
        attachments=GetComponentsInChildren<MagicaCloth2.MagicaCloth>(true);
#endif
        body=GetComponent<Animator>();
        motor=GetComponent<PlayerAttackMotion>();
        hips=body.GetBoneTransform(HumanBodyBones.Hips);
        spine=body.GetBoneTransform(HumanBodyBones.Spine);
        chest=body.GetBoneTransform(HumanBodyBones.Chest);
        var bones=new[]{HumanBodyBones.Spine,HumanBodyBones.Chest,HumanBodyBones.UpperChest,HumanBodyBones.Neck,HumanBodyBones.Head,
            HumanBodyBones.LeftShoulder,HumanBodyBones.RightShoulder,HumanBodyBones.LeftUpperArm,HumanBodyBones.RightUpperArm,
            HumanBodyBones.LeftLowerArm,HumanBodyBones.RightLowerArm,HumanBodyBones.LeftHand,HumanBodyBones.RightHand};
        joints=System.Array.ConvertAll(bones,b=>new FollowThrough(body,b));
        left=new Leg(body,true);
        right=new Leg(body,false);
        if (!ground) ground=Terrain.activeTerrain;
        if (veil && veil.dissolve && veil.smokeOut && veil.smokeIn)
        {
            var dissolve=Resources.Load<Shader>("LuciaDissolve");
            if (!dissolve || !dissolve.isSupported) dissolve=veil.dissolve;
            foreach (var sk in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var source=sk.sharedMaterials;
                var mats=new Material[source.Length];
                for (int i=0;i<mats.Length;i++)
                {
                    var original=source[i];
                    if (!original) continue;
                    if (!veilMaterials.TryGetValue(original,out var v))
                    {
                        v=new Material(dissolve);
                        v.CopyPropertiesFromMaterial(original);
                        veilMaterials.Add(original,v);
                    }
                    mats[i]=v;
                }
                skins.Add((sk,source,mats));
            }
            outgoing=Smoke(veil.smokeOut,out smokeOut,381);
            incoming=Smoke(veil.smokeIn,out smokeIn,757);
        }
        bound=true;
    }

    ParticleSystem Smoke(GameObject source,out Material mat,uint seed)
    {
        var ps=Instantiate(source,transform,false).GetComponentInChildren<ParticleSystem>(true);
        ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        ps.useAutoRandomSeed=false; ps.randomSeed=seed;
        var m=ps.main;
        m.playOnAwake=false;
        m.simulationSpace=ParticleSystemSimulationSpace.Local;
        m.scalingMode=ParticleSystemScalingMode.Hierarchy;
        var e=ps.emission;
        if(e.burstCount>0){var burst=e.GetBurst(0);burst.count=4;e.SetBurst(0,burst);}
        var renderer=ps.GetComponent<ParticleSystemRenderer>();
        mat=new Material(renderer.sharedMaterial);
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.SetFloat("_AlphaCutoffEnable",0);
        renderer.sharedMaterial=mat;
        ps.gameObject.SetActive(false);
        return ps;
    }

    void Mist(ParticleSystem ps,Material mat,Vector3 point,float u,bool arrival,float size)
    {
        if (!ps) return;
        // 양쪽 연기가 겹치는 동안 이동한다. 떠난 자리에는 옅은 연기가 늦게까지 남는다.
        float t=arrival ? (u-.294f)/.706f : u/.964f;
        if(t<=0 || t>=1){if(ps.gameObject.activeSelf) ps.gameObject.SetActive(false);return;}
        if(!ps.gameObject.activeSelf)ps.gameObject.SetActive(true);
        float intensity=Smooth(.014f,.216f,t)*(1-Smooth(arrival?.46f:.53f,.996f,t));
        mat.SetFloat("_VertexAlphaThreshold",Mathf.Lerp(.97f,.176f,intensity));
        mat.SetFloat("_VertexAlphaMultiplier",1.20f*intensity);
        var smoke=Color.Lerp(new Color(.055f,.039f,.074f),VeilTint,.09f+.08f*Pulse(t,.15f,.52f,.88f));
        smoke.a=.61f*intensity;
        mat.SetColor("_Color",smoke);
        var height=arrival ? Mathf.Lerp(.25f,.042f,Smooth(.025f,.75f,t)) : Mathf.Lerp(.035f,.27f,Smooth(.06f,.864f,t));
        var y=arrival ? .55f-.314f*Smooth(.22f,.85f,t) : .274f+.29f*Smooth(.035f,.728f,t);
        var drift=transform.forward*((arrival?-.23f:.19f)*Smooth(.07f,.84f,t));
        ps.transform.SetPositionAndRotation(point+(Vector3.up*height+drift)*size,transform.rotation);
        ps.transform.localScale=new Vector3(.52f,y*1.06f,.48f)*size/Mathf.Max(.01f,transform.lossyScale.x);
        ps.Simulate(.49f+1.47f*t,false,true,false);
    }

    internal void ComboVeil(Vector3 home, Vector3 landing, float u, bool returning=false)
    {
        float size=transform.lossyScale.y;
        Mask(Smooth(.13f,.355f,u)*(1-Smooth(.545f,.775f,u)),u<.46f,size);
        Mist(outgoing,smokeOut,returning?landing:home,u,false,size);
        Mist(incoming,smokeIn,returning?home:landing,u,true,size);
    }

    void Mask(float value,bool leaving,float scale)
    {
        bool active=value>.001f;
        if(obscured!=active)
        {
            foreach(var s in skins)if(s.skin)s.skin.sharedMaterials=active ? s.fade : s.original;
            obscured=active;
        }
        if(!active) return;
        var p=transform.position;
        var d=transform.forward;
        foreach(var m in veilMaterials.Values)
        {
            m.SetColor("_Vein",VeilTint);
            m.SetFloat("_Phase",value);
            m.SetVector("_Root",new Vector4(p.x,p.y,p.z,leaving?1:-1));
            m.SetVector("_VeilSpace",new Vector4(d.x,d.z,1/scale,0));
        }
    }

    float Height(Vector3 p) => ground ? ground.SampleHeight(p)+ground.transform.position.y : home.y-groundOffset;

    // 선택한 적과 현재 공격의 타격점은 다를 수 있다. 공격이 끝날 때 마지막 선택을 다시 본다.
    Transform turnRoot, selected;
    Quaternion neutral, turnFrom, turnTo;
    const float SettleTime=.095f;
    float elapsed, duration, angle, compression;
    bool aiming,rightFirst;
    Pivot leftPivot, rightPivot;

    internal void Focus(Transform root,Transform enemy)
    {
        if(!root || (selected==enemy && (enemy || !turnRoot)))return;
        if(!turnRoot){turnRoot=root;neutral=root.rotation;}
        selected=enemy;
        if(!aiming)FaceSelection();
    }

    void FaceSelection()
    {
        if(!turnRoot)return;
        var axis=selected?Vector3.ProjectOnPlane(selected.position-turnRoot.position,Vector3.up):Vector3.zero;
        BeginTurn(axis.sqrMagnitude>.0001f?Quaternion.LookRotation(axis):neutral);
    }

    internal void BeginAim(Transform root,Quaternion direction,bool melee)
    {
        if(!turnRoot){turnRoot=root;neutral=root.rotation;}
        aiming=true;
        // 순간이동으로 모습을 드러낼 때는 이미 적을 향해야 한다.
        BeginTurn(direction,melee?.105f:.19f);
    }

    internal void EndAim()
    {
        aiming=false;
        FaceSelection();
    }

    void BeginTurn(Quaternion goal,float limit=.19f)
    {
        if(duration>0 && Quaternion.Angle(turnTo,goal)<.1f)
        {
            if(duration-elapsed>limit)
            {
                float phase=elapsed/duration;
                duration=limit/(1-phase);
                elapsed=duration*phase;
            }
            return;
        }
        turnFrom=turnRoot.rotation;
        turnTo=goal;
        angle=Mathf.DeltaAngle(turnFrom.eulerAngles.y,goal.eulerAngles.y);
        elapsed=0;
        duration=Mathf.Min(limit,.095f+.0024f*Mathf.Abs(angle));
        rightFirst=Mathf.Abs(rightPivot.lift-leftPivot.lift)>.012f ? rightPivot.lift>leftPivot.lift : angle>0;
        leftPivot.Start();rightPivot.Start();
    }

    // DarkSorceress walk_left와 walk_right에서 발목과 루트 높이를 합친 뒤
    // 발을 떼고 다시 디딜 때까지의 구간을 정규화해 양쪽 평균을 사용한다.
    static readonly AnimationCurve strideHeight = StrideHeight();
    static AnimationCurve StrideHeight()
    {
        var c=Curve((0,0),(.1f,.212f),(.2f,.674f),(.3f,.874f),(.4f,.99f),(.5f,.997f),
            (.6f,.81f),(.7f,.551f),(.8f,.38f),(.9f,.128f),(1,0));
        for(int i=1;i<c.length-1;i++)c.SmoothTangents(i,0);
        return c;
    }

    // 회전 도중 다시 선택하면 들려 있는 발부터 새 방향에 디딘다.
    struct Pivot
    {
        float startYaw,startLift;
        public float yaw,lift;
        public void Start(){startYaw=yaw;startLift=lift;}
        public void Sample(float angle,float body,float phase,bool first)
        {
            float step=Smooth(.055f,.94f,phase);
            yaw=Mathf.Lerp(startYaw,angle,step)-angle*body;
            float arc=Mathf.Clamp01(strideHeight.Evaluate(Mathf.Clamp01(phase)));
            // 다리를 거의 폈을 때는 작은 높이 차이도 무릎에서 크게 보인다.
            float wave=Mathf.Sin(Mathf.PI*Mathf.Clamp01(phase));
            arc=Mathf.Lerp(arc,wave*wave,.68f);
            float travel=Mathf.Abs(angle-startYaw);
            float peak=(.045f+.024f*Smooth(10,39,travel))*Smooth(1,15,travel);
            lift=Mathf.Lerp(startLift*(1-step),peak*(first?1:.9f),arc);
        }

        public void Release(float dt)
        {
            lift=Mathf.MoveTowards(lift,0,dt*1.25f);
            yaw=Mathf.MoveTowards(yaw,0,dt*390f);
        }
    }

    void Turn(float dt)
    {
        if(duration<=0 || !turnRoot)return;
        elapsed+=dt;
        float weight=Smooth(0,duration,elapsed);
        turnRoot.rotation=Quaternion.Slerp(turnFrom,turnTo,weight);
        // 몸이 먼저 목표를 향한다. 뒷발의 착지를 기다리지 않고 공격을 받는다.
        float t=elapsed/(duration+SettleTime);
        // 지지발을 바꿀 때 무릎을 살짝 접었다가 뒷발이 닿으며 체중을 풀어 준다.
        float load=aiming ? 0 : Smooth(2,17,Mathf.Abs(angle))*Smooth(0,.32f,t)*(1-Smooth(.68f,1,t));
        compression=Mathf.MoveTowards(compression,load*.009f,dt*.18f);
        if(aiming)
        {
            leftPivot.Release(dt);
            rightPivot.Release(dt);
        }
        else
        {
            float lead=t/.535f,trail=(t-.465f)/.535f;
            leftPivot.Sample(angle,weight,rightFirst?trail:lead,!rightFirst);
            rightPivot.Sample(angle,weight,rightFirst?lead:trail,rightFirst);
        }
        if(t<1)return;
        duration=compression=0;
        leftPivot=rightPivot=default;
        if(!selected && !aiming)turnRoot=null;
    }

    Vector3 WeightTransfer()
    {
        left.PivotFoot(plantOrigin,transform.rotation,leftPivot);
        right.PivotFoot(plantOrigin,transform.rotation,rightPivot);
        float balance=leftPivot.lift-rightPivot.lift;
        float sink=(leftPivot.lift+rightPivot.lift)*.15f;
        return transform.rotation*new Vector3(balance*.37f,-sink,balance*.22f);
    }

    public float Pose(int kind,float t,Transform target,float scale,float playback=-1,Vector3? battleTarget=null)
    {
        Initialize();
        // 가방 동작은 각 클립의 발 디딤을 따른다. 기존 시전용 이동 곡선은 겹치지 않는다.
        if(kind==LuciaMagic.BuffKind && body)
        {
            var current=body.GetCurrentAnimatorStateInfo(0);
            if(current.IsTag("ItemGesture") || (body.IsInTransition(0) && body.GetNextAnimatorStateInfo(0).IsTag("ItemGesture")))
                kind=-1;
        }
        if(kind!=Fall && kind!=StandUp && kind!=Dodge)Turn(Time.deltaTime);
        var forward=transform.forward;
        var side=transform.right;
        bool reacting=kind==Fall || kind==StandUp;
        if(onBack && !reacting)
        {
            home=fallOrigin;
            transform.position=home;
            onBack=false;
        }
        var pos=reacting?Reaction(kind,Mathf.Clamp01(t)):home;
        bool melee=kind==0 || kind==3;
        float hide=0,phase=0,dissolve=0;
        plantOrigin=home;
        float v=Mathf.Clamp01(t);
        float dt=Application.isPlaying?Mathf.Max(.001f,Time.deltaTime):1f/60f;
        Follow(kind,v,dt);
        if (melee && (battleTarget.HasValue || target))
        {
            var goal=(battleTarget ?? target.position)-forward*reach*scale;
            goal.y=Height(goal)+groundOffset;
            float retreat=kind==0 ? .554f : .657f;
            bool back=v>=retreat;
            // 몸과 그림자는 연기 안에서 한 번만 위치를 바꾼다. 검과 접지는 기존 박자를 유지한다.
            float start=back ? retreat : 0;
            float cross=back ? (kind==0?.760f:.787f) : (kind==0?.161f:.184f);
            // 몸이 다시 드러난 뒤, 검을 내미는 준비 자세를 읽을 시간을 남긴다.
            float end=back ? .967f : (kind==0?.264f:.368f);
            phase=v<cross ? .5f*Mathf.InverseLerp(start,cross,v) : .5f+.5f*Mathf.InverseLerp(cross,end,v);
            dissolve=Mathf.Clamp01(Mathf.Min(phase,1-phase)*2.14f);
            float gripTime=back ? Mathf.InverseLerp(kind==0?.606f:.657f,.924f,v) :
                Mathf.InverseLerp(.012f,kind==0?.28f:.32f,v);
            hide=(kind==0 ? ThrustVeil : vanish).Evaluate(gripTime);
            var from=back?goal:home;
            var to=back?home:goal;
            pos=phase<.5f ? from : to;
            bool near=back ? phase<.5f : phase>=.5f;
            if(near)plantOrigin=goal;
            if (near) pos+=forward*((kind==0?thrust:cut).Evaluate(v)*scale);
            if (near && kind==3)pos+=side*(sway.Evaluate(v)*scale);
            // 연기의 월드 좌표를 계산하기 전에 부모 루트를 먼저 옮긴다.
            pos.y=Height(pos)+groundOffset;
            transform.position=pos;
            Mist(outgoing,smokeOut,from,phase,false,scale);
            Mist(incoming,smokeIn,to,phase,true,scale);
        }
        else
        {
            if(outgoing && outgoing.gameObject.activeSelf)outgoing.gameObject.SetActive(false);
            if(incoming && incoming.gameObject.activeSelf)incoming.gameObject.SetActive(false);
            if(kind>=0)
            {
                var forwardMotion=kind switch {1=>draw,2=>spell,4=>volley,LuciaMagic.BuffKind=>blessing,_=>charm};
                float lateral=kind switch {
                    1=>sway.Evaluate(v)*.36f,
                    4=>-.058f*Pulse(v,.04f,.427f,.588f)+.051f*Pulse(v,.49f,.602f,.916f),
                    LuciaMagic.BuffKind=>.025f*Pulse(v,.025f,.251f,.583f)-.018f*Pulse(v,.434f,.64f,.941f),
                    5=>.086f*Pulse(v,.02f,.314f,.615f)-.039f*Pulse(v,.535f,.698f,.952f),
                    _=>sway.Evaluate(v)};
                pos+=scale*(forward*forwardMotion.Evaluate(v)+side*lateral);
            }
        }
        if(reacting || kind>=0 || lastKind>=0 || (motor && motor.IsAttacking))
        {
            pos.y=Height(pos)+groundOffset;
            // R4의 부츠가 바닥을 뚫는 구간에서만 몸 전체를 올린다. 공중 동작은 낮추지 않는다.
            if(!HasSoles && kind>=0 && bootClearance!=null && kind<bootClearance.Length && bootClearance[kind]!=null)
                pos.y+=bootClearance[kind].Evaluate(v)*(1-hide);
            transform.position=pos;
        }
        else
        {
            home=transform.position;
            if(ground){home.y=Height(home)+groundOffset;transform.position=home;}
        }
#if MAGICACLOTH2
        // 연기 속에서 위치가 바뀔 때만 천과 사슬도 같은 거리만큼 옮긴다.
        if(Application.isPlaying && (transform.position-lastRenderedPosition).sqrMagnitude>1f && (melee || lastKind==0 || lastKind==3))
            foreach(var item in attachments)
                if(item && item.isActiveAndEnabled)item.ResetCloth(true);
        lastRenderedPosition=transform.position;
#endif
        Mask(dissolve,phase<.5f,scale);
        if(body)
        {
            float support=Contact(kind,v);
            bool measured=HasSoles && (support>0 || (kind==Fall && v<.12f) || (kind==StandUp && v>.59f));
            float lg=0,rg=0;
            if(measured)Seat(support,out lg,out rg);
            int stance=kind,gesture=-1;
            float itemFrame=0,guardLanding=0,guardStep=0;
            if(kind==-1 && Application.isPlaying)
            {
                var info=body.GetCurrentAnimatorStateInfo(0);
                if(body.IsInTransition(0))
                {
                    var next=body.GetNextAnimatorStateInfo(0);
                    if(!next.IsName("Base Layer.Idle"))info=next;
                }
                if(info.IsName("Base Layer.GuardHit") || info.IsName("Base Layer.GuardReady") || info.IsName("Base Layer.BattleStart"))stance=8;
                else if(info.IsName("Base Layer.Hit"))stance=9;
                else if(info.IsTag("ItemGesture"))
                {
                    stance=7;
                    gesture=LuciaActor.ItemIndex(info);
                    itemFrame=info.normalizedTime*info.length*60f+1f;
                }
                else if(info.IsName("Base Layer.Idle"))stance=7;
                playback=info.normalizedTime;
                if(info.IsName("Base Layer.GuardHit"))
                {
                    // 방어 성공 직후에 발이 모인 대기 자세와 벌린 자세 사이를 지난다.
                    guardStep=1-Smooth(.12f,.26f,playback);
                    guardLanding=Smooth(.67f,.84f,playback)*(1-Smooth(.87f,.97f,playback));
                }
            }
            if(measured && hide<.55f && support>.96f && stance>=0 && stance<frameCount.Length)
            {
                if(playback<0)playback=t;
                left.Plan(this,stance,playback,scale,lg,hide,guardLanding,guardStep);
                right.Plan(this,stance,playback,scale,rg,hide,0,guardStep);
                bool turning=duration>0 && hips && ((stance==7 && gesture<0) || (aiming && kind>=0 && kind<6));
                // 발이 들릴 때 골반이 함께 솟지 않도록 디디기 전의 높이를 기준으로 삼는다.
                float restingDrop=turning ? Mathf.Max(left.RestDrop(scale),right.RestDrop(scale)) : 0;
                var shift=turning?WeightTransfer():Vector3.zero;
                // 어느 한쪽은 항상 받쳐 준다. 발을 옮기는 쪽에는 짧은 발끝 궤적을 더한다.
                float common=Mathf.Min(left.extra,right.extra);
                var drop=Mathf.Max(left.SetLift(common,scale,shift),right.SetLift(common,scale,shift));
                if(turning)
                {
                    drop=Mathf.Max(drop,restingDrop)+compression;
                    hips.position+=shift;
                }
                transform.position-=Vector3.up*(drop*(1-Smooth(.05f,.55f,hide)));
                left.Apply();
                right.Apply();
                Seat(1,out lg,out rg);
                if(gesture>=0 && hips && ground && left.HasToe && right.HasToe)
                    ItemStep(gesture,itemFrame,lg,rg);
            }
            else { left.Release(); right.Release(); }
        }
        lastKind=kind;
        return hide;
    }

    // R4의 부츠 앞꿈치 기준. 좌표는 최초 위치를 기준으로 한 가로·전방 거리(cm)다.
    // 연기는 도착 위치에서 새로 시작하고, 구르거나 공중에 있을 때는 원본 궤적을 쓴다.
    readonly struct Stance
    {
        public readonly float first,last;
        public readonly Vector2 point;
        public Stance(float from,float to,float x,float z)
        {first=from;last=to;point=new Vector2(x,z)*.01f;}
    }
    static Stance[] Track(params (float a,float b,float x,float z)[] k)
        =>System.Array.ConvertAll(k,v=>new Stance(v.a,v.b,v.x,v.z));

    // 60fps 클립에서 발을 딛는 구간. 사이 구간은 발을 옮기는 시간이다.
    static readonly float[] frameCount={59,70,79,67,66,52,71,1,40,26};
    static readonly Stance[][] footprints={
        Track((0,1,4,-5),(7,37,3,27),(49,60,4,-5)),
        Track((0,3,10,26),(11,35,24,-32),(45,60,10,26)),
        Track((0,3,4,-5),(11,46,3,36),(56,71,4,-5)),
        Track((0,1,10,26),(7,49,3,-6),(58,71,10,26)),
        Track((0,1,4,-5),(7,16,-29,33),(28,42,5,1),(50,63,-5,-3),(74,80,4,-5)),
        Track((0,3,10,26),(9,19,4,2),(27,28,1,15),(58,61,-3,16),(72,80,10,26)),
        Track((0,6,4,-5),(15,21,0,-19),(28,49,-17,-12),(56,68,4,-5)),
        Track((0,9,10,26),(17,21,21,-11),(28,34,6,32),(45,50,2,17),(58,68,10,26)),
        Track((0,2,4,-5),(10,24,-32,-19),(31,39,-21,-16),(51,67,4,-5)),
        Track((0,5,10,26),(11,19,0,6),(26,36,14,11),(44,67,10,26)),
        Track((0,10,4,-5),(17,24,-5,58),(34,40,-8,1),(47,53,4,-5)),
        Track((0,1,10,26),(9,10,0,19),(16,19,35,-30),(35,36,8,4),(42,53,10,26)),
        Track((0,5,4,-5),(13,16,-6,36),(21,34,-7,22),(42,47,0,0),(52,72,4,-5)),
        Track((0,1,10,26),(12,15,38,-25),(21,32,32,-11),(38,41,2,0),(48,72,10,26)),
        Track((0,1,4,-5)), Track((0,1,10,26)),
        Track((0,1,4,-5),(8,20,-27,42),(35,41,4,-5)),
        Track((0,3,10,26),(10,24,17,-30),(35,41,10,26)),
        Track((0,2,4,-5),(9,16,1,2),(23,27,4,-5)),
        Track((0,5,10,26),(11,16,2,32),(24,27,10,26))
    };
    // 비교 촬영에서 측정한 A~D 버프와 B 방패의 접지 구간. 두 줄이 한 동작의 왼발, 오른발이다.
    static readonly Stance[][] itemSteps={
        Track((0,2,4,-5),(13,36,-28,-14),(47,60,4,-5)),
        Track((0,12,10,26),(22,44,4,12),(53,60,10,26)),
        Track((0,8,4,-5),(20,27,-25,-32),(36,42,-10,-26),(54,60,4,-5)),
        Track((0,14,10,26),(24,26,-9,2),(36,38,3,6),(46,60,10,26)),
        Track((0,2,4,-5),(13,21,-33,-24),(37,41,5,-9),(49,60,4,-5)),
        Track((0,10,10,26),(17,19,8,36),(32,46,-2,-3),(56,60,10,26)),
        Track((0,2,4,-5),(13,42,-6,25),(53,60,4,-5)),
        Track((0,11,10,26),(23,36,17,-17),(47,60,10,26)),
        Track((0,2,4,-5),(13,34,-29,-19),(45,60,4,-5)),
        Track((0,12,10,26),(21,41,11,8),(51,60,10,26))
    };

    void ItemStep(int index,float frame,float lg,float rg)
    {
        var shift=left.ItemTarget(this,itemSteps[2*index],frame,lg,out float a)
                 +right.ItemTarget(this,itemSteps[2*index+1],frame,rg,out float b);
        float blend=Smooth(0,5,frame);
        shift=Vector3.ClampMagnitude(shift/(a+b+.52f),.079f)*blend;
        float drop=Mathf.Max(left.SetLift(0,1,shift),right.SetLift(0,1,shift));
        hips.position+=shift-Vector3.up*(Mathf.Min(drop,.077f)*blend);
        left.Apply();
        right.Apply();
        float low=Mathf.Min(Gap(leftSole),Gap(rightSole));
        hips.position-=Vector3.up*(low<=.008f ? low : .008f+.72f*(low-.008f));
    }

    Vector3 plantOrigin;

    // 앞꿈치를 축으로 발뒤꿈치는 회전할 수 있게 한다. 골반과 무릎은 남은 다리 길이 안에서만 움직인다.
    sealed class Leg
    {
        readonly Transform hip,knee,ankle,toe;
        readonly int side;
        Vector3 target,sourceAxis,bendPole;
        Quaternion rotation;
        float upper,lower;
        public float extra,step;
        public bool HasToe=>toe;
        public Leg(Animator a,bool left)
        {
            side=left?0:1;
            hip=a.GetBoneTransform(left?HumanBodyBones.LeftUpperLeg:HumanBodyBones.RightUpperLeg);
            knee=a.GetBoneTransform(left?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg);
            ankle=a.GetBoneTransform(left?HumanBodyBones.LeftFoot:HumanBodyBones.RightFoot);
            toe=a.GetBoneTransform(left?HumanBodyBones.LeftToes:HumanBodyBones.RightToes);
        }
        public void Release(){extra=step=0;}

        void Capture()
        {
            step=0;
            var raw=target=ankle.position;
            rotation=ankle.rotation;
            upper=Vector3.Distance(hip.position,knee.position);
            lower=Vector3.Distance(knee.position,raw);

            // 골반과 발을 옮기기 전의 굽힘 방향을 보존한다. 다리를 거의 폈을 때는
            // R4의 양쪽 무릎이 접히는 로컬 X축을 쓴다. 발끝이 아래로 향하면 영향이 줄어든다.
            sourceAxis=(raw-hip.position).normalized;
            var source=Vector3.ProjectOnPlane(knee.position-hip.position,sourceAxis);
            var hinge=Vector3.Cross(sourceAxis,knee.right).normalized;
            var boot=toe ? Vector3.ProjectOnPlane((toe.position-raw).normalized,Vector3.up) : Vector3.zero;
            var guide=hinge+.36f*Vector3.ProjectOnPlane(boot,sourceAxis);
            float trust=Smooth(.06f,.25f,source.magnitude/Mathf.Max(.001f,upper));
            trust*=Smooth(.05f,.7f,Vector3.Dot(source.normalized,hinge));
            bendPole=Vector3.Lerp(guide,source.normalized,trust).normalized;
        }

        Vector2 Footprint(Stance[] keys,float frame,out float span)
        {
            span=0;
            var goal=keys[0].point;
            for(int j=1;j<keys.Length;j++)
            {
                if(frame<=keys[j-1].last)break;
                if(frame>=keys[j].first){goal=keys[j].point;continue;}
                float t=Mathf.InverseLerp(keys[j-1].last,keys[j].first,frame);
                span=Vector2.Distance(keys[j-1].point,keys[j].point);
                goal=Vector2.Lerp(keys[j-1].point,keys[j].point,Smooth(0,1,t));
                step=16*t*t*(1-t)*(1-t);
                break;
            }
            return goal;
        }

        public Vector3 ItemTarget(LuciaMovement stage,Stance[] track,float frame,float gap,out float weight)
        {
            Capture();
            var goal=Footprint(track,frame,out float span);
            var point=stage.transform.TransformPoint(new Vector3(goal.x,0,goal.y));
            var delta=Vector3.ProjectOnPlane(point-toe.position,Vector3.up);
            float free=Smooth(.043f,.135f,gap);
            float peak=Mathf.Clamp(.021f+.091f*span,.037f,.072f);
            var shift=Vector3.ClampMagnitude(delta,.19f)*(1-free)*(1-.52f*step);
            weight=(1-step)*(1-free);
            float lift=Mathf.Max(step*peak,gap*free);
            target+=shift+Vector3.up*(lift-gap+stage.Height(toe.position+shift)-stage.Height(toe.position));
            return shift*weight;
        }

        public void Plan(LuciaMovement stage,int kind,float playback,float size,float clearance,float hide,float landing=0,float guardStep=0)
        {
            Release();
            if(!ankle || !hip || !knee)return;
            Capture();
            if(!toe || kind<0 || kind>=frameCount.Length)return;
            var goal=Footprint(footprints[kind*2+side],playback*frameCount[kind],out _);
            var anchor=stage.plantOrigin+stage.transform.rotation*new Vector3(goal.x,0,goal.y)*(size/.8674077f);
            var delta=Vector3.ProjectOnPlane(anchor-toe.position,Vector3.up);
            float reach=delta.magnitude;
            // 막은 뒤 왼발이 내려오는 동안 접지를 미리 나눠서 받는다.
            float free=Smooth(.029f,.076f,clearance)*(1-.78f*landing);
            float lockWeight=(1-free)*(1-Smooth(.06f,.55f,hide));
            // 반동 중에는 자세가 바뀌기 전의 발자국으로 부츠를 다시 당기지 않는다.
            lockWeight*=1-.82f*guardStep;
            if(kind==7)lockWeight*=1-Smooth(.048f,.13f,reach);
            // 발이 멀리 떠 있을 때는 원래 발의 각도와 궤적을 보존한다.
            float drift=kind==7?0:Smooth(.18f,.34f,reach)*(1-.82f*landing);
            step=Mathf.Max(step,drift);
            var correction=Vector3.ClampMagnitude(delta,.225f)*lockWeight*(1-step*.79f);
            if (kind==2)
            {
                // 주문을 모으며 두 발이 교차하는 구간에만 기존 발자국의 비중을 높인다.
                float frame=playback*frameCount[2];
                float turn=Smooth(18,22.8f,frame)*(1-Smooth(25.5f,28.5f,frame));
                if(side==1)
                {
                    step*=1-.82f*turn;
                    correction=Vector3.ClampMagnitude(delta,.225f)*lockWeight*(1-step*.79f);
                }
                else
                {
                    step=Mathf.Max(step,.86f*turn);
                    correction=Vector3.Lerp(correction,Vector3.ClampMagnitude(delta,.32f)*.68f,turn);
                }
            }
            target+=correction;
            extra=Mathf.Max(clearance*free,step*.064f*size);
            target.y+=Mathf.Clamp(extra-clearance,-.034f,.064f);
        }

        public void PivotFoot(Vector3 origin,Quaternion facing,Pivot pivot)
        {
            if(!ankle || !toe)return;
            // 뒤쪽 발은 회전축에 가까워서 옆으로 벌려야 보폭이 생긴다.
            var turn=Quaternion.AngleAxis(pivot.yaw,Vector3.up);
            float swing=pivot.lift*Smooth(0,.018f,pivot.lift);
            var arc=new Vector3(side==0?-1.04f*swing:.52f*swing,pivot.lift,side==0?-.24f*swing:.67f*swing);
            target=origin+turn*(target-origin)+facing*arc;
            rotation=turn*rotation;
            bendPole=Quaternion.AngleAxis(.7f*pivot.yaw,Vector3.up)*bendPole;
            extra+=pivot.lift;
        }

        public float SetLift(float lift,float size,Vector3 shift=default)
        {
            target.y-=lift;
            return RestDrop(size,shift);
        }

        public float RestDrop(float size,Vector3 shift=default)
        {
            Vector3 d=hip.position+shift-target;
            float radius=upper+lower-.0015f*size;
            float horizontal=d.x*d.x+d.z*d.z;
            float vertical=Mathf.Sqrt(Mathf.Max(.0001f,radius*radius-horizontal));
            return Mathf.Clamp(d.y-vertical,0,.083f*size);
        }

        public void Apply()
        {
            if(!ankle || !hip || !knee || upper<.001f || lower<.001f)return;
            var axis=(target-hip.position).normalized;
            var bend=Vector3.ProjectOnPlane(Quaternion.FromToRotation(sourceAxis,axis)*bendPole,axis);
            if(bend.sqrMagnitude<.000001f)return;
            float len=Mathf.Clamp(Vector3.Distance(hip.position,target),Mathf.Abs(upper-lower)+.0001f,upper+lower-.0001f);
            float parallel=(upper*upper-lower*lower+len*len)/(2*len);
            var next=axis*parallel+bend.normalized*Mathf.Sqrt(Mathf.Max(0,upper*upper-parallel*parallel));
            hip.rotation=Quaternion.FromToRotation(knee.position-hip.position,next)*hip.rotation;
            knee.rotation=Quaternion.FromToRotation(ankle.position-knee.position,hip.position+axis*len-knee.position)*knee.rotation;
            ankle.rotation=rotation;
        }
    }

    void OnDisable()
    {
        if(turnRoot)turnRoot.rotation=neutral;
        selected=turnRoot=null;
        duration=compression=0;
        aiming=false;
        leftPivot=rightPivot=default;
        RestoreLean();
        blendTime=blendLength=0;
        Mask(0,false,1);
        if(outgoing)outgoing.gameObject.SetActive(false);
        if(incoming)incoming.gameObject.SetActive(false);
        left?.Release();right?.Release();
        if(bound && (lastKind>=0 || onBack))transform.position=home;
        onBack=false;
        lastKind=-2;
    }
    public void ReleaseMaterials()
    {
        Mask(0,false,1);
        foreach(var m in veilMaterials.Values)Free(m);
        Free(smokeIn);Free(smokeOut);
        veilMaterials.Clear();
    }
    static void Free(Material m)
    {
        if(!m)return;
        if(Application.isPlaying)Destroy(m);
        else DestroyImmediate(m);
    }
    void OnDestroy()=>ReleaseMaterials();
}

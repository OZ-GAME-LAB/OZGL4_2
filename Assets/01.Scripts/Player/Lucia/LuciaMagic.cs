using UnityEngine;

// 원본 이펙트의 입자, 재질과 꼬리를 유지하고 시점과 위치만 클립에 맞춘다.
[DefaultExecutionOrder(100), RequireComponent(typeof(Animator))]
public sealed class LuciaMagic : MonoBehaviour
{
    public Transform target;
    internal Vector3? battleTarget;
    internal static float TimeToRelease(AnimatorStateInfo state)
    {
        int k=System.Array.IndexOf(Attacks,state.shortNameHash);
        if(k<0)return 0f;
        float release=Release[k]>0?Release[k]:Hit[k];
        return (release-SourcePhase(k,state.normalizedTime))*Duration[k];
    }

    internal static float SwingProgress(AnimatorStateInfo state)
    {
        int k=System.Array.IndexOf(Attacks,state.shortNameHash);
        return k<0 ? 0 : Mathf.Clamp01(SourcePhase(k,state.normalizedTime)/Hit[k]);
    }
    public ParticleSystem buff;
    [Min(.1f)] public float buffCycle = 5.7f;
    public ParticleSystem fullBarrier, partialBarrier;
    [Min(.1f)] public float buffSeconds=2.85f;
    [Range(0,.55f)] public float buffStart=.273f;
    public const int BuffKind=6;
    static readonly int FallHash=Animator.StringToHash("Die");
    static readonly int RiseHash=Animator.StringToHash("Rise");
    static readonly int DodgeHash=Animator.StringToHash("Evade");
    public bool quickTiming;
    // 가로축은 실제 재생 시간, 세로축은 원본 동작의 진행률이다.
    // 같은 곡선을 클립 제작과 런타임 효과에 사용한다.
    static readonly AnimationCurve[] timing={
        Pace((0,0),(.13f,.176f),(.253f,.303f),(.339f,.39f),(.448f,.465f),(.68f,.626f),(.866f,.887f),(1,1)),
        Pace((0,0),(.108f,.172f),(.26f,.391f),(.355f,.488f),(.409f,.535f),(.577f,.69f),(.754f,.814f),(1,1)),
        Pace((0,0),(.14f,.204f),(.315f,.425f),(.394f,.525f),(.55f,.70f),(.758f,.84f),(1,1)),
        Pace((0,0),(.132f,.201f),(.267f,.38f),(.384f,.51f),(.451f,.57f),(.572f,.647f),(.781f,.794f),(1,1)),
        Pace((0,0),(.118f,.163f),(.287f,.426f),(.399f,.55f),(.611f,.76f),(.814f,.883f),(1,1)),
        Pace((0,0),(.115f,.155f),(.252f,.34f),(.466f,.58f),(.729f,.805f),(1,1)),
        Pace((0,0),(.111f,.123f),(.202f,.25f),(.308f,.335f),(.394f,.413f),(.514f,.599f),(.706f,.752f),(.865f,.877f),(1,1))
    };

    static AnimationCurve Pace(params (float t,float p)[] anchors)
    {
        var keys=new Keyframe[anchors.Length];
        float Rate(int i)=>(anchors[i+1].p-anchors[i].p)/(anchors[i+1].t-anchors[i].t);
        for(int i=0;i<keys.Length;i++)
        {
            float a=Rate(Mathf.Max(0,i-1)),b=Rate(Mathf.Min(keys.Length-2,i));
            float speed=2*a*b/(a+b);
            keys[i]=new Keyframe(anchors[i].t,anchors[i].p,speed,speed);
        }
        return new AnimationCurve(keys);
    }

    public static float SourcePhase(int kind,float time)
        =>kind<0 || kind>=timing.Length || time<=0 || time>=1 ? time : timing[kind].Evaluate(time);
    public static float PlaybackPhase(int kind,float source)
    {
        float a=0,b=1;
        for(int i=0;i<20;i++)
        {
            float m=(a+b)*.5f;
            if(SourcePhase(kind,m)<source)a=m;
            else b=m;
        }
        return (a+b)*.5f;
    }


    Effect aura, fullGuard, partialGuard, currentGuard;
    float guardTime;
    public ParticleSystem[] casts, missiles, hits;
    [Range(.72f,1.28f)] public float weaponScale=1;
    public Vector3 leftGripOffset, rightGripOffset;
    public float swordOffset=.34f, arrowOffset=.14f;
    public Vector3 swordAngles, bowAngles=new(0,0,90);
    static readonly int[] Attacks={
        Animator.StringToHash("Attack"), Animator.StringToHash("AttackRanged"),
        Animator.StringToHash("AttackMagic"), Animator.StringToHash("AttackDive")
    };
    static readonly float[] Hit={.39f,.69f,.7f,.57f,.76f,.58f};
    static readonly float[] Release={0,.535f,.525f,0,.55f,.34f};
    internal static float BowReleaseProgress => Release[1] / Hit[1];
    static readonly float[] Duration={1.524f,2.019f,2.5f,1.929f,1.948f,1.425f};
    Animator actor;
    LuciaMovement movement;
    Transform left,right,leftPalm,rightPalm;
    int previous=-1;
    float lastTime;
    Vector3 launch;
    Effect[] hand,flight,contact;
    float Scale=>Mathf.Clamp(weaponScale,.72f,1.28f);

    internal bool TryBladeSegment(out Vector3 first,out Vector3 tip,out Vector3 up)
    {
        first=tip=up=default;
        if(!right || hand==null || hand.Length<4)return false;
        if(!hand[0].TryBladePose(out var tr,out var ratio) && !hand[3].TryBladePose(out tr,out ratio))return false;
        float size=Mathf.Clamp(ratio*Mathf.Max(.01f,transform.lossyScale.x),0,Scale);
        if(size<.20f)return false;
        Vector3 axis=tr.rotation*(Quaternion.Inverse(Quaternion.Euler(swordAngles))*Vector3.forward);
        Vector3 grip=tr.position-axis*(swordOffset*size);
        if((grip-Grip(right,rightPalm,rightGripOffset)).sqrMagnitude>.12f*.12f)return false;
        first=grip+axis*(.025f*size);
        tip=tr.position+axis*(.90f*size);
        up=tr.up;
        return true;
    }

    enum FadeStyle { Shrink, Aura, Barrier }

    sealed class Effect
    {
        readonly ParticleSystem fx;
        readonly TrailRenderer[] tails;
        bool sweepTrail;
        Vector3 previousTip;
        float trailSeconds,trailWidth;
        readonly Vector3 scale;
        float clock=-1;
        ParticleSystem[] particles;
        bool fading;
        float elapsed, lifetime;
        Vector3 anchor;
        Quaternion orientation;
        // 파티클은 메인 스레드에서 한 시스템씩 읽고 바로 돌려 쓴다.
        static ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[64];
        readonly FadeStyle style;

        internal bool TryBladePose(out Transform tr,out float ratio)
        {
            tr=fx?fx.transform:null;
            ratio=0;
            if(!tr || !tr.gameObject.activeInHierarchy || fading || scale.sqrMagnitude<.000001f)return false;
            ratio=tr.localScale.magnitude/scale.magnitude;
            return true;
        }

        public Effect(ParticleSystem prefab, FadeStyle style=FadeStyle.Shrink)
        {
            this.style=style;
            fx=prefab;
            scale=fx.transform.localScale;
            tails=fx.GetComponentsInChildren<TrailRenderer>(true);
            Off();
        }

        public void Off()
        {
            if(!fx)return;
            if(sweepTrail)
            {
                tails[0].time=trailSeconds;
                tails[0].widthMultiplier=trailWidth;
                sweepTrail=false;
            }
            if(fx.gameObject.activeSelf)
            {
                fx.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                foreach(var tail in tails)tail.Clear();
                fx.gameObject.SetActive(false);
            }
            fading=false;
            clock=-1;
        }

        // 방출만 멈춘다. 손이나 캐릭터가 움직여도 남은 빛은 마지막 위치에서 사그라든다.
        public void Fade(float seconds, bool landed=false)
        {
            if(fading || clock<0)return;
            if(!Application.isPlaying){Off();return;}
            fading=true;
            elapsed=0;
            lifetime=seconds;
            foreach(var trail in tails)
            {
                trail.emitting=false;
                lifetime=Mathf.Max(lifetime,trail.time);
            }
            particles??=fx.GetComponentsInChildren<ParticleSystem>(true);
            foreach(var ps in particles)
            {
                if(!ps.gameObject.activeInHierarchy)continue;
                // 명중한 탄두만 바로 걷는다. 화살의 나선 궤적과 흩어진 불티는 남긴다.
                var head=landed && ps.main.simulationSpace==ParticleSystemSimulationSpace.Local && !ps.trails.enabled;
                if(!head && ps.particleCount>0 && !ps.isPlaying)ps.Play(false);
                ps.Stop(false,head?ParticleSystemStopBehavior.StopEmittingAndClear:ParticleSystemStopBehavior.StopEmitting);
            }
            fx.transform.SetPositionAndRotation(anchor,orientation);
        }

        public void Advance(float dt)
        {
            if(!fading)return;
            fx.transform.SetPositionAndRotation(anchor,orientation);
            if(dt<=0)return;
            float previous=elapsed;
            elapsed+=dt;
            if(elapsed>=lifetime){Off();return;}
            foreach(var ps in particles)
            {
                int count=ps.particleCount;
                // 버프 궤적은 입자의 폭과 색을 상속한다. 투사체 꼬리는 원래 수명대로 둔다.
                if(count==0 || (ps.trails.enabled && style!=FadeStyle.Aura))continue;
                // 발광 중심이 먼저 수그러들고 흩어진 입자가 마지막까지 남는다.
                var main=ps.main;
                bool scattered=main.simulationSpace==ParticleSystemSimulationSpace.World;
                float length=lifetime*(scattered?1f:.86f);
                float before=1-Ease(0,length,previous);
                if(before<=0)continue;
                float ratio=(1-Ease(0,length,elapsed))/before;
                float size=Mathf.Sqrt(ratio);
                if(buffer.Length<count)buffer=new ParticleSystem.Particle[Mathf.NextPowerOfTwo(count)];
                count=ps.GetParticles(buffer);
                bool volume=main.startSize3D;
                for(int i=0;i<count;i++)
                {
                    var c=buffer[i].startColor;
                    c.a=(byte)Mathf.RoundToInt(c.a*ratio);
                    buffer[i].startColor=c;
                    if(style==FadeStyle.Barrier)continue;
                    if(volume)buffer[i].startSize3D*=size;
                    else buffer[i].startSize*=size;
                }
                ps.SetParticles(buffer,count);
            }
        }

        public void Land(Vector3 point,Quaternion pose,float age,float size)
        {
            if(fading || clock<0)return;
            At(point,pose,age,size);
            Fade(.34f,true);
        }

        public void At(Vector3 point,Quaternion pose,float age,float size,Vector3 trailTip=default)
        {
            if(age<0){if(!Application.isPlaying)Off();return;}
            var root=fx.transform;
            if(fading || age<clock)Off();
            anchor=point;
            orientation=pose;
            root.localScale=scale*size;
            if(clock<0)
            {
                root.SetPositionAndRotation(point,pose);
                fx.gameObject.SetActive(true);
                sweepTrail=trailTip!=Vector3.zero && Application.isPlaying && tails.Length==1;
                foreach(var trail in tails)
                {
                    trail.Clear();
                    trail.emitting=!sweepTrail;
                    if(!sweepTrail)continue;
                    trailSeconds=trail.time;
                    trailWidth=trail.widthMultiplier;
                    trail.time=.058f;
                    trail.widthMultiplier=trailWidth*.78f;
                    trail.AddPosition(point+pose*trailTip);
                }
                fx.Simulate(Mathf.Max(.001f,age),true,true,false);
            }
            else
            {
                float delta=age-clock;
                var start=root.position;
                var rotation=root.rotation;
                int steps=Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(start,point)*6),1,16);
                if(sweepTrail)
                    steps=Mathf.Clamp(Mathf.CeilToInt((Vector3.Distance(start,point)+Quaternion.Angle(rotation,pose)*Mathf.Deg2Rad)*9),1,12);
                for(int i=1;i<=steps;i++)
                {
                    float t=i/(float)steps;
                    root.SetPositionAndRotation(Vector3.Lerp(start,point,t),Quaternion.Slerp(rotation,pose,t));
                    if(delta>0)fx.Simulate(delta/steps,true,false,false);
                    // 렌더 프레임 사이의 칼끝 궤적도 남겨 급회전할 때 잔상이 접히지 않게 한다.
                    if(sweepTrail)tails[0].AddPosition(root.position+root.rotation*Vector3.Lerp(previousTip,trailTip,t));
                    else if(!Application.isPlaying)
                        foreach(var trail in tails)
                        {
                            trail.AddPosition(trail.transform.position);
                            int limit=Mathf.Max(4,Mathf.CeilToInt(trail.time*150));
                            if(trail.positionCount>limit)
                            {
                                var p=trail.GetPosition(trail.positionCount-limit);
                                for(int j=0;j<trail.positionCount-limit;j++)trail.SetPosition(j,p);
                            }
                        }
                }
            }
            previousTip=trailTip;
            clock=age;
        }
    }

    static Effect[] Prepare(ParticleSystem[] group)
    {
        if(group==null || group.Length!=6)return null;
        var result=new Effect[6];
        for(int i=0;i<6;i++)
        {
            if(!group[i])return null;
            result[i]=new Effect(group[i]);
        }
        return result;
    }

    // R4 얼굴에 이미 들어 있는 표정을 필요한 만큼만 섞는다.
    sealed class Expression
    {
        readonly SkinnedMeshRenderer face;
        readonly int[] slot;
        readonly float[] baseValue;
        readonly float[] current;
        float clock;
        public Expression(SkinnedMeshRenderer mesh)
        {
            face=mesh;
            string[] names={"Eye_Blink","Eye_Soft","Eye_Hard","Brows_Hard","Brows_Soft","Mouth_Smile","Mouth_Clench","Lip_aa"};
            slot=System.Array.ConvertAll(names,mesh.sharedMesh.GetBlendShapeIndex);
            baseValue=System.Array.ConvertAll(slot,i=>i<0?0:mesh.GetBlendShapeWeight(i));
            current=(float[])baseValue.Clone();
        }
        public void Reset()
        {
            if(!face)return;
            for(int i=0;i<slot.Length;i++)
                if(slot[i]>=0)face.SetBlendShapeWeight(slot[i],current[i]=baseValue[i]);
        }
        public void Apply(int kind,float t,bool struck,float dt)
        {
            if(!face)return;
            clock=Mathf.Repeat(clock+dt,6.8f);
            float Blink(float u)=>Ease(0,.058f,u)*(1-Ease(.078f,.181f,u));
            float blink=Mathf.Max(Blink(clock-1.26f),Blink(clock-5.07f));
            bool fallen=kind==LuciaMovement.Fall;
            bool rising=kind==LuciaMovement.StandUp;
            float closed=fallen?Ease(.03f,.23f,t):rising?1-Ease(.13f,.49f,t):struck?.73f:0;
            bool casting=kind==2 || kind==5 || kind==BuffKind;
            float amount=kind>=0?Ease(.01f,.22f,t)*(1-Ease(.66f,.936f,t)):0;
            float effort=casting?0:amount;
            float soft=casting?amount:0;
            float pain=struck?1:fallen?1-Ease(.16f,.72f,t):0;
            float lip=kind>=0?Ease(.25f,.46f,t)*(1-Ease(.54f,.71f,t)):0;
            float damp=1-Mathf.Exp(-dt*21);
            void Set(int i,float value)
            {
                if(slot[i]<0)return;
                var next=Mathf.Lerp(baseValue[i],100,Mathf.Clamp01(value));
                current[i]=i==0 && blink>closed?next:Mathf.Lerp(current[i],next,damp);
                face.SetBlendShapeWeight(slot[i],current[i]);
            }
            float eyelid=Mathf.Max(blink,closed);
            Set(0,eyelid);
            Set(1,.28f*soft*(1-eyelid));
            Set(2,.26f*effort*(1-eyelid));
            Set(3,.31f*effort+.38f*pain);
            Set(4,.22f*soft);
            Set(5,(.075f+.29f*soft)*(1-Mathf.Max(effort,Mathf.Max(closed,pain))));
            Set(6,.37f*pain+.11f*effort);
            Set(7,(casting?.155f:.09f)*lip);
        }
    }
    Expression face;

    void Awake()=>Bind();
    void Bind()
    {
        actor=GetComponent<Animator>();
        movement=GetComponent<LuciaMovement>();
        if(movement)movement.Initialize();
        left=actor.GetBoneTransform(HumanBodyBones.LeftHand);
        right=actor.GetBoneTransform(HumanBodyBones.RightHand);
        leftPalm=actor.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
        rightPalm=actor.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        foreach(var sk in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if(sk.sharedMesh && sk.sharedMesh.GetBlendShapeIndex("Eye_Blink")>=0)
            {
                face=new Expression(sk);
                break;
            }
        if(buff)aura=new Effect(buff,FadeStyle.Aura);
        if(fullBarrier)fullGuard=new Effect(fullBarrier,FadeStyle.Barrier);
        if(partialBarrier)partialGuard=new Effect(partialBarrier,FadeStyle.Barrier);
        hand=Prepare(casts);
        flight=Prepare(missiles);
        contact=Prepare(hits);
    }

    // 방어력 획득과 실제 타격은 서로 다른 시점이다. 막은 순간에만 보호막을 펼친다.
    internal bool TryPlayBarrier(bool tookDamage)
    {
        var next=tookDamage ? partialGuard : fullGuard;
        if(next==null || !isActiveAndEnabled)return false;
        // 연속 막기는 구체가 열린 구간부터 이어서 재생한다.
        float resume=currentGuard==next ? Mathf.Min(guardTime,.092f) : 0;
        currentGuard?.Off();
        currentGuard=next;
        guardTime=resume;
        DrawBarrier(0);
        return true;
    }

    // 원거리와 마법은 Guard 상태에 들어가지 않아도 같은 타격 박자를 쓴다.
    void DrawBarrier(float dt)
    {
        if(currentGuard==null)return;
        bool cracked=currentGuard==partialGuard;
        float hold=cracked ? .145f : .29f;
        float tail=cracked ? .235f : .37f;
        guardTime+=dt;
        if(guardTime>=hold)
        {
            currentGuard.Fade(tail);
            currentGuard.Advance(dt);
            if(guardTime>=hold+tail)
            {
                currentGuard.Off();
                currentGuard=null;
            }
            return;
        }

        // 충격 직후 빠르게 펼치고 표면만 천천히 흐르게 한다.
        float open=Ease(0,.105f,guardTime);
        float age=cracked ? .108f+guardTime*1.55f+.09f*open
                          : .234f+guardTime*1.66f+.48f*open;
        float size=(.948f+.085f*open-.033f*Ease(.105f,hold,guardTime))/Mathf.Max(.01f,transform.lossyScale.x);
        if(cracked)size*=1f-.16f*Ease(.047f,hold,guardTime);
        currentGuard.At(transform.position+Vector3.up*1.01f,transform.rotation,age,size);
    }

    internal PlayerCombo combo;
    void LateUpdate()
    {
        if (combo)
        {
            int kind = (int)combo.Style + (combo.Index%3 == 1 ? 3 : 0);
            bool melee = combo.Style == AttackStyle.Melee;
            float t = combo.Timing(melee ? Hit[kind] : Release[kind], Hit[kind], melee ? 21 : 17);
            Draw(kind, t);
            return;
        }
        var state=actor.GetCurrentAnimatorStateInfo(0);
        if(actor.IsInTransition(0))
        {
            var next=actor.GetNextAnimatorStateInfo(0);
            if(next.shortNameHash==FallHash || next.shortNameHash==RiseHash || next.shortNameHash==DodgeHash ||
               next.IsTag("ItemGesture") || System.Array.IndexOf(Attacks,next.shortNameHash)>=0)state=next;
        }
        if(state.shortNameHash==FallHash){Draw(LuciaMovement.Fall,state.normalizedTime);return;}
        if(state.shortNameHash==RiseHash){Draw(LuciaMovement.StandUp,state.normalizedTime);return;}
        if(state.shortNameHash==DodgeHash){Draw(LuciaMovement.Dodge,state.normalizedTime);return;}
        if(LuciaActor.IsBuff(state)){Draw(BuffKind,state.normalizedTime);return;}
        int k=System.Array.IndexOf(Attacks,state.shortNameHash);
        bool dive=k==3;
        if(k>=0 && !dive && actor.runtimeAnimatorController is AnimatorOverrideController)k+=3;
        Draw(k,state.normalizedTime,dive);
    }

    void OnDisable()
    {
        face?.Reset();
        ResetEffects();
        previous=-1;
    }
    void ResetEffects()
    {
        currentGuard?.Off();
        currentGuard=null;
        aura?.Off();
        if(hand!=null)foreach(var e in hand)e.Off();
        if(flight!=null)foreach(var e in flight)e.Off();
        if(contact!=null)foreach(var e in contact)e.Off();
    }
    void FadeEffects()
    {
        aura?.Fade(.28f);
        if(hand!=null)foreach(var e in hand)e.Fade(.19f);
        if(flight!=null)foreach(var e in flight)e.Fade(.24f);
        if(contact!=null)foreach(var e in contact)e.Fade(.30f);
    }

    void AdvanceEffects(float dt)
    {
        aura?.Advance(dt);
        if(hand!=null)foreach(var e in hand)e.Advance(dt);
        if(flight!=null)foreach(var e in flight)e.Advance(dt);
        if(contact!=null)foreach(var e in contact)e.Advance(dt);
    }

    Vector3 Grip(Transform wrist,Transform palm,Vector3 offset)=>
        (palm?Vector3.Lerp(wrist.position,palm.position,.66f):wrist.position)+transform.rotation*offset*Scale;
    static float Ease(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));

    // 손이 내려오기 전에 칼끝이 어깨 뒤에서 정점을 지나도록 원본 클립의 진행률로 회전한다.
    static readonly AnimationCurve divePitch = new(
        new Keyframe(.28f, 125f),
        new Keyframe(.37f, 119f, -111f, -111f),
        new Keyframe(.46f, 103f, -275f, -275f),
        new Keyframe(.51f, 80f, -695f, -695f),
        new Keyframe(.54f, 52f, -1160f, -1160f),
        new Keyframe(.572f, 13f, -1100f, -1100f),
        new Keyframe(.606f, -12f, -410f, -410f),
        new Keyframe(.65f, -23f),
        new Keyframe(.74f, -7f, 120f, 120f));

    Quaternion DivePose(float t,out Vector3 axis)
    {
        float yaw=-12f+23f*Ease(.537f,.597f,t)+18f*Ease(.61f,.73f,t);
        var forward=Quaternion.AngleAxis(yaw,Vector3.up)*transform.forward;
        var side=Vector3.Cross(Vector3.up,forward);
        var normal=(side-Vector3.up*(.11f*(1-Ease(.47f,.55f,t)))).normalized;
        axis=Quaternion.AngleAxis(-divePitch.Evaluate(t),normal)*forward;
        if(rightPalm)
        {
            var hand=rightPalm.position-right.position;
            float weight=.18f*Ease(.438f,.514f,t)*(1-Ease(.605f,.701f,t));
            if(hand.sqrMagnitude>.00001f)axis=Vector3.Slerp(axis,hand.normalized,weight);
        }
        return Quaternion.LookRotation(axis,normal);
    }

    void Blade(int k,float t,float hidden,Vector3 grip,Vector3 goal,float size,bool dive)
    {
        bool sweep=k==3;
        Vector3 axis;
        Quaternion pose;
        if(dive)pose=DivePose(t,out axis);
        else
        {
            float swing=Ease(.435f,.70f,t);
            float yaw=sweep?Mathf.Lerp(-88,94,swing):Mathf.Lerp(29,0,Ease(.23f,.38f,t));
            float lift=sweep?(.5f-swing)*.67f:.75f*(1-Ease(.22f,.37f,t))-.55f*Ease(.48f,.72f,t);
            axis=(Quaternion.AngleAxis(yaw,Vector3.up)*transform.forward+Vector3.up*lift).normalized;
            pose=Quaternion.LookRotation(axis,Vector3.up+transform.right*(sweep?-.51f:.24f));
            var delta=goal-grip;
            if(!sweep && (battleTarget.HasValue || target) && delta.sqrMagnitude>.01f)
            {
                float weight=Ease(.21f,.365f,t)*(1-Ease(.474f,.635f,t));
                var turn=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(axis,delta),weight);
                axis=turn*axis;
                pose=turn*pose;
            }
        }
        float reveal=dive ? Ease(.268f,.405f,t)*(1-Ease(.64f,.733f,t)) :
            Ease(.16f,.245f,t)*(1-Ease(sweep?.659f:.56f,sweep?.757f:.69f,t));
        reveal*=1-hidden;
        var sword=hand[dive?0:k];
        if(reveal<.03f){sword.Fade(.16f);return;}
        var correction=Quaternion.Euler(swordAngles);
        // SwordIce의 기본 잔상 위치는 칼날 중간이다. 내려찍기는 빛나는 끝부분을 따라간다.
        const float bladeLength=.90f;
        var tip=dive ? Quaternion.Inverse(correction)*Vector3.forward*(bladeLength*Scale*reveal) : Vector3.zero;
        sword.At(grip+axis*(swordOffset*Scale*reveal),pose*correction,(t-.16f)*Duration[k]+.08f,size*reveal,tip);
    }

    void Fire(int k,Vector3 to,float t,float size)
    {
        var axis=(to-launch).normalized;
        var span=Hit[k]-Release[k];
        float u=(t-Release[k])/span;
        if(u<0)return;
        for(int j=k==4?-1:0;j<=(k==4?1:0);j++)
        {
            int index=k==4?3+j:k==1?0:k==2?1:5;
            var offset=k==4 ? Vector3.up*(j*.478f)+Vector3.Cross(Vector3.up,axis).normalized*(j==0?.095f:-.065f) : Vector3.zero;
            var start=launch+offset*.53f;
            var end=to+offset;
            var pose=Quaternion.LookRotation(end-start);
            if(u>=1)flight[index].Land(end,pose,.078f+span*Duration[k],size);
            else flight[index].At(Vector3.Lerp(start,end,u),pose,.078f+u*span*Duration[k],size);
        }
    }

    public void Draw(int kind,float t) => Draw(kind,t,false);

    void Draw(int kind,float t,bool dive)
    {
        if(!actor)Bind();
        face?.Apply(kind,t,Application.isPlaying && actor.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Hit"),Application.isPlaying?Time.deltaTime:1f/60f);
        float playback=t;
        if(quickTiming && !combo)t=SourcePhase(kind,t);
        float hidden=movement && !combo?movement.Pose(kind,t,target,Scale,playback,battleTarget):0;
        if(combo && movement && combo.Style==AttackStyle.Melee)
            movement.ComboVeil(combo.Origin,combo.Landing,combo.Returning?
                (combo.SinceHit-8)/28 : combo.Index==0?(combo.Travel-1)/27:1f,combo.Returning);
        if(Application.isPlaying)
        {
            AdvanceEffects(Time.deltaTime);
            DrawBarrier(Time.deltaTime);
        }
        if(previous!=kind || t<lastTime)
        {
            if(!Application.isPlaying)ResetEffects();
            else FadeEffects();
            launch=transform.position+Vector3.up*1.2f;
        }
        previous=kind;
        lastTime=t;
        if(kind==BuffKind)
        {
            // 손을 펼치는 구간에 회오리가 올라오고 팔을 내릴 때 잔광만 남는다.
            if(aura==null)return;
            float u=Mathf.InverseLerp(buffStart,1f,t);
            if(u<=0 || u>=.90f){aura.Fade(.32f);return;}
            float age=u*buffCycle;
            float radius=Scale/Mathf.Max(.01f,transform.lossyScale.x);
            float gain=.92f+.08f*Ease(0,.14f,u);
            var anchor=transform.position+Vector3.up*.033f;
            if(movement && movement.ground)
                anchor.y=movement.ground.SampleHeight(anchor)+movement.ground.transform.position.y+.031f;
            aura.At(anchor,transform.rotation,age,radius*gain);
            return;
        }
        if(kind<0 || kind>=6 || hand==null || flight==null || contact==null || !left || !right)return;
        if(t>=.974f){FadeEffects();return;}
        float size=Scale/Mathf.Max(.01f,transform.lossyScale.x);
        var f=transform.forward;
        var to=battleTarget ?? (target?target.position:transform.position+Vector3.up*1.15f+f*8);
        var l=Grip(left,leftPalm,leftGripOffset);
        var r=Grip(right,rightPalm,rightGripOffset);
        if(kind==0 || kind==3)Blade(kind,t,hidden,r,to,size,dive);
        else
        {
            var grip=combo && combo.Hand==2?(l+r)*.5f:kind==4?r:l;
            var axis=(to-grip).normalized;
            var pose=Quaternion.LookRotation(axis);
            float release=Release[kind];
            if(t<=release)launch=grip+axis*(kind==1?arrowOffset*Scale:.034f);
            if(kind==1)
            {
                // 시위를 놓은 뒤에만 활 자체의 소멸 곡선을 길게 재생한다.
                float charge=t<release ? .80f*(t-.128f)/(release-.128f) : .8f+(t-release)*1.05f;
                if(charge>.855f)hand[kind].Fade(.19f);
                else hand[kind].At(grip,pose*Quaternion.Euler(bowAngles),charge,size);
            }
            else
            {
                float age=(t-release)*Duration[kind]+.172f;
                if(age>.45f)hand[kind].Fade(.30f);
                else hand[kind].At(grip,pose,age,size);
            }
            Fire(kind,to,t,size);
        }
        float impact=(t-Hit[kind])*Duration[kind];
        var spark=contact[dive?0:kind];
        if(impact>.42f)spark.Fade(.34f);
        else if(impact>=0)
        {
            var direction=Quaternion.LookRotation(-f);
            if(dive)
            {
                // 적의 앞면에서 칼날이 통과하는 높이에만 맞춘다. 피해 판정은 기존 이벤트가 맡는다.
                to-=Vector3.up*(.21f*Scale);
                direction=Quaternion.AngleAxis(52f,transform.right)*direction;
            }
            spark.At(to,direction,impact+.012f,dive ? .74f : 1f);
        }
    }
}

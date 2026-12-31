using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Experimental.Animations;
using UnityEngine.Events;
using UnityEngine.Playables;
using UnityEngine.Rendering;

// Attach to the top-level Ciel. Damage, stun thresholds and turns belong to battle code.
[DisallowMultipleComponent, DefaultExecutionOrder(255)]
public sealed class CielReactions : MonoBehaviour
{
    public enum State { Idle, Hit, Falling, Stunned, Rising, Dying, Dead }
    public enum Demo { Off, Hit, Groggy, Death, All }
    [Header("Humanoid reactions")]
    [SerializeField] Animator body = null;
    [SerializeField] AnimationClip hit = null, down = null, rise = null, death = null;
    [Header("Timing")]
    [SerializeField, Min(.1f)] float hitSeconds = .33f;
    [SerializeField, Min(.2f)] float downSeconds = .83f;
    [SerializeField, Min(.2f)] float riseSeconds = .74f;
    [SerializeField, Min(.6f)] float deathSeconds = 2.2f;
    [SerializeField] Vector3 needleFloor = new Vector3(.46f,.05f,.36f);
    [Header("Preview only")]
    [SerializeField] Demo previewOnEnable = Demo.Off;
    [SerializeField, Min(.1f)] float previewStun = 1.25f;
    [Header("Signals")]
    [SerializeField] UnityEvent onStunned = new UnityEvent();
    [SerializeField] UnityEvent onRecovered = new UnityEvent();
    [SerializeField] UnityEvent onDeathFinished = new UnityEvent();
    public State Current { get; private set; }
    public bool IsDead => Current==State.Dying || Current==State.Dead;
    public bool IsGroggy => Current==State.Falling || Current==State.Stunned || Current==State.Rising;

    CielEntrance intro;
    CielPhaseTwo phase;
    CielFirstStitch first;
    CielNeedleRain rain;
    CielVerticalStitch vertical;
    CielFinalCut last;
    CielMagicThread thread;
    CielNeedleHover needle;
    Transform left,right,chest;
    Quaternion leftRot,rightRot,needleRot;
    Vector3 needlePos,dropFrom;
    Quaternion dropRot;
    bool posed, suspended, recoverRequested, hidden;
    readonly List<Behaviour> paused = new List<Behaviour>();
    readonly List<Renderer> concealed = new List<Renderer>();
    readonly List<(Renderer mesh,Material[] original)> original = new List<(Renderer,Material[])>();
    readonly List<Material> ash = new List<Material>();
    readonly AnimationClipPlayable[] clips = new AnimationClipPlayable[4];
    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    AnimationPlayableOutput output;
    float clock, delay, startFold, fold;
    Demo demo;
    int sequence;
    GameObject fx;
    Material red,gold;
    readonly LineRenderer[] rays = new LineRenderer[12], silk = new LineRenderer[4], moths = new LineRenderer[14];
    readonly Vector3[] points = new Vector3[28];
    Vector3 burst;
    Shader burn;
    static readonly int Burn = Shader.PropertyToID("_Burn"), Space = Shader.PropertyToID("_ToCiel");

#if UNITY_EDITOR
    void Reset() => Assign();
    [ContextMenu("Assign Reaction Clips")]
    void Assign()
    {
        UnityEditor.Undo.RecordObject(this,"Assign Ciel reactions");
        hit = Find("hit_front"); down = Find("down_01"); rise = Find("rise_01"); death = Find("dead_01");
        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this);
    }
    static AnimationClip Find(string name)
    {
        string path = "Assets/ThirdParty/Characters/DarkSorcerer_AnimSet/Animations/Humanoid/Inplace/"+name+"_inplace.fbx";
        foreach (var o in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path))
            if (o is AnimationClip c && c.humanMotion && !c.name.StartsWith("__preview__")) return c;
        Debug.LogWarning("Assign Ciel reaction manually from "+path);
        return null;
    }
#endif

    void Awake()
    {
        if (!body) body = GetComponentInChildren<Animator>(true);
        if (body && body.isHuman) chest = body.GetBoneTransform(HumanBodyBones.Chest);
        intro = GetComponent<CielEntrance>();
        phase = GetComponent<CielPhaseTwo>();
        first = GetComponent<CielFirstStitch>();
        rain = GetComponent<CielNeedleRain>();
        vertical = GetComponent<CielVerticalStitch>();
        last = GetComponent<CielFinalCut>();
        needle = GetComponentInChildren<CielNeedleHover>(true);
        thread = GetComponentInChildren<CielMagicThread>(true);
        var wings = GetComponentInChildren<CielWingMotion>(true);
        if (wings) { left=wings.transform.Find("Wing_L"); right=wings.transform.Find("Wing_R"); }
        burn = Resources.Load<Shader>("CielReactions/Unravel");
    }

    void OnEnable() { demo=previewOnEnable; sequence=0; delay=.45f; }
    bool Valid => Application.isPlaying && isActiveAndEnabled;
    bool Entering => (intro && intro.IsPlaying) || (phase && phase.IsTransitioning);
    static float Ease(float a,float b,float t) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
    float T(float seconds) => Mathf.Clamp01(clock/Mathf.Max(.01f,seconds));
    Vector3 Heart => chest ? transform.InverseTransformPoint(chest.position)+new Vector3(0,.07f,.14f) : new Vector3(0,1.34f,.2f);

    void SetState(State next)
    {
        Current=next;
        startFold=fold;
        clock=0;
        if (next==State.Hit || next==State.Falling || next==State.Dying) burst=Heart;
        if (next!=State.Idle && next!=State.Dead)
        {
            if (!fx) BuildFx();
            if (fx) fx.SetActive(true);
            if (!graph.IsValid()) SetupMotion();
        }
    }

    [ContextMenu("Play Hit")]
    public void PlayHit()
    {
        if (!Valid || IsDead || IsGroggy || Entering) return;
        SetState(State.Hit);
    }

    [ContextMenu("Begin Groggy")]
    public void BeginGroggy()
    {
        if (!Valid || IsDead || IsGroggy || Entering) return;
        Suspend();
        recoverRequested=false;
        SetState(State.Falling);
    }

    [ContextMenu("Recover")]
    public void Recover()
    {
        if (Current==State.Falling) recoverRequested=true;
        if (Current==State.Stunned) SetState(State.Rising);
    }

    [ContextMenu("Play Death")]
    public void PlayDeath()
    {
        if (!Valid || IsDead) return;
        demo=Demo.Off;
        if (intro && intro.IsPlaying) intro.SkipIntro();
        if (phase && phase.IsTransitioning) phase.ResetPhaseOne();
        Suspend();
        if (needle) { dropFrom=needle.transform.localPosition; dropRot=needle.transform.localRotation; }
        SetState(State.Dying);
    }

    void Pause(Behaviour component)
    {
        if (!component || !component.enabled) return;
        paused.Add(component);
        component.enabled=false;
    }

    void Suspend()
    {
        if (suspended) return;
        suspended=true;
        // Attack OnDisable cancels pending impact without firing completion.
        Pause(first); Pause(rain); Pause(vertical); Pause(last); Pause(thread);
        if (needle) { dropFrom=needle.transform.localPosition; dropRot=needle.transform.localRotation; }
    }

    void Resume()
    {
        if (!suspended) return;
        suspended=false;
        foreach(var c in paused) if(c) c.enabled=true;
        paused.Clear();
        // Re-enabling an attack may arm its automatic scene preview.
        if (first) first.CancelAttack();
        if (rain) rain.CancelAttack();
        if (vertical) vertical.CancelAttack();
        if (last) last.CancelAttack();
    }

    void SetupMotion()
    {
        if (!body || !body.isHuman) return;
        graph=PlayableGraph.Create("Ciel reactions");
        mixer=AnimationMixerPlayable.Create(graph,4);
        AnimationClip[] source={hit,down,rise,death};
        for(int i=0;i<4;i++)
        {
            if (!source[i] || !source[i].humanMotion)
            {
                Debug.LogWarning("CielReactions: check Assign Reaction Clips, slot "+i,this);
                continue;
            }
            clips[i]=AnimationClipPlayable.Create(graph,source[i]);
            clips[i].SetSpeed(0);
            clips[i].SetApplyFootIK(false);
            graph.Connect(clips[i],0,mixer,i);
        }
        output=AnimationPlayableOutput.Create(graph,"Reaction",body);
        output.SetAnimationStreamSource(AnimationStreamSource.PreviousInputs);
        output.SetSortingOrder(650);
        output.SetSourcePlayable(mixer);
        output.SetWeight(0);
        graph.Play();
    }

    void Sample(int slot,float t,float weight)
    {
        if (!clips[slot].IsValid()) return;
        var clip=clips[slot];
        clip.SetTime(clip.GetAnimationClip().length*Mathf.Clamp(t,0,.995f));
        mixer.SetInputWeight(slot,weight);
    }
    void Update()
    {
        RestorePose();
        if (Current==State.Idle || Current==State.Dead) return;
        clock+=Time.deltaTime;
        if (!graph.IsValid()) return;
        for(int i=0;i<4;i++) mixer.SetInputWeight(i,0);
        float w=1;
        if (Current==State.Hit)
        {
            float t=T(hitSeconds);
            Sample(0,t,1);
            w=Ease(0,.14f,t)*(1-Ease(.62f,1,t));
        }
        else if (Current==State.Falling || Current==State.Stunned)
        {
            float t=Current==State.Stunned?1:T(downSeconds);
            Sample(1,t,1); w=Ease(0,.16f,t);
        }
        else if (Current==State.Rising)
        {
            float t=T(riseSeconds), b=Ease(0,.19f,t);
            Sample(1,1,1-b); Sample(2,t,b); w=1-Ease(.76f,1,t);
        }
        else
        {
            float t=T(deathSeconds);
            Sample(3,Mathf.Min(1,t*1.55f),1);
            w=Ease(0,.1f,t);
        }
        float sum=0;
        for(int i=0;i<4;i++) sum+=mixer.GetInputWeight(i);
        output.SetWeight(sum>.01f?w:0);
    }

    void RestorePose()
    {
        if (!posed) return;
        if (left) left.localRotation=leftRot;
        if (right) right.localRotation=rightRot;
        if (needle) needle.transform.SetLocalPositionAndRotation(needlePos,needleRot);
        posed=false;
    }

    void Drop(float amount,float fall)
    {
        fold=amount;
        posed=true;
        if (left)
        {
            leftRot=left.localRotation;
            left.localRotation=Quaternion.Euler(0,-42*amount,58*amount)*leftRot;
        }
        if (right)
        {
            rightRot=right.localRotation;
            right.localRotation=Quaternion.Euler(0,42*amount,-58*amount)*rightRot;
        }
        if (!needle) return;
        var n=needle.transform;
        needlePos=n.localPosition;
        needleRot=n.localRotation;
        var landing=Quaternion.Euler(0,24,-90);
        Vector3 position=Vector3.Lerp(dropFrom,needleFloor,fall*fall);
        n.SetLocalPositionAndRotation(Vector3.Lerp(needlePos,position,amount),
            Quaternion.Slerp(needleRot,Quaternion.Slerp(dropRot,landing,fall),amount));
    }

    void LateUpdate()
    {
        PreviewTick();
        if (Current==State.Idle || Current==State.Dead) return;
        float t=Current==State.Hit?T(hitSeconds):Current==State.Falling?T(downSeconds):
            Current==State.Rising?T(riseSeconds):Current==State.Dying?T(deathSeconds):1;
        if (Current==State.Falling) Drop(Ease(0,.68f,t),Mathf.Min(1,t/.68f));
        if (Current==State.Stunned) Drop(1,1);
        if (Current==State.Rising) Drop(1-Ease(.12f,.88f,t),1);
        if (Current==State.Dying)
        {
            Drop(Mathf.Lerp(startFold,1,Ease(0,.31f,t)),Mathf.Min(1,t/.31f));
            if (t>=.32f) Dissolve(Ease(.32f,.84f,t));
        }
        if (fx) Draw(t);
        if (t>=1 && Current!=State.Stunned) Advance();
    }

    void Advance()
    {
        if (Current==State.Falling)
        {
            SetState(State.Stunned);
            onStunned.Invoke();
            if (recoverRequested) Recover();
            return;
        }
        bool died=Current==State.Dying, recovered=Current==State.Rising;
        if (fx) fx.SetActive(false);
        RestorePose();
        fold=0;
        if (graph.IsValid()) output.SetWeight(0);
        Current=died?State.Dead:State.Idle;
        if (died) { Hide(); onDeathFinished.Invoke(); }
        else if (recovered) { Resume(); onRecovered.Invoke(); }
    }

    IEnumerable<Renderer> Parts()
    {
        if (body) foreach(var r in body.GetComponentsInChildren<Renderer>(true))
            if (r is MeshRenderer || r is SkinnedMeshRenderer) yield return r;
        if (needle && (!body || !needle.transform.IsChildOf(body.transform)))
            foreach(var r in needle.GetComponentsInChildren<MeshRenderer>(true)) yield return r;
    }
    void Dissolve(float amount)
    {
        if (!burn || !burn.isSupported) return;
        if (original.Count==0)
        {
            foreach(var r in Parts())
            {
                Material[] mats=r.sharedMaterials;
                original.Add((r,mats));
                var temp=(Material[])mats.Clone();
                for(int i=0;i<mats.Length;i++)
                {
                    var src=mats[i];
                    if (!src) continue;
                    var m=new Material(burn);
                    if (src.HasProperty("_BaseMap")) m.SetTexture("_BaseMap",src.GetTexture("_BaseMap"));
                    if (src.HasProperty("_BaseColor")) m.SetColor("_BaseColor",src.GetColor("_BaseColor"));
                    temp[i]=m;
                    ash.Add(m);
                }
                r.sharedMaterials=temp;
            }
        }
        foreach(var m in ash) { m.SetFloat(Burn,amount); m.SetMatrix(Space,transform.worldToLocalMatrix); }
    }
    void RestoreMaterials()
    {
        foreach(var item in original) if (item.mesh) item.mesh.sharedMaterials=item.original;
        original.Clear();
        foreach(var m in ash) Destroy(m);
        ash.Clear();
    }
    void Hide()
    {
        if(hidden) return;
        hidden=true;
        foreach(var r in Parts())
            if(!r.forceRenderingOff) { concealed.Add(r); r.forceRenderingOff=true; }
        RestoreMaterials();
    }

    LineRenderer Line(Material ink,int count)
    {
        var o=new GameObject("Silk");
        o.layer=gameObject.layer;
        o.transform.SetParent(fx.transform,false);
        var l=o.AddComponent<LineRenderer>();
        l.enabled=false;
        l.sharedMaterial=ink;
        l.useWorldSpace=false;
        l.positionCount=count;
        l.shadowCastingMode=ShadowCastingMode.Off;
        l.receiveShadows=false;
        return l;
    }
    void BuildFx()
    {
        var shader=Resources.Load<Shader>("CielThread/CielSilk");
        if (!shader || !shader.isSupported) return;
        fx=new GameObject("Ciel reaction effects");
        fx.transform.SetParent(transform,false);
        red=new Material(shader);
        gold=new Material(shader);
        red.SetColor("_ThreadTint",new Color(1,.018f,.04f));
        gold.SetColor("_ThreadTint",new Color(1,.56f,.09f));
        for(int i=0;i<rays.Length;i++) rays[i]=Line(i%3==0?gold:red,2);
        for(int i=0;i<silk.Length;i++) silk[i]=Line(i==0?gold:red,points.Length);
        for(int i=0;i<moths.Length;i++) moths[i]=Line(i%3==0?red:gold,9);
        ClearLines();
    }
    void ClearLines()
    {
        if (!fx) return;
        foreach(var l in rays) l.enabled=false;
        foreach(var l in silk) l.enabled=false;
        foreach(var l in moths) l.enabled=false;
    }
    void Draw(float t)
    {
        bool dying=Current==State.Dying;
        bool falling=Current==State.Falling;
        if (!dying && !falling && Current!=State.Hit) { ClearLines(); return; }
        float p=dying?Mathf.InverseLerp(.23f,.51f,t):falling?Mathf.Min(1,t*2.1f):t;
        if (dying && t<.24f) burst=Heart;
        float extent=dying?.74f:falling?.48f:.31f;
        for(int i=0;i<rays.Length;i++)
        {
            var l=rays[i];
            l.enabled=p>0 && p<1;
            if (!l.enabled) continue;
            float a=i*2.4f;
            Vector3 v=new Vector3(Mathf.Cos(a),Mathf.Sin(a),.23f+.22f*Mathf.Cos(i))*extent*(i%2==0?1:.62f);
            l.widthMultiplier=.064f*(1-p);
            l.SetPosition(0,burst+v*p);
            l.SetPosition(1,burst+v*(.46f+.54f*p));
        }
        for(int i=0;i<silk.Length;i++)
        {
            var l=silk[i];
            float u=dying?Mathf.InverseLerp(.25f,.91f,t):p;
            l.enabled=(dying || falling) && u>0 && u<1;
            if (!l.enabled) continue;
            for(int j=0;j<points.Length;j++)
            {
                float x=j/(points.Length-1f);
                float a=i*1.57f+x*6.28f+u*4;
                float radius=x*(.2f+u*.88f);
                points[j]=burst+new Vector3(Mathf.Cos(a)*radius,
                    (i%2==0?1:-1)*x*(.35f+u*.49f)+u*.25f,Mathf.Sin(a)*radius);
            }
            l.widthMultiplier=.033f*Mathf.Sin(u*Mathf.PI);
            l.SetPositions(points);
        }
        for(int i=0;i<moths.Length;i++)
        {
            var l=moths[i];
            float u=Mathf.InverseLerp(.35f+.016f*i,.81f+.014f*i,t);
            l.enabled=dying && u>0 && u<1;
            if (!l.enabled) continue;
            float a=i*2.4f;
            float flap=i+u*25;
            Vector3 pos=burst+new Vector3(Mathf.Cos(a)*(u*1.3f+.08f),u*(.72f+.25f*(i%4))+.05f*Mathf.Sin(flap),Mathf.Sin(a)*u*.87f);
            float size=Mathf.Sin(Mathf.PI*u)*.093f;
            float span=.4f+.6f*Mathf.Abs(Mathf.Cos(flap));
            l.widthMultiplier=size*.32f;
            for(int j=0;j<9;j++)
            {
                float side=j<4?-1:1;
                int k=j%4;
                Vector3 point=k==0 ? Vector3.zero : k==1 ? new Vector3(1,.84f,0) :
                    k==2 ? new Vector3(.64f,.05f,0) : new Vector3(.5f,-.48f,0);
                point.z=point.x*Mathf.Sin(flap);
                point.x*=side*span;
                l.SetPosition(j,pos+Quaternion.Euler(0,15*Mathf.Sin(a),-25*Mathf.Cos(a))*point*size);
            }
        }
    }

    [ContextMenu("Preview All")]
    public void PreviewAll()
    {
        if(!Valid) return;
        ResetReactions();
        demo=Demo.All; sequence=0; delay=.35f;
    }
    void PreviewTick()
    {
        if (demo==Demo.Off || Entering) return;
        if (Current==State.Stunned)
        {
            if (clock>=previewStun) { Recover(); delay=.65f; }
            return;
        }
        if (Current!=State.Idle || (delay-=Time.deltaTime)>0) return;
        if (demo==Demo.Hit || (demo==Demo.All && sequence==0))
        {
            PlayHit(); sequence=1; delay=.65f;
            if (demo==Demo.Hit) demo=Demo.Off;
        }
        else if (demo==Demo.Groggy || (demo==Demo.All && sequence==1))
        {
            if (sequence==2) { demo=Demo.Off; return; }
            BeginGroggy(); sequence=2;
        }
        else PlayDeath();
    }

    [ContextMenu("Skip Reaction")]
    public void SkipReaction()
    {
        if (Current==State.Idle || Current==State.Dead || Current==State.Stunned) return;
        Advance();
    }

    [ContextMenu("Reset Reactions")]
    public void ResetReactions()
    {
        demo=Demo.Off;
        RestorePose();
        if (graph.IsValid()) { output.SetWeight(0); graph.Destroy(); }
        if(fx) fx.SetActive(false);
        RestoreMaterials();
        foreach(var r in concealed) if(r) r.forceRenderingOff=false;
        concealed.Clear();
        hidden=false;
        fold=0;
        Current=State.Idle;
        Resume();
    }
    void OnDisable() => ResetReactions();
    void OnDestroy()
    {
        if(fx) Destroy(fx);
        if(red) Destroy(red);
        if(gold) Destroy(gold);
    }
}


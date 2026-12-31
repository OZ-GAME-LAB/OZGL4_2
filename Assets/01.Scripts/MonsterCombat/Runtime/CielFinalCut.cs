using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Experimental.Animations;
using UnityEngine.Playables;
using UnityEngine.Events;
using UnityEngine.Rendering;

[DefaultExecutionOrder(248), DisallowMultipleComponent]
public sealed class CielFinalCut : MonoBehaviour, ICielPattern
{
    public Transform CombatTarget { get; set; }
    public event System.Action CombatImpact;
    [SerializeField] Animator body = null;
    [SerializeField] AnimationClip castClip = null;
    [Header("Optional world anchors")]
    [SerializeField] Transform sword = null;
    [SerializeField] Transform shield = null;
    [SerializeField] Transform amulet = null;
    [SerializeField] Vector3 rowCenter = new Vector3(0,.94f,1.05f);
    [SerializeField, Min(.2f)] float rowWidth = 1.68f;
    [Header("Scissors")]
    [SerializeField, Min(.2f)] float forecastSeconds = .8f;
    [SerializeField, Min(.6f)] float attackSeconds = 1.85f;
    [SerializeField, Range(85,140)] float closingAngle = 119f;
    [SerializeField, Range(.1f,.85f)] float wingReach = .52f;
    [Header("Needle choreography")]
    [SerializeField, Range(0f,.5f)] float dashLag = .24f;
    [SerializeField, Range(0f,.8f)] float windArc = .32f;
    [SerializeField, Range(0f,.8f)] float returnLift = .38f;
    [SerializeField, Range(0f,.7f)] float returnSweep = .28f;
    bool needlePosed;
    Vector3 hoverPosition;
    Quaternion hoverRotation;
    public enum Demo { Intact, ShieldThenSword, SwordThenShield, AmuletThenShield }
    [Header("Preview only")]
    [SerializeField] bool previewOnEnable = false;
    [SerializeField] Demo previewChoice = Demo.Intact;
    [SerializeField, Min(.8f)] float previewHold = 1.6f;
    [Header("Events")]
    [SerializeField] UnityEvent onReady = new UnityEvent();
    [SerializeField] UnityEvent onGoldCut = new UnityEvent();
    [SerializeField] UnityEvent onImpact = new UnityEvent();
    [SerializeField] UnityEvent onFinished = new UnityEvent();

    enum Stage { Idle, Forecast, Hold, Cast }
    public enum Choice { None, Blue, Red }
    Stage stage;
    int used;
    public Choice Selected { get; private set; }
    public bool GoldCut => (used & (used-1)) != 0;
    public bool IsReady => stage == Stage.Hold;
    public bool IsPlaying => stage != Stage.Idle;
    public int ForecastDamage => 26 - (Selected == Choice.Blue ? 8 : 0) - (GoldCut ? 8 : 0);

    CielEntrance intro;
    CielPhaseTwo phase;
    CielVerticalStitch vertical;
    CielFirstStitch first;
    CielNeedleRain rain;
    CielNeedleHover needle;
    bool Busy => (intro && intro.IsPlaying) || (phase && phase.IsTransitioning) ||
        (vertical && vertical.IsPlaying) || (first && first.IsPlaying) || (rain && rain.IsPlaying);
    bool pending, preview, impacted;
    float clock, delay, cutTime;
    GameObject fx;
    Material red, blue, gold;
    readonly Vector3[] row = new Vector3[3];
    readonly Transform[] wings = new Transform[2];
    readonly Quaternion[] idleRot = new Quaternion[2];
    readonly Vector3[] idlePos = new Vector3[2];
    bool posed;
    readonly LineRenderer[] dashes = new LineRenderer[14], knots = new LineRenderer[3],
        leads = new LineRenderer[2], sparks = new LineRenderer[10], blades = new LineRenderer[4];
    readonly Vector3[] path = new Vector3[25];
    static readonly int Travel = Shader.PropertyToID("_Travel");
    PlayableGraph graph;
    AnimationClipPlayable clip;
    AnimationPlayableOutput output;

#if UNITY_EDITOR
    void Reset() => AssignCast();
    [ContextMenu("Assign Mixamo Attack 02")]
    void AssignCast()
    {
        const string path = "Assets/ThirdParty/Characters/Ciel/Animations/Standing 2H Magic Attack 02.fbx";
        foreach (var obj in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path))
        {
            if (!(obj is AnimationClip a) || a.name.StartsWith("__preview__")) continue;
            UnityEditor.Undo.RecordObject(this,"Assign Ciel Final Cut");
            castClip = a;
            UnityEditor.EditorUtility.SetDirty(this);
            UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this);
            return;
        }
        Debug.LogWarning("Assign Cast Clip from " + path,this);
    }
#endif
    void OnEnable()
    {
        vertical = GetComponent<CielVerticalStitch>();
        var motion = GetComponentInChildren<CielWingMotion>(true);
        if (motion)
        {
            wings[0] = motion.transform.Find("Wing_L");
            wings[1] = motion.transform.Find("Wing_R");
        }
        intro = GetComponent<CielEntrance>();
        phase = GetComponent<CielPhaseTwo>();
        rain = GetComponent<CielNeedleRain>();
        first = GetComponent<CielFirstStitch>();
        needle = GetComponentInChildren<CielNeedleHover>(true);
        if (!body) body = GetComponentInChildren<Animator>(true);
        pending = previewOnEnable;
        delay = .35f;
    }

    static float Ease(float a,float b,float t) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
    float Progress(float seconds) => Mathf.Clamp01(clock / Mathf.Max(.01f,seconds));

    [ContextMenu("Preview Final Cut")]
    public void Preview()
    {
        if (!Application.isPlaying || !isActiveAndEnabled || Busy) return;
        CancelAttack();
        pending = true;
        delay = .3f;
    }

    [ContextMenu("Begin Forecast")]
    public void BeginForecast()
    {
        if (!Application.isPlaying || !isActiveAndEnabled || Busy || IsPlaying) return;
        pending = false;
        if (!phase || !phase.IsPhaseTwo || !needle || !needle.isActiveAndEnabled)
        {
            Debug.LogWarning("Final Cut needs active Phase Two and Needle Hover.",this);
            return;
        }
        if (!wings[0] || !wings[1]) { Debug.LogWarning("Final Cut requires Wing_L and Wing_R.",this); return; }
        if (!fx && !Build()) return;
        Selected = Choice.None;
        used = 0;
        impacted = false;
        stage = Stage.Forecast;
        clock = 0;
        fx.SetActive(true);
        Locate();
        Draw(0,0);
    }

    public float DashTime => stage == Stage.Cast ? Progress(attackSeconds) : 0f;

    void Locate()
    {
        row[0] = sword ? transform.InverseTransformPoint(sword.position) : rowCenter - Vector3.right*rowWidth*.5f;
        row[1] = shield ? transform.InverseTransformPoint(shield.position) : rowCenter;
        row[2] = amulet ? transform.InverseTransformPoint(amulet.position) : rowCenter + Vector3.right*rowWidth*.5f;
    }

    [ContextMenu("Use Sword")]
    public void UseSword() => Use(1);
    [ContextMenu("Use Shield")]
    public void UseShield() => Use(2);
    [ContextMenu("Use Amulet")]
    public void UseAmulet() => Use(4);
    void Use(int bit)
    {
        if (!IsReady || (used & bit)!=0) return;
        bool wasCut = GoldCut;
        if (Selected==Choice.None && bit!=4) Selected = bit==1 ? Choice.Blue : Choice.Red;
        used |= bit;
        if (!wasCut && GoldCut)
        {
            cutTime = 0;
            onGoldCut.Invoke();
        }
    }

    [ContextMenu("Strike")]
    public void Strike()
    {
        if (!IsReady || Busy || !needle) return;
        Locate();
        stage = Stage.Cast;
        clock = 0;
        if (!castClip || !castClip.humanMotion || !body || !body.isActiveAndEnabled || !body.isHuman)
        {
            Debug.LogWarning("Final Cut: assign the Humanoid Cast Clip and Animator. Effects only.",this);
            return;
        }
        graph = PlayableGraph.Create("Ciel Final Cut");
        clip = AnimationClipPlayable.Create(graph,castClip);
        clip.SetApplyFootIK(false);
        clip.SetSpeed(0);
        output = AnimationPlayableOutput.Create(graph,"Final Cut",body);
        output.SetAnimationStreamSource(AnimationStreamSource.PreviousInputs);
        output.SetSortingOrder(510);
        output.SetSourcePlayable(clip);
        output.SetWeight(0);
        graph.Play();
    }

    void Update()
    {
        RestoreNeedle();
        RestoreWings();
        if (!graph.IsValid() || stage != Stage.Cast) return;
        float t = Mathf.Clamp01((clock+Time.deltaTime)/Mathf.Max(.01f,attackSeconds));
        clip.SetTime(t*clip.GetAnimationClip().length);
        output.SetWeight(Ease(0,.13f,t)*(1-Ease(.78f,1,t)));
    }

    void LateUpdate()
    {
        if (Busy || !wings[0] || !wings[1] || !needle || !needle.isActiveAndEnabled || !phase || !phase.isActiveAndEnabled)
        {
            if (IsPlaying) CancelAttack();
            return;
        }
        if (pending && !phase.IsPhaseTwo) { phase.PlayPhaseTwo(); return; }
        if (pending && (delay -= Time.deltaTime)<=0)
        {
            BeginForecast();
            preview = IsPlaying;
        }
        if (!IsPlaying) return;
        if (!phase.IsPhaseTwo) { CancelAttack(); return; }
        clock += Time.deltaTime;
        if (GoldCut) cutTime += Time.deltaTime;
        gold.SetFloat(Travel,Time.time*.88f);
        blue.SetFloat(Travel,Time.time*.49f);
        red.SetFloat(Travel,Time.time*.49f+.2f);
        if (stage==Stage.Cast)
        {
            float t = Progress(attackSeconds);
            if (t>=1) { Complete(); return; }
            Draw(1,t);
            if (t>=.56f) Impact();
            return;
        }
        Locate();
        if (stage==Stage.Forecast)
        {
            float p = Progress(forecastSeconds);
            Draw(p,0);
            if (p>=1) Ready();
            return;
        }
        Draw(1,0);
        if (!preview) return;
        float h = Progress(previewHold);
        if (previewChoice!=Demo.Intact)
        {
            bool blueFirst = previewChoice==Demo.SwordThenShield;
            if (h>=.23f) Use(previewChoice==Demo.AmuletThenShield ? 4 : blueFirst ? 1 : 2);
            if (h>=.57f) Use(previewChoice==Demo.ShieldThenSword ? 1 : 2);
        }
        if (h>=1) Strike();
    }

    void Ready()
    {
        stage = Stage.Hold;
        clock = 0;
        Draw(1,0);
        onReady.Invoke();
    }

    void RestoreWings()
    {
        if (!posed) return;
        for (int i=0;i<2;i++)
            if (wings[i]) wings[i].SetLocalPositionAndRotation(idlePos[i],idleRot[i]);
        posed = false;
    }

    // Sample only this frame's idle pose. Never modify Phase Two's wing scale.
    void CloseWings(float t)
    {
        if (t<=0 || t>=.96f) return;
        float open = Ease(0,.30f,t)*(1-Ease(.33f,.53f,t));
        float close = Ease(.34f,.59f,t)*(1-Ease(.64f,.96f,t));
        float forward = Ease(.31f,.47f,t)*(1-Ease(.74f,.96f,t));
        float intensity = GoldCut ? .62f : 1;
        for(int i=0;i<2;i++)
        {
            float side = i==0 ? -1 : 1;
            Transform wing = wings[i];
            idlePos[i] = wing.localPosition;
            idleRot[i] = wing.localRotation;
            Vector3 offset = new Vector3(side*.18f*forward*(1-close),-.18f*close,
                (wingReach+side*.055f)*forward)*intensity;
            wing.position += transform.TransformVector(offset);
            Quaternion delta = Quaternion.AngleAxis(34f*close*intensity,transform.right)
                * Quaternion.AngleAxis(side*(16*open-closingAngle*close*intensity),transform.up)
                * Quaternion.AngleAxis(side*9*open,transform.forward);
            wing.rotation = delta*wing.rotation;
        }
        posed = true;
    }

    void RestoreNeedle()
    {
        if (needlePosed && needle)
            needle.transform.SetLocalPositionAndRotation(hoverPosition,hoverRotation);
        needlePosed=false;
    }

    // One shared edge parameter for the needle tip and both blades.
    float CutDistance(float t)
    {
        if (t < .56f)
        {
            float u=Mathf.InverseLerp(.454f,.56f,t);
            return -1.16f*Mathf.Cos(u*Mathf.PI*.5f);
        }
        // Always show a frame on the target, including at low frame rates.
        if (!impacted) return 0f;
        return 1.25f*Mathf.Sin(Mathf.InverseLerp(.56f,.666f,t)*Mathf.PI*.5f);
    }

    void SweepNeedle(float t,Vector3 center,Vector3 axis,float edge,float power)
    {
        if (t<=.105f || t>=.97f) return;
        var n=needle.transform;
        hoverPosition=n.localPosition;
        hoverRotation=n.localRotation;
        needlePosed=true;

        float lag=Ease(.105f,.265f,t)*(1-Ease(.30f,.454f,t));
        float reach=Ease(.295f,.454f,t);
        float ret=Ease(.666f,.955f,t);
        Vector3 back=new Vector3(.20f,.26f,-1f)*(dashLag*lag);
        Vector3 restingTip=transform.InverseTransformPoint(needle.TipPosition)+back;
        Vector3 edgeTip=center+axis*edge;
        Vector3 approach=Vector3.Lerp(restingTip,edgeTip,reach)
            + new Vector3(-1f,.42f,0)*windArc*power*(4f*reach*(1-reach));
        Vector3 tip=Vector3.Lerp(approach,restingTip,ret)
            + new Vector3(returnSweep,returnLift,0)*power*(4f*ret*(1-ret));

        // Point into the slash while keeping the eye on the caster's side.
        Vector3 dir=(Vector3.forward*.72f+axis.normalized).normalized;
        Quaternion cutRotation=Quaternion.FromToRotation(Vector3.up,dir);
        float weight=Ease(.21f,.454f,t)*(1-Ease(.704f,.955f,t));
        Quaternion rest=Quaternion.AngleAxis(-18f*lag,transform.right)*n.rotation;
        n.rotation=Quaternion.Slerp(rest,transform.rotation*cutRotation,weight);
        n.position+=transform.TransformPoint(tip)-needle.TipPosition;
    }

    void Draw(float p,float t)
    {
        CloseWings(t);
        Vector3 center = CombatTarget ? transform.InverseTransformPoint(CombatTarget.position) : row[1]+Vector3.forward*.06f;
        float power = GoldCut ? .58f : 1;
        float span = Mathf.Max(.3f,Vector3.Distance(row[0],row[2])*.58f);
        float distance = CutDistance(t);
        SweepNeedle(t,center,new Vector3(span,.46f,0)*power,distance,power);
        Vector3 eye = transform.InverseTransformPoint(needle.EyePosition);
        float keep = 1-Ease(.16f,.41f,t);
        float cut = GoldCut ? Ease(0,.28f,cutTime) : 0;
        for(int i=0;i<3;i++)
        {
            float reach = Ease(.09f*i,.47f+.09f*i,p);
            bool chosen = (used & (1<<i))!=0;
            var knot = knots[i];
            knot.enabled = reach*keep>.001f;
            knot.transform.localPosition = row[i];
            knot.transform.localScale = Vector3.one*Ease(.4f,1,reach)*(chosen?1.22f:1);
            knot.widthMultiplier = (chosen?.075f:.047f)*keep;
            if(i==2) continue;
            var line = leads[i];
            line.enabled = reach*keep>.001f;
            if (!line.enabled) continue;
            for(int j=0;j<path.Length;j++)
            {
                float u = reach*j/(path.Length-1f);
                path[j] = Vector3.Lerp(eye,row[i],u)+4*u*(1-u)*new Vector3(i==0?-.18f:.16f,.21f,.24f);
            }
            line.widthMultiplier = .045f*keep*(Selected==Choice.None ? 1 : ((int)Selected==i+1 ? 1.35f : .2f));
            line.SetPositions(path);
        }
        for(int i=0;i<14;i++)
        {
            int k=i/7;
            float a=(i%7+.12f)/7, b=(i%7+.8f)/7;
            Vector3 from=Vector3.Lerp(row[k],row[k+1],Mathf.Lerp(a,k,cut));
            Vector3 to=Vector3.Lerp(row[k],row[k+1],Mathf.Lerp(b,k,cut));
            Segment(dashes[i],from,to,.069f*(1-cut)*(1-Ease(.42f,.56f,t))*Ease(.33f+i*.032f,.49f+i*.032f,p));
        }

        float light = Ease(.446f,.515f,t)*(1-Ease(.64f,.805f,t))*power;
        for(int i=0;i<2;i++)
        {
            float side=i==0?-1:1;
            Vector3 axis = new Vector3(-side*span,.46f,0)*power;
            Vector3 edge = center+axis*distance;
            Vector3 tail = center+axis*Mathf.Lerp(-1.16f,1.25f,Ease(.57f,.805f,t));
            Segment(blades[i],tail,edge,.128f*light);
            Segment(blades[i+2],tail+Vector3.up*.043f,edge,.036f*light);
        }
        bool breaking = GoldCut && cutTime<.28f && t<.56f;
        float flash = breaking ? cutTime/.28f : Mathf.InverseLerp(.56f,.86f,t);
        for(int i=0;i<sparks.Length;i++)
        {
            float a = i*Mathf.PI*.2f;
            Vector3 ray = new Vector3(Mathf.Cos(a),Mathf.Sin(a),.13f)*(breaking?.29f:.64f*power)*(i%2==0?1:.58f);
            Segment(sparks[i],center+ray*flash,center+ray*(.45f+.55f*flash),
                (breaking || t>=.56f) ? .08f*(1-flash) : 0);
        }
    }

    Material Ink(Shader shader,Color color)
    {
        var m = new Material(shader);
        m.SetColor("_ThreadTint",color);
        m.SetFloat("_Pull",.7f);
        return m;
    }

    Transform Child(string label,Transform parent)
    {
        var go = new GameObject(label);
        go.layer = gameObject.layer;
        go.transform.SetParent(parent,false);
        return go.transform;
    }

    LineRenderer Line(Material m,int count=2)
    {
        var l = Child("Silk",fx.transform).gameObject.AddComponent<LineRenderer>();
        l.useWorldSpace = false;
        l.positionCount = count;
        l.sharedMaterial = m;
        l.shadowCastingMode = ShadowCastingMode.Off;
        l.receiveShadows = false;
        l.enabled = false;
        return l;
    }

    static void Segment(LineRenderer l,Vector3 a,Vector3 b,float w)
    {
        l.enabled = w>.001f;
        if (!l.enabled) return;
        l.widthMultiplier = w;
        l.SetPosition(0,a);
        l.SetPosition(1,b);
    }

    bool Build()
    {
        var shader = Resources.Load<Shader>("CielThread/CielSilk");
        if (!shader || !shader.isSupported)
        {
            Debug.LogWarning("Final Cut requires Resources/CielThread/CielSilk.",this);
            return false;
        }
        fx = Child("Final Cut",transform).gameObject;
        red = Ink(shader,new Color(1,.015f,.04f));
        blue = Ink(shader,new Color(.02f,.46f,1));
        gold = Ink(shader,new Color(1,.64f,.18f));
        for(int i=0;i<dashes.Length;i++) dashes[i]=Line(gold);
        for(int i=0;i<sparks.Length;i++) sparks[i]=Line(i%2==0?gold:red);
        for(int i=0;i<blades.Length;i++) blades[i]=Line(i<2?gold:red);
        for(int i=0;i<3;i++)
        {
            var ink = i==0?blue:i==1?red:gold;
            if (i<2) leads[i] = Line(ink,path.Length);
            var k = knots[i] = Line(ink,25);
            for(int j=0;j<=24;j++)
            {
                float a = j*Mathf.PI/12;
                k.SetPosition(j,new Vector3(.113f*Mathf.Cos(a),.113f*Mathf.Sin(a),0));
            }
        }
        return true;
    }

    void Impact()
    {
        if (impacted) return;
        impacted = true;
        CombatImpact?.Invoke();
        onImpact.Invoke();
    }
    void Complete()
    {
        Impact();
        if (stage!=Stage.Cast) return;
        CancelAttack();
        onFinished.Invoke();
    }
    [ContextMenu("Skip Current Step")]
    public void SkipStep()
    {
        if (stage==Stage.Forecast) Ready();
        else if (stage==Stage.Cast) Complete();
    }
    [ContextMenu("Cancel Attack")]
    public void CancelAttack()
    {
        RestoreNeedle();
        RestoreWings();
        pending = preview = false;
        stage = Stage.Idle;
        if (graph.IsValid()) { output.SetWeight(0); graph.Destroy(); }
        if (fx) fx.SetActive(false);
    }
    void OnDisable() => CancelAttack();
    void OnDestroy()
    {
        if (fx) Destroy(fx);
        if (red) Destroy(red);
        if (blue) Destroy(blue);
        if (gold) Destroy(gold);
    }
}

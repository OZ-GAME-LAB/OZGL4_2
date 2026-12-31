using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Experimental.Animations;
using UnityEngine.Playables;
using UnityEngine.Events;
using UnityEngine.Rendering;

[DefaultExecutionOrder(245), DisallowMultipleComponent]
public sealed class CielVerticalStitch : MonoBehaviour, ICielPattern
{
    public Transform CombatTarget { get; set; }
    public event System.Action CombatImpact;
    [SerializeField] Animator body = null;
    [SerializeField] AnimationClip castClip = null;
    [Header("Optional world anchors")]
    [SerializeField] Transform shield = null;
    [SerializeField] Transform awl = null;
    [SerializeField] Vector3 columnCenter = new Vector3(.72f,1.04f,.88f);
    [SerializeField, Min(.1f)] float knotSpacing = .76f;
    [Header("Timing")]
    [SerializeField, Min(.2f)] float forecastSeconds = .76f;
    [SerializeField, Min(.6f)] float attackSeconds = 1.75f;
    [SerializeField, Range(1,2.5f)] float needleScale = 1.62f;
    [Header("Vertical pull")]
    [SerializeField, Range(0f,.5f)] float handLift = .19f;
    [SerializeField, Range(0f,60f)] float handSweep = 38f;
    [SerializeField, Range(0f,.65f)] float windUp = .26f;
    [SerializeField, Range(0f,.8f)] float silkArc = .36f;
    [SerializeField, Range(0f,.3f)] float recoil = .095f;
    bool posed;
    Vector3 home;
    Quaternion homeRotation;
    LineRenderer tether;
    public enum Demo { Intact, ShieldThenAwl, AwlThenShield }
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
    public bool GoldCut => used == 3;
    public bool IsReady => stage == Stage.Hold;
    public bool IsPlaying => stage != Stage.Idle;
    public int ForecastDamage => 24 - (Selected == Choice.Blue ? 8 : 0) - (GoldCut ? 8 : 0);

    CielEntrance intro;
    CielPhaseTwo phase;
    CielFirstStitch first;
    CielNeedleRain rain;
    CielNeedleHover needle;
    bool Busy => (intro && intro.IsPlaying) || (phase && phase.IsTransitioning) ||
        (first && first.IsPlaying) || (rain && rain.IsPlaying);
    bool pending, preview, impacted;
    float clock, delay, cutTime;
    Vector3 top, bottom;
    GameObject fx;
    Transform lance;
    Material red, blue, gold;
    LineRenderer core, halo;
    readonly LineRenderer[] dashes = new LineRenderer[8], knots = new LineRenderer[2],
        leads = new LineRenderer[2], sparks = new LineRenderer[8];
    readonly Vector3[] path = new Vector3[25];
    static readonly int Travel = Shader.PropertyToID("_Travel");
    PlayableGraph graph;
    AnimationClipPlayable clip;
    AnimationPlayableOutput output;

#if UNITY_EDITOR
    void Reset() => AssignCast();
    [ContextMenu("Assign Mixamo Attack 01")]
    void AssignCast()
    {
        const string path = "Assets/ThirdParty/Characters/Ciel/Animations/Standing 2H Magic Attack 01.fbx";
        foreach (var obj in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path))
        {
            if (!(obj is AnimationClip a) || a.name.StartsWith("__preview__")) continue;
            UnityEditor.Undo.RecordObject(this,"Assign Ciel Area");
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

    [ContextMenu("Preview Vertical Stitch")]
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
            Debug.LogWarning("Vertical Stitch needs active Phase Two and Needle Hover.",this);
            return;
        }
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

    void Locate()
    {
        if (CombatTarget)
        {
            bottom = transform.InverseTransformPoint(CombatTarget.position);
            top = bottom + Vector3.up * 1.55f;
            return;
        }
        top = shield ? transform.InverseTransformPoint(shield.position) : columnCenter+Vector3.up*knotSpacing*.5f;
        bottom = awl ? transform.InverseTransformPoint(awl.position) : columnCenter-Vector3.up*knotSpacing*.5f;
        if ((top-bottom).sqrMagnitude<.0001f) top = bottom + Vector3.up*.1f;
    }

    [ContextMenu("Use Shield")]
    public void UseShield() => Use(1);
    [ContextMenu("Use Awl")]
    public void UseAwl() => Use(2);
    void Use(int bit)
    {
        if (!IsReady || (used & bit)!=0) return;
        if (used==0) Selected = bit==1 ? Choice.Blue : Choice.Red;
        used |= bit;
        if (GoldCut)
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
            Debug.LogWarning("Vertical Stitch: assign the Humanoid Cast Clip and Animator. Effects only.",this);
            return;
        }
        graph = PlayableGraph.Create("Ciel Vertical Stitch");
        clip = AnimationClipPlayable.Create(graph,castClip);
        clip.SetApplyFootIK(false);
        clip.SetSpeed(0);
        output = AnimationPlayableOutput.Create(graph,"Vertical",body);
        output.SetAnimationStreamSource(AnimationStreamSource.PreviousInputs);
        output.SetSortingOrder(510);
        output.SetSourcePlayable(clip);
        output.SetWeight(0);
        graph.Play();
    }

    void Update()
    {
        RestoreHand();
        if (!graph.IsValid() || stage != Stage.Cast) return;
        float t = Mathf.Clamp01((clock+Time.deltaTime)/Mathf.Max(.01f,attackSeconds));
        clip.SetTime(t*clip.GetAnimationClip().length);
        output.SetWeight(Ease(0,.13f,t)*(1-Ease(.78f,1,t)));
    }

    void LateUpdate()
    {
        if (Busy || !needle || !needle.isActiveAndEnabled || !phase || !phase.isActiveAndEnabled)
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
            PoseHand(t);
            Draw(1,t);
            if (t>=.57f) Impact();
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
            bool blueFirst = previewChoice==Demo.ShieldThenAwl;
            if (h>=.23f) Use(blueFirst?1:2);
            if (h>=.57f) Use(blueFirst?2:1);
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

    void RestoreHand()
    {
        if (posed && needle) needle.transform.SetLocalPositionAndRotation(home,homeRotation);
        posed=false;
    }

    // Layer the gesture onto this frame's moving hover. Release it before the next hand update.
    void PoseHand(float t)
    {
        Transform pivot=needle.transform;
        home=pivot.localPosition;
        homeRotation=pivot.localRotation;
        posed=true;
        Vector3 toward=Vector3.ProjectOnPlane(top-transform.InverseTransformPoint(pivot.position),Vector3.up);
        toward=toward.sqrMagnitude>.0001f ? toward.normalized : Vector3.forward;
        Vector3 across=Vector3.Cross(Vector3.up,toward);
        float lift=Ease(.015f,.345f,t)*(1-Ease(.365f,.515f,t));
        float snap=Ease(.366f,.525f,t)*(1-Ease(.57f,.835f,t));
        float settle=Ease(.56f,.655f,t)*(1-Ease(.655f,.88f,t));
        Vector3 delta=(Vector3.up-.32f*toward)*(handLift*lift)
                    + (toward*.95f-Vector3.up*.54f)*(handLift*snap)
                    + (Vector3.up-.38f*toward)*(recoil*settle);
        pivot.position+=transform.TransformVector(delta);
        float angle=handSweep*(-.35f*lift+snap-.24f*settle);
        pivot.rotation=Quaternion.AngleAxis(angle,transform.TransformDirection(across))*pivot.rotation;
    }

    void DrawTether(Vector3 head, float t, float cut)
    {
        float reach=Ease(.015f,.19f,t);
        float release=Ease(.416f,.535f,t);
        float weight=reach*(1-release)*(1-cut);
        tether.enabled=weight>.001f;
        if(!tether.enabled) return;
        Vector3 origin=transform.InverseTransformPoint(needle.TipPosition);
        float slack=1-Ease(.19f,.385f,t);
        for(int j=0;j<path.Length;j++)
        {
            float v=Mathf.Lerp(release,1,j/(path.Length-1f))*reach;
            path[j]=Vector3.Lerp(origin,head,v)+Vector3.up*(4f*v*(1f-v)*silkArc*slack);
        }
        tether.widthMultiplier=.035f*weight;
        tether.SetPositions(path);
    }

    void Draw(float p,float t)
    {
        Vector3 axis = (top-bottom).normalized;
        Vector3 eye = transform.InverseTransformPoint(needle.EyePosition);
        float keep = 1-Ease(.16f,.39f,t);
        float cut = GoldCut ? Ease(0,.28f,cutTime) : 0;
        for(int i=0;i<2;i++)
        {
            Vector3 end = i==0?top:bottom;
            float reach = Ease(.14f*i,.48f+.14f*i,p);
            bool chosen = (used & (1<<i))!=0;
            float strength = Selected==Choice.None ? 1 : ((int)Selected==i+1?1.4f:.28f);
            var line = leads[i];
            line.enabled = reach*keep>.001f;
            if(line.enabled)
            {
                for(int j=0;j<path.Length;j++)
                {
                    float u = reach*j/(path.Length-1f);
                    path[j] = Vector3.Lerp(eye,end,u) + 4*u*(1-u)*
                        new Vector3(i==0?-.13f:.13f,i==0?.23f:-.22f,.29f);
                }
                line.widthMultiplier = .043f*keep*strength;
                line.SetPositions(path);
            }
            var knot = knots[i];
            knot.enabled = reach*keep>.001f;
            knot.transform.localPosition = end;
            knot.transform.localScale = Vector3.one*Ease(.4f,1,reach)*(chosen?1.3f:1);
            knot.widthMultiplier = (chosen?.083f:.056f)*keep;
        }
        float seam = Ease(.45f,1,p);
        for(int i=0;i<8;i++)
        {
            float a = (i+.12f)/8, b = (i+.8f)/8;
            float anchor = i<4?0:1;
            Vector3 from = Vector3.Lerp(top,bottom,Mathf.Lerp(a,anchor,cut));
            Vector3 to = Vector3.Lerp(top,bottom,Mathf.Lerp(b,anchor,cut));
            Segment(dashes[i],from,to,.078f*(1-cut)*(1-Ease(.39f,.59f,t))*Ease(a,b,seam));
        }

        // Build from the eye toward the tip, pull taut, then drop down the marked column.
        float grow = Ease(.18f,.36f,t);
        float pull = Ease(.27f,.416f,t);
        float fall = Mathf.InverseLerp(.416f,.57f,t);
        float fade = Ease(.66f,.91f,t);
        float power = GoldCut?.64f:1;
        float size = needleScale*grow*(1-fade)*power;
        float drop = fall*fall*(.63f+.37f*fall);
        float bounce = Ease(.615f,.705f,t)*(1-Ease(.705f,.82f,t));
        Vector3 raised=top+axis*(.06f+windUp*pull*power);
        Vector3 tip=Vector3.Lerp(raised,bottom,drop)
            +axis*((1-grow)*.836f*needleScale*power+recoil*bounce*power);
        Vector3 head=tip+axis*(.836f*size);
        DrawTether(head,t,cut);
        lance.gameObject.SetActive(size>.001f);
        lance.localScale=Vector3.one*size;
        lance.localRotation=Quaternion.FromToRotation(Vector3.up,-axis);
        lance.localPosition=tip+axis*(.6792f*size);
        Segment(core,tip+Vector3.forward*.025f,head+Vector3.forward*.025f,.065f*size);
        float streak=.1f+.55f*drop*(1-Ease(.57f,.655f,t));
        Segment(halo,head,head+axis*streak,.092f*size);

        bool cutBurst = GoldCut && cutTime<.28f && t<.57f;
        float flash = cutBurst ? cutTime/.28f : Mathf.InverseLerp(.57f,.86f,t);
        Vector3 center = cutBurst ? (top+bottom)*.5f : bottom;
        float radius = cutBurst?.23f:.43f*power;
        for(int i=0;i<8;i++)
        {
            float angle = i*Mathf.PI*.25f;
            Vector3 v = new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),.15f)*radius*(i%2==0?1:.64f);
            Segment(sparks[i],center+v*flash,center+v*(.4f+.6f*flash),
                (cutBurst || t>=.57f) ? .082f*(1-flash) : 0);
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
        var source = needle.GetComponentInChildren<MeshFilter>(true);
        if (!shader || !shader.isSupported || !source || !source.sharedMesh ||
            !source.TryGetComponent<MeshRenderer>(out var renderer))
        {
            Debug.LogWarning("Vertical Stitch needs CielSilk and a needle MeshFilter with MeshRenderer.",this);
            return false;
        }
        fx = Child("Vertical Stitch",transform).gameObject;
        red = Ink(shader,new Color(1,.015f,.04f));
        blue = Ink(shader,new Color(.02f,.46f,1));
        gold = Ink(shader,new Color(1,.64f,.18f));
        var relative = needle.transform.worldToLocalMatrix*source.transform.localToWorldMatrix;
        lance = Child("Gold needle",fx.transform);
        var mesh = Child("Needle mesh",lance);
        mesh.localPosition = relative.MultiplyPoint3x4(Vector3.zero);
        mesh.localRotation = relative.rotation;
        mesh.localScale = relative.lossyScale;
        mesh.gameObject.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
        var mr = mesh.gameObject.AddComponent<MeshRenderer>();
        mr.sharedMaterials = renderer.sharedMaterials;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        var tint = new MaterialPropertyBlock();
        tint.SetColor("_BaseColor",new Color(1,.78f,.29f));
        mr.SetPropertyBlock(tint);
        core = Line(gold);
        halo = Line(gold);
        tether = Line(gold,path.Length);
        for(int i=0;i<8;i++)
        {
            dashes[i] = Line(gold);
            sparks[i] = Line(gold);
        }
        for(int i=0;i<2;i++)
        {
            var ink = i==0?blue:red;
            leads[i] = Line(ink,path.Length);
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
        RestoreHand();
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

using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Experimental.Animations;
using UnityEngine.Playables;
using UnityEngine.Events;
using UnityEngine.Rendering;

// Runs after First Stitch (230), before the permanent hand thread (250).
[DefaultExecutionOrder(240), DisallowMultipleComponent]
public sealed class CielNeedleRain : MonoBehaviour, ICielPattern
{
    public Transform CombatTarget { get; set; }
    public event System.Action CombatImpact;
    [Header("Mixamo")]
    [SerializeField] Animator body = null;
    [SerializeField] AnimationClip areaClip = null;
    [Header("Optional world anchors")]
    [SerializeField] Transform amulet = null;
    [SerializeField] Transform awl = null;
    [SerializeField] Transform hitTarget = null;
    [SerializeField] Vector3 previewTarget = new Vector3(0,.82f,1.18f);
    [Header("Choreography")]
    [SerializeField, Min(.2f)] float forecastSeconds = .72f;
    [SerializeField, Min(.6f)] float attackSeconds = 1.85f;
    [SerializeField, Range(.65f,3f)] float rise = 1.26f;
    [SerializeField, Range(.25f,1.6f)] float spread = .92f;
    [Header("Rain motion")]
    [SerializeField, Range(0f,1.2f)] float arcLift = .54f;
    [SerializeField, Range(0f,.65f)] float fanDepth = .31f;
    [SerializeField, Range(0f,.28f)] float windUp = .135f;
    [SerializeField, Range(0f,.45f)] float threadBend = .20f;
    readonly Vector3[] origins = new Vector3[5];
    readonly Vector3[] trail = new Vector3[13];
    int emitted;
    Vector3 forward, right;
    [Header("Preview")]
    [SerializeField] bool previewOnEnable = false;
    [SerializeField, Min(.1f)] float previewHold = 1.35f;
    [SerializeField] UnityEvent onReady = new UnityEvent();
    [SerializeField] UnityEvent onImpact = new UnityEvent();
    [SerializeField] UnityEvent onFinished = new UnityEvent();

    public enum Choice { None, Blue, Red }
    enum Stage { Idle, Forecast, Hold, Cast }
    Stage stage;
    public Choice Selected { get; private set; }
    public bool IsPlaying => stage != Stage.Idle;
    public bool IsReady => stage == Stage.Hold;

    CielFirstStitch first;
    CielEntrance intro;
    CielPhaseTwo phase;
    CielNeedleHover needle;
    bool Busy => (intro && intro.IsPlaying) || (phase && phase.IsTransitioning) || (first && first.IsPlaying);
    bool pending, preview, impacted, posed;
    float clock, delay;
    Vector3 home, target, launch;
    Quaternion rotation;
    GameObject fx;
    Material red, blue, gold;
    readonly LineRenderer[] threads = new LineRenderer[2], marks = new LineRenderer[2];
    readonly Transform[] copies = new Transform[5];
    readonly LineRenderer[] tails = new LineRenderer[5], stars = new LineRenderer[10];
    readonly Vector3[] arc = new Vector3[33];
    static readonly int Travel = Shader.PropertyToID("_Travel");
    PlayableGraph graph;
    AnimationClipPlayable clip;
    AnimationPlayableOutput output;

#if UNITY_EDITOR
    void Reset() => AssignArea();
    [ContextMenu("Assign Mixamo Area 01")]
    void AssignArea()
    {
        const string path = "Assets/ThirdParty/Characters/Ciel/Animations/Standing 2H Magic Area Attack 01.fbx";
        foreach (var obj in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path))
        {
            if (!(obj is AnimationClip a) || a.name.StartsWith("__preview__")) continue;
            UnityEditor.Undo.RecordObject(this,"Assign Ciel Area");
            areaClip = a;
            UnityEditor.EditorUtility.SetDirty(this);
            UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this);
            return;
        }
        Debug.LogWarning("Assign Area Clip from " + path,this);
    }
#endif
    void OnEnable()
    {
        intro = GetComponent<CielEntrance>();
        phase = GetComponent<CielPhaseTwo>();
        first = GetComponent<CielFirstStitch>();
        needle = GetComponentInChildren<CielNeedleHover>(true);
        if (!body) body = GetComponentInChildren<Animator>(true);
        pending = previewOnEnable;
        delay = .35f;
    }

    static float Ease(float a,float b,float t) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
    float Progress(float seconds) => Mathf.Clamp01(clock / Mathf.Max(.01f,seconds));

    [ContextMenu("Preview Needle Rain")]
    public void Preview()
    {
        if (!Application.isPlaying || !isActiveAndEnabled || Busy) return;
        CancelAttack();
        BeginForecast();
        preview = IsPlaying;
    }

    [ContextMenu("Begin Forecast")]
    public void BeginForecast()
    {
        if (!Application.isPlaying || !isActiveAndEnabled || Busy || IsPlaying) return;
        pending = false;
        if (!needle || !needle.isActiveAndEnabled)
        {
            Debug.LogWarning("Needle Rain needs an active CielNeedleHover.",this);
            return;
        }
        if (!fx && !Build()) return;
        fx.SetActive(true);
        stage = Stage.Forecast;
        Selected = Choice.None;
        clock = 0;
        impacted = false;
        DrawThreads(0,1);
    }

    [ContextMenu("Choose Blue")]
    public void ChooseBlue() { if (IsReady && Selected == Choice.None) Selected = Choice.Blue; }
    [ContextMenu("Choose Red")]
    public void ChooseRed() { if (IsReady && Selected == Choice.None) Selected = Choice.Red; }

    [ContextMenu("Strike")]
    public void Strike()
    {
        if (!IsReady || Busy || !needle) return;
        var aim = CombatTarget ? CombatTarget : hitTarget;
        target = aim ? transform.InverseTransformPoint(aim.position) : previewTarget;
        launch = transform.InverseTransformPoint(needle.transform.position);
        emitted = 0;
        forward = Vector3.ProjectOnPlane(target, Vector3.up).normalized;
        if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
        right = Vector3.Cross(Vector3.up,forward);
        stage = Stage.Cast;
        clock = 0;
        if (!areaClip || !areaClip.humanMotion || !body || !body.isActiveAndEnabled || !body.isHuman)
        {
            Debug.LogWarning("Needle Rain: assign the Humanoid Area Clip and Animator. Effects only.",this);
            return;
        }
        graph = PlayableGraph.Create("Ciel Needle Rain");
        clip = AnimationClipPlayable.Create(graph,areaClip);
        clip.SetApplyFootIK(false);
        clip.SetSpeed(0);
        output = AnimationPlayableOutput.Create(graph,"Rain",body);
        output.SetAnimationStreamSource(AnimationStreamSource.PreviousInputs);
        output.SetSortingOrder(510);
        output.SetSourcePlayable(clip);
        output.SetWeight(0);
        graph.Play();
    }

    void Update()
    {
        Restore();
        if (!graph.IsValid() || stage != Stage.Cast) return;
        float t = Mathf.Clamp01((clock+Time.deltaTime)/Mathf.Max(.01f,attackSeconds));
        clip.SetTime(t*clip.GetAnimationClip().length);
        output.SetWeight(Ease(0,.13f,t)*(1-Ease(.78f,1,t)));
    }

    void LateUpdate()
    {
        if (Busy || !needle || !needle.isActiveAndEnabled)
        {
            if (IsPlaying) CancelAttack();
            return;
        }
        if (pending && (delay -= Time.deltaTime) <= 0) Preview();
        if (!IsPlaying) return;
        clock += Time.deltaTime;
        red.SetFloat(Travel,Time.time*.63f);
        blue.SetFloat(Travel,Time.time*.63f+.2f);
        gold.SetFloat(Travel,Time.time*1.2f);
        if (stage == Stage.Cast)
        {
            float t = Progress(attackSeconds);
            if (t >= 1) { Complete(); return; }
            Toss(t);
            DrawThreads(1,1-Ease(0,.21f,t));
            for (int i=0;i<5;i++) Rain(i,t);
            if (t >= .64f) Impact();
            return;
        }
        float p = IsReady ? 1 : Progress(forecastSeconds);
        DrawThreads(p,1);
        if (!IsReady && p >= 1) Ready();
        else if (IsReady && preview && clock >= previewHold) Strike();
    }

    void Ready()
    {
        stage = Stage.Hold;
        clock = 0;
        DrawThreads(1,1);
        onReady.Invoke();
    }

    void Toss(float t)
    {
        var n = needle.transform;
        home = n.localPosition;
        rotation = n.localRotation;
        posed = true;
        float lift = Ease(.08f,.36f,t)*(1-Ease(.46f,.79f,t));
        float sweep = Ease(.10f,.48f,t);
        Vector3 crest = new Vector3(0,1.96f,.38f)
            + right * (.12f * Mathf.Sin(sweep*Mathf.PI))
            + Vector3.up * (.085f * Mathf.Sin(sweep*Mathf.PI*1.5f));
        n.SetPositionAndRotation(Vector3.Lerp(n.position,transform.TransformPoint(crest),lift),
            Quaternion.Slerp(n.rotation,transform.rotation*Quaternion.AngleAxis(17f*sweep,right),lift));
        launch = transform.InverseTransformPoint(needle.TipPosition);
    }

    void Restore()
    {
        if (posed && needle) needle.transform.SetLocalPositionAndRotation(home,rotation);
        posed = false;
    }

    void Rain(int i,float t)
    {
        int rank = i==2 ? 0 : i==1 ? 1 : i==3 ? 2 : i==0 ? 3 : 4;
        float side = (i-2)*.5f;
        // Keep the original contact order and impact clock, independent of visual release.
        float hit = .64f+.047f*rank;
        float release = .19f + .024f*rank + (rank==2 ? .009f : 0f);
        if (t<release) return;
        if ((emitted & (1<<i))==0)
        {
            emitted |= 1<<i;
            origins[i] = launch;
        }
        float outer = Mathf.Abs(side);
        float depth = i==2 ? 0f : i==0 ? -.78f : i==1 ? .58f : i==3 ? -.36f : .91f;
        float fallStart = hit - (.15f + .013f*outer);
        float arrive = fallStart - (.062f + .009f*rank);
        float u = Ease(release,arrive,t);
        float grow = Ease(release,release+.092f,t);
        float fall = Mathf.InverseLerp(fallStart,hit,t);
        float fade = Ease(hit,hit+.105f,t);

        Vector3 end = target + right*(side*spread*.49f) + forward*(fanDepth*depth*.36f);
        Vector3 top = target + right*(side*spread) + forward*(fanDepth*depth-.18f)
            + Vector3.up*(rise+.11f-.21f*outer+.11f*depth);
        Vector3 start = origins[i];
        Vector3 fan = right*(side*spread*.48f) + Vector3.up*(arcLift*(1f-.23f*outer));
        Vector3 path = Vector3.Lerp(start,top,u) + (4f*u*(1f-u))*fan;
        // A short draw before the drop. The outer needles keep moving as the middle one hits.
        float pull = Ease(arrive-.04f,fallStart,t);
        Vector3 draw = (Vector3.up + right*(.36f*side))*windUp*pull;
        Vector3 dive = (end-top-draw).normalized;
        float drop = fall*fall*(.78f+.22f*fall);
        Vector3 tip = Vector3.Lerp(path+draw,end,drop);
        Vector3 outDir = (forward + right*(.48f*side) + Vector3.up*(1.15f*(1f-u))).normalized;
        float turn = Ease(release+(arrive-release)*.43f,fallStart,t);
        Vector3 dir = Vector3.Slerp(outDir,dive,turn).normalized;
        // Rotate via the forward vector, avoiding the ambiguous 180-degree up-to-down axis.
        Quaternion face = Quaternion.FromToRotation(forward,dir) * Quaternion.FromToRotation(Vector3.up,forward);
        float size = .68f*grow*(1-fade);
        var copy = copies[i];
        copy.gameObject.SetActive(size>.001f);
        copy.localScale = Vector3.one*size;
        copy.localRotation = face;
        copy.localPosition = tip-dir*(.6792f*size);

        Vector3 eye = tip-dir*(.836f*size);
        float free = Ease(arrive-.065f,fallStart,t);
        var line = tails[i];
        float width = .032f*grow*(1-fade);
        line.enabled = width>.001f;
        if(line.enabled)
        {
            Vector3 tailEnd = Vector3.Lerp(launch,eye-dir*(.12f+.51f*fall),free);
            Vector3 bow = (right*side - Vector3.up)*threadBend*(1-free)*u;
            for(int j=0;j<trail.Length;j++)
            {
                float v = j/(trail.Length-1f);
                trail[j] = Vector3.Lerp(eye,tailEnd,v) + 4*v*(1-v)*bow;
            }
            line.SetPositions(trail);
            line.widthMultiplier=width;
        }
        float flash = t<hit ? 0 : 1-fade;
        Vector3 x = new Vector3(.15f,.045f,0)*(1+fade);
        Vector3 y = new Vector3(-.035f,.105f,0)*(1+fade);
        Segment(stars[i*2],end-x,end+x,.058f*flash);
        Segment(stars[i*2+1],end-y,end+y,.052f*flash);
    }

    void DrawThreads(float t,float fade)
    {
        Vector3 eye = transform.InverseTransformPoint(needle.EyePosition);
        for(int i=0;i<2;i++)
        {
            Transform anchor = i==0?amulet:awl;
            float sign = i==0?1:-1;
            Vector3 end = anchor ? transform.InverseTransformPoint(anchor.position)
                : new Vector3(.85f*sign,.69f,.62f);
            float reach = Ease(.27f*i,.58f+.27f*i,t);
            float emphasis = Selected==Choice.None ? 1 : ((int)Selected==i+1?1.36f:.18f);
            float w = .045f*fade*emphasis;
            var line = threads[i];
            line.enabled = w*reach>.001f;
            if (line.enabled)
            {
                for(int j=0;j<arc.Length;j++)
                {
                    float u = reach*j/(arc.Length-1f);
                    arc[j] = Vector3.Lerp(eye,end,u) + 4*u*(1-u)*
                        new Vector3(sign*.21f,.16f+.035f*Mathf.Sin(4*Time.time+u*4),.36f);
                }
                line.widthMultiplier = w;
                line.SetPositions(arc);
            }
            marks[i].enabled = w*reach>.001f;
            marks[i].transform.localPosition = end;
            marks[i].widthMultiplier = w*(1+.35f*Mathf.Sin(Mathf.PI*reach));
            marks[i].transform.localScale = Vector3.one*Ease(0,.55f,reach);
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
            Debug.LogWarning("Needle Rain needs CielSilk and a needle MeshFilter with MeshRenderer.",this);
            return false;
        }
        fx = Child("Needle Rain",transform).gameObject;
        red = Ink(shader,new Color(1,.015f,.04f));
        blue = Ink(shader,new Color(.02f,.46f,1));
        gold = Ink(shader,new Color(1,.64f,.18f));
        var relative = needle.transform.worldToLocalMatrix*source.transform.localToWorldMatrix;
        for(int i=0;i<5;i++)
        {
            copies[i] = Child("Rain "+i,fx.transform);
            var mesh = Child("Needle",copies[i]);
            mesh.localPosition = relative.MultiplyPoint3x4(Vector3.zero);
            mesh.localRotation = relative.rotation;
            mesh.localScale = relative.lossyScale;
            mesh.gameObject.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            var mr = mesh.gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterials = renderer.sharedMaterials;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            copies[i].gameObject.SetActive(false);
            tails[i] = Line(i%2==0?red:gold,trail.Length);
            stars[i*2] = Line(gold);
            stars[i*2+1] = Line(gold);
        }
        for(int i=0;i<2;i++)
        {
            var m = i==0?blue:red;
            threads[i] = Line(m,arc.Length);
            marks[i] = Line(m,5);
            marks[i].SetPositions(i==0 ?
                new[]{new Vector3(0,.15f,0),new Vector3(.11f,0,0),new Vector3(0,-.15f,0),new Vector3(-.11f,0,0),new Vector3(0,.15f,0)} :
                new[]{new Vector3(-.04f,-.12f,0),new Vector3(.04f,-.12f,0),new Vector3(.04f,-.04f,0),new Vector3(0,.17f,0),new Vector3(-.04f,-.12f,0)});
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
        pending = preview = false;
        stage = Stage.Idle;
        Restore();
        if (graph.IsValid()) { output.SetWeight(0); graph.Destroy(); }
        if (fx)
        {
            fx.SetActive(false);
            foreach(var copy in copies) copy.gameObject.SetActive(false);
            foreach(var line in tails) line.enabled = false;
            foreach(var line in stars) line.enabled = false;
        }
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

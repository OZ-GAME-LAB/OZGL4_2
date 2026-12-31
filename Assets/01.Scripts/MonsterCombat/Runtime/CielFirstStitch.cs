using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;

// Ciel root. Reads the hand follower after 150, before the hand thread at 250.
[RequireComponent(typeof(CielCastGesture))]
[DisallowMultipleComponent, DefaultExecutionOrder(230)]
public sealed class CielFirstStitch : MonoBehaviour, ICielPattern
{
    public Transform CombatTarget { get; set; }
    public event System.Action CombatImpact;
    [Header("Optional world anchors (not screen coordinates)")]
    [SerializeField] Transform sword = null;
    [SerializeField] Transform shield = null;
    [SerializeField] Transform hitTarget = null;
    [Header("Aim when Hit Target is empty")]
    [SerializeField] Vector3 previewTarget = new Vector3(.18f,1.42f,1.55f);
    [SerializeField, Range(0,30)] float maxDownAngle = 6f;
    [Header("Needle flight")]
    [SerializeField, Range(0f,.45f)] float drawDistance = .24f;
    [SerializeField, Range(0f,.9f)] float returnHeight = .43f;
    [SerializeField, Range(-.9f,.9f)] float returnSide = .34f;
    [SerializeField, Range(.15f,.7f)] float returnSeconds = .48f;
    [SerializeField, Range(0f,.2f)] float settleDistance = .085f;
    Vector3 drawPoint, strikePivot, returnBend, settleOffset;
    float recovery;
    bool anchored;
    [Header("Timing")]
    [SerializeField, Min(.1f)] float forecastSeconds = .75f;
    [SerializeField, Min(.1f)] float strikeSeconds = .6f;
    [SerializeField, Min(.01f)] float width = .045f;
    [Header("Scene preview only")]
    [SerializeField] bool previewOnEnable = false;
    [SerializeField, Min(.1f)] float previewHold = 1.8f;
    [SerializeField] UnityEvent onReady = new UnityEvent();
    [SerializeField] UnityEvent onImpact = new UnityEvent();
    [SerializeField] UnityEvent onFinished = new UnityEvent();

    public enum Choice { None, Red, Blue }
    enum Step { Idle, Forecast, Hold, Strike }
    Step step;
    public Choice Selected { get; private set; }
    public bool IsPlaying => step != Step.Idle;
    public bool IsReady => step == Step.Hold;
    float delay, total, flight;
    bool launched, returned;
    CielNeedleHover needle;
    CielEntrance intro;
    CielPhaseTwo phase;
    bool preview, pending, posed, impacted;
    float clock, waiting;
    Vector3 hoverPos, startPos, contact;
    Quaternion hoverRot, startRot, aim;
    GameObject fx;
    Material red, blue, ivory;
    readonly LineRenderer[] rays = new LineRenderer[2], icons = new LineRenderer[2],
        split = new LineRenderer[2], spark = new LineRenderer[4];
    readonly Vector3[] points = new Vector3[37];
    static readonly int Travel = Shader.PropertyToID("_Travel");
    static readonly Vector3[] Blade = {
        new Vector3(-.055f,-.055f,0), new Vector3(-.035f,.11f,0), new Vector3(0,.17f,0),
        new Vector3(.035f,.11f,0), new Vector3(.055f,-.055f,0), new Vector3(.092f,-.055f,0),
        new Vector3(-.092f,-.055f,0),new Vector3(0,-.055f,0),new Vector3(0,-.15f,0) };
    static readonly Vector3[] Guard = {
        new Vector3(0,.15f,0),new Vector3(.125f,.105f,0),new Vector3(.103f,-.056f,0),
        new Vector3(0,-.155f,0),new Vector3(-.103f,-.056f,0),new Vector3(-.125f,.105f,0),
        new Vector3(0,.15f,0) };

    bool Busy => (intro && intro.IsPlaying) || (phase && phase.IsTransitioning);

    void OnEnable()
    {
        needle = GetComponentInChildren<CielNeedleHover>(true);
        intro = GetComponent<CielEntrance>();
        phase = GetComponent<CielPhaseTwo>();
        pending = previewOnEnable;
        waiting = .35f;
    }
    void OnDisable() => CancelAttack();
    void Update() => Restore();

    void Restore()
    {
        if (posed && needle) needle.transform.SetLocalPositionAndRotation(hoverPos, hoverRot);
        posed = false;
    }

    [ContextMenu("Preview First Stitch")]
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
            Debug.LogWarning("First Stitch requires CielNeedleHover.", this);
            return;
        }
        var shader = Resources.Load<Shader>("CielThread/CielSilk");
        if (!shader || !shader.isSupported)
        {
            Debug.LogWarning("Missing Resources/CielThread/CielSilk.", this);
            return;
        }
        if (!fx) Build(shader);
        fx.SetActive(true);
        Selected = Choice.None;
        impacted = false;
        clock = 0;
        step = Step.Forecast;
    }

    [ContextMenu("Choose Red")]
    public void ChooseRed() { if (IsReady && Selected == Choice.None) Selected = Choice.Red; }
    [ContextMenu("Choose Blue")]
    public void ChooseBlue() { if (IsReady && Selected == Choice.None) Selected = Choice.Blue; }

    [ContextMenu("Strike")]
    public void Strike()
    {
        if (!IsReady || Busy || !needle) return;
        var aim = CombatTarget ? CombatTarget : hitTarget;
        anchored = aim != null;
        contact = anchored ? transform.InverseTransformPoint(aim.position) : previewTarget;
        flight = Mathf.Max(.1f,strikeSeconds);
        var cast = GetComponent<CielCastGesture>();
        cast.Begin(flight);
        delay = cast.NeedleDelay;
        total = cast.Duration;
        // The clip can have spare time after the original flight. Never extend the action.
        recovery = Mathf.Min(Mathf.Max(.01f,returnSeconds), total-delay-.62f*flight);
        launched = returned = false;
        step = Step.Strike;
        clock = 0;
    }

    static float Ease(float a, float b, float t) =>
        Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));

    void LateUpdate()
    {
        if (Busy || !needle || !needle.isActiveAndEnabled)
        {
            if (IsPlaying) CancelAttack();
            return;
        }
        if (pending && (waiting -= Time.deltaTime) <= 0) Preview();
        if (!IsPlaying) return;
        clock += Time.deltaTime;
        red.SetFloat(Travel, Time.time*.62f);
        blue.SetFloat(Travel, Time.time*.62f+.23f);
        if (step == Step.Strike) { Stab(); return; }
        float t = IsReady ? 1 : Mathf.Clamp01(clock / Mathf.Max(.1f,forecastSeconds));
        if (t < 1)
        {
            Save();
            float lift = Ease(0,.29f,t) - Ease(.55f,1,t);
            needle.transform.localPosition += new Vector3(0,.16f,.12f)*lift;
            needle.transform.localRotation = Quaternion.Euler(18*lift,0,-23*lift)*hoverRot;
        }
        Threads(t,1);
        if (step == Step.Forecast && t >= 1)
        {
            step = Step.Hold;
            clock = 0;
            onReady.Invoke();
        }
        else if (IsReady && preview && clock >= previewHold) Strike();
    }

    void Save()
    {
        hoverPos = needle.transform.localPosition;
        hoverRot = needle.transform.localRotation;
        posed = true;
    }

    void Stab()
    {
        if (clock < delay) { Threads(1,1); return; }
        if (!launched)
        {
            launched = true;
            var pivot = needle.transform;
            startPos = pivot.localPosition;
            startRot = pivot.localRotation;
            Vector3 origin = transform.InverseTransformPoint(pivot.position);
            if (!anchored)
            {
                Vector3 horizontal = Vector3.ProjectOnPlane(contact - origin, Vector3.up);
                float drop = horizontal.magnitude * Mathf.Tan(maxDownAngle * Mathf.Deg2Rad);
                contact.y = Mathf.Max(contact.y, origin.y - drop);
            }
            Vector3 axis = (contact - origin).normalized;
            if (axis.sqrMagnitude < .001f) axis = Vector3.forward;
            drawPoint = pivot.parent.InverseTransformPoint(transform.TransformPoint(origin - axis * drawDistance + Vector3.up * (.30f * drawDistance)));
            Vector3 direction = transform.TransformVector(axis);
            aim = Quaternion.Inverse(pivot.parent.rotation) * Quaternion.FromToRotation(pivot.up,direction) * pivot.rotation;

            // Anchor the pivot using the fully aimed tip. Keep that pivot fixed while retrieving.
            Vector3 tip = pivot.parent.InverseTransformPoint(needle.TipPosition) - startPos;
            strikePivot = pivot.parent.InverseTransformPoint(transform.TransformPoint(contact))
                - (aim * Quaternion.Inverse(startRot)) * tip;
            float strength = Mathf.SmoothStep(0f,1f,Mathf.Clamp01(Vector3.Distance(origin,contact)/2.6f));
            Vector3 side = Vector3.Cross(Vector3.up,axis);
            if (side.sqrMagnitude < .001f) side = Vector3.right;
            Vector3 curve = Vector3.up * returnHeight + side.normalized * returnSide;
            returnBend = pivot.parent.InverseTransformVector(transform.TransformVector(curve)) * strength;
            settleOffset = pivot.parent.InverseTransformVector(transform.TransformVector(-axis)) * (settleDistance*strength);
        }
        float t = Mathf.Clamp01((clock-delay)/flight);
        float recall = Mathf.Clamp01((clock-delay-.62f*flight) / Mathf.Max(.001f,recovery));
        if (clock >= total) { Complete(); return; }
        if (recall >= 1f)
        {
            if (!returned)
            {
                returned = true;
                fx.SetActive(false);
                Impact();
            }
            return;
        }

        // Capture the current moving hand pose after CielNeedleHover, not last frame's cast.
        Save();
        var n = needle.transform;
        if (t < .26f)
        {
            float wind = Ease(0,.26f,t);
            n.localRotation = Quaternion.Slerp(startRot,aim,wind);
            n.localPosition = Vector3.Lerp(startPos,drawPoint,wind);
        }
        else if (t < .52f)
        {
            float u = Mathf.InverseLerp(.26f,.52f,t);
            // Slow release, accelerating into the target. Hit timing stays at .52.
            n.localRotation = aim;
            n.localPosition = Vector3.Lerp(drawPoint,strikePivot,u*u*(1.55f-.55f*u));
        }
        else
        {
            // Pull back eye-first, then tilt into the hover as the hand catches up.
            float u = Ease(0,.84f,recall);
            float settle = Ease(.57f,.84f,recall)-Ease(.84f,1f,recall);
            n.localPosition = Vector3.Lerp(strikePivot,hoverPos,u)
                + returnBend*(4f*u*(1f-u)) + settleOffset*settle;
            n.localRotation = Quaternion.Slerp(aim,hoverRot,Ease(.35f,.96f,recall));
        }
        Threads(1,1-Ease(0,.32f,t));
        float flash = Mathf.InverseLerp(.52f,.94f,t);
        for (int i=0;i<spark.Length;i++)
        {
            float a = .18f + i*Mathf.PI*.25f;
            Vector3 arm = new Vector3(Mathf.Cos(a),Mathf.Sin(a),0) * ((i%2==0?.27f:.15f)*(1+.5f*flash));
            Segment(spark[i],contact-arm,contact+arm,t < .52f ? 0 : width*1.6f*(1-flash));
        }
        if (t >= .52f) Impact();
    }

    void Threads(float t,float fade)
    {
        Vector3 tip = transform.InverseTransformPoint(needle.TipPosition);
        Vector3 eye = transform.InverseTransformPoint(needle.EyePosition);
        float fork = Ease(.12f,.34f,t) - Ease(.63f,.93f,t);
        Vector3 root = Vector3.Lerp(tip,eye,Ease(.63f,.97f,t));
        for (int i=0;i<2;i++)
        {
            var anchor = i==0?sword:shield;
            float side = i==0?-1:1;
            var end = anchor ? transform.InverseTransformPoint(anchor.position)
                : new Vector3(.82f*side,.55f,.72f);
            Vector3 head = root + new Vector3(.16f*side,-.19f,.06f)*fork;
            float lit = Selected == Choice.None ? 1 : (int)Selected == i+1 ? 1.36f : .18f;
            float w = width*fade*lit;
            Segment(split[i],tip,head,w*fork*1.45f);
            float reach = Ease(.25f,.83f,t) * fade;
            rays[i].enabled = reach > .001f;
            if (rays[i].enabled)
            {
                for (int j=0;j<points.Length;j++)
                {
                    float u = reach*j/(points.Length-1f);
                    float bend = 4*u*(1-u);
                    Vector3 curve = new Vector3(side*(.37f-.21f*t),.08f+.045f*Mathf.Sin(Time.time*4+5*u),.43f);
                    points[j] = Vector3.Lerp(head,end,u)+bend*curve;
                }
                rays[i].widthMultiplier = w;
                rays[i].SetPositions(points);
            }
            icons[i].enabled = !anchor && t>.6f && fade>0;
            icons[i].transform.localPosition = end;
            icons[i].widthMultiplier = w*.8f*Ease(.6f,.82f,t);
        }
    }

    void Impact()
    {
        if (impacted) return;
        impacted = true;
        CombatImpact?.Invoke();
        onImpact.Invoke();
    }

    [ContextMenu("Skip Current Step")]
    public void SkipStep()
    {
        if (step == Step.Forecast)
        {
            Restore();
            step = Step.Hold;
            clock = 0;
            Threads(1,1);
            onReady.Invoke();
        }
        else if (step == Step.Strike) Complete();
    }

    void Complete()
    {
        Impact();
        if (step != Step.Strike) return;
        CancelAttack();
        onFinished.Invoke();
    }

    [ContextMenu("Cancel Attack")]
    public void CancelAttack()
    {
        Restore();
        if (TryGetComponent<CielCastGesture>(out var gesture)) gesture.Restore();
        pending = preview = false;
        step = Step.Idle;
        if (fx)
        {
            fx.SetActive(false);
            foreach (var s in spark) s.enabled = false;
        }
    }

    static void Segment(LineRenderer line, Vector3 a, Vector3 b, float w)
    {
        line.enabled = w > .0001f;
        if (!line.enabled) return;
        line.widthMultiplier = w;
        line.SetPosition(0,a);
        line.SetPosition(1,b);
    }
    Material Ink(Shader sh,Color c)
    {
        var m = new Material(sh);
        m.SetColor("_ThreadTint",c);
        m.SetFloat("_Pull",.76f);
        return m;
    }
    LineRenderer Line(Material m, int count)
    {
        var go = new GameObject("Stitch");
        go.layer = gameObject.layer;
        go.transform.SetParent(fx.transform,false);
        var line = go.AddComponent<LineRenderer>();
        line.enabled = false;
        line.useWorldSpace = false;
        line.positionCount = count;
        line.sharedMaterial = m;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        return line;
    }
    void Build(Shader shader)
    {
        fx = new GameObject("First Stitch");
        fx.transform.SetParent(transform,false);
        red = Ink(shader,new Color(1,.015f,.045f));
        blue = Ink(shader,new Color(.025f,.44f,1));
        ivory = Ink(shader,new Color(1,.71f,.33f));
        for (int i=0;i<2;i++)
        {
            var ink = i==0?red:blue;
            rays[i] = Line(ink,points.Length);
            split[i] = Line(ink,2);
            var shape = i==0?Blade:Guard;
            icons[i] = Line(ink,shape.Length);
            icons[i].numCornerVertices = 3;
            icons[i].SetPositions(shape);
        }
        for(int i=0;i<spark.Length;i++) spark[i] = Line(ivory,2);
    }
    void OnDestroy()
    {
        if (fx) Destroy(fx);
        if (red) Destroy(red);
        if (blue) Destroy(blue);
        if (ivory) Destroy(ivory);
    }
}

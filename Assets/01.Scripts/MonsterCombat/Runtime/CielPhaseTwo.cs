using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;

// Attach to Ciel. Sample the idle wing motion after it runs, before the hand thread.
[DisallowMultipleComponent, DefaultExecutionOrder(220)]
public sealed class CielPhaseTwo : MonoBehaviour
{
    [SerializeField, Min(.25f)] float duration = 1.8f;
    [SerializeField, Range(0,1)] float darkness = .82f;
    [SerializeField, Range(1,1.4f)] float finalWingSize = 1.14f;
    [SerializeField] bool previewOnEnable = false;
    [SerializeField, Min(0)] float previewDelay = 1f;
    [SerializeField] CielMagicThread.ThreadMode originalMode = CielMagicThread.ThreadMode.Red;
    [SerializeField, Range(0,1)] float originalTension = 0;
    [SerializeField] UnityEvent onFinished = new UnityEvent();
    public bool IsTransitioning { get; private set; }
    public bool IsPhaseTwo { get; private set; }

    CielEntrance intro;
    CielMagicThread thread;
    CielWingMotion wings;
    Transform left, right;
    Vector3 leftSize, rightSize;
    Quaternion leftIdle, rightIdle;
    bool posed, queued, preview, gold;
    float elapsed, delay, lastDark, lastSize;
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    static readonly int Tint = Shader.PropertyToID("_ThreadTint");
    static readonly int Travel = Shader.PropertyToID("_Travel");
    readonly List<Surface> surfaces = new List<Surface>();
    GameObject fx;
    Material silk;
    readonly LineRenderer[] lines = new LineRenderer[8];
    readonly Vector3[] path = new Vector3[25];

    sealed class Surface
    {
        public Renderer mesh;
        public Color source, target;
        public MaterialPropertyBlock saved = new MaterialPropertyBlock();
        public MaterialPropertyBlock active = new MaterialPropertyBlock();
    }

    void OnEnable()
    {
        intro = GetComponent<CielEntrance>();
        thread = GetComponentInChildren<CielMagicThread>(true);
        wings = GetComponentInChildren<CielWingMotion>(true);
        preview = previewOnEnable;
        delay = previewDelay;
    }

    void OnDisable() => ResetPhaseOne();

    [ContextMenu("Play Phase Two")]
    public void PlayPhaseTwo()
    {
        if (!Application.isPlaying || !isActiveAndEnabled || IsPhaseTwo || IsTransitioning) return;
        preview = false;
        IsTransitioning = true;
        queued = true;
    }

    public IEnumerator PlayAndWait()
    {
        PlayPhaseTwo();
        while (IsTransitioning) yield return null;
    }

    bool Begin()
    {
        queued = false;
        var body = transform.Find("Ciel_AutoRig");
        left = wings ? wings.transform.Find("Wing_L") : null;
        right = wings ? wings.transform.Find("Wing_R") : null;
        if (!body || !left || !right)
        {
            Debug.LogWarning("CielPhaseTwo needs Ciel_AutoRig and WingRoot with Wing_L, Wing_R.", this);
            IsTransitioning = false;
            return false;
        }
        leftSize = left.localScale;
        rightSize = right.localScale;
        elapsed = 0;
        foreach (var r in body.GetComponentsInChildren<Renderer>(true))
        {
            if (!(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
            var mat = r.sharedMaterial;
            if (!mat || !mat.HasProperty(BaseColor)) continue;
            var s = new Surface { mesh = r };
            r.GetPropertyBlock(s.saved);
            r.GetPropertyBlock(s.active);
            s.source = s.saved.HasColor(BaseColor) ? s.saved.GetColor(BaseColor) : mat.GetColor(BaseColor);
            bool wing = r.transform.IsChildOf(wings.transform);
            s.target = s.source * (wing ? new Color(.59f,.24f,.44f) : new Color(.43f,.29f,.53f));
            surfaces.Add(s);
        }
        var shader = Resources.Load<Shader>("CielThread/CielSilk");
        if (shader && shader.isSupported)
        {
            fx = new GameObject("Ciel - Breaking Stitches");
            fx.transform.SetParent(transform, false);
            silk = new Material(shader);
            silk.SetFloat("_Pull", 1);
            for (int i = 0; i < lines.Length; i++)
            {
                var go = new GameObject("Thread " + i);
                go.layer = gameObject.layer;
                go.transform.SetParent(fx.transform, false);
                var line = lines[i] = go.AddComponent<LineRenderer>();
                line.useWorldSpace = false;
                line.positionCount = path.Length;
                line.sharedMaterial = silk;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.enabled = false;
            }
        }
        return true;
    }

    static float Ease(float a, float b, float t) =>
        Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));

    void Dye(float amount)
    {
        lastDark = darkness;
        foreach (var s in surfaces)
        {
            if (!s.mesh) continue;
            s.active.SetColor(BaseColor, Color.Lerp(s.source, s.target, amount));
            s.mesh.SetPropertyBlock(s.active);
        }
    }

    void Update()
    {
        if (posed) RestorePose();
    }

    void ApplyFinalSize(float size)
    {
        lastSize = size;
        if (left) left.localScale = leftSize * size;
        if (right) right.localScale = rightSize * size;
    }

    void RestorePose()
    {
        if (!posed) return;
        if (left) { left.localRotation = leftIdle; left.localScale = leftSize; }
        if (right) { right.localRotation = rightIdle; right.localScale = rightSize; }
        posed = false;
    }

    void Spread(float t)
    {
        if (!left || !right) return;
        float fold = Ease(0,.34f,t) - Ease(.36f,.53f,t);
        float burst = Ease(.36f,.53f,t) - Ease(.53f,.86f,t);
        float angle = 54 * fold - 13 * burst;
        float scale = Mathf.Lerp(1,finalWingSize,Ease(.36f,.55f,t)) + .09f * burst;
        leftIdle = left.localRotation;
        rightIdle = right.localRotation;
        posed = true;
        left.localRotation = Quaternion.AngleAxis(-angle, Vector3.up) * leftIdle;
        right.localRotation = Quaternion.AngleAxis(angle, Vector3.up) * rightIdle;
        left.localScale = leftSize * scale;
        right.localScale = rightSize * scale;
    }

    // Four crossed stitches, each split into two loose ends at the instant of release.
    void Draw(float t)
    {
        if (!fx) return;
        if (t >= .83f) { ClearFx(); return; }
        float wind = Ease(0,.35f,t);
        silk.SetColor(Tint, Color.Lerp(new Color(.94f,.008f,.04f), new Color(1,.52f,.06f),Ease(.32f,.42f,t)));
        silk.SetFloat(Travel, t * 1.6f);
        for (int i = 0; i < lines.Length; i++)
        {
            int row = i / 2;
            float side = i % 2 == 0 ? -1 : 1;
            float slope = row % 2 == 0 ? .24f : -.24f;
            float release = Ease(.38f + row*.018f,.76f + row*.02f,t);
            float draw = Ease(row*.035f,.19f+row*.035f,t);
            var line = lines[i];
            line.enabled = draw > 0 && release < 1;
            if (!line.enabled) continue;
            line.widthMultiplier = (.042f + .025f*wind) * draw * (1-release);
            for (int j = 0; j < path.Length; j++)
            {
                float u = j / (path.Length-1f);
                float x = Mathf.Lerp(1-draw,1,u);
                float y = .78f + row*.265f + side*slope*x;
                y -= (1-wind)*.2f*(1-x*x);
                y += release*((row-1.5f)*.34f + .17f*Mathf.Sin(8*u + 13*t)*(1-u));
                path[j] = new Vector3(side*(x*(.98f-.4f*wind) + release*(1.32f-.44f*x)),
                    y, .42f-.32f*x*x+.11f*release);
            }
            line.SetPositions(path);
        }
    }

    void LateUpdate()
    {
        if (intro && intro.IsPlaying)
        {
            if (IsPhaseTwo || (IsTransitioning && !queued)) ResetPhaseOne();
            return;
        }
        if (preview && (delay -= Time.deltaTime) <= 0) PlayPhaseTwo();
        if (IsPhaseTwo)
        {
            if (lastDark != darkness) Dye(darkness);
            if (lastSize != finalWingSize) ApplyFinalSize(finalWingSize);
            return;
        }
        if (!IsTransitioning || (queued && !Begin())) return;
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / Mathf.Max(.25f, duration));
        if (t >= 1) { Finish(); return; }
        float dim = Ease(0,.36f,t);
        Dye(Mathf.Lerp(dim, darkness, Ease(.42f,.76f,t)));
        Spread(t);
        Draw(t);
        if (thread)
        {
            thread.SetTension(Mathf.Lerp(originalTension,1,dim) - .65f*Ease(.45f,.88f,t));
            if (t >= .38f && !gold) SetGold();
        }
    }

    void SetGold()
    {
        gold = true;
        if (thread) thread.SetMode(CielMagicThread.ThreadMode.Gold);
    }

    [ContextMenu("Skip Phase Two Transition")]
    public void SkipTransition()
    {
        if (!IsTransitioning) return;
        if (queued)
        {
            if (intro && intro.IsPlaying) intro.SkipIntro();
            if (!IsTransitioning || (queued && !Begin())) return;
        }
        Finish();
    }

    void Finish()
    {
        RestorePose();
        Dye(darkness);
        ApplyFinalSize(finalWingSize);
        SetGold();
        if (thread) thread.SetTension(.35f);
        ClearFx();
        IsTransitioning = false;
        IsPhaseTwo = true;
        onFinished.Invoke();
    }

    void ClearFx()
    {
        if (fx) { fx.SetActive(false); Destroy(fx); fx = null; }
        if (silk) { Destroy(silk); silk = null; }
    }

    [ContextMenu("Reset Phase One")]
    public void ResetPhaseOne()
    {
        RestorePose();
        if (IsPhaseTwo) ApplyFinalSize(1);
        foreach (var s in surfaces)
            if (s.mesh) s.mesh.SetPropertyBlock(s.saved.isEmpty ? null : s.saved);
        surfaces.Clear();
        if (thread && (IsPhaseTwo || (IsTransitioning && !queued)))
        {
            thread.SetMode(originalMode);
            thread.SetTension(originalTension);
        }
        preview = queued = gold = IsTransitioning = IsPhaseTwo = false;
        ClearFx();
    }
}

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;

// Runs between the hand follower (150) and the hand thread (250).
[DefaultExecutionOrder(200), DisallowMultipleComponent]
public sealed class CielEntrance : MonoBehaviour
{
    [SerializeField] bool playOnEnable = true;
    [SerializeField, Min(.2f)] float duration = 2.2f;
    [SerializeField] Transform actor = null;
    [SerializeField] CielNeedleHover needle = null;
    [SerializeField] CielMagicThread thread = null;
    [SerializeField] UnityEvent onFinished = new UnityEvent();
    public bool IsPlaying { get; private set; }

    const int Samples = 113;
    readonly Vector3[] points = new Vector3[Samples];
    readonly LineRenderer[] strands = new LineRenderer[5];
    readonly List<(Renderer target, Material[] original)> saved = new List<(Renderer, Material[])>();
    readonly List<(Material copy, Color tint, bool wing)> dyes = new List<(Material, Color, bool)>();
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    GameObject fx;
    Material ruby, amber;
    float elapsed;
    bool restoreThread, posed;
    Vector3 handPosition;
    Quaternion handRotation;

    void OnEnable() { if (playOnEnable) PlayIntro(); }
    void OnDisable() { End(false); }

    [ContextMenu("Replay Intro (Play Mode)")]
    public void PlayIntro()
    {
        if (!Application.isPlaying || !isActiveAndEnabled) return;
        End(false);
        if (!actor) actor = transform.Find("Ciel_AutoRig");
        if (!needle) needle = GetComponentInChildren<CielNeedleHover>(true);
        if (!thread) thread = GetComponentInChildren<CielMagicThread>(true);
        var silk = Resources.Load<Shader>("CielThread/CielSilk");
        if (!actor || !needle || !silk || !silk.isSupported)
        {
            Debug.LogWarning("CielEntrance needs Ciel_AutoRig, CielNeedleHover and Resources/CielThread/CielSilk.", this);
            onFinished.Invoke();
            return;
        }
        elapsed = 0;
        IsPlaying = true;
        restoreThread = thread && thread.enabled;
        if (restoreThread) thread.enabled = false;
        foreach (var r in actor.GetComponentsInChildren<Renderer>(true))
        {
            if (!(r is SkinnedMeshRenderer || r is MeshRenderer)) continue;
            var original = r.sharedMaterials;
            var temp = (Material[])original.Clone();
            bool wing = r.GetComponentInParent<CielWingMotion>(true) != null;
            for (int i = 0; i < temp.Length; i++)
            {
                var m = original[i];
                if (!m || !m.HasProperty(BaseColor)) continue;
                temp[i] = new Material(m);
                dyes.Add((temp[i], m.GetColor(BaseColor), wing));
            }
            saved.Add((r, original));
            r.sharedMaterials = temp;
        }
        Tint(0);
        fx = new GameObject("Ciel - Unspooling");
        fx.transform.SetParent(transform, false);
        ruby = MakeSilk(silk, new Color(.94f,.009f,.043f));
        amber = MakeSilk(silk, new Color(1f,.46f,.08f));
        for (int i = 0; i < strands.Length; i++)
        {
            var go = new GameObject("Stitch " + i);
            go.layer = gameObject.layer;
            go.transform.SetParent(fx.transform, false);
            var line = strands[i] = go.AddComponent<LineRenderer>();
            line.enabled = false;
            line.sharedMaterial = i == 4 ? amber : ruby;
            line.useWorldSpace = false;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.positionCount = Samples;
            line.textureMode = LineTextureMode.Stretch;
        }
    }

    static Material MakeSilk(Shader shader, Color tint)
    {
        var m = new Material(shader);
        m.SetColor("_ThreadTint", tint);
        m.SetFloat("_Pull", .55f);
        return m;
    }

    static float Ease(float a, float b, float t) =>
        Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));

    void Tint(float t)
    {
        foreach (var d in dyes)
        {
            float v = d.wing ? Ease(.44f,.79f,t) : Ease(.24f,.61f,t);
            Color c = d.tint;
            d.copy.SetColor(BaseColor, new Color(c.r * (.085f+.915f*v),
                c.g * (.016f+.984f*v), c.b * (.038f+.962f*v), c.a));
        }
    }

    // Feed the follower its own last sample, never the cinematic override.
    void Update() { RestorePose(); }
    void RestorePose()
    {
        if (posed && needle) needle.transform.SetLocalPositionAndRotation(handPosition, handRotation);
        posed = false;
    }

    void LateUpdate()
    {
        if (!IsPlaying) return;
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / Mathf.Max(.2f, duration));
        if (!needle || t >= 1) { End(true); return; }
        Tint(t);
        float cut = Ease(.08f,.39f,t);
        float home = Ease(.39f,.81f,t);
        if (home < 1)
        {
            var n = needle.transform;
            handPosition = n.localPosition;
            handRotation = n.localRotation;
            posed = true;
            Vector3 strike = new Vector3(0, 2.18f - 1.43f * cut, .61f);
            Vector3 palm = transform.InverseTransformPoint(n.position);
            float arc = Mathf.Sin(Mathf.PI * home);
            var path = Vector3.Lerp(strike, palm, home)
                + new Vector3(palm.x < 0 ? -.27f : .27f, .48f, .12f) * arc;
            var down = transform.rotation * Quaternion.Euler(0, 0, 180);
            n.SetPositionAndRotation(transform.TransformPoint(path), Quaternion.Slerp(down, n.rotation, home));
        }
        if (t >= .65f) ReturnThread();
        if (t < .8f) Draw(t, transform.InverseTransformPoint(needle.EyePosition));
        else if (fx.activeSelf) fx.SetActive(false);
    }

    void Draw(float t, Vector3 eye)
    {
        ruby.SetFloat("_Travel", t * .86f);
        amber.SetFloat("_Travel", t * 1.3f);
        for (int i = 0; i < strands.Length; i++)
        {
            var line = strands[i];
            float pull = Ease(.23f + i*.039f,.59f + i*.05f,t);
            line.enabled = pull < .999f;
            if (!line.enabled) continue;
            line.widthMultiplier = (i == 4 ? .031f : .05f) * (1 - Ease(.72f,1,pull));
            for (int j = 0; j < Samples; j++)
            {
                float s = j / (Samples - 1f);
                float h = Mathf.Lerp(s, 1, pull);
                float a = i * 1.257f + (i%2 == 0 ? 1 : -1) * (h * 13.6f + t * 3.2f);
                float radius = .11f + .68f * Mathf.Sin(Mathf.PI * h);
                Vector3 p = new Vector3(radius * Mathf.Cos(a), .04f + h * 2.14f,
                    radius * .72f * Mathf.Sin(a));
                float tail = Ease(.84f,1,s);
                points[j] = Vector3.Lerp(p, eye, Mathf.Lerp(tail, 1, pull));
            }
            line.SetPositions(points);
        }
    }

    void ReturnThread()
    {
        if (restoreThread && thread) thread.enabled = true;
        restoreThread = false;
    }

    [ContextMenu("Skip Intro (Play Mode)")]
    public void SkipIntro() { End(true); }

    public IEnumerator PlayAndWait()
    {
        PlayIntro();
        while (IsPlaying) yield return null;
    }

    void End(bool notify)
    {
        if (!IsPlaying) return;
        IsPlaying = false;
        RestorePose();
        ReturnThread();
        foreach (var item in saved)
            if (item.target) item.target.sharedMaterials = item.original;
        saved.Clear();
        foreach (var d in dyes) Destroy(d.copy);
        dyes.Clear();
        if (fx) { fx.SetActive(false); Destroy(fx); }
        if (ruby) Destroy(ruby);
        if (amber) Destroy(amber);
        if (notify) onFinished.Invoke();
    }
}

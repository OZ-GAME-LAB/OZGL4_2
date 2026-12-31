using UnityEngine;
using UnityEngine.Rendering;

// Add to Ciel/VFXRoot. Runs after CielNeedleHover (150).
[DisallowMultipleComponent, DefaultExecutionOrder(250)]
public sealed class CielMagicThread : MonoBehaviour
{
    public enum ThreadMode { Red, Blue, Gold }

    [Header("Optional references")]
    [SerializeField] CielNeedleHover needle = null;
    [SerializeField] Animator body = null;
    [SerializeField] Transform fingerOverride = null;
    [SerializeField] Shader threadShader = null;

    [Header("Thread")]
    [SerializeField] ThreadMode mode = ThreadMode.Red;
    [SerializeField, Range(0f, 1f)] float tension = 0f;
    [SerializeField, Range(.01f, .12f)] float width = .046f;
    [SerializeField, Range(0f, .45f)] float drop = .145f;
    [SerializeField, Range(0f, .35f)] float bow = .105f;
    [SerializeField, Range(0f, .1f)] float wave = .026f;
    [SerializeField, Min(.15f)] float period = 2.7f;
    [SerializeField] Color red = new Color(1f, .025f, .086f);
    [SerializeField] Color blue = new Color(.055f, .53f, 1f);
    [SerializeField] Color gold = new Color(1f, .54f, .046f);

    const int Steps = 40;
    readonly Vector3[] points = new Vector3[Steps + 1];
    static readonly int Tint = Shader.PropertyToID("_ThreadTint");
    static readonly int Travel = Shader.PropertyToID("_Travel");
    static readonly int Pull = Shader.PropertyToID("_Pull");
    LineRenderer line;
    Material ink;
    Transform joint, actor;
    float phase, pull;
    Color current;
    bool timeReady;

    Color TargetColor => mode == ThreadMode.Gold ? gold : mode == ThreadMode.Blue ? blue : red;
    public void SetMode(ThreadMode next) => mode = next;
    public void SetTension(float value) => tension = Mathf.Clamp01(value);

    bool Bind()
    {
        actor = transform.parent ? transform.parent : transform;
        if (!needle) needle = actor.GetComponentInChildren<CielNeedleHover>(true);
        if (!needle || !needle.transform.parent) return false;
        actor = needle.transform.parent;
        if (!body)
        {
            var rig = actor.Find("Ciel_AutoRig");
            body = (rig ? rig : actor).GetComponentInChildren<Animator>(true);
        }
        joint = fingerOverride;
        if (!joint && body && body.avatar && body.avatar.isValid && body.isHuman)
        {
            joint = body.GetBoneTransform(HumanBodyBones.RightIndexDistal);
            if (!joint) joint = body.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            if (!joint) joint = body.GetBoneTransform(HumanBodyBones.RightHand);
        }
        return joint;
    }

    void Start()
    {
        if (!Bind())
        {
            Debug.LogWarning("CielMagicThread: check NeedleRoot, Animator or Finger Override.", this);
            enabled = false;
            return;
        }
        if (!threadShader) threadShader = Resources.Load<Shader>("CielThread/CielSilk");
        if (!threadShader || !threadShader.isSupported)
        {
            Debug.LogWarning("CielMagicThread: missing or unsupported Resources/CielThread/CielSilk.shader", this);
            enabled = false;
            return;
        }
        ink = new Material(threadShader) { name = "Ciel Silk (Runtime)" };
        var child = new GameObject("Ciel Thread (Runtime)");
        child.layer = gameObject.layer;
        child.transform.SetParent(transform, false);
        line = child.AddComponent<LineRenderer>();
        line.enabled = false;
        line.sharedMaterial = ink;
        line.useWorldSpace = true;
        line.positionCount = points.Length;
        line.alignment = LineAlignment.View;
        line.textureMode = LineTextureMode.Stretch;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.loop = false;
        line.startColor = line.endColor = Color.white;
    }

    void LateUpdate()
    {
        if (!line) return;
        if (!needle || !actor || !joint || !needle.gameObject.activeInHierarchy || !joint.gameObject.activeInHierarchy)
        {
            line.enabled = false;
            return;
        }
        float dt = Time.deltaTime;
        float blend = timeReady ? 1f - Mathf.Exp(-dt * 14f) : 1f;
        timeReady = true;
        pull = Mathf.Lerp(pull, tension, blend);
        current = Color.Lerp(current, TargetColor, blend);
        phase = Mathf.Repeat(phase + dt / Mathf.Max(.15f, period), 1f);
        float t = phase * Mathf.PI * 2f;
        Vector3 start = joint.position;
        Vector3 end = needle.EyePosition;
        Vector3 right = actor.TransformVector(Vector3.right);
        Vector3 up = actor.TransformVector(Vector3.up);
        Vector3 front = actor.TransformVector(Vector3.forward);
        float size = Mathf.Max(.0001f, up.magnitude);
        // Reduce slack when the needle moves away from the hand.
        float span = Vector3.Distance(start, end) / size;
        float slack = (1f - pull) / (1f + 2f * Mathf.Max(0f, span - .35f));
        Vector3 bend = right * (bow + wave * Mathf.Cos(t))
                     - up * (drop + wave * Mathf.Sin(t))
                     + front * (.058f + wave * Mathf.Cos(t + 1f));
        points[0] = start;
        points[Steps] = end;
        for (int i = 1; i < Steps; i++)
        {
            float s = i / (float)Steps;
            float envelope = 4f * s * (1f - s);
            float curl = s * Mathf.PI * 2f - t;
            Vector3 drift = wave * (right * Mathf.Sin(curl) + front * Mathf.Cos(curl)
                          + up * (.5f * Mathf.Sin(curl + 1.4f)));
            points[i] = Vector3.Lerp(start, end, s) + (bend + drift) * (envelope * slack);
        }
        line.widthMultiplier = size * width * (1f + pull * .15f);
        line.SetPositions(points);
        ink.SetColor(Tint, current);
        ink.SetFloat(Travel, phase);
        ink.SetFloat(Pull, pull);
        line.enabled = true;
    }

    void OnDisable()
    {
        if (line) line.enabled = false;
        timeReady = false;
    }

    void OnDestroy()
    {
        if (line) Destroy(line.gameObject);
        if (ink) Destroy(ink);
    }
}

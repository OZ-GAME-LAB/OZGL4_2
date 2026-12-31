using UnityEngine;

// Attach to Ciel/NeedleRoot. The child mesh has its tip along local +Y.
[DisallowMultipleComponent]
[DefaultExecutionOrder(150)]
public sealed class CielNeedleHover : MonoBehaviour
{
    [SerializeField] Animator body;
    [SerializeField] Transform handOverride = null;
    [SerializeField] Vector3 offset = new Vector3(0.045f, 0.19f, 0.075f);
    [SerializeField] Vector3 tilt = new Vector3(14f, 0f, -38f);
    [SerializeField, Min(0f)] float bobHeight = 0.023f;
    [SerializeField, Min(0.1f)] float cycleSeconds = 2.25f;
    [SerializeField, Range(0f, 12f)] float swayDegrees = 4f;
    [SerializeField, Min(0f)] float followSeconds = 0.045f;

    [Header("Floating needle")]
    [SerializeField, Range(0f, 1f)] float inertia = .85f;
    [SerializeField, Range(0f, .15f)] float orbitRadius = .082f;
    [SerializeField, Range(0f, .4f)] float maxLag = .21f;
    [SerializeField, Range(0f, 35f)] float leanDegrees = 23f;

    [SerializeField, Range(0f, .25f)] float extraLift = .095f;

    // Keep a private hover pose. A cast can take over the visible transform later in the frame.
    Vector3 spring, velocity, previousPalm, lean;
    Quaternion orientation;
    Transform wrist, finger;
    float phase;
    bool positioned;

    public Vector3 EyePosition => transform.TransformPoint(new Vector3(0f, -0.1568f, 0f));
    public Vector3 TipPosition => transform.TransformPoint(new Vector3(0f, 0.6792f, 0f));

    void OnEnable() { positioned = false; }

    void Start()
    {
        var owner = transform.parent;
        if (!body && owner)
        {
            var actor = owner.Find("Ciel_AutoRig");
            if (actor) body = actor.GetComponentInChildren<Animator>(true);
            if (!body) body = owner.GetComponentInChildren<Animator>(true);
        }
        if (handOverride) wrist = handOverride;
        else if (body && body.avatar && body.avatar.isValid && body.isHuman)
        {
            wrist = body.GetBoneTransform(HumanBodyBones.RightHand);
            finger = body.GetBoneTransform(HumanBodyBones.RightIndexProximal);
        }
        if (!wrist || wrist.IsChildOf(transform))
        {
            Debug.LogWarning("CielNeedleHover: assign the character Animator or a right hand Transform.", this);
            enabled = false;
        }
    }

    void LateUpdate()
    {
        if (!wrist) return;
        var frame = transform.parent;
        var basis = frame ? frame.rotation : Quaternion.identity;
        float dt = Time.deltaTime;
        phase = Mathf.Repeat(phase + dt / Mathf.Max(.1f, cycleSeconds), 12f);
        float t = phase * (2f * Mathf.PI);
        var palm = finger ? Vector3.Lerp(wrist.position, finger.position, .55f) : wrist.position;
        float scale = frame ? Mathf.Max(.001f, frame.TransformVector(Vector3.up).magnitude) : 1f;
        float lag = maxLag * scale;

        // The spring follows the hand in world space, including motion of the boss root.
        bool reset = !positioned || dt > .18f || (palm - previousPalm).sqrMagnitude > 2.25f * scale * scale;
        if (reset || followSeconds <= 0f || lag <= 0f)
        {
            spring = palm;
            velocity = lean = Vector3.zero;
        }
        else if (dt > 0f)
        {
            float omega = Mathf.Clamp(1f / followSeconds, 4f, 60f);
            int count = Mathf.Max(1, Mathf.CeilToInt(dt * Mathf.Max(180f, 8f * omega)));
            float h = dt / count;
            for (int i = 0; i < count; i++)
            {
                Vector3 anchor = Vector3.Lerp(previousPalm, palm, (i + .5f) / count);
                velocity += ((anchor - spring) * (omega * omega) - velocity * (1.32f * omega)) * h;
                spring += velocity * h;
                Vector3 end = Vector3.Lerp(previousPalm, palm, (i + 1f) / count);
                Vector3 delta = spring - end;
                if (delta.sqrMagnitude > lag * lag)
                {
                    spring = end + delta.normalized * lag;
                    velocity = Vector3.ClampMagnitude(velocity, lag * omega);
                }
            }
            Vector3 drift = Quaternion.Inverse(basis) * (spring - palm) / lag;
            Vector3 torque = new Vector3(drift.z, -.32f * drift.x, -drift.x + .45f * drift.y);
            lean = Vector3.Lerp(lean, Vector3.ClampMagnitude(torque, 1f) * leanDegrees, 1f - Mathf.Exp(-dt * 19f));
        }
        previousPalm = palm;

        float wave = t + .24f * Mathf.Sin(t * 5f / 12f);
        var orbit = new Vector3(orbitRadius * Mathf.Cos(wave),
            extraLift + bobHeight * (1.32f * Mathf.Sin(wave) + .32f * Mathf.Sin(t * 7f / 4f)),
            orbitRadius * .65f * Mathf.Sin(wave + .4f));
        var hover = offset + Vector3.Lerp(Vector3.up * (bobHeight * Mathf.Sin(t)), orbit, inertia);
        var position = Vector3.Lerp(palm, spring, inertia) + (frame ? frame.TransformVector(hover) : hover);
        var sway = new Vector3(2.1f * Mathf.Sin(wave + .7f), .86f * Mathf.Cos(t * 7f / 12f),
            1.7f * Mathf.Cos(wave) + .85f * Mathf.Sin(t * 5f / 4f));
        var angles = tilt + swayDegrees * Vector3.Lerp(Vector3.forward * Mathf.Cos(t), sway, inertia) + lean * inertia;
        var desired = basis * Quaternion.Euler(angles);
        orientation = reset || inertia <= 0f ? desired : Quaternion.Slerp(orientation, desired, 1f - Mathf.Exp(-dt / (.055f * inertia)));
        transform.SetPositionAndRotation(position, orientation);
        positioned = true;
    }
}

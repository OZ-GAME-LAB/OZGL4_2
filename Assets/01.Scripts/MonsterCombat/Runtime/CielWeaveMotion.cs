using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Experimental.Animations;
using UnityEngine.Playables;

// Put this on the Animator child, never on the battle placement root.
[DisallowMultipleComponent, DefaultExecutionOrder(115)]
public sealed class CielWeaveMotion : MonoBehaviour
{
    [Header("Mixamo forecast gestures")]
    [SerializeField] AnimationClip oneHand = null;
    [SerializeField] AnimationClip twoHands = null;
    [SerializeField, Range(0f,1f)] float weight = .92f;
    [SerializeField, Range(.1f,.6f)] float releaseSeconds = .32f;
    [SerializeField, Range(.5f,1.6f)] float gestureSpeed = 1f;
    [Header("Child transform only")]
    [SerializeField] bool lockLocalPosition = true;
    [SerializeField] bool lockLocalRotation = true;

    Animator body;
    CielFirstStitch first;
    CielNeedleRain rain;
    CielVerticalStitch vertical;
    CielFinalCut last;
    Vector3 origin;
    Quaternion facing;
    bool bound;
    PlayableGraph graph;
    AnimationClipPlayable motion;
    AnimationPlayableOutput output;
    AnimationClip current;
    float time, fade, speed, start;
    int owner;
    bool sawHold, striking, warned;

#if UNITY_EDITOR
    void Reset() => AssignClips();
    [ContextMenu("Assign Weave Clips")]
    void AssignClips()
    {
        UnityEditor.Undo.RecordObject(this,"Set Ciel weave clips");
        oneHand = FindClip("standing 1H cast spell 01");
        twoHands = FindClip("Standing 2H Cast Spell 01");
        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this);
    }

    static AnimationClip FindClip(string name)
    {
        string path = "Assets/ThirdParty/Characters/Ciel/Animations/" + name + ".fbx";
        foreach (var obj in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path))
            if (obj is AnimationClip c && !c.name.StartsWith("__preview__") && c.humanMotion)
                return c;
        Debug.LogWarning("Ciel: assign the Humanoid clip manually from " + path);
        return null;
    }
#endif

    void Awake()
    {
        body = GetComponent<Animator>();
        var root = transform.parent;
        if (!body || !root || !root.GetComponentInChildren<CielNeedleHover>(true))
        {
            Debug.LogWarning("CielWeaveMotion belongs on Ciel/Ciel_AutoRig with the Animator.",this);
            enabled = false;
            return;
        }
        first = root.GetComponent<CielFirstStitch>();
        rain = root.GetComponent<CielNeedleRain>();
        vertical = root.GetComponent<CielVerticalStitch>();
        last = root.GetComponent<CielFinalCut>();
        origin = transform.localPosition;
        facing = transform.localRotation;
        bound = true;
    }

    // Consume clip root deltas here. Placement, facing and movement belong to the parent.
    void OnAnimatorMove()
    {
        if (!bound) return;
        if (!lockLocalPosition) transform.position += body.deltaPosition;
        if (!lockLocalRotation) transform.rotation *= body.deltaRotation;
        Align();
    }

    void Align()
    {
        if (!bound) return;
        if (lockLocalPosition) transform.localPosition = origin;
        if (lockLocalRotation) transform.localRotation = facing;
    }

    // In particular cover graph changes and frames without an Animator evaluation.
    void LateUpdate() => Align();

    int Active(out bool ready)
    {
        if (first && first.IsPlaying) { ready = first.IsReady; return 1; }
        if (rain && rain.IsPlaying) { ready = rain.IsReady; return 2; }
        if (vertical && vertical.IsPlaying) { ready = vertical.IsReady; return 3; }
        if (last && last.IsPlaying) { ready = last.IsReady; return 4; }
        ready = false;
        return 0;
    }

    void Begin(int pattern)
    {
        owner = pattern;
        sawHold = striking = false;
        time = fade = 0;
        current = pattern == 1 || pattern == 3 ? oneHand : twoHands;
        if (!current || !current.humanMotion || !body.isHuman)
        {
            if (!warned) Debug.LogWarning("Ciel: check One Hand, Two Hands and the Humanoid Avatar.",this);
            warned = true;
            return;
        }
        // Trim the idle lead-in, play the preparation, fade before the separate strike.
        start = pattern == 1 ? .04f : pattern == 2 ? .02f : pattern == 3 ? .12f : .08f;
        speed = pattern == 1 ? 1.23f : pattern == 2 ? 1.12f : pattern == 3 ? .98f : 1.05f;
        graph = PlayableGraph.Create("Ciel thread gesture");
        motion = AnimationClipPlayable.Create(graph,current);
        motion.SetSpeed(0);
        motion.SetApplyFootIK(false);
        output = AnimationPlayableOutput.Create(graph,"Thread gesture",body);
        output.SetAnimationStreamSource(AnimationStreamSource.PreviousInputs);
        output.SetSortingOrder(475);
        output.SetSourcePlayable(motion);
        output.SetWeight(0);
        graph.Play();
    }

    void Update()
    {
        int active = Active(out bool ready);
        if (active != owner)
        {
            StopGesture();
            owner = 0;
            if (active != 0) Begin(active);
        }
        if (active == 0) return;
        // All four existing components go Forecast -> Hold -> Attack.
        // Never restart the preparation while the actual attack is playing.
        if (ready) sawHold = true;
        else if (sawHold) striking = true;
        if (!graph.IsValid()) return;
        if (striking || !current || !body.isActiveAndEnabled)
        {
            StopGesture();
            return;
        }
        float dt = Time.deltaTime;
        time += dt;
        if (ready || time > 1.15f) fade += dt;
        float blend = Mathf.SmoothStep(0,1,time/.14f) *
            (1-Mathf.SmoothStep(0,1,fade/Mathf.Max(.05f,releaseSeconds)));
        motion.SetTime(Mathf.Min(current.length*.96f,current.length*start+time*speed*gestureSpeed));
        output.SetWeight(weight*blend);
        if (fade >= releaseSeconds) StopGesture();
    }

    void StopGesture()
    {
        if (!graph.IsValid()) return;
        output.SetWeight(0);
        graph.Destroy();
    }

    void OnDisable()
    {
        StopGesture();
        owner = 0;
        Align();
    }
}

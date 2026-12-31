using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Experimental.Animations;
using UnityEngine.Playables;

[DisallowMultipleComponent, DefaultExecutionOrder(110)]
public sealed class CielCastGesture : MonoBehaviour
{
    [SerializeField] Animator body = null;
    [SerializeField] AnimationClip attackClip = null;
    [SerializeField, Min(.5f)] float attackSeconds = 1.45f;
    [SerializeField, Range(.15f,.75f)] float releasePoint = .37f;
    PlayableGraph graph;
    AnimationClipPlayable motion;
    AnimationPlayableOutput output;
    float elapsed;
    bool running;
    internal float Duration { get; private set; }
    internal float NeedleDelay { get; private set; }

#if UNITY_EDITOR
    [ContextMenu("Assign Mixamo Attack 01")]
    void AssignClip()
    {
        const string path = "Assets/ThirdParty/Characters/Ciel/Animations/Standing 1H Magic Attack 01.fbx";
        foreach (var asset in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path))
        {
            if (!(asset is AnimationClip clip) || clip.name.StartsWith("__preview__")) continue;
            UnityEditor.Undo.RecordObject(this, "Set Ciel attack clip");
            attackClip = clip;
            UnityEditor.EditorUtility.SetDirty(this);
            UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this);
            return;
        }
        Debug.LogWarning("Assign Attack Clip manually from " + path, this);
    }
    void Reset() => AssignClip();
#endif

    internal void Begin(float needleSeconds)
    {
        Restore();
        Duration = needleSeconds;
        NeedleDelay = 0;
        if (!body) body = GetComponentInChildren<Animator>(true);
        if (!isActiveAndEnabled || !body || !body.isActiveAndEnabled || !body.isHuman ||
            !attackClip || !attackClip.humanMotion || attackClip.legacy)
        {
            Debug.LogWarning("Ciel: assign a Humanoid Attack Clip and active Humanoid Animator. Playing needle only.",this);
            return;
        }
        if (graph.IsValid() && motion.GetAnimationClip() != attackClip) graph.Destroy();
        if (!graph.IsValid())
        {
            graph = PlayableGraph.Create("Ciel Mixamo Attack");
            motion = AnimationClipPlayable.Create(graph,attackClip);
            motion.SetApplyFootIK(false);
            motion.SetSpeed(0);
            output = AnimationPlayableOutput.Create(graph,"Full body",body);
            output.SetAnimationStreamSource(AnimationStreamSource.PreviousInputs);
            output.SetSortingOrder(500);
            output.SetSourcePlayable(motion);
            output.SetWeight(0);
            graph.Play();
        }
        Duration = Mathf.Max(attackSeconds,needleSeconds);
        NeedleDelay = Mathf.Clamp(Duration*releasePoint - .26f*needleSeconds,0,Duration-needleSeconds);
        elapsed = 0;
        running = true;
    }

    void Update()
    {
        if (!running || !graph.IsValid()) return;
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / Duration);
        motion.SetTime(t * attackClip.length);
        output.SetWeight(Mathf.SmoothStep(0,1,Mathf.Min(t/.13f,(1-t)/.22f)));
        if (t >= 1) Restore();
    }

    internal void Restore()
    {
        running = false;
        if (graph.IsValid()) output.SetWeight(0);
    }
    void OnDisable()
    {
        Restore();
        if (graph.IsValid()) graph.Destroy();
    }
}

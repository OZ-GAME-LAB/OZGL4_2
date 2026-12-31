using System.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

[RequireComponent(typeof(CielCombatBridge)), DisallowMultipleComponent]
public sealed class CielQuarterViewDemo : MonoBehaviour
{
    public GameObject playerPrefab;
    public AnimationClip idle, hit;
    public Camera shot;
    public bool repeat;
    public Vector3 playerPosition = new Vector3(-2.15f,0,-1.45f);
    public Vector3 bossPosition = new Vector3(2.15f,0,1.45f);
    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    AnimationClipPlayable resting, hurt;
    GameObject stage;
    Transform target;
    CielCombatBridge bridge;
    float sinceHit = 100;
    int contacts;

    IEnumerator Start()
    {
        if (!playerPrefab || !idle || !hit || !shot)
        {
            Debug.LogError("Ciel demo references missing.",this);
            yield break;
        }
        bridge = GetComponent<CielCombatBridge>();
        var phase = GetComponent<CielPhaseTwo>();
        var intro = GetComponent<CielEntrance>();
        transform.SetPositionAndRotation(bossPosition,Quaternion.LookRotation(playerPosition-bossPosition));
        Vector3 focus = (playerPosition+bossPosition)*.5f+Vector3.up*1.02f;
        shot.transform.position = focus+new Vector3(0,8,-11);
        shot.transform.LookAt(focus);
        shot.orthographic = true;
        shot.orthographicSize = Mathf.Max(3.45f,4.45f/shot.aspect);

        stage = new GameObject("Player | Visual preview only");
        stage.SetActive(false);
        stage.transform.SetPositionAndRotation(playerPosition,Quaternion.LookRotation(bossPosition-playerPosition));
        GameObject model = Instantiate(playerPrefab,stage.transform,false);
        model.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
        var animator = model.GetComponent<Animator>();
        foreach (var script in model.GetComponentsInChildren<MonoBehaviour>(true))
            if (script) Destroy(script);
        foreach (var c in model.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        foreach (var b in model.GetComponentsInChildren<Rigidbody>(true)) b.isKinematic = true;
        foreach (var audioSource in model.GetComponentsInChildren<AudioSource>(true)) audioSource.enabled = false;
        foreach (var other in model.GetComponentsInChildren<Animator>(true)) other.enabled = other==animator;
        // Destroy deferred scripts before the visual clone can run Awake.
        yield return null;
        if (!animator || !animator.avatar || !animator.avatar.isHuman)
        {
            Debug.LogError("Player needs a Humanoid avatar.",this);
            yield break;
        }
        animator.runtimeAnimatorController = null;
        animator.fireEvents = false;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        model.SetActive(true);
        stage.SetActive(true);
        graph = PlayableGraph.Create("Ciel player preview");
        mixer = AnimationMixerPlayable.Create(graph,2);
        resting = AnimationClipPlayable.Create(graph,idle);
        hurt = AnimationClipPlayable.Create(graph,hit);
        graph.Connect(resting,0,mixer,0);
        graph.Connect(hurt,0,mixer,1);
        mixer.SetInputWeight(0,1);
        AnimationPlayableOutput.Create(graph,"Player",animator).SetSourcePlayable(mixer);
        graph.Play();
        graph.Evaluate(0);
        target = new GameObject("Chest target").transform;
        target.SetParent(stage.transform,false);
        Transform chest = animator.GetBoneTransform(HumanBodyBones.Chest);
        target.position = playerPosition+Vector3.up*(chest ? chest.position.y-playerPosition.y : 1.1f);
        while (intro && intro.IsPlaying) yield return null;
        do
        {
            if (phase.IsPhaseTwo) phase.ResetPhaseOne();
            for (int i=0;i<4;i++)
            {
                if (i==2) yield return phase.PlayAndWait();
                yield return new WaitForSeconds(.45f);
                contacts = 0;
                var id = (CielCombatBridge.Pattern)i;
                yield return bridge.PlayAttack(id,target,Hit);
                if (contacts!=1)
                {
                    Debug.LogError($"Ciel {id} expected one impact, received {contacts}.",this);
                    yield break;
                }
                Debug.Log($"Ciel {id} | 1 impact",this);
            }
            yield return new WaitForSeconds(1.5f);
        } while (repeat);
    }

    void Hit()
    {
        contacts++;
        sinceHit = 0;
        hurt.SetTime(0);
        hurt.SetDone(false);
        Blend(1);
    }

    void Blend(float weight)
    {
        mixer.SetInputWeight(0,1-weight);
        mixer.SetInputWeight(1,weight);
    }

    void Update()
    {
        if (!graph.IsValid()) return;
        sinceHit += Time.deltaTime;
        if (resting.GetTime()>=idle.length) resting.SetTime(0);
        Blend(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(hit.length*.63f,hit.length,sinceHit)));
    }

    void OnDisable()
    {
        StopAllCoroutines();
        if (bridge) bridge.Cancel();
        if (graph.IsValid()) graph.Destroy();
        if (stage) Destroy(stage);
    }
}

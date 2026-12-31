using System.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using OZGL4.Monsters;

[DisallowMultipleComponent]
public sealed class CielUnitTrial : MonoBehaviour
{
    public MonsterUnit unit;
    public GameObject playerPrefab;
    public AnimationClip idle,hit;
    public Vector3 bossPosition,playerPosition;
    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    AnimationClipPlayable resting,hurt;
    GameObject stage;
    Transform target;
    CielCombatBridge bridge;
    MonsterAppearance view;
    CielPhaseTwo phase;
    float sinceHit=100;
    int contacts,dummyHp=100;
    bool busy=true,paused;
    string status="시엘 등장 중";

    IEnumerator Start()
    {
        var shot=GetComponent<Camera>();
        if(!unit || !shot || !playerPrefab || !idle || !hit) yield break;
        view=unit.GetComponent<MonsterAppearance>();
        bridge=unit.GetComponentInChildren<CielCombatBridge>();
        phase=bridge.GetComponent<CielPhaseTwo>();
        var intro=bridge.GetComponent<CielEntrance>();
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

        if(intro) yield return intro.PlayAndWait();
        status="행동을 선택하세요";
        busy=false;
    }

    void OnGUI()
    {
        if(!unit || !phase) return;
        float w=Mathf.Min(Screen.width-16,570);
        GUILayout.BeginArea(new Rect(8,8,w,148),GUI.skin.box);
        GUILayout.Label("시엘   HP "+unit.CurrentHp+" / "+unit.MaxHp+"     "+(phase.IsPhaseTwo?"2":"1")+"페이즈     연습 대상 HP "+dummyHp+" / 100");
        GUILayout.Label(status);
        bool previous=GUI.enabled;
        GUI.enabled=previous && !busy && !unit.IsDead;
        GUILayout.BeginHorizontal();
        if(GUILayout.Button(phase.IsPhaseTwo?"수직 봉합":"첫 봉합",GUILayout.Height(32))) StartCoroutine(Act(0));
        if(GUILayout.Button(phase.IsPhaseTwo?"최후의 재단":"바늘비",GUILayout.Height(32))) StartCoroutine(Act(1));
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if(GUILayout.Button("시엘 HP -25",GUILayout.Height(32))) StartCoroutine(Act(2));
        if(GUILayout.Button("시엘 쓰러뜨리기",GUILayout.Height(32))) StartCoroutine(Act(3));
        if(GUILayout.Button("대상 회복",GUILayout.Height(32))) dummyHp=100;
        GUILayout.EndHorizontal();
        GUI.enabled=previous;
        GUILayout.EndArea();
    }

    IEnumerator Act(int button)
    {
        if(busy || unit.IsDead) yield break;
        busy=true;
        try
        {
            if(button>=2)
            {
                unit.TakeDamage(button==2?25:unit.CurrentHp);
                status=unit.IsDead?"시엘 사망  ·  다시 시작하려면 Play 재실행":"시엘 피격";
                if(unit.IsDead) yield break;
                yield return new WaitForSeconds(.85f);
                if(unit.CurrentHp*2<=unit.MaxHp && !phase.IsPhaseTwo)
                {
                    status="2페이즈 전환 중";
                    yield return phase.PlayAndWait();
                    if(!phase.IsPhaseTwo) { status="전환 실패 · Console 확인"; yield break; }
                }
                status="행동을 선택하세요";
                yield break;
            }
            if(dummyHp<=0) { status="대상 회복을 눌러주세요"; yield break; }
            var pattern=(CielCombatBridge.Pattern)(button+(phase.IsPhaseTwo?2:0));
            contacts=0;
            status=pattern+" 재생 중";
            // Only in the trial. The shared manual graph otherwise overwrites Ciel's animated pose.
            paused=view.enabled;
            if(paused) view.enabled=false;
            yield return bridge.PlayAttack(pattern,target,Hit);
            status=pattern+"  ·  적중 "+contacts+"회";
            if(contacts!=1) Debug.LogError(status,this);
        }
        finally
        {
            if(paused && view) view.enabled=true;
            paused=false;
            busy=false;
        }
    }

    void Hit()
    {
        contacts++;
        dummyHp=Mathf.Max(0,dummyHp-unit.AttackDamage);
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
        if (view && paused) view.enabled=true;
        if (graph.IsValid()) graph.Destroy();
        if (stage) Destroy(stage);
    }
}

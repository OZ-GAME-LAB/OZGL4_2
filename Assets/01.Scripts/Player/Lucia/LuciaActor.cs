using UnityEngine;

// 전투 판정과 가방은 기존 플레이어가 맡고, 4번 프리팹에는 연출만 둔다.
[RequireComponent(typeof(LuciaMagic), typeof(LuciaMovement))]
public sealed class LuciaActor : MonoBehaviour
{
    public const int Number = 4;
    public static LuciaActor Model => Resources.Load<LuciaActor>("Lucia04");

    PlayerAnimation host;
    Animator actor;
    LuciaMagic magic;
    LuciaMovement movement;
    PlayerModelVisibility visibility;

    internal static void Select(PlayerStatus player, LuciaActor model)
    {
        if (!player) return;
        var current = player.GetComponentInChildren<LuciaActor>(true);
        if (!model)
        {
            if (current && current.gameObject.activeSelf) current.Restore();
            return;
        }
        if (current && current.gameObject.activeSelf) return;

        var original = player.GetComponent<Animator>();
        var previous = new PlayerModelVisibility(player, current);

        if (!current)
        {
            current = Instantiate(model, player.transform, false);
            // 발자국과 검의 사거리는 검수한 모델의 월드 크기를 기준으로 한다.
            current.transform.localScale = model.transform.localScale / player.transform.lossyScale.x;
            current.movement = current.GetComponent<LuciaMovement>();
        }
        current.host = player.GetComponent<PlayerAnimation>();
        current.actor = current.GetComponent<Animator>();
        current.magic = current.GetComponent<LuciaMagic>();
        current.visibility = previous;
        previous.Hide();
        original.enabled = false;
        current.gameObject.SetActive(true);
        current.host.SetVisualAnimator(current.actor);
    }

    void Restore()
    {
        gameObject.SetActive(false);
        var original = host.GetComponent<Animator>();
        original.enabled = true;
        host.SetVisualAnimator(original);
        visibility.Restore();
    }

    // 전투 층을 바꾸면 이전 지형은 비활성화되고 새 지형이 생성된다.
    internal void BeginCombo(PlayerCombo combo)
    {
        magic.combo = combo;
        magic.battleTarget = combo.Point;
    }

    internal void EndCombo()
    {
        magic.combo = null;
        movement.ComboVeil(default, default, 1f);
        EndAim();
    }

    void LateUpdate()
    {
        if (movement && (!movement.ground || !movement.ground.isActiveAndEnabled))
            movement.ground = Terrain.activeTerrain;
    }

    internal void Focus(Transform enemy) => movement.Focus(host.transform, enemy);

    internal void BeginAim(Transform root, Vector3 point, Quaternion direction, AttackStyle style)
    {
        magic.battleTarget = point;
        movement.BeginAim(root, direction, style == AttackStyle.Melee);
    }

    internal bool ReturningToIdle
    {
        get
        {
            if (!actor || !actor.isActiveAndEnabled) return false;
            var state = actor.GetCurrentAnimatorStateInfo(0);
            if (!actor.IsInTransition(0)) return !state.IsName("Base Layer.Idle");
            // 공격 종료 신호를 받고 발이 돌아온 뒤의 대기 전환만 다음 동작과 겹친다.
            if (!actor.GetNextAnimatorStateInfo(0).IsName("Base Layer.Idle")) return true;
            int action = state.fullPathHash;
            if (action != ThrustState && action != BowState && action != SpellState) return true;
            return state.normalizedTime < .86f || actor.GetAnimatorTransitionInfo(0).normalizedTime < .52f;
        }
    }
    internal void EndAim() => movement.EndAim();

    public void OnAttackImpacted() => host?.OnAttackImpacted();
    public void OnAttackFinished() => host?.OnAttackFinished();
    public void OnBattleStartFinished() => host?.OnBattleStartFinished();

    // 연출에서 고른 동작이 전투와 보상의 난수 순서에 영향을 주지 않도록 분리한다.
    readonly System.Random gestures = new();
    static readonly int DiveState = Animator.StringToHash("Base Layer.AttackDive");

    static readonly int ThrustState = Animator.StringToHash("Base Layer.Attack");

    // 연기에서 나온 직후만 뒷발에 무게를 모은다. 검이 닿을 때는 이미 원속도에
    // 도달하고 명중 뒤의 잔동작은 유지한 채 사라지는 동안 속도를 회복한다.
    static readonly AnimationCurve thrustOffset = new(
        new Keyframe(.074f, 0f),
        new Keyframe(.15f, -.017f, -.33f, -.33f),
        new Keyframe(.224f, -.046f, -.48f, -.48f),
        new Keyframe(.321f, -.087f, -.26f, -.26f),
        new Keyframe(.384f, -.097f),
        new Keyframe(.436f, -.097f, .095f, .095f),
        new Keyframe(.469f, -.096f),
        new Keyframe(.573f, -.118f, -.16f, -.16f),
        new Keyframe(.663f, -.122f),
        new Keyframe(.819f, -.080f, .32f, .32f),
        new Keyframe(.961f, -.054f));
    // 원본의 팔이 두 프레임 안에 펴진다. 어깨 회전을 앞당겨 낙하 구간을 넓히고 명중 시각은 유지한다.
    static readonly AnimationCurve diveOffset = new(
        new Keyframe(.183f, 0f),
        new Keyframe(.243f, -.007f),
        new Keyframe(.33f, .017f, .35f, .35f),
        new Keyframe(.372f, .025f),
        new Keyframe(.418f, .014f, -.415f, -.415f),
        new Keyframe(.451f, 0f, -.36f, -.36f),
        new Keyframe(.552f, -.033f, -.34f, -.34f),
        new Keyframe(.671f, -.06f),
        new Keyframe(.751f, -.047f, .32f, .32f),
        new Keyframe(.909f, 0f));

    // 키는 클립 진행률과 그 구간의 속도다. 활시위를 놓거나 구슬이 날아가는 순간은 보존한다.
    static readonly int BowState = Animator.StringToHash("Base Layer.AttackRanged");
    static readonly int SpellState = Animator.StringToHash("Base Layer.AttackMagic");
    // 왼발에 무게를 옮기는 구간을 넓히고 활을 들어 올릴 때 속도를 회복한다.
    // 찌르기처럼 누적 시간 차로 계산해 낮은 프레임에서도 무릎을 굽히는 순간과
    // 시위가 풀리는 순서를 유지한다. 명중 이후에는 원래 호흡을 따른다.
    static readonly AnimationCurve drawOffset = new(
        new Keyframe(0, 0, -.55f, -.55f),
        new Keyframe(.113f, -.0606f, -.51f, -.51f),
        new Keyframe(.168f, -.0869f, -.352f, -.352f),
        new Keyframe(.19f, -.0923f, .028f, .028f),
        new Keyframe(.271f, -.059f, .58f, .58f),
        new Keyframe(.329f, -.026f, .48f, .48f),
        new Keyframe(.409f, -.0155f, .019f, .019f),
        new Keyframe(.504f, -.0092f, .093f, .093f),
        new Keyframe(.59f, -.0045f),
        new Keyframe(.727f, -.0104f, -.111f, -.111f),
        new Keyframe(.826f, -.0167f, .026f, .026f),
        new Keyframe(.957f, -.0092f));
    static readonly AnimationCurve spellPace = new(
        new(0, 1), new(.22f, .937f), new(.389f, 1.068f), new(.552f, 1),
        new(.716f, .86f), new(.854f, 1.065f), new(.935f, 1));

    static readonly int EnterState = Animator.StringToHash("BattleStart");
    static readonly int HitState = Animator.StringToHash("Hit");
    static readonly int BlockState = Animator.StringToHash("GuardHit");
    static readonly int BreakState = Animator.StringToHash("GuardBreak");
    static readonly AnimationCurve openPace = new(
        new(0,1), new(.16f,.76f), new(.42f,.87f), new(.70f,.70f), new(.90f,1));
    static readonly AnimationCurve hurtPace = new(
        new(0,1), new(.19f,1), new(.398f,.64f), new(.63f,.55f), new(.82f,.83f), new(.91f,1));
    static readonly AnimationCurve bracePace = new(
        new(0,1), new(.24f,1), new(.49f,.78f), new(.72f,.77f), new(.9f,1));
    static readonly AnimationCurve gesturePace = new(
        new(0,1), new(.27f,.87f), new(.50f,.98f), new(.74f,.76f), new(.92f,1));

    AnimationCurve tempo;
    float baseSpeed, duration, offset;

    void Update()
    {
        if (host && host.Combo) return;
        if (!actor || !actor.isActiveAndEnabled)
        {
            ResetTempo();
            return;
        }
        // 회전 클립과 대기 자세를 오래 섞으면 골반이 반대 방향으로 꺾인다.
        // 전환은 짧게 유지하고 첫 프레임부터 다음 클립의 속도 곡선을 따른다.
        bool entering = actor.IsInTransition(0);
        var state = entering ? actor.GetNextAnimatorStateInfo(0) : actor.GetCurrentAnimatorStateInfo(0);
        if (entering && state.fullPathHash != BowState)
        {
            ResetTempo();
            return;
        }
        var curve = TempoFor(state);
        if (tempo != curve) ResetTempo();
        if (curve == null) return;

        if (tempo == null)
        {
            if (actor.runtimeAnimatorController is AnimatorOverrideController || state.length <= 0f || actor.speed <= 0f) return;
            tempo = curve;
            baseSpeed = actor.speed;
            // 이후 state.length에는 매 프레임 바꾼 배속이 반영되므로 처음 길이만 쓴다.
            duration = state.length;
        }
        float speed = host && host.TravelRate > 1f && (curve == thrustOffset || curve == diveOffset ||
            curve == drawOffset || curve == spellPace) ? host.AttackRate(LuciaMagic.TimeToRelease(state)) : 1f;
        if (curve != thrustOffset && curve != diveOffset && curve != drawOffset)
        {
            actor.speed = baseSpeed * curve.Evaluate(state.normalizedTime) * speed;
            return;
        }
        // 이번 프레임이 지나는 구간의 평균 배속을 써서 타격 시점을 유지한다.
        float dt = Time.deltaTime / duration;
        if (dt < .000001f) return;
        float next = curve.Evaluate(state.normalizedTime - offset + dt * speed);
        actor.speed = baseSpeed * (speed + (next - offset) / dt);
        offset = next;
    }

    static AnimationCurve TempoFor(AnimatorStateInfo state)
    {
        int path = state.fullPathHash;
        if (path == ThrustState) return thrustOffset;
        if (path == DiveState) return diveOffset;
        if (path == BowState) return drawOffset;
        if (path == SpellState) return spellPace;

        int action = state.shortNameHash;
        if (action == EnterState) return openPace;
        if (action == HitState || action == BreakState) return hurtPace;
        if (action == BlockState) return bracePace;
        return IsBuff(state) ? gesturePace : null;
    }

    void ResetTempo()
    {
        if (tempo != null && actor) actor.speed = baseSpeed;
        tempo = null;
        offset = 0f;
    }

    void OnDisable() => ResetTempo();

    [SerializeField, Tooltip("켜면 근접 공격 두 번에 찌르기와 내려찍기가 한 번씩 나옵니다.")]
    bool enableDive = false;
    bool? firstDive, nextDive;

    // 타격점 계산과 실제 재생에서 같은 동작을 사용한다. 순서는 재생할 때만 넘긴다.
    bool? PendingDive()
    {
        if (!enableDive) return null;
        if (!actor || actor.runtimeAnimatorController is AnimatorOverrideController || !actor.HasState(0, DiveState))
            return null;
        if (nextDive.HasValue) return nextDive;
        firstDive ??= gestures.Next(2) == 1;
        return firstDive;
    }

    internal bool WillDive => PendingDive() == true;

    // 전용 동작 비교 씬은 고른 클립을 그대로 재생한다.
    internal bool TryPlayDive()
    {
        var selected = PendingDive();
        if (!selected.HasValue) return false;

        // 두 번의 근접 공격마다 찌르기와 내려찍기의 순서를 섞는다.
        bool dive = selected.Value;
        firstDive = null;
        nextDive = nextDive.HasValue ? null : !dive;
        if (!dive) return false;
        actor.ResetTrigger("Attack");
        actor.CrossFadeInFixedTime(DiveState, .05f, 0, 0f);
        return true;
    }

    static readonly int[] BuffStates =
    {
        Animator.StringToHash("Base Layer.Buff"), Animator.StringToHash("Base Layer.BuffB"),
        Animator.StringToHash("Base Layer.BuffC"), Animator.StringToHash("Base Layer.BuffD")
    };
    static readonly int ShieldUseState = Animator.StringToHash("Base Layer.ShieldUse");

    internal static int ItemIndex(AnimatorStateInfo state) => state.fullPathHash == ShieldUseState
        ? BuffStates.Length : System.Array.IndexOf(BuffStates, state.fullPathHash);

    internal static bool IsBuff(AnimatorStateInfo state) => System.Array.IndexOf(BuffStates, state.fullPathHash) >= 0;

    public void PlayBuff() => PlayItemGesture(BuffStates[gestures.Next(BuffStates.Length)], .085f);
    internal void PlayShieldUse() => PlayItemGesture(ShieldUseState, .132f);

    // 가방 사용 동작은 따로 입력을 잠그지 않는다. 다음 공격은 기존 전투 흐름이 바로 이어받는다.
    void PlayItemGesture(int state, float blend)
    {
        if (!actor || !actor.isActiveAndEnabled || !actor.HasState(0, state)) return;
        var current = actor.IsInTransition(0) ? actor.GetNextAnimatorStateInfo(0) : actor.GetCurrentAnimatorStateInfo(0);
        if (current.IsName("Base Layer.Idle") || current.IsTag("ItemGesture"))
            actor.CrossFadeInFixedTime(state, blend, 0, 0f);
    }
}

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

    internal bool ReturningToIdle => actor && actor.isActiveAndEnabled &&
        (actor.IsInTransition(0) || !actor.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Idle"));

    internal void EndAim() => movement.EndAim();

    public void OnAttackImpacted() => host?.OnAttackImpacted();
    public void OnAttackFinished() => host?.OnAttackFinished();
    public void OnBattleStartFinished() => host?.OnBattleStartFinished();

    // 연출에서 고른 동작이 전투와 보상의 난수 순서에 영향을 주지 않도록 분리한다.
    readonly System.Random gestures = new();
    static readonly int DiveState = Animator.StringToHash("Base Layer.AttackDive");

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

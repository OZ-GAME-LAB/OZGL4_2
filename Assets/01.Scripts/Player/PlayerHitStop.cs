using GameLab.UI;
using UnityEngine;

// 루시아의 Update와 마검사의 LateUpdate 사이에서 이번 애니메이션 평가에만 적용한다.
[DefaultExecutionOrder(90)]
internal sealed class PlayerHitStop : MonoBehaviour
{
    const float Recovery = .245f;

    // 멈춰 둔 시간은 후속 동작에 나누어 돌려준다. 경계에 걸친 프레임은 겹치는 구간만 반영한다.
    internal static float PoseTime(float age, float duration, float lead)
    {
        if (duration <= 0 || age <= lead || age >= lead + duration + Recovery) return age;
        if (age <= lead + duration) return lead;
        float t = (age - lead - duration) / Recovery;
        return age - duration * (1 - Mathf.SmoothStep(0, 1, t));
    }

    Animator rig;
    UiRoot ui;
    float hold, elapsed, speed, applied;
    bool receiving, changed;
    int startFrame = -1;

    internal void Begin(Animator animator, UiRoot root, float duration, bool struck)
    {
        if (!animator || !animator.isActiveAndEnabled || !root || root.reduceMotion || root.IsBlocked || root.HasModal) return;
        if (startFrame == Time.frameCount && enabled && hold >= duration) return;
        Restore();
        rig = animator;
        ui = root;
        receiving = struck;
        startFrame = Time.frameCount;
        hold = duration;
        elapsed = 0;
        enabled = true;
    }

    static readonly int Attack = Animator.StringToHash("Attack");
    static readonly int Dive = Animator.StringToHash("AttackDive");
    static readonly int Hit = Animator.StringToHash("Hit");
    static readonly int Guard = Animator.StringToHash("GuardHit");
    static readonly int Break = Animator.StringToHash("GuardBreak");

    void Update()
    {
        if (!rig || !rig.isActiveAndEnabled || !ui || ui.reduceMotion || ui.HasModal || ui.IsBlocked)
        {
            enabled = false;
            return;
        }
        float dt = Time.deltaTime;
        if (dt <= 0 || Time.frameCount == startFrame) return;
        var state = rig.IsInTransition(0) ? rig.GetNextAnimatorStateInfo(0) : rig.GetCurrentAnimatorStateInfo(0);
        int id = state.shortNameHash;
        // 12/26 전찬우 · 피격 정지 대상 애니메이션 보정. AI 검토 시 사용자에게 공유.
        // if (receiving ? id != Hit && id != Guard && id != Break : id != Attack && id != Dive)
        if (receiving ? id != Hit && id != Guard && id != Break : id != Attack && id != Dive && id != BerserkerActor.HeavyState)
        {
            enabled = false;
            return;
        }

        float lead = receiving ? 1f / 30 : 0;
        if (elapsed >= lead + hold + Recovery)
        {
            enabled = false;
            return;
        }
        float before = PoseTime(elapsed, hold, lead);
        elapsed += dt;
        float advance = PoseTime(elapsed, hold, lead) - before;
        if (Mathf.Approximately(advance, dt)) return;
        speed = rig.speed;
        applied = speed * Mathf.Max(0, advance / dt);
        rig.speed = applied;
        changed = true;
    }

    void LateUpdate() => Restore();

    void Restore()
    {
        if (changed && rig && rig.speed == applied) rig.speed = speed;
        changed = false;
    }

    void OnDisable()
    {
        Restore();
        rig = null;
        ui = null;
    }
}

using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class BattleItemCue
    {
        ClockworkActor clockwork;
        void BeginWinding(BagItem first, PlayerBattlePresenter presenter)
        {
            if (!reduced && presenter && presenter.TryGetComponent<PlayerAnimation>(out var pose) && pose.Clockwork && pose.Clockwork.WindCore(this, first, route.Count))
                clockwork = pose.Clockwork;
        }

        // 화면에 남은 전류 경로를 그대로 사용한다. 배낭을 다시 탐색하거나 판정을 선행하지 않는다.
        internal bool WindNext(ClockworkActor actor)
        {
            if (!actor || reduced || !isActiveAndEnabled || Flushing || chain.Count == 0 || chainHead?.Record.Effect != EffectKey.PulseCore || entry == null)
                return false;
            var upcoming = chain.Peek();
            if (!NeedsMotion(upcoming.item, upcoming.slot) || !striker.TryClockworkAim(upcoming.slot, upcoming.item.Data.AttackStyle, out var enemy, out var at))
                return false;
            if (!routed)
                BuildPath(upcoming.leg);
            if (!actor.WindLink(this, upcoming.item, enemy, at, route.Count, upcoming.slot))
                return false;
            clockwork = actor;
            return true;
        }

        // 무기 사이의 방어구는 가방에서 처리한다. 다음 무기를 미리 소비하지 않는다.
        internal bool PassingEquipment
        {
            get
            {
                if (reduced || !isActiveAndEnabled || Flushing || chain.Count < 2 || chainHead?.Record.Effect != EffectKey.PulseCore || entry == null)
                    return false;
                var next = chain.Peek();
                return !NeedsMotion(next.item, next.slot) && HasPendingStrike;
            }
        }

        bool TraceCurrent(bool first) => clockwork && clockwork.CurrentTime(this, first ? 0 : ContactAt, BranchStart, route.Count * Leg, ref elapsed);
        bool WindDelayedWeapon()
        {
            if (!clockwork || !clockwork.ChargingLink(this))
            {
                // 방어구의 접촉 효과를 먼저 내고, 실제로 다음 무기가 맨 앞일 때만 동작을 연결한다.
                if (gesture != Gesture.Pulse && elapsed < ContactAt && !reduced && chainHead?.Record.Effect == EffectKey.PulseCore && striker && striker.RepeatsStrikes)
                    return true;
                if (chainHead?.Record.Effect != EffectKey.PulseCore || reduced || !striker || striker.IsPlayingAction || !striker.TryGetComponent<PlayerAnimation>(out var pose) || !WindNext(pose.Clockwork))
                    return false;
                TraceCurrent(gesture == Gesture.Pulse);
            }

            return true;
        }

        void ReleaseWinding()
        {
            // 첫 타격으로 코어를 확정할 때는 예측 경로만 비우고 같은 동작에서 실경로를 잇는다.
            if (gesture == Gesture.Pulse && swinging && clockwork && clockwork.Driving(this) && clockwork.Progress >= 1)
                return;
            if (clockwork)
                clockwork.DropCurrent(this);
            clockwork = null;
        }
    }
}

using System.Collections.Generic;

namespace OZGL4.BattleCore
{
    /// <summary>
    /// 전투 진행이 기본으로 가지고 있는 플레이어 쪽 상태 수신기.
    /// 지금은 강화(Boost: 플레이어 공격 피해 +Amount)만 처리한다.
    ///
    /// - 전투 안에서만 유지되는 효과라서 PlayerStatus 를 바꾸지 않고 여기서 들고 있다.
    /// - 지속 턴이 있으면 플레이어 턴이 시작될 때마다 1씩 줄고, 0 이 되면 사라진다.
    /// - 같은 상태를 다시 걸면 따로 쌓인다 (강화 3 + 강화 2 = 피해 +5).
    /// </summary>
    public sealed class PlayerBattleBuffs : IPlayerStatusReceiver, IStatusTurnListener, IPlayerDamageModifier, IStatusReset
    {
        // 걸려 있는 효과 하나 (남은 턴이 0 이하면 전투 끝까지)
        private sealed class Active
        {
            public EffectKey Key;
            public int Amount;
            public int TurnsLeft;
            public bool Timed;
        }

        private readonly List<Active> actives = new List<Active>();

        /// <summary>지금 걸려 있는 강화 수치 합 (화면 표시용)</summary>
        public int BoostTotal
        {
            get
            {
                int sum = 0;
                foreach (var a in actives)
                    if (a.Key == EffectKey.Boost) sum += a.Amount;
                return sum;
            }
        }

        public bool Accepts(EffectKey key) => key == EffectKey.Boost;

        public bool Apply(BattleStatus status, out string result)
        {
            if (status.Amount <= 0)
            {
                result = "강화 수치가 0 입니다.";
                return false;
            }
            actives.Add(new Active
            {
                Key = status.Key,
                Amount = status.Amount,
                TurnsLeft = status.Turns,
                Timed = status.HasDuration,
            });
            result = status.HasDuration
                ? $"공격 피해 +{status.Amount} ({status.Turns}턴)"
                : $"공격 피해 +{status.Amount} (전투 끝까지)";
            return true;
        }

        // 플레이어 턴 시작: 지난 턴까지 걸려 있던 효과의 남은 턴을 1 줄이고, 끝난 효과를 지운다.
        // 효과는 플레이어 턴 중에 걸리므로, 1턴 효과는 건 턴에만 적용되고 다음 턴 시작에 사라진다.
        public void OnPlayerTurnStarted(int turn)
        {
            for (int i = actives.Count - 1; i >= 0; i--)
            {
                Active a = actives[i];
                if (!a.Timed) continue;
                a.TurnsLeft--;
                if (a.TurnsLeft <= 0) actives.RemoveAt(i);
            }
        }

        // 플레이어 피해에 강화 수치를 더한다
        public int ModifyPlayerDamage(int damage) => damage > 0 ? damage + BoostTotal : damage;

        public void ClearStatuses() => actives.Clear();
    }
}

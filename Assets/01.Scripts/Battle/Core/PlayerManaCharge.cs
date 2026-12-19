using System.Collections.Generic;

namespace OZGL4.BattleCore
{
    /// <summary>
    /// 마나 충전(EffectKey.ManaCharge) 상태 수신기. "공격 대신 마나를 회복하는" 아이템용.
    ///
    /// - 걸리는 즉시 플레이어 MP 를 Amount 만큼 회복한다 (최대 MP 까지).
    /// - 지속 턴(duration)이 2 이상이면 다음 플레이어 턴부터 남은 턴 동안, 턴 시작마다 Amount 만큼 다시 회복한다.
    ///   턴 시작 회복은 MP 채우기·적의 마나 감소 뒤에 일어나므로, 마나를 깎는 몬스터를 상대로 깎인 만큼 되돌린다.
    /// - 지속 턴이 0 이하 또는 1 이면 즉시 회복만 한다.
    /// - 전투가 끝나면 남은 효과를 지운다.
    ///
    /// BattleController 가 하나 만들어 상태 중계기에 등록한다. 아이템 시트에서는 effectKey 칸에 ManaCharge,
    /// value 칸에 회복량, duration 칸에 지속 턴을 쓴다.
    /// </summary>
    public sealed class PlayerManaCharge : IPlayerStatusReceiver, IStatusTurnListener, IStatusReset
    {
        // 다음 턴들에 남은 회복 하나
        private sealed class Pending
        {
            public int Amount;    // 턴마다 회복할 MP
            public int TurnsLeft; // 남은 회복 횟수
        }

        private readonly IBattlePlayer player;
        private readonly List<Pending> pendings = new List<Pending>();

        public PlayerManaCharge(IBattlePlayer player) => this.player = player;

        /// <summary>앞으로 턴 시작마다 회복될 MP 합 (화면 표시용)</summary>
        public int PerTurnTotal
        {
            get
            {
                int sum = 0;
                foreach (var p in pendings) sum += p.Amount;
                return sum;
            }
        }

        public bool Accepts(EffectKey key) => key == EffectKey.ManaCharge;

        public bool Apply(BattleStatus status, out string result)
        {
            if (status.Amount <= 0)
            {
                result = "마나 회복량이 0 입니다.";
                return false;
            }

            // 즉시 회복
            player.RestoreMp(status.Amount);

            // 지속 턴이 2 이상이면 나머지 턴 동안 턴 시작마다 회복
            int laterTurns = status.Turns - 1;
            if (laterTurns > 0)
            {
                pendings.Add(new Pending { Amount = status.Amount, TurnsLeft = laterTurns });
                result = $"마나 +{status.Amount} (이후 {laterTurns}턴 동안 턴마다 +{status.Amount})";
            }
            else
            {
                result = $"마나 +{status.Amount}";
            }
            return true;
        }

        // 플레이어 턴 시작: 남은 회복을 적용하고 횟수를 줄인다
        public void OnPlayerTurnStarted(int turn)
        {
            for (int i = pendings.Count - 1; i >= 0; i--)
            {
                Pending p = pendings[i];
                player.RestoreMp(p.Amount);
                p.TurnsLeft--;
                if (p.TurnsLeft <= 0) pendings.RemoveAt(i);
            }
        }

        public void ClearStatuses() => pendings.Clear();
    }
}

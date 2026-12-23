using System;
using System.Collections.Generic;

namespace OZGL4.BattleCore
{
    /// <summary>
    /// 상태 효과 중계기. 아이템·무기·몬스터 행동이 건 상태(BattleStatus)를 받을 수 있는 쪽에 넘겨 준다.
    ///
    /// - 중계기는 상태의 뜻(화상이 몇 피해인지 등)을 모른다. Key 를 받겠다고 한 수신기에 그대로 넘긴다.
    /// - 수신기는 플레이어 쪽(IPlayerStatusReceiver)과 몬스터 쪽(IEnemyStatusReceiver)으로 나뉘고, 여러 개 등록할 수 있다.
    ///   같은 Key 를 받는 수신기가 여럿이면 먼저 등록한 것이 처리한다.
    /// - 수신기가 IStatusTurnListener / IPlayerDamageModifier / IStatusReset 도 구현하면
    ///   턴 시작 알림, 플레이어 피해 보정, 전투 끝 정리를 함께 받는다.
    ///
    /// BattleController 가 하나를 만들어 Statuses 로 공개한다. 다른 코드는 Controller.ApplyStatus 로 상태를 건다.
    /// </summary>
    public sealed class BattleStatusRelay
    {
        private readonly List<IPlayerStatusReceiver> playerReceivers = new List<IPlayerStatusReceiver>();
        private readonly List<IEnemyStatusReceiver> enemyReceivers = new List<IEnemyStatusReceiver>();

        /// <summary>상태가 걸림 (받는 쪽, 몬스터 slot(플레이어면 -1), 상태, 결과 문장). 연출·로그용</summary>
        public event Action<StatusTarget, int, BattleStatus, string> StatusApplied;

        // ───────────── 등록 ─────────────

        /// <summary>플레이어 쪽 수신기를 등록한다 (같은 것은 한 번만)</summary>
        public void AddPlayerReceiver(IPlayerStatusReceiver receiver)
        {
            if (receiver != null && !playerReceivers.Contains(receiver)) playerReceivers.Add(receiver);
        }

        /// <summary>몬스터 쪽 수신기를 등록한다 (같은 것은 한 번만)</summary>
        public void AddEnemyReceiver(IEnemyStatusReceiver receiver)
        {
            if (receiver != null && !enemyReceivers.Contains(receiver)) enemyReceivers.Add(receiver);
        }

        public void RemovePlayerReceiver(IPlayerStatusReceiver receiver) => playerReceivers.Remove(receiver);
        public void RemoveEnemyReceiver(IEnemyStatusReceiver receiver) => enemyReceivers.Remove(receiver);

        // ───────────── 상태 걸기 ─────────────

        /// <summary>이 상태를 받을 수 있는 수신기가 있는지. 없으면 false 와 이유</summary>
        public bool CanApply(BattleStatus status, out string reason)
        {
            if (status.Key == EffectKey.None || status.Key == EffectKey.Unknown)
            {
                reason = "상태 종류가 비어 있습니다.";
                return false;
            }
            bool found = status.Target == StatusTarget.Player
                ? FindPlayer(status.Key) != null
                : FindEnemy(status.Key) != null;
            reason = found ? "" : status.Target == StatusTarget.Player
                ? $"플레이어 쪽에서 아직 '{status.Key}' 상태를 받을 수 없습니다."
                : $"몬스터 쪽에서 아직 '{status.Key}' 상태를 받을 수 없습니다.";
            return found;
        }

        /// <summary>
        /// 상태를 건다. 몬스터 대상이면 slot 몬스터에게, 플레이어 대상이면 slot 은 무시한다.
        /// 받을 수신기가 없거나 수신기가 거절하면 false 와 이유.
        /// </summary>
        public bool Apply(BattleStatus status, int slot, out string result)
        {
            if (!CanApply(status, out result)) return false;

            bool applied;
            if (status.Target == StatusTarget.Player)
            {
                applied = FindPlayer(status.Key).Apply(status, out result);
                slot = -1;
            }
            else
            {
                applied = FindEnemy(status.Key).Apply(slot, status, out result);
            }

            if (applied) StatusApplied?.Invoke(status.Target, slot, status, result);
            return applied;
        }

        // ───────────── 전투 진행이 부르는 것 ─────────────

        /// <summary>플레이어가 주는 피해를 등록된 피해 보정(강화 등)에 차례로 통과시킨 뒤 영구 강화의 직격 피해 비율을 더한다</summary>
        public int ModifyPlayerDamage(int damage)
        {
            foreach (var receiver in AllReceivers())
                if (receiver is IPlayerDamageModifier modifier) damage = modifier.ModifyPlayerDamage(damage);
            return Math.Max(0, OZGL4.Growth.RunGrowth.BoostDamage(damage));
        }

        /// <summary>플레이어 턴 시작을 턴 알림을 원하는 수신기에 전한다</summary>
        public void NotifyPlayerTurnStarted(int turn)
        {
            foreach (var receiver in AllReceivers())
                if (receiver is IStatusTurnListener listener) listener.OnPlayerTurnStarted(turn);
        }

        /// <summary>전투가 끝남: 정리를 원하는 수신기의 상태를 모두 지운다</summary>
        public void ClearAll()
        {
            foreach (var receiver in AllReceivers())
                if (receiver is IStatusReset reset) reset.ClearStatuses();
        }

        // ───────────── 내부 ─────────────

        private IPlayerStatusReceiver FindPlayer(EffectKey key) => playerReceivers.Find(r => r.Accepts(key));
        private IEnemyStatusReceiver FindEnemy(EffectKey key) => enemyReceivers.Find(r => r.Accepts(key));

        // 등록된 수신기 전체 (같은 객체가 양쪽에 등록됐으면 한 번만)
        private IEnumerable<object> AllReceivers()
        {
            var seen = new HashSet<object>();
            foreach (var r in playerReceivers) if (seen.Add(r)) yield return r;
            foreach (var r in enemyReceivers) if (seen.Add(r)) yield return r;
        }
    }
}

using System;
using System.Collections.Generic;

namespace OZGL4.BattleCore
{
    /// <summary>
    /// 단순 적 규칙. 적 턴에 살아 있는 몬스터가 slot 순서대로 공격력만큼 플레이어를 때린다.
    /// 몬스터 데이터(행동 시트)가 없거나 가상의 적과 싸울 때 쓴다.
    ///
    /// 몬스터 상태 수신기(IEnemyStatusReceiver)의 예시 구현도 겸한다.
    /// - 화상(Burn): 적 턴이 시작될 때 Amount 피해, 지속 턴 1 감소
    /// - 약화(Weaken): 공격력 Amount 감소 (최소 0), 적 턴이 끝날 때 지속 턴 1 감소
    /// - 같은 상태를 다시 걸면 수치는 더하고 지속 턴은 긴 쪽을 따른다
    /// </summary>
    public sealed class SimpleEnemySide : IEnemySide, IEnemyStatusReceiver, IStatusReset
    {
        // 몬스터 한 마리에 걸린 상태 하나 (Turns 가 0 이하면 전투 끝까지)
        private sealed class Effect
        {
            public int Amount;
            public int Turns;
        }

        private readonly IBattlePlayer player;
        private readonly List<EnemySpec> specs;
        private readonly int[] hp;
        private readonly Dictionary<EffectKey, Effect>[] effects; // 목록 위치별 상태 (Key → 상태)
        private int cursor;          // 적 턴에서 다음에 행동할 위치
        private bool enemyTurn;

        public event Action<string> Log;

        public SimpleEnemySide(BattleSetup setup, IBattlePlayer player)
        {
            this.player = player;
            specs = new List<EnemySpec>(setup.Enemies);
            hp = new int[specs.Count];
            for (int i = 0; i < specs.Count; i++) hp[i] = specs[i].MaxHp;
            effects = new Dictionary<EffectKey, Effect>[specs.Count];
            for (int i = 0; i < specs.Count; i++) effects[i] = new Dictionary<EffectKey, Effect>();
        }

        public int ForcedTarget => -1;
        // 12/21 전찬우 · 단순 전투는 도발 없음 · AI 검토 시 사용자에게 공유
        public bool IsTaunting(int slot) => false;

        public int PendingDamage
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < specs.Count; i++)
                    if (hp[i] > 0) sum += AttackOf(i);
                return Math.Max(0, sum - player.CurrentBlock);
            }
        }

        public int GetHp(int slot)
        {
            int i = Index(slot);
            return i >= 0 ? hp[i] : 0;
        }

        public string GetIntent(int slot)
        {
            int i = Index(slot);
            return i >= 0 && hp[i] > 0 ? $"Attack {AttackOf(i)}" : "";
        }

        public int Hit(int slot, int damage)
        {
            int i = Index(slot);
            if (i < 0 || hp[i] == 0 || damage <= 0) return 0;

            int applied = Math.Min(hp[i], damage);
            hp[i] -= applied;
            if (hp[i] == 0) Log?.Invoke($"{specs[i].Name} 쓰러짐");
            return applied;
        }

        public bool NotifyPlayerAction() => false;

        public void BeginEnemyTurn(bool usedGuard)
        {
            enemyTurn = true;
            cursor = 0;
            TickBurn();
        }

        public bool TryPlayNext(out EnemyTurnStep step)
        {
            step = default;
            if (!enemyTurn) return false;

            while (cursor < specs.Count)
            {
                int i = cursor++;
                if (hp[i] == 0) continue;
                if (player.IsDead) break;

                int before = player.CurrentHp;
                player.TakeDamage(AttackOf(i));
                step = new EnemyTurnStep(specs[i].Slot, "Attack", before - player.CurrentHp);
                return true;
            }

            enemyTurn = false;
            Expire(EffectKey.Weaken); // 적 턴이 끝나면 약화 지속 턴 1 감소
            return false;
        }

        public void OnPlayerTurnStarted() { }

        public void Dispose() { }

        // ───────────── 상태 수신 (IEnemyStatusReceiver) ─────────────

        public bool Accepts(EffectKey key) => key == EffectKey.Burn || key == EffectKey.Weaken;

        public bool Apply(int slot, BattleStatus status, out string result)
        {
            int i = Index(slot);
            if (i < 0 || hp[i] == 0 || status.Amount <= 0)
            {
                result = "상태를 걸 수 없습니다.";
                return false;
            }

            // 같은 상태가 이미 있으면 수치를 더하고 지속 턴은 긴 쪽 (0 이하 = 끝까지는 가장 긴 것으로 본다)
            if (effects[i].TryGetValue(status.Key, out Effect current))
            {
                current.Amount += status.Amount;
                current.Turns = current.Turns <= 0 || status.Turns <= 0 ? 0 : Math.Max(current.Turns, status.Turns);
            }
            else
            {
                effects[i][status.Key] = new Effect { Amount = status.Amount, Turns = status.Turns };
            }

            result = status.Key == EffectKey.Burn ? $"화상 {status.Amount}" : $"공격력 -{status.Amount}";
            return true;
        }

        public void ClearStatuses()
        {
            foreach (var list in effects) list.Clear();
        }

        // ───────────── 내부 ─────────────

        // 약화를 반영한 공격력
        private int AttackOf(int i)
        {
            int weaken = effects[i].TryGetValue(EffectKey.Weaken, out Effect e) ? e.Amount : 0;
            return Math.Max(0, specs[i].Attack - weaken);
        }

        // 적 턴 시작: 화상이 걸린 몬스터가 피해를 받고, 화상 지속 턴이 1 줄어든다
        private void TickBurn()
        {
            for (int i = 0; i < specs.Count; i++)
            {
                if (hp[i] == 0 || !effects[i].TryGetValue(EffectKey.Burn, out Effect burn)) continue;
                int applied = Math.Min(hp[i], burn.Amount);
                hp[i] -= applied;
                Log?.Invoke($"{specs[i].Name} 화상 피해 {applied}");
                if (hp[i] == 0) Log?.Invoke($"{specs[i].Name} 쓰러짐");
            }
            Expire(EffectKey.Burn);
        }

        // key 상태의 지속 턴을 1 줄이고, 끝난 것은 지운다 (전투 끝까지 가는 상태는 그대로)
        private void Expire(EffectKey key)
        {
            foreach (var list in effects)
            {
                if (!list.TryGetValue(key, out Effect e) || e.Turns <= 0) continue;
                e.Turns--;
                if (e.Turns <= 0) list.Remove(key);
            }
        }

        // slot 번호 → 목록 위치. 없으면 -1
        private int Index(int slot) => specs.FindIndex(s => s.Slot == slot);
    }
}

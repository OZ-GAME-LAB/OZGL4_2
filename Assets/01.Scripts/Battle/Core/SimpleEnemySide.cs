using System;
using System.Collections.Generic;

namespace OZGL4.BattleCore
{
    /// <summary>
    /// 단순 적 규칙. 적 턴에 살아 있는 몬스터가 slot 순서대로 공격력만큼 플레이어를 때린다.
    /// 몬스터 데이터(행동 시트)가 없거나 가상의 적과 싸울 때 쓴다.
    /// </summary>
    public sealed class SimpleEnemySide : IEnemySide
    {
        private readonly IBattlePlayer player;
        private readonly List<EnemySpec> specs;
        private readonly int[] hp;
        private int cursor;          // 적 턴에서 다음에 행동할 위치
        private bool enemyTurn;

        public event Action<string> Log;

        public SimpleEnemySide(BattleSetup setup, IBattlePlayer player)
        {
            this.player = player;
            specs = new List<EnemySpec>(setup.Enemies);
            hp = new int[specs.Count];
            for (int i = 0; i < specs.Count; i++) hp[i] = specs[i].MaxHp;
        }

        public int ForcedTarget => -1;

        public int PendingDamage
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < specs.Count; i++)
                    if (hp[i] > 0) sum += specs[i].Attack;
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
            return i >= 0 && hp[i] > 0 ? $"Attack {specs[i].Attack}" : "";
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
                player.TakeDamage(specs[i].Attack);
                step = new EnemyTurnStep(specs[i].Slot, "Attack", before - player.CurrentHp);
                return true;
            }

            enemyTurn = false;
            return false;
        }

        public void OnPlayerTurnStarted() { }

        public void Dispose() { }

        // slot 번호 → 목록 위치. 없으면 -1
        private int Index(int slot) => specs.FindIndex(s => s.Slot == slot);
    }
}

using System;
using System.Collections.Generic;

namespace OZGL4.BattleCore
{
    /// <summary>
    /// 아이템 한 번 사용의 전투 효과. BattleController.UseItem 에 넘긴다.
    /// 아이템 데이터(effectKey, value, duration)를 이 값으로 바꾸는 일은 가방 연결 쪽(BattleHudBridge)이 한다.
    /// </summary>
    public readonly struct BattleItemEffect
    {
        public readonly int ManaCost; // 쓰는 MP
        public readonly int Damage;   // 대상 적에게 주는 피해
        public readonly int Block;    // 얻는 방어도
        public readonly int Heal;     // 회복하는 HP
        public readonly int Mana;     // 회복하는 MP

        private readonly BattleStatus[] statuses;

        /// <summary>함께 거는 상태 효과 (화상, 약화, 강화 ...). 몬스터 대상 상태는 피해와 같은 대상에게 걸린다</summary>
        public IReadOnlyList<BattleStatus> Statuses => statuses ?? Array.Empty<BattleStatus>();

        /// <summary>몬스터에게 거는 상태가 있는지 (있으면 대상을 골라야 한다)</summary>
        public bool HasEnemyStatus
        {
            get
            {
                foreach (var status in Statuses)
                    if (status.Target == StatusTarget.Enemy) return true;
                return false;
            }
        }

        public BattleItemEffect(int manaCost, int damage = 0, int block = 0, int heal = 0, int mana = 0,
            params BattleStatus[] statuses)
        {
            ManaCost = manaCost;
            Damage = damage;
            Block = block;
            Heal = heal;
            Mana = mana;
            this.statuses = statuses;
        }
    }
}

using System;
using OZGL4.Monsters;

namespace OZGL4.BattleCore
{
    // 12/18 전찬우 추가 · 가방 효과와 전투 결과 중계 · AI 확인 시 사용자에게 변경 안내
    public sealed partial class BattleController
    {
        public BattlePack Pack { get; private set; }
        public void Equip(BagInventory bag,PlayerStatus actor,MonsterEncounter encounter)
        {
            if (Phase != BattlePhase.NotStarted || Pack!=null || bag==null || !actor || encounter==null)
                throw new InvalidOperationException("전투 시작 전에 가방을 한 번만 연결하세요.");
            Pack = new BattlePack(this,bag,actor,encounter);
        }

        internal void ItemDamage(int slot,int amount)
        {
            var target=GetEnemy(slot);
            if (target==null || target.IsDead) return;
            target.SetHp(enemySide.GetHp(slot));
            if (amount>0) EnemyDamaged?.Invoke(slot,amount,target.Hp);
            if (target.IsDead) EnemyDied?.Invoke(slot);
        }

        internal void ItemBlock(int value)
        {
            player.AddBlock(value);
            guardedThisTurn=true;
            PlayerGuarded?.Invoke(value);
        }

        internal void ItemHeal(int value)
        {
            int before=player.CurrentHp;
            player.Heal(value);
            PlayerHealed?.Invoke(player.CurrentHp-before);
        }

        internal void ItemComplete() => AfterPlayerAction();
    }
}

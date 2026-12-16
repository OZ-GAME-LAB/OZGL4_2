using System;
using OZGL4.Monsters;

namespace OZGL4.MonsterTest
{
    public sealed class MonsterTestReceiver : IMonsterActionReceiver
    {
        public const int MaxMana = 3, Attack = 14, BlockPerUse = 5;
        public int Hp { get; private set; } = 100;
        public int Gold { get; private set; } = 20;
        public int Mana { get; private set; } = MaxMana;
        public int Block { get; private set; }
        public int Hits { get; private set; }
        public bool Guarded { get; private set; }
        int loss;

        public void Refill()
        {
            Mana = Math.Max(0, MaxMana - loss);
            Block = loss = 0;
            Guarded = false;
        }

        public bool Spend()
        {
            if (Mana <= 0) return false;
            Mana--;
            return true;
        }

        public void Guard(int amount = BlockPerUse)
        {
            if (!Spend()) return;
            Guarded = true;
            Block += amount;
        }

        public int TakeHit(int amount)
        {
            Hits++;
            int absorbed = Math.Min(amount, Block);
            Block -= absorbed;
            int hit = Math.Min(Hp, amount - absorbed);
            Hp -= hit;
            return hit;
        }

        public void QueueManaLoss(int amount) => loss += amount;
        public int Steal(int amount)
        {
            int take = Math.Min(amount, Gold);
            Gold -= take;
            return take;
        }
        public void Refund(int amount) => Gold += amount;
    }
}

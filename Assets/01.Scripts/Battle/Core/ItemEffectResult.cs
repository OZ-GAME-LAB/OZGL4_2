namespace OZGL4.BattleCore
{
    public readonly struct ItemEffectResult
    {
        public int ManaCost { get; }
        public int Damage { get; } 
        public int Magic { get; }  
        public int Block { get; } 
        public int Heal { get; }  
        public int Mana { get; } 

        public ItemEffectResult(int manaCost, int damage, int magic, int block, int heal, int mana)
        {
            ManaCost = manaCost;
            Damage = damage;
            Magic = magic;
            Block = block;
            Heal = heal;
            Mana = mana;
        }

        public bool HasTarget
        {
            get { return Damage > 0 || Magic > 0; }
        }

        public BattleItemEffect ToBattleItemEffect()
        {
            return new BattleItemEffect(ManaCost, Damage + Magic, Block, Heal, Mana);
        }
    }

    public interface IItemEffects
    {
        bool TryGetEffect(int itemId, out ItemEffectResult result);

        bool TryGetEffect(int itemId, int bonus, out ItemEffectResult result);
    }
}

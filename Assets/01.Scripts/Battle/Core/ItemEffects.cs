using OZGL4.BattleCore;

public sealed class ItemEffects : IItemEffects
{
    private const string PhysicalDamageKey = "PhysicalDamage";
    private const string PierceKey = "Pierce";
    private const string BlockKey = "Block";
    private const string HealKey = "Heal";
    private const string ManaKey = "Mana";

    private readonly DataManager _dataManager;

    public ItemEffects(DataManager dataManager = null)
    {
        _dataManager = dataManager;
    }

    public bool TryGetEffect(int itemId, out ItemEffectResult result)
    {
        return TryGetEffect(itemId, 0, out result);
    }

    public bool TryGetEffect(int itemId, int bonus, out ItemEffectResult result)
    {
        result = default;

        DataManager dataManager = FindDataManager();
        if (dataManager == null) return false;
        if (!dataManager.TryGetRecord(itemId, out ItemRecord record)) return false;

        return TryCalculate(record, bonus, out result);
    }

    public static bool TryCalculate(ItemRecord record, int bonus, out ItemEffectResult result)
    {
        result = default;
        if (record.category == ItemCategory.Gem) return false;

        int manaCost = record.manaCost < 0 ? 0 : record.manaCost;
        int amount = record.value + bonus;
        if (amount < 0)
        {
            amount = 0;
        }

        switch (record.effectKey)
        {
            case PhysicalDamageKey:
                result = new ItemEffectResult(manaCost, amount, 0, 0, 0, 0);
                return true;
            case PierceKey:
                result = new ItemEffectResult(manaCost, 0, amount, 0, 0, 0);
                return true;
            case BlockKey:
                result = new ItemEffectResult(manaCost, 0, 0, amount, 0, 0);
                return true;
            case HealKey:
                result = new ItemEffectResult(manaCost, 0, 0, 0, amount, 0);
                return true;
            case ManaKey:
                result = new ItemEffectResult(manaCost, 0, 0, 0, 0, amount);
                return true;
            default:
                return false;
        }
    }

    public static bool IsSupported(string effectKey)
    {
        return effectKey == PhysicalDamageKey
            || effectKey == PierceKey
            || effectKey == BlockKey
            || effectKey == HealKey
            || effectKey == ManaKey;
    }

    private DataManager FindDataManager()
    {
        return _dataManager != null ? _dataManager : DataManager.Instance;
    }
}

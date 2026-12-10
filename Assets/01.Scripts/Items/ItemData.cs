using System;
using UnityEngine;

public enum ItemCategory { Weapon, Armor, Gem, Consumable }
public enum ItemTier { Low, Mid, High }

[Serializable]
public struct ItemRecord
{
    [Min(1)] public int id;
    public string displayName;
    public ItemCategory category;
    public ItemTier tier;
    [Min(0)] public int manaCost;
    public string effectKey;
    public int value;
    [Min(0)] public int duration;
    [Min(1)] public int width, height;
    [TextArea] public string description;
}

public sealed class ItemData : ScriptableObject
{
    [SerializeField] private ItemRecord data;
    public ItemRecord Data => data;

#if UNITY_EDITOR
    public void SetData(ItemRecord record) => data = record;
#endif
}

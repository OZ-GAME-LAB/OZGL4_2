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
    public string shape;

    public bool IsOccupied(int x, int y)
    {
        if (x < 0 || y < 0 || x >= width || y >= height) return false;
        if (string.IsNullOrEmpty(shape)) return true;
        long index = y * ((long)width + 1) + x;
        return index < shape.Length && shape[(int)index] == '1';
    }
}

public sealed class ItemData : ScriptableObject
{
    [SerializeField] private ItemRecord data;
    public ItemRecord Data => data;

#if UNITY_EDITOR
    public void SetData(ItemRecord record) => data = record;
#endif
}

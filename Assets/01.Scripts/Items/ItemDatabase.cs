using System.Collections.Generic;
using UnityEngine;

public sealed class ItemDatabase : ScriptableObject
{
    [SerializeField] private List<ItemData> items = new List<ItemData>();
    public IReadOnlyList<ItemData> Items => items;

    public ItemData Find(int id) => items.Find(item => item && item.Data.id == id);

#if UNITY_EDITOR
    public void Add(ItemData item) => items.Add(item);
    public bool Remove(ItemData item) => items.Remove(item);
#endif
}

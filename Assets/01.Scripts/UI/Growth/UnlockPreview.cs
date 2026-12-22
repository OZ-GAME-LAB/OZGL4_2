#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameLab.UI
{
    // F1로 시작한 통합 씬에서만 사용. 실제 가격표, 해금 기록과 분리.
    internal sealed class UnlockPreview : IItemUnlocks
    {
        readonly MemoryDraft draft;
        readonly Dictionary<int,long> fees = new();
        readonly HashSet<int> owned = new();

        internal UnlockPreview(MemoryDraft draft, InventoryLibrary library)
        {
            this.draft = draft;
            int index = 0;
            foreach (var entry in library.entries.Where(e => e.item && e.sprite &&
                e.item.Data.category == ItemCategory.Weapon && e.item.Data.id != 11001).Take(7))
            {
                int id = entry.item.Data.id;
                if (index == 0) owned.Add(id);
                fees[id] = index == 2 ? 120 : 8+4*index;
                index++;
            }
        }

        public bool IsUnlocked(int id) => !fees.ContainsKey(id) || owned.Contains(id);
        public bool TryGetPrice(int id,out long price) => fees.TryGetValue(id,out price);

        public bool TryUnlock(int id,long expectedRevision,out string reason)
        {
            reason = "재봉실이 부족해요.";
            if (IsUnlocked(id) || !TryGetPrice(id,out long cost) || !draft.SpendExample((int)cost)) return false;
            reason = null;
            return owned.Add(id);
        }
    }
}
#endif

using System;
using System.Collections.Generic;
using GameLab.UI;
using UnityEngine;

namespace OZGL4.Growth
{
    /// <summary>
    /// 강화 단계와 해금한 아이템 목록. 재봉실 지갑의 저장 칸(GrowthSave)에 JSON 한 줄로 들어간다.
    /// 강화는 순서가 바뀌어도 안전하도록 번호가 아니라 이름으로 저장한다.
    /// </summary>
    [Serializable]
    internal sealed class GrowthSave
    {
        const int CurrentVersion = 1;

        [Serializable]
        sealed class Entry
        {
            public string upgrade;
            public int rank;
        }

        [SerializeField] int version = CurrentVersion;
        [SerializeField] List<Entry> ranks = new List<Entry>();
        [SerializeField] List<int> unlocked = new List<int>();

        public bool migrated, cleared, promised, tree, dragon, arena;
        public List<string> receipts = new();
        public List<int> unread = new(), trials = new();
        public int[] counts = new int[11];

        public int Rank(MemoryUpgrade type)
        {
            string key = type.ToString();
            Entry entry = ranks.Find(e => e.upgrade == key);
            return entry == null ? 0 : entry.rank;
        }

        public void SetRank(MemoryUpgrade type, int rank)
        {
            string key = type.ToString();
            Entry entry = ranks.Find(e => e.upgrade == key);
            if (entry == null) ranks.Add(entry = new Entry { upgrade = key });
            entry.rank = rank;
        }

        public bool Owns(int itemId) => unlocked.Contains(itemId);

        public void Own(int itemId)
        {
            if (!unlocked.Contains(itemId)) unlocked.Add(itemId);
        }

        public string ToJson() => JsonUtility.ToJson(this);

        /// <summary>저장값을 읽는다. 빈 값은 새 기록이고, 읽을 수 없는 값이면 false (덮어쓰지 않도록)</summary>
        public static bool TryParse(string json, out GrowthSave save)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                save = new GrowthSave();
                return true;
            }

            try { save = JsonUtility.FromJson<GrowthSave>(json); }
            catch (ArgumentException) { save = null; }

            if (save == null || save.version != CurrentVersion || save.ranks == null || save.unlocked == null ||
                save.ranks.Exists(e => e == null || string.IsNullOrEmpty(e.upgrade) || e.rank < 0))
            {
                save = null;
                return false;
            }
            if(save.cleared)save.promised=true;
            save.receipts ??= new();
            save.unread ??= new();
            save.trials ??= new();
            if(save.counts==null || save.counts.Length==0)save.counts=new int[11];
            return save.counts.Length==ItemProgress.Goals.Length && Array.TrueForAll(save.counts,n=>n>=0 && n<=2);
        }
    }
}

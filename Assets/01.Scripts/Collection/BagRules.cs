using System;
using System.Collections.Generic;
using System.Linq;
using OZGL4.Save;

namespace OZGL4.Collection
{
    [Serializable]
    internal sealed class BagReceipt
    {
        public string id, skin;
        public int[] fresh;
    }

    [Serializable]
    internal sealed class BagProfile
    {
        public int schema = 2;
        public long revision;
        public List<string> skins = new();
        public List<int> charms = new();
        public List<string> sources = new();
        public List<string> dragons = new();
        public List<string> closed = new();
        public List<BagReceipt> pending = new();
        // v1 필드와 순서는 그대로 두고 추가 정보는 뒤에 붙인다.
        public List<string> treants = new();
        public List<string> seenEndings = new();
        public int bestLoop, bestFloor;

        internal BagProfile Next() => new()
        {
            revision = revision + 1, skins = new(skins), charms = new(charms), sources = new(sources),
            dragons = new(dragons), closed = new(closed), pending = new(pending),
            treants = new(treants), seenEndings = new(seenEndings), bestLoop = bestLoop, bestFloor = bestFloor
        };

        internal bool Valid()
        {
            static bool Unique<T>(List<T> values) => values != null && values.Count == values.Distinct().Count();
            if (schema is not (1 or 2) || !Unique(treants) || treants.Count > 3 || treants.Any(string.IsNullOrEmpty) ||
                !Unique(seenEndings) || seenEndings.Any(id => !BagCatalog.Ending(id) || skins == null || !skins.Contains(id)) ||
                bestLoop < 0 || bestFloor < 0 || bestFloor > 15 || revision < 1 || !Unique(skins) || !skins.Contains("base") ||
                !Unique(charms) || sources == null || sources.Count != charms.Count ||
                !Unique(dragons) || dragons.Count > 5 || !Unique(closed) || closed.Count > 2 || pending == null ||
                skins.Concat(dragons).Concat(closed).Any(string.IsNullOrEmpty)) return false;
            foreach (var skin in skins.Where(BagCatalog.Known))
                if (BagCatalog.Initial(skin).Any(i => i >= 0 && !charms.Contains(i))) return false;
            if (charms.Any(i => i < 0 || i >= BagCatalog.CharmCount) ||
                sources.Any(s => !string.IsNullOrEmpty(s) && !skins.Contains(s))) return false;
            var used = new HashSet<int>();
            var receipts = new HashSet<string>();
            var granted = new HashSet<string>();
            return pending.All(p => p != null && !string.IsNullOrEmpty(p.id) && receipts.Add(p.id) &&
                skins.Contains(p.skin) && granted.Add(p.skin) && p.fresh != null &&
                p.fresh.All(i => used.Add(i) && charms.Contains(i) && sources[charms.IndexOf(i)] == p.skin));
        }
    }

    // 순수 판정. 호출자가 건넨 다음 버전만 바꾼다. 연출 순서와 장식의 첫 출처는 별개다.
    internal static class BagRules
    {
        internal const int Dragon = 24001;

        static bool AddCharm(BagProfile next, int id, string source)
        {
            if (id < 0 || next.charms.Contains(id)) return false;
            next.charms.Add(id);
            next.sources.Add(source);
            return true;
        }

        static bool Grant(BagProfile next, string skin, bool notify = true)
        {
            if (next.skins.Contains(skin)) return false;
            next.skins.Add(skin);
            var fresh = BagCatalog.Initial(skin).Where(id => AddCharm(next, id, skin)).ToArray();
            if (notify) next.pending.Add(new BagReceipt { id = next.revision + "/" + skin, skin = skin, fresh = fresh });
            return true;
        }

        internal static BagProfile Migrate(string selected, IEnumerable<(string skin, int[] slots)> sets,
            int bestLoop, int bestFloor)
        {
            var next = new BagProfile { revision = 1 };
            Grant(next, "base", false);
            // 수집 기록이 없던 시절의 차림에서 당시 존재한 가방과 장식만 복구한다.
            static bool Legacy(string id) => BagCatalog.Known(id) &&
                BagCatalog.Initial(id).All(i => i < BagCatalog.LegacyCharmCount);
            if (Legacy(selected)) Grant(next, selected, false);
            foreach (var (skin, slots) in sets)
            {
                if (!Legacy(skin) || !BagCatalog.Valid(skin, slots) ||
                    slots.Any(i => i >= BagCatalog.LegacyCharmCount) || slots.SequenceEqual(BagCatalog.Initial(skin))) continue;
                Grant(next, skin, false);
                foreach (int id in slots) AddCharm(next, id, "");
            }
            RememberFloor(next, bestLoop, bestFloor);
            if (bestLoop > 1 || bestLoop == 1 && bestFloor == 15) Grant(next, "moon", false);
            if (bestLoop > 2 || bestLoop == 2 && bestFloor == 15) Grant(next, "stars", false);
            return next;
        }

        internal static BagProfile Upgrade(BagProfile old, BagProfile closet)
        {
            var next = old.Next();
            foreach (var id in closet.skins) Grant(next, id, false);
            foreach (var id in closet.charms) AddCharm(next, id, "");
            RememberFloor(next, closet.bestLoop, closet.bestFloor);
            return next;
        }

        static bool RememberFloor(BagProfile next, int loop, int floor)
        {
            if (loop < 1 || floor is < 1 or > 15 ||
                loop < next.bestLoop || loop == next.bestLoop && floor <= next.bestFloor) return false;
            next.bestLoop = loop;
            next.bestFloor = floor;
            return true;
        }

        internal const int ClassBagFloor = 5;
        internal static bool CompleteFloor(BagProfile next, string run, int floor, int adventurer)
        {
            if (floor != ClassBagFloor || string.IsNullOrEmpty(run) || next.closed.Contains(run)) return false;
            return BagCatalog.ClassSkin(adventurer) is string skin && Grant(next, skin);
        }

        internal static bool Arrive(BagProfile next, int loop, int floor, bool delivery = false)
        {
            bool changed = RememberFloor(next, loop, floor);
            if (floor != 15 || loop < 1) return changed;
            if (loop == 1) changed |= Grant(next, "moon");
            if (loop == 2) changed |= Grant(next, "stars");
            if (delivery) changed |= Grant(next, "letter");
            return changed;
        }

        internal static bool Close(BagProfile next, string run)
        {
            if (string.IsNullOrEmpty(run) || next.closed.Contains(run)) return false;
            if (next.closed.Count >= 2) next.closed.RemoveAt(0);
            next.closed.Add(run);
            return true;
        }

        internal static bool Ending(BagProfile next, string run, string final, bool survived)
        {
            if (final is not ("bread" or "release" or "hunger") || !Close(next, run)) return false;
            string id = final == "hunger" && survived ? "survivor" : final;
            if (!next.seenEndings.Contains(id)) next.seenEndings.Add(id);
            Grant(next, id);
            return true;
        }

        internal static bool Inventory(BagProfile next, int discarded, bool shards, bool awakened)
        {
            bool changed = discarded >= 10 && Grant(next, "bin");
            if (shards || awakened) changed |= Grant(next, "sun");
            if (awakened) changed |= Grant(next, "void");
            return changed;
        }

        internal static bool Progress(BagProfile next, int expansions, int roads, int rests)
        {
            bool changed = expansions >= 3 && Grant(next, "loom");
            if (roads >= 3) changed |= Grant(next, "shroom");
            if (rests >= 3) changed |= Grant(next, "oven");
            return changed;
        }

        internal const int Treant = 23001;

        internal static bool Victory(BagProfile next, string run, int loop, int floor, BossReport win, int streak, bool wearing)
        {
            if (win.monster is not (Treant or Dragon) || loop < 1 || string.IsNullOrEmpty(run) ||
                next.closed.Contains(run)) return false;
            bool dragon = win.monster == Dragon;
            string key = run + "/" + loop + "/" + win.monster;
            var wins = dragon ? next.dragons : next.treants;
            int target = dragon ? 5 : 3;
            bool changed = wins.Count < target && !wins.Contains(key);
            if (changed) wins.Add(key);
            if (wins.Count >= target) changed |= Grant(next, dragon ? "dragon" : "oak");
            if (!dragon && win.turn == 1 && !win.enemyActed) changed |= Grant(next, "wood");
            if (dragon)
            {
                changed |= Grant(next, "scale");
                if (wearing && next.charms.Contains(BagCatalog.Crescent)) changed |= Grant(next, "eclipse");
            }
            if (win.hp == 1) changed |= Grant(next, "bell");
            if (!win.injured) changed |= Grant(next, "left");
            if (win.turn == 13) changed |= Grant(next, "watch");
            if (loop >= 2 && streak >= 4 && win.spentLast) changed |= Grant(next, "dark");
            if (dragon && loop >= 3)
            {
                if (!win.injured && win.guarded) changed |= Grant(next, "light");
                if (win.comeback) changed |= Grant(next, "myth");
                if (loop == 5 && floor == 15) changed |= Grant(next, "cosmos");
                if (win.magicFinish) changed |= Grant(next, "witch");
            }
            return changed;
        }
    }
}

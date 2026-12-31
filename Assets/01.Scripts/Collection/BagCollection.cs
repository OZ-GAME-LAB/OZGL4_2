using System;
using System.Collections.Generic;
using System.Linq;
using OZGL4.Save;

namespace OZGL4.Collection
{
    internal sealed class BagCollection
    {
        readonly Func<BagProfile, bool> write;
        readonly Queue<Func<BagProfile, bool>> changes = new();
        readonly HashSet<string> confirming = new();
        BagProfile current, saving;
        internal bool Busy => changes.Count != 0;
        internal bool Blocking => changes.Count > confirming.Count;
        internal bool HasSkin(string skin) => current.skins.Contains(skin);
        internal bool Owns(int charm) => current.charms.Contains(charm);
        internal string Source(int charm)
        {
            int i = current.charms.IndexOf(charm);
            return i < 0 ? null : current.sources[i];
        }
        internal bool Closed(string run) => current.closed.Contains(run);
        internal IEnumerable<BagReceipt> Pending => current.pending.Where(p => !confirming.Contains(p.id) && BagCatalog.Known(p.skin))
            .OrderBy(p => BagCatalog.Grade(p.skin));

        internal BagCollection(BagProfile profile, Func<BagProfile, bool> write)
        {
            current = profile;
            this.write = write;
        }

        void Apply(Func<BagProfile, bool> change)
        {
            changes.Enqueue(change);
            if (changes.Count == 1) Retry();
        }

        // 저장에 실패하면 계산한 버전과 이후 동작을 순서대로 보관한다.
        internal bool Retry()
        {
            while (Busy)
            {
                if (saving == null)
                {
                    var next = current.Next();
                    if (!changes.Peek()(next)) { changes.Dequeue(); continue; }
                    saving = next;
                }
                if (!write(saving)) return false;
                current = saving;
                confirming.RemoveWhere(id => current.pending.All(p => p.id != id));
                saving = null;
                changes.Dequeue();
            }
            return true;
        }

        internal int BestLoop => current.bestLoop;
        internal bool SawEnding => current.seenEndings.Count > 0;
        internal bool Seen(string id) => current.seenEndings.Contains(id);

        internal void DefeatBern(string run) => Apply(next => BagRules.DefeatBern(next, run));
        internal void CompleteFloor(string run, int floor, int adventurer) =>
            Apply(next => BagRules.CompleteFloor(next, run, floor, adventurer));
        internal void Arrive(int loop, int floor, bool delivery) =>
            Apply(next => BagRules.Arrive(next, loop, floor, delivery));
        internal void Inventory(int discarded, bool shards, bool awakened) =>
            Apply(next => BagRules.Inventory(next, discarded, shards, awakened));
        internal void Ending(string run, string final, bool survived) =>
            Apply(next => BagRules.Ending(next, run, final, survived));
        internal void Close(string run) => Apply(next => BagRules.Close(next, run));

        internal BagProgressSave Run { get; private set; }

        internal void Begin(string endlessId, string skin, int[] slots)
        {
            Run = new BagProgressSave
            {
                schema = 2, runId = endlessId ?? Guid.NewGuid().ToString("N"),
                outfitKnown = endlessId != null, startSkin = skin ?? "",
                startSlots = slots == null ? Array.Empty<int>() : (int[])slots.Clone(),
                ownedCrescent = endlessId != null && Owns(BagCatalog.Crescent)
            };
        }

        internal void Restore(BagProgressSave saved) => Run = saved?.Copy();

        internal void Expand()
        {
            if (Run.expansionCount >= 3) return;
            Run.expansionCount++;
            Progress(Run);
        }

        internal void Visit(int loop, int floor, int lane, bool rest)
        {
            string key = loop + "/" + floor + "/" + lane;
            if (rest)
            {
                if (Run.lastRest == key || Run.restCount >= 3) return;
                Run.lastRest = key;
                Run.restCount++;
            }
            else
            {
                if (Run.lastRoad == key || Run.roadCount >= 3) return;
                Run.lastRoad = key;
                Run.roadCount++;
            }
            Progress(Run);
        }

        void Progress(BagProgressSave run)
        {
            int a = run.expansionCount, b = run.roadCount, c = run.restCount;
            if (a >= 3 || b >= 3 || c >= 3) Apply(next => BagRules.Progress(next, a, b, c));
        }

        internal void Victory(BagProgressSave start, int loop, int floor, BossReport win)
        {
            string run = start.runId;
            string key = loop + "/" + win.monster;
            if (start.lastBoss == key || Closed(run) || win.monster is not (BagRules.Treant or BagRules.Dragon)) return;
            start.lastBoss = key;
            int streak = start.exactStreak = loop >= 2 && win.spentLast ? Math.Min(4, start.exactStreak + 1) : 0;
            bool wearing = start.outfitKnown && start.ownedCrescent &&
                Array.IndexOf(start.startSlots, BagCatalog.Crescent) >= 0;
            Apply(next => BagRules.Victory(next, run, loop, floor, win, streak, wearing));
        }

        internal void Acknowledge(string id)
        {
            // 닫힘 저장만 실패했을 때 같은 실행에서 연출을 반복하거나 이동을 막지 않는다.
            if (current.pending.Any(p => p.id == id) && confirming.Add(id))
                Apply(next => next.pending.RemoveAll(p => p.id == id) > 0);
        }
    }
}

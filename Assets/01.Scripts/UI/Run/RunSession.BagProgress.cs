using System;
using System.Linq;
using Dungeon;
using OZGL4.Collection;
using OZGL4.Save;
using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        BagCollection collection;
        BagProgressSave departure => collection?.Run;
        bool waitingForProfile, resumeAwards;
        float retryCollectionAt;
        internal bool SavingBags => waitingForProfile || collection?.Blocking == true;
        internal void FlushCollection()
        {
            if (collection?.Busy == true) collection.Retry();
        }
        bool Collecting => collection != null && !PracticeRun && departure != null;

        internal bool OpenCollection()
        {
            if (collection != null) return true;
            var store = new BagCollectionStore(RunSaveFile.SaveDirectory);
            collection = store.Open();
            waitingForProfile = collection == null;
            if (waitingForProfile) BagNotice("가방 기록을 다시 불러오는 중이에요.");
            else
            {
                if (store.Recovered) BagNotice("이전 가방 기록을 불러왔어요.");
                resumeAwards = collection.Pending.Any();
            }
            return !waitingForProfile;
        }

        void BagNotice(string message)
        {
            var view = Root.popupLayer.GetComponentInChildren<MemoryLoom>(true);
            if (view) view.ShowSaveNotice(message);
            else Debug.LogWarning(message, this);
        }

        void BeginBagProgress(bool preview)
        {
            if (PracticeRun || preview) collection?.Restore(null);
            else collection?.Begin(Endless ? journal.RunId : null, EndlessOutfit?.selected, EndlessOutfit?.Slots);
        }

        static string BagRunId(RunSaveData data) => data.bagProgress?.runId;

        internal bool ClosedBagRun(RunSaveData data) =>
            !data.practice && collection?.Closed(BagRunId(data)) == true;

        internal bool CloseBagRun(RunSaveData written)
        {
            if (SavingBags) return false;
            if (!Collecting) return true;
            if (written == null || BagRunId(written) != departure.runId) return false;
            if (!collection.Closed(departure.runId)) collection.Close(departure.runId);
            return !SavingBags;
        }

        static bool ValidDeparture(RunSaveData data)
        {
            var saved = data.bagProgress;
            if (data.bag.items.Any(i => i.deliveryLoop < 0 || i.deliveryLoop > data.loop ||
                i.deliveryLoop > 0 && !data.endless)) return false;
            if (data.practice) return saved == null || saved.schema == 0;
            if (saved == null || saved.schema != 2 || string.IsNullOrEmpty(saved.runId) ||
                saved.expansionCount is < 0 or > 3 || saved.restCount is < 0 or > 3 ||
                saved.roadCount is < 0 or > 3 || saved.exactStreak is < 0 or > 4) return false;
            if (!data.endless) return !saved.outfitKnown && !saved.ownedCrescent &&
                string.IsNullOrEmpty(saved.startSkin) && (saved.startSlots == null || saved.startSlots.Length == 0);
            return saved.runId == data.threads.run && BagCatalog.Valid(saved.startSkin, saved.startSlots);
        }

        void RestoreBagProgress(RunSaveData data)
        {
            collection?.Restore(data.practice ? null : data.bagProgress);
            EndlessOutfit = null;
            if (Endless)
            {
                if (PracticeRun) EndlessOutfit = StartingOutfit();
                else
                {
                    EndlessOutfit = BagCloset.Read("");
                    EndlessOutfit.selected = departure.startSkin;
                    departure.startSlots.CopyTo(EndlessOutfit.Slots, 0);
                    if (OutfitRequirement(EndlessOutfit) != null)
                    {
                        EndlessOutfit = BagCloset.Read("");
                        departure.outfitKnown = false;
                    }
                }
            }
            resumeAwards = Collecting && collection.Pending.Any();
        }

        void UpdateCollection()
        {
            if (collection == null) return;
            if (collection.Busy && Time.unscaledTime >= retryCollectionAt)
            {
                retryCollectionAt = Time.unscaledTime + 2;
                if (!collection.Retry()) BagNotice("가방 기록을 저장하지 못해 다시 시도 중이에요.");
            }
            if (!resumeAwards || PracticeRun || SavingBags || ShowingBagAward || Root.CapturesGameInput ||
                Reading || !(Route == "title" || CanCheckpoint)) return;
            resumeAwards = false;
            AfterBagAwards(() => { });
        }
    }
}

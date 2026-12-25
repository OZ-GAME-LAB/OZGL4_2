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
        BagProgressSave departure;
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
            collection = store.Open(ImportCloset);
            waitingForProfile = collection == null;
            if (waitingForProfile) BagNotice("가방 기록을 다시 불러오는 중이에요.");
            else
            {
                if (store.Recovered) BagNotice("이전 가방 기록을 불러왔어요.");
                resumeAwards = collection.Pending.Any();
            }
            return !waitingForProfile;
        }

        BagProfile ImportCloset()
        {
            // Parse는 편집하지 않은 기본 배치까지 채운다. 이전에는 원문만 쓴다.
            BagCloset old = null;
            int bestLoop = 0, bestFloor = 0;
            if (!RunSaveFile.Isolated)
            {
                string text = readOutfit();
                if (!string.IsNullOrEmpty(text))
                    try { old = JsonUtility.FromJson<BagCloset>(text); }
                    catch (ArgumentException) { Debug.LogWarning("기존 가방 차림을 읽지 못했습니다."); }
                bestLoop = RunMode.BestLoop;
                bestFloor = RunMode.BestFloor;
            }
            var sets = old?.sets ?? Array.Empty<BagCloset.Entry>();
            return BagRules.Migrate(old?.selected, sets.Where(e => e != null).Select(e => (e.id, e.charms)), bestLoop, bestFloor);
        }

        void BagNotice(string message)
        {
            var view = Root.popupLayer.GetComponentInChildren<MemoryLoom>(true);
            if (view) view.ShowSaveNotice(message);
            else Debug.LogWarning(message, this);
        }

        void BeginBagProgress(bool preview)
        {
            departure = null;
            if (collection == null || PracticeRun || preview) return;
            departure = new BagProgressSave
            {
                schema = 2, runId = Endless ? journal.RunId : Guid.NewGuid().ToString("N"),
                outfitKnown = Endless, startSkin = Endless ? EndlessOutfit.selected : "",
                startSlots = Endless ? (int[])EndlessOutfit.Slots.Clone() : Array.Empty<int>(),
                ownedCrescent = Endless && collection.Owns(BagCatalog.Crescent)
            };
        }

        // 이전 스토리 저장의 본문과 백업에는 모험 번호가 없다. 같은 지도라면 같은 판으로 닫는다.
        static string BagRunId(RunSaveData data) => data.endless ? data.threads?.run :
            data.bagProgress?.schema == 2 ? data.bagProgress.runId : "legacy-story/" + data.map?.seed;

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
            if (data.bag?.items != null && data.bag.items.Any(i => i == null || i.deliveryLoop < 0 || i.deliveryLoop > data.loop ||
                i.deliveryLoop > 0 && (saved?.schema != 2 || !data.endless))) return false;
            if (saved == null) return true;
            if (saved.expansionCount is < 0 or > 3 || saved.restCount is < 0 or > 3 ||
                saved.roadCount is < 0 or > 3 || saved.exactStreak is < 0 or > 4) return false;
            if (saved.schema < 2 && (saved.expansionCount + saved.roadCount + saved.restCount + saved.exactStreak > 0 ||
                !string.IsNullOrEmpty(saved.lastBoss) || !string.IsNullOrEmpty(saved.lastRoad) || !string.IsNullOrEmpty(saved.lastRest))) return false;
            if (saved.schema == 0) return string.IsNullOrEmpty(saved.runId) && string.IsNullOrEmpty(saved.startSkin) &&
                (saved.startSlots == null || saved.startSlots.Length == 0) && !saved.outfitKnown && !saved.ownedCrescent;
            if (saved.schema is not (1 or 2) || string.IsNullOrEmpty(saved.runId)) return false;
            if (!data.endless) return saved.schema == 2 && !saved.outfitKnown && !saved.ownedCrescent &&
                string.IsNullOrEmpty(saved.startSkin) && (saved.startSlots == null || saved.startSlots.Length == 0);
            return saved.runId == data.threads.run && BagCatalog.Valid(saved.startSkin, saved.startSlots);
        }

        void RestoreBagProgress(RunSaveData data)
        {
            departure = null;
            EndlessOutfit = null;
            if (data.bagProgress?.schema is 1 or 2)
            {
                departure = data.bagProgress.Copy();
                departure.schema = 2;
                if (Endless)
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
            else
            {
                if (Endless) EndlessOutfit = StartingOutfit();
                BeginBagProgress(false);
                if (departure != null)
                {
                    departure.runId = BagRunId(data);
                    departure.outfitKnown = false;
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

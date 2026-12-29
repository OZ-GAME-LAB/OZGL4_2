using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        readonly List<(BagLook look, int[] charms)> awards = new();
        readonly HashSet<string> shownSkins = new();
        readonly HashSet<int> shownCharms = new();
        BagAwardView bagAward;
        bool presentingAwards;
        internal bool ShowingBagAward => presentingAwards || (bagAward && bagAward.isActiveAndEnabled);

        // Core can supply confirmed drops instead of the provisional, session-only milestones.
        bool suppliedAwards;
        public bool BagAwardsFromCore
        {
            get => suppliedAwards || Collecting;
            set => suppliedAwards = value;
        }

        public bool NotifyBagSkinAcquired(string skinId, params int[] newCharmIds)
        {
            var look = Array.Find(BagLook.All, x => x.id == skinId);
            if (Collecting || look == null || PracticeRun || !shownSkins.Add(skinId)) return false;
            var fresh = look.initial.Where(i => i >= 0 && newCharmIds != null &&
                Array.IndexOf(newCharmIds,i) >= 0 && shownCharms.Add(i)).ToArray();
            awards.Add((look, fresh));
            return true;
        }

        bool FindAwardScreen()
        {
            if (!bagAward)
            {
                var template = Resources.Load<BagAwardView>(BagLook.Path + "BagAward");
                if (!template) { Debug.LogError("가방 획득 화면을 찾을 수 없습니다.",this); return false; }
                bagAward = Instantiate(template, Root.popupLayer, false);
            }
            return true;
        }

        internal void ReplayBagAward(BagLook look)
        {
            if (!CanReplay(look.id) || ShowingBagAward || Root.IsBlocked || Root.Dragging || !FindAwardScreen()) return;
            bagAward.Show(Root,look,look.initial.Where(i => i>=0).Distinct().ToArray());
        }

        void AfterBagAwards(Action proceed)
        {
            if (presentingAwards) return;
            if (Collecting && SavingBags)
            {
                StartCoroutine(AfterCollectionSaved(departure, proceed));
                return;
            }
            if (PracticeRun || Collecting) awards.Clear();
            var saved = !PracticeRun && collection != null && (Collecting || Route == "title")
                ? collection.Pending.ToArray() : Array.Empty<OZGL4.Collection.BagReceipt>();
            if (awards.Count == 0 && saved.Length == 0) { proceed(); return; }
            presentingAwards = true;
            StartCoroutine(ShowBagAwards(proceed, saved));
        }

        IEnumerator AfterCollectionSaved(OZGL4.Save.BagProgressSave run, Action proceed)
        {
            while (run == departure && SavingBags) yield return null;
            if (run == departure && isActiveAndEnabled) AfterBagAwards(proceed);
        }

        IEnumerator ShowBagAwards(Action proceed, OZGL4.Collection.BagReceipt[] saved)
        {
            // Finish the action that closed the loot or result screen before capturing input.
            yield return null;
            while (Root.CapturesGameInput) yield return null;
            ui.tooltip.Hide();
            if (FindAwardScreen())
            {
                foreach (var receipt in saved)
                {
                    bagAward.Show(Root, BagLook.ById(receipt.skin), receipt.fresh);
                    while (bagAward && bagAward.isActiveAndEnabled) yield return null;
                    if (!bagAward || !bagAward.Confirmed) break;
                    collection.Acknowledge(receipt.id);
                }
                while (awards.Count > 0)
                {
                    int first = 0;
                    for (int i=1; i<awards.Count; i++)
                        if (awards[i].look.Grade < awards[first].look.Grade) first = i;
                    var award = awards[first];
                    awards.RemoveAt(first);
                    bagAward.Show(Root,award.look,award.charms);
                    while (bagAward && bagAward.isActiveAndEnabled) yield return null;
                }
            }
            presentingAwards = false;
            proceed();
        }

        void ExitReport(bool retry)
        {
            if (SavingBags && !PracticeRun) return;
            int number = JourneyHero;
            AfterBagAwards(() => {
                if (!retry) { ToTitle(); return; }
                Root.PrepareAdventure(!Endless, () => {
                    if (!BeginAdventure(Endless, Progress.Preparation, number)) ToTitle();
                });
            });
        }

        void CheckBagAwards()
        {
            if (Collecting) resumeAwards = true;
        }
    }
}

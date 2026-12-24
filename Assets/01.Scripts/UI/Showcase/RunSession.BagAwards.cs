using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Dungeon;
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
        public bool BagAwardsFromCore { get; set; }

        public bool NotifyBagSkinAcquired(string skinId, params int[] newCharmIds)
        {
            var look = Array.Find(BagLook.All, x => x.id == skinId);
            if (look == null || PracticeRun || !shownSkins.Add(skinId)) return false;
            var fresh = look.initial.Where(i => i >= 0 && newCharmIds != null &&
                Array.IndexOf(newCharmIds,i) >= 0 && shownCharms.Add(i)).ToArray();
            awards.Add((look, fresh));
            return true;
        }

        void Milestone(string skinId)
        {
            if (BagAwardsFromCore || PracticeRun || shownSkins.Contains(skinId)) return;
            // The starter bag already comes with its compass and key.
            foreach (int id in BagLook.All[0].initial) if (id >= 0) shownCharms.Add(id);
            NotifyBagSkinAcquired(skinId, BagLook.ById(skinId).initial);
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
            if (ShowingBagAward || Root.IsBlocked || Root.Dragging || !FindAwardScreen()) return;
            bagAward.Show(Root,look,look.initial.Where(i => i>=0).Distinct().ToArray());
        }

        void AfterBagAwards(Action proceed)
        {
            if (presentingAwards) return;
            if (PracticeRun) awards.Clear();
            if (awards.Count == 0) { proceed(); return; }
            presentingAwards = true;
            StartCoroutine(ShowBagAwards(proceed));
        }

        IEnumerator ShowBagAwards(Action proceed)
        {
            // Finish the action that closed the loot or result screen before capturing input.
            yield return null;
            while (Root.IsBlocked || Root.Dragging) yield return null;
            ui.tooltip.Hide();
            if (FindAwardScreen())
            {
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
            if (!Endless && ui.Current=="result" && story?.Final != null)
                Milestone(story.Survived ? "survivor" : story.Final);
            int number = Endless && player.TryGetComponent(out PlayerAnimation visual) ? visual.Adventurer : 1;
            AfterBagAwards(() => {
                if (!retry || !BeginAdventure(Endless, preparation, number)) ToTitle();
            });
        }

        // These counters only drive presentation. They never change the wardrobe or saved outfit.
        int expansions, treants, dragons, lastHp, blockedTurn, startingMax, healing;
        readonly HashSet<int> usedItems = new();
        int exactWins, previousMana;
        bool spentLastMana, restoredMana, wonOnZero, wonWithMagic;
        bool injured, critical;
        BagInventory observedBag;
        void ObserveBagAwards()
        {
            StopObservingAwards();
            expansions = exactWins = 0;
            if (!Endless || BagAwardsFromCore || PracticeRun) return;
            observedBag = Bag;
            observedBag.Expanded += ExpandedForAward;
        }
        void StopObservingAwards()
        {
            if (observedBag != null) observedBag.Expanded -= ExpandedForAward;
            observedBag = null;
            StopWatchingBoss();
        }
        void ExpandedForAward(IReadOnlyList<Vector2Int> cells)
        {
            if (cells.Count > 0 && ++expansions == 3) Milestone("loom");
        }
        void CheckBagAwards()
        {
            if (!Endless || BagAwardsFromCore || PracticeRun) return;
            if (Bag.Items.Any(item=>item.Awakened)) Milestone("void");
            if (Bag.Items.Select(item=>Gauntlet.Socket(item.Record.id)).Where(i=>i>=0).Distinct().Count()==4) Milestone("sun");
        }
        void WatchBoss()
        {
            StopWatchingBoss();
            if (!Endless || BagAwardsFromCore || PracticeRun || map.Current?.Type is not (NodeType.MidBoss or NodeType.FinalBoss)) return;
            injured = critical = false;
            blockedTurn = -1;
            healing = 0;
            startingMax = player.MaxHp;
            lastHp = player.CurrentHp;
            wonOnZero = wonWithMagic = false;
            StartAwardTurn(battle.Turn);
            battle.TurnStarted += StartAwardTurn;
            battlePanel.battle.ItemCommitted += UsedForAward;
            player.MpChanged += WatchMana;
            player.HpChanged += WatchHealth;
            player.Damaged += WatchGuard;
        }
        void StopWatchingBoss()
        {
            if (battle != null) battle.TurnStarted -= StartAwardTurn;
            if (battlePanel && battlePanel.battle) battlePanel.battle.ItemCommitted -= UsedForAward;
            if (!player) return;
            player.MpChanged -= WatchMana;
            player.HpChanged -= WatchHealth;
            player.Damaged -= WatchGuard;
        }
        // TurnStarted follows automatic mana refill. Only a successful manual use reaches the HUD.
        void StartAwardTurn(int turn)
        {
            previousMana = player.CurrentMp;
            spentLastMana = restoredMana = false;
            usedItems.Clear();
        }
        void WatchMana(int value, int max)
        {
            if (battle.Phase == OZGL4.BattleCore.BattlePhase.PlayerTurn)
            {
                if (value > previousMana) restoredMana = true;
                if (previousMana > 0 && value == 0) spentLastMana = true;
            }
            previousMana = value;
        }
        void UsedForAward(BagItem item)
        {
            if (item == null || !item.Data) return;
            usedItems.Add(item.Record.id);
            if (battle.Phase == OZGL4.BattleCore.BattlePhase.Won)
            {
                wonOnZero = spentLastMana && player.CurrentMp == 0;
                wonWithMagic = restoredMana && usedItems.Count >= 4 &&
                    item.Record.category == ItemCategory.Weapon && item.Data.AttackStyle == AttackStyle.Magic;
            }
            spentLastMana = false;
        }
        void WatchHealth(int hp,int max)
        {
            if (hp < lastHp)
            {
                injured = true;
                if (4*hp <= startingMax) critical = true;
            }
            if (critical && hp > lastHp) healing += hp-lastHp;
            lastHp = hp;
        }
        void WatchGuard(int blocked,int damage)
        {
            if (blocked>0 && damage==0 && battle.Phase==OZGL4.BattleCore.BattlePhase.EnemyTurn) blockedTurn=battle.Turn;
        }

        void WonBagAwards(bool victory)
        {
            StopWatchingBoss();
            if (!victory || !Endless || BagAwardsFromCore || PracticeRun || arena && arena.Running) return;
            if (map.Current?.Type is not (NodeType.MidBoss or NodeType.FinalBoss)) return;
            if (!injured) Milestone("left");
            if (player.CurrentHp == 1) Milestone("bell");
            if (battle.Turn == 13) Milestone("watch");
            exactWins = loop >= 2 && wonOnZero ? exactWins+1 : 0;
            if (exactWins == 4) Milestone("dark");
            if (map.Current.Type == NodeType.MidBoss)
            {
                if (++treants == 3) Milestone("oak");
                if (battle.Turn == 1) Milestone("wood");
                return;
            }
            if (++dragons == 5) Milestone("dragon");
            Milestone("scale");
            if (EndlessOutfit != null && Array.IndexOf(EndlessOutfit.Slots,18)>=0) Milestone("eclipse");
            if (loop>=3 && !injured && blockedTurn>=1 && blockedTurn+1 == battle.Turn) Milestone("light");
            if (loop>=3 && critical && healing*2>=startingMax && player.CurrentHp*10>=startingMax*9) Milestone("myth");
            if (loop==5 && Floor==15) Milestone("cosmos");
            if (loop>=3 && wonWithMagic) Milestone("witch");
        }
    }
}

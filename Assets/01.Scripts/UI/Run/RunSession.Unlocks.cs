using Dungeon;
using OZGL4.BattleCore;
using OZGL4.Growth;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        bool TracksItems => !PracticeRun && RunGrowth.ItemRules && Unlocks is RunItemFilter;
        string EncounterKey => $"{RunGrowth.RunKey}/{loop}/{Floor}/{map.Current.Lane}";
        int ItemSeed => unchecked(map.Data.Seed*397 ^ loop*7919 ^ Floor*31 ^ map.Current.Lane);
        bool firstTrove;
        CodexCeremony ceremony;
        UnlockFolio folio;
        UnlockFolio Folio => folio ? folio : folio=Resources.Load<UnlockFolio>("GameLab/UnlockFolio");
        int[] readingItems;
        long checkedItems=-1;
        ThreadWallet checkedWallet;
        readonly Queue<Func<GrowthSave,bool>> pendingItems=new();
        ThreadWallet pendingWallet;

        void RecordItems(Func<GrowthSave,bool> edit)
        {
            if(!TracksItems)return;
            pendingWallet=Threads;
            pendingItems.Enqueue(edit);
            FlushItems();
        }
        bool FlushItems()
        {
            while(pendingItems.Count>0)
            {
                var apply=pendingItems.Peek();
                if(!ItemProgress.Update(pendingWallet,apply))return false;
                pendingItems.Dequeue();
            }
            return true;
        }

        void RestoreUnlocks(OZGL4.Save.RunSaveData data)
        {
            if(PracticeRun || data.endless || data.growth.itemRules || story==null)return;
            ItemProgress.Update(Threads,s=>{
                int unread=s.unread.Count;
                bool changed=story.Read(6) && ItemProgress.Chapter(s,6,story.Hunt);
                if(story.Read(7) || data.reachedFloor>7)changed|=ItemProgress.Chapter(s,7);
                if(story.Read(12))changed|=ItemProgress.Chapter(s,12);
                s.unread.RemoveRange(unread,s.unread.Count-unread);
                return changed;
            });
        }

        string itemNote;
        int newGoals;
        void ShowItemNote()
        {
            if((itemNote==null && newGoals==0) || !journey || !journey.isActiveAndEnabled || !journey.codex ||
                !journey.codex.isActiveAndEnabled || pendingItems.Count!=0)return;
            var template=Resources.Load<GameObject>("GameLab/ItemNote");
            if(!template)return;
            var view=Instantiate(template,journey.codex.transform,false);
            view.GetComponentInChildren<TMPro.TMP_Text>().text=itemNote ??
                (newGoals==1?"해금 목표  1 / 2":$"해금 목표 {newGoals}개 진행");
            itemNote=null;
            newGoals=0;
            Destroy(view,2.4f);
        }

        void StoryItems(int floor)
        {
            if(PracticeRun || Endless || story==null || (floor!=6 && floor!=12))return;
            bool grip=story.Hunt;
            bool Advance(GrowthSave s)
            {
                int count=ItemProgress.Story.Count(s.Owns);
                if(!ItemProgress.Chapter(s,floor,grip))return false;
                int added=ItemProgress.Story.Count(s.Owns)-count;
                if(added>0)itemNote=$"무한 전용 +{added}";
                return true;
            }
            if(RunGrowth.ItemRules)RecordItems(Advance);
            else ItemProgress.Update(Threads,Advance);
        }

        void BeginItemBattle(BattleController owner)
        {
            firstTrove=false;
            if(!TracksItems || !Endless || owner.Pack==null || !CurrentJournal() ||
               map.Current.Type is not (NodeType.Fight or NodeType.Elite or NodeType.MidBoss or NodeType.FinalBoss))return;
            string key=EncounterKey;
            owner.Pack.Record=new BattlePack.Deeds {reached=goal=>{
                if(battle!=owner || ItemProgress.RequiresWin(goal))return;
                bool notified=false;
                RecordItems(s=>{
                    if(!ItemProgress.Count(s,goal,key,false))return false;
                    if(s.counts[goal]==1 && !notified){newGoals++;notified=true;}
                    return true;
                });
            }};
        }

        void FinishItemBattle()
        {
            if(PracticeRun || map.Current==null || (arena && arena.Running))return;
            if(!TracksItems){
                if(!Endless && map.Current.Type is NodeType.MidBoss or NodeType.FinalBoss)
                    ItemProgress.Update(Threads,s=>ItemProgress.Chapter(s,map.Current.Type==NodeType.MidBoss?7:15));
                return;
            }
            var type=map.Current.Type;
            if(!Endless)
            {
                if(type==NodeType.MidBoss)
                {
                    RunGrowth.StoryWin();
                    RecordItems(s=>firstTrove=ItemProgress.Chapter(s,7));
                }
                if(type==NodeType.FinalBoss)RecordItems(s=>ItemProgress.Chapter(s,15));
                return;
            }
            if(!CurrentJournal() || type is not (NodeType.Fight or NodeType.Elite or NodeType.MidBoss or NodeType.FinalBoss))return;
            var record=battle.Pack?.Record;
            string key=EncounterKey;
            int seed=ItemSeed;
            RecordItems(s=>{
                bool changed=false;
                if(record!=null)
                    foreach(int g in record.goals)
                        if(ItemProgress.RequiresWin(g))changed|=ItemProgress.Count(s,g,key,true);
                if(type is NodeType.FinalBoss or NodeType.MidBoss)
                    changed|=ItemProgress.Boss(s,type==NodeType.FinalBoss,key,seed,record?.bosses ?? new HashSet<int>());
                return changed;
            });
            if(GrowthSave.TryParse(Threads.GrowthSave,out var state))RunGrowth.RefreshTiers(state);
        }

        void CompleteArenaItems(bool cleared,int wins)
        {
            if(!TracksItems || !CurrentJournal() || map.Current.Type!=NodeType.Arena || !Payments.RecordedWin(loop,Floor,3) ||
                !cleared || wins!=3 || arena.State!=ArenaRun.ArenaState.Cleared)return;
            string key=EncounterKey;
            int seed=ItemSeed;
            RecordItems(s=>ItemProgress.Draw(s,ItemProgress.Arena,key,seed));
        }

        bool TickBook()
        {
            if(pendingItems.Count>0)FlushItems();
            if(ceremony?.Active==true)
            {
                int page=ceremony.Page;
                ceremony.Tick(Time.unscaledDeltaTime);
                if(ceremony.Page>page && readingItems!=null)
                {
                    int[] read=readingItems.Skip(page*CodexCeremony.PageSize).Take(CodexCeremony.PageSize).ToArray();
                    if(!ItemProgress.Update(checkedWallet,s=>s.unread.RemoveAll(i=>read.Contains(i))>0))
                        checkedItems=-1;
                }
                if(!ceremony.Active){readingItems=null;checkedItems=-1;}
                return true;
            }
            if(!ui || !Root || !rooms || Reading || PracticeRun || Root.CapturesGameInput || fighting ||
                ui.Current is not ("reward" or "result" or "result/loss" or "title" or "map"))return false;
            ShowItemNote();
            var wallet=Threads;
            if(wallet==null || !wallet.Available || (checkedWallet==wallet && checkedItems==wallet.Revision))return false;
            checkedWallet=wallet;checkedItems=wallet.Revision;
            if(!GrowthSave.TryParse(wallet.GrowthSave,out var state) || state.unread.Count==0 || !Folio)return false;
            var items=state.unread.Select(Art).Where(x=>x?.item).ToArray();
            if(items.Length==0)return false;
            readingItems=items.Select(x=>x.item.Data.id).ToArray();
            if(Endless && RunGrowth.ItemRules)
                RunGrowth.Exchanges.UnionWith(state.trials.Where(readingItems.Contains));
            ceremony??=Folio.Create(ui);
            ceremony.Enqueue(items);
            ceremony.Tick(0,null,false);
            return true;
        }

        ItemAppearance Art(int id) => ui.inventory.library.entries.FirstOrDefault(a=>a.item && a.item.Data.id==id);
        void StopBook()
        {
            ceremony?.Dispose();ceremony=null;
            itemNote=null;newGoals=0;
            checkedItems=-1;readingItems=null;
            FlushItems();
        }

        ItemData ExtraStock()
        {
            if(!Endless || !TracksItems || map.Current==null)return null;
            var rng=new System.Random(ItemSeed);
            int id=ItemProgress.Extras[rng.Next(ItemProgress.Extras.Length)];
            if(!RunGrowth.Owned(id) || boughtExtra==EncounterKey)return null;
            var source=Art(id)?.item;
            return source ? WeaponTiers.Supply(source,Floor,NodeType.Shop,rng) : null;
        }
        string boughtExtra;
        void BoughtItem(int id)
        {
            if(!TracksItems || !Endless || !ItemProgress.Separate(id))return;
            if(ItemProgress.Extras.Contains(id))boughtExtra=EncounterKey;
            RecordItems(s=>s.trials.Remove(id));
            RunGrowth.Exchanges.Remove(id);
        }

        void GuaranteeTrove()
        {
            if(!firstTrove || Endless || map.Current.Type!=NodeType.MidBoss)return;
            firstTrove=false;
            var flags=ItemProgress.Trove;
            if(rewards.SelectMany(c=>c.items).Any(d=>flags.Contains(d.Data.id)))return;
            var slot=Loot.RandomSlots.FirstOrDefault(t=>t.chest.grade==3);
            if(slot.chest!=null)slot.chest.items[slot.index]=Art(flags[new System.Random(ItemSeed).Next(flags.Length)]).item;
        }
    }
}

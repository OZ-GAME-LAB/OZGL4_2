using OZGL4.Growth;
using Chest = OZGL4.BattleCore.BattleRewards.Chest;
using System;
using System.Linq;
using Dungeon;
using UnityEngine;
using UnityEngine.InputSystem;
using OZGL4.BattleCore;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
#if UNITY_EDITOR
        [Header("테스트 씬 전용 상자 · 전투에서 상자를 전달하지 않은 경우")]
        public bool useTestRewards;
        public bool randomizeTestChests=true;
        readonly System.Random rewardRoll=new();
        public Chest normal, midBoss, finalBoss;
        public Chest[] extraMid, extraFinal;
#endif
        public RunChest coffer;
        public RunCoin coin;
        public RunLootAudio lootAudio=new();
        BattleRewards Loot => combat.Rewards;
        Chest[] rewards => Loot?.Chests;
        public int FightNumber => Progress.FightNumber;
        public event Action<int,int[]> LootConfirmed;

#if UNITY_EDITOR
        Chest[] TemporaryChests(int xp)
        {
            var result=new Chest[rewardRoll.Next(1,BattleRewards.MaxChests+1)];
            for(int i=0;i<result.Length;i++)
                result[i]=new Chest{grade=rewardRoll.Next(1,4),experience=i==0?xp:0};
            return result;
        }

#endif
        bool CanDisplayLoot(ItemData item)
        {
            var art = ui.inventory.library.Find(item);
            return art?.model && art.sprite && CanStock(item) && !PendingEffect(item.Data);
        }

        void StartReward()
        {
#if UNITY_EDITOR
            if(rewards==null && useTestRewards){
                var type=map.Current.Type;
                var main=type switch{NodeType.FinalBoss=>finalBoss,NodeType.MidBoss=>midBoss,_=>normal};
                var extra=type switch{NodeType.FinalBoss=>extraFinal,NodeType.MidBoss=>extraMid,_=>null};
                var preview=new[]{main}.Concat(extra??Array.Empty<Chest>()).ToArray();
                Loot.Supply(battle,randomizeTestChests?TemporaryChests(preview.Sum(c=>c.experience)):preview);
            }
#endif
            if (rewards == null && !Loot.Supply(battle, Array.Empty<Chest>())) return;
            Loot.PrepareRecovery(player, map.Current, Endless);
            ui.Show("reward");
        }

        internal void PresentVictory(VictoryView view)
        {
            var counts=Vector3Int.zero;
            int xp=Loot.Experience;
            foreach(var chest in rewards){
                counts[chest.grade-1]++;
            }
            string caption=map.Current.Type switch{
                NodeType.Arena => arena.State==ArenaRun.ArenaState.Cleared ? $"투기장 완주  ·  {arena.Wins}승" : $"투기장  ·  {arena.Wins}승",
                NodeType.FinalBoss=>"최종 보스 격파", NodeType.MidBoss=>"중간 보스 격파", NodeType.Elite=>"엘리트 격파", _=>"전투 승리"};
            long delta = Endless && journal != null && (!arena || !arena.Running) ? UnshownThreads() : 0;
            view.Bind(caption,counts,xp>0?$"경험치 +{xp}":"",Root,delta,
                delta > 0 && journal.Last.Source == ThreadSource.Boss, Loot.Recovery);
        }

        void AdvanceReward()
        {
            if(!Loot.ExperienceGranted){
                ui.SampleVictory();
                float duration = Root.reduceMotion ? (Loot.Recovery.Gain > 0 ? 1.15f : .4f) : VictoryView.Duration;
                if (ui.clock < duration || Pointer.current?.press.isPressed == true) return;
                int before=Level.Level, cells=Bag.PendingCells, mana=player.MaxMp;
                if (!Progress.PayVictory(Loot, Payments, map.Current, player)) return;
                if(ui.BeginLevelUp(before,cells,player.MaxMp-mana))return;
            }
            else if(!ui.FinishLevelUp())return;
            if(!Bag.IsExpanding && rewards.Length==0){FinishLoot(Array.Empty<int>());return;}
            ui.Show("bag");
            ui.inventory.OpenEncounter(false,OpenChest);
        }

        void OpenChest()
        {
            if(rewards.Length==0){FinishLoot(Array.Empty<int>());return;}
            // Loot.Fill(Bag, CanDisplayLoot, combat.PipeChance);
            // 추가로 주는 관은 상점과 같은 층 진행도로 티어를 정한다
            Loot.Fill(Bag, CanDisplayLoot, combat.PipeCount,
                rooms.Market.Progress(Floor, map.Data?.FloorCount ?? 0), map.Current);
            GuaranteeTrove();
            if(!OfferExchange())PresentChest();
        }
        void PresentChest()
        {
            var offered=rewards.SelectMany(c=>c.items).ToArray();
            if(!ui.inventory.OpenRewards(offered,Math.Max(1,offered.Length),FinishLoot))
                throw new InvalidOperationException("보상 데이터와 아이콘 연결을 확인하세요.");
            new LootOpening(ui,lootStage,lootMaterial,coffer,coin,lootAudio,rewards,
                map.Current?.Type==NodeType.Arena ? $"투기장  {arena.Wins}승" : $"제{Floor}층",Loot.Collect,()=>Wallet.Gold).BeginOpening();
        }

        void FinishLoot(int[] picked)
        {
            if (!resolving || !Loot.Finish(out int left)) return;
            resolving=false;
            ui.Loot?.EndOpening();
            LootConfirmed?.Invoke(FightNumber,picked);
            if(left>0)lootAudio.Play(Root,RunLootAudio.Cue.Purse);
            CheckBagAwards();
            if(map.IsFinalBossCleared && !Endless){StoryResult(true);return;}
            AfterBagAwards(LeaveLoot);
        }

        void LeaveLoot()
        {
            if (map.Current?.Type == NodeType.Arena)
            {
                // 이미 경기 종료 신호를 보냈으므로 다시 Finish하지 않는다.
                flow.ShowMap();
                map.CompleteCurrent();
                ui.Show("map");
            }
            else{
                // 다음 지도는 RunFlow에서 생성. 새 모험 초기화는 생략
                awaitingLoop = Endless && map.IsOnFinalBoss;
                OfferArenaPath();
                combat.Finish();
                if (arena && arena.Running) ui.Park();
                else ui.Show("map");
            }
        }
    }
}

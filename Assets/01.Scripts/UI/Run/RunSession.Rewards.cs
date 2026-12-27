using System;
using System.Linq;
using System.Collections.Generic;
using Dungeon;
using UnityEngine;
using UnityEngine.InputSystem;
using OZGL4.BattleCore;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        [Serializable]
        public sealed class Chest
        {
            [Range(1,3)] public int grade=1;
            public string title;
            [Min(0)] public int gold, experience;
            public ItemData[] items=Array.Empty<ItemData>();
        }

        public const int MaxChests=5;

        [Header("임시 상자 지급 · 전투 드롭 연결 전까지")]
        public bool useTestRewards;
        public bool randomizeTestChests=true;
        readonly System.Random rewardRoll=new();
        public Chest normal, midBoss, finalBoss;
        public Chest[] extraMid, extraFinal;
        [Header("상자별 골드 미지정 시 등급별 임시값")]
        public Vector3Int defaultGold=new(10,22,36);
        [Tooltip("가방에 맥동 코어가 있을 때 전투 전리품에 관이 나올 확률(%)")]
        [Range(0,100)] public int pipeChance=75;
        public RunChest coffer;
        public RunCoin coin;
        public RunLootAudio lootAudio=new();
        Chest[] rewards;
        bool paid;
        int fightNumber;
        public int FightNumber => fightNumber;
        public event Action<int,int[]> LootConfirmed;

        public bool SupplyChest(BattleController owner,Chest value)=>SupplyChests(owner,new[]{value});

        // 전투마다 한 번 수신. 빈 목록은 보상 없음, 내용물 생략 시 개봉 때 추첨
        public bool SupplyChests(BattleController owner,IReadOnlyList<Chest> list)
        {
            if(owner==null || owner!=battle || rewards!=null || paid || (!fighting && !resolving)
                || list==null || list.Count>MaxChests)return false;
            var snapshot=new Chest[list.Count];
            long coins=0,xp=0;
            for(int i=0;i<list.Count;i++){
                var value=list[i];
                if(value==null || value.grade is <1 or >3 || value.gold<0 || value.experience<0)return false;
                var items=value.items??Array.Empty<ItemData>();
                if(items.Any(x=>!x || (!ui.inventory.library.Find(x)?.sprite && !x.Icon)
                        || x.Data.width<1 || x.Data.height<1))return false;
                int grade=value.grade;
                int amount=value.gold>0?value.gold:Mathf.Max(1,defaultGold[grade-1]);
                coins+=amount;
                xp+=value.experience;
                if(coins>int.MaxValue-Wallet.Gold || xp>int.MaxValue)return false;
                snapshot[i]=new Chest{grade=grade,title=string.IsNullOrEmpty(value.title)?ChestTitle(grade):value.title,
                    gold=amount,experience=value.experience,items=items.ToArray()};
            }
            rewards=snapshot;
            return true;
        }

        string ChestTitle(int grade)=>(grade==1?normal:grade==2?midBoss:finalBoss).title;

        // 임시 · 전투에서 상자 목록을 넘기기 전까지 수량과 등급만 무작위 지급
        Chest[] TemporaryChests(int xp)
        {
            var result=new Chest[rewardRoll.Next(1,MaxChests+1)];
            for(int i=0;i<result.Length;i++)
                result[i]=new Chest{grade=rewardRoll.Next(1,4),experience=i==0?xp:0};
            return result;
        }

        // 지정된 아이템은 유지하고 나머지만 상자 등급에 맞춰 전투당 총 3~5개
        void FillChests()
        {
            var empty=rewards.Where(c=>c.items.Length==0).ToArray();
            if(empty.Length==0)return;
            var database=DataManager.Instance;
            if(!database){
                Debug.LogError("전리품을 뽑을 DataManager가 없습니다.",this);
                return;
            }
            var taken=rewards.SelectMany(c=>c.items).Select(d=>d.Data.id).ToHashSet();
            var pools=new List<(ItemData item,int weight)>[3];
            foreach(var item in database.AllItems){
                if(!item)continue;
                // 해금하지 않은 아이템은 상자에서 제외
                if(!WeaponTiers.InSupply(item.Data) || !CanStock(item))continue;
                var data=item.Data;
                if(data.category==ItemCategory.Event || data.width<1 || data.height<1 ||
                   !ItemSupplyTable.Loot(data.id,out int grade,out int weight) ||
                   data.Effect==EffectKey.Unknown || PendingEffect(data))continue;
                var art=ui.inventory.library.Find(item);
                if(!art?.model || !art.sprite || !taken.Add(data.id))continue;
                (pools[grade-1]??=new()).Add((item,weight));
            }

            // 첫 바퀴에 상자마다 한 개씩. 같은 등급은 한 줄에서 순서대로 꺼내 중복 방지.
            int count=Math.Max(empty.Length,rewardRoll.Next(3,6)-rewards.Sum(c=>c.items.Length));
            // 영구 강화의 행운: 확률에 따라 전리품 하나 추가
            if(OZGL4.Growth.RunGrowth.RollLuck(rewardRoll))count++;
            int start=rewardRoll.Next(empty.Length);
            // 가방에 맥동 코어가 있으면 pipeChance 확률로 전리품 한 자리를 관으로 채움. 관이 들어간 상자의 다음 상자부터 나머지를 채움
            int pipeChest=PlacePipe(empty,pools);
            if(pipeChest>=0){start=(pipeChest+1)%empty.Length;count--;}
            var draws=new Queue<ItemData>[pools.Length];
            for(int i=0;i<empty.Length;i++){
                int grade=empty[i].grade-1;
                if(pools[grade]!=null)
                    draws[grade]??=new Queue<ItemData>(ItemSupplyTable.Draw(pools[grade],rewardRoll).Take(count));
            }
            int skipped=0;
            for(int i=start;count>0 && skipped<empty.Length;i++){
                var chest=empty[i%empty.Length];
                var queue=draws[chest.grade-1];
                if(queue==null || queue.Count==0){skipped++;continue;}
                chest.items=chest.items.Append(queue.Dequeue()).ToArray();
                skipped=0;
                count--;
            }
            if(count>0)Debug.LogWarning($"상자에 넣을 수 있는 전리품이 {count}개 부족합니다.",this);
        }

        // 맥동 코어 연계 전리품. 직선관·꺾임관·갈림관 중 하나를 가중치로 뽑아 상자에 넣고 그 상자의 순번을 반환.
        // 가방에 코어가 없거나 넣을 수 있는 관이 없으면 -1.
        // 확률 판정에 실패하면 관을 일반 추첨 후보에서도 모두 빼고 -1. 그 전투에는 관이 나오지 않아 pipeChance가 최종 확률이 된다.
        // 관은 자기 등급 이상의 상자에만 들어가고, 그중 등급이 가장 낮은 상자를 고른다.
        int PlacePipe(Chest[] empty,List<(ItemData item,int weight)>[] pools)
        {
            var pipes=pools.Take(empty.Max(c=>c.grade)).Where(p=>p!=null).SelectMany(p=>p)
                .Where(e=>ItemLinks.IsPipe(e.item.Data.Effect)).ToArray();
            if(pipes.Length==0)return -1;
            // 코어가 없을 때도 일반 추첨 후보에서 관을 뺀다.
            if(!Bag.Items.Any(i=>i.Record.Effect==EffectKey.PulseCore) || rewardRoll.Next(100)>=pipeChance){
                foreach(var pool in pools)pool?.RemoveAll(e=>ItemLinks.IsPipe(e.item.Data.Effect));
                return -1;
            }

            var pipe=ItemSupplyTable.Draw(pipes,rewardRoll).First();
            // 같은 관이 일반 추첨에서 또 나오지 않도록 후보에서 제외
            foreach(var pool in pools)pool?.RemoveAll(e=>e.item==pipe);

            ItemSupplyTable.Loot(pipe.Data.id,out int grade,out _);
            int lowest=empty.Where(c=>c.grade>=grade).Min(c=>c.grade);
            var slots=Enumerable.Range(0,empty.Length).Where(i=>empty[i].grade==lowest).ToArray();
            int index=slots[rewardRoll.Next(slots.Length)];
            empty[index].items=new[]{pipe};
            return index;
        }

        void StartReward()
        {
            if(rewards==null && useTestRewards){
                var type=map.Current.Type;
                var main=type switch{NodeType.FinalBoss=>finalBoss,NodeType.MidBoss=>midBoss,_=>normal};
                var extra=type switch{NodeType.FinalBoss=>extraFinal,NodeType.MidBoss=>extraMid,_=>null};
                var preview=new[]{main}.Concat(extra??Array.Empty<Chest>()).ToArray();
                SupplyChests(battle,randomizeTestChests?TemporaryChests(preview.Sum(c=>c.experience)):preview);
            }
            rewards??=Array.Empty<Chest>();
            ui.Show("reward");
        }

        internal void PresentVictory(VictoryView view)
        {
            var counts=Vector3Int.zero;
            int xp=0;
            foreach(var chest in rewards){
                counts[chest.grade-1]++;
                xp+=chest.experience;
            }
            string caption=map.Current.Type switch{
                NodeType.Arena => arena.State==ArenaRun.ArenaState.Cleared ? $"투기장 완주  ·  {arena.Wins}승" : $"투기장  ·  {arena.Wins}승",
                NodeType.FinalBoss=>"최종 보스 격파", NodeType.MidBoss=>"중간 보스 격파", NodeType.Elite=>"엘리트 격파", _=>"전투 승리"};
            long delta = Endless && journal != null && (!arena || !arena.Running) ? UnshownThreads() : 0;
            view.Bind(caption,counts,xp>0?$"경험치 +{xp}":"",Root,delta,
                delta > 0 && journal.Last.Source == ThreadSource.Boss);
        }

        void AdvanceReward()
        {
            if(!paid){
                ui.SampleVictory();
                if(ui.clock<VictoryView.Duration && !Root.reduceMotion || ui.clock<.4f ||
                    Pointer.current?.press.isPressed==true)return;
                paid=true;
                int before=Level.Level, cells=Bag.PendingCells, mana=player.MaxMp;
                int experience = rewards.Sum(c=>c.experience);
                // 상자별로 중복 처리하지 않고 해당 층의 실제 보상만 모험가에게도 적립한다.
                if (Endless && !PracticeRun && journal != null && map.Current != null && experience > 0)
                {
                    journal.Experience(adventureNumber, loop, map.Current.Floor, experience);
                    SaveThreads();
                }
                Level.AddExp(experience);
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
            // 투기장 상자는 추첨이 끝난 상태다. 1승 골드 상자에도 일반 전리품을 채우지 않는다.
            if (map.Current?.Type != NodeType.Arena) FillChests();
            var offered=rewards.SelectMany(c=>c.items).ToArray();
            if(!ui.inventory.OpenRewards(offered,Math.Max(1,offered.Length),FinishLoot))
                throw new InvalidOperationException("보상 데이터와 아이콘 연결을 확인하세요.");
            new LootOpening(ui,lootStage,lootMaterial,coffer,coin,lootAudio,rewards,
                map.Current?.Type==NodeType.Arena ? $"투기장  {arena.Wins}승" : $"제{Floor}층",amount=>Wallet.Deposit(amount),()=>Wallet.Gold).BeginOpening();
        }

        void FinishLoot(int[] picked)
        {
            if(!resolving || !paid)return;
            resolving=false;
            ui.Loot?.EndOpening();
            int left=rewards.Sum(c=>c.gold);
            rewards=null;
            Wallet.Deposit(left);
            LootConfirmed?.Invoke(fightNumber,picked);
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

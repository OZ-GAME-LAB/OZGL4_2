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

        [Header("드롭 연동 전 검수용 보상")]
        public bool useTestRewards;
        public bool randomizeTestChests=true;
        readonly System.Random rewardRoll=new();
        public Chest normal, midBoss, finalBoss;
        public Chest[] extraMid, extraFinal;
        [Header("상자별 골드 미지정 시 등급별 임시값")]
        public Vector3Int defaultGold=new(10,22,36);
        public RunChest coffer;
        public RunCoin coin;
        public RunLootAudio lootAudio=new();
        Chest[] rewards;
        ItemData[] offered;
        bool paid;
        int fightNumber;
        public int FightNumber => fightNumber;
        public event Action<int,int[]> LootConfirmed;

        public bool SupplyChest(BattleController owner,Chest value)=>SupplyChests(owner,new[]{value});

        // 전투별 확정 목록 한 번 수신
        public bool SupplyChests(BattleController owner,IReadOnlyList<Chest> list)
        {
            if(owner==null || owner!=battle || rewards!=null || paid || (!fighting && !resolving)
                || list==null || list.Count==0)return false;
            var snapshot=new Chest[list.Count];
            long coins=0,xp=0;
            for(int i=0;i<list.Count;i++){
                var value=list[i];
                if(value==null || value.gold<0 || value.experience<0 || value.items==null
                    || value.items.Any(x=>!x || (!ui.inventory.library.Find(x)?.sprite && !x.Icon)
                        || x.Data.width<1 || x.Data.height<1))return false;
                int grade=Mathf.Clamp(value.grade,1,3);
                int amount=value.gold>0?value.gold:Mathf.Max(1,defaultGold[grade-1]);
                coins+=amount;
                xp+=value.experience;
                if(coins>int.MaxValue-Wallet.Gold || xp>int.MaxValue)return false;
                snapshot[i]=new Chest{grade=grade,title=value.title,gold=amount,
                    experience=value.experience,items=value.items.ToArray()};
            }
            rewards=snapshot;
            return true;
        }

        // 복사 씬용 가상 드롭. 경험치는 전투별 고정
        Chest[] RollTestChests(System.Random rng,int xp)
        {
            int count=rng.Next(1,5);
            int total=rng.Next(Math.Max(3,count),6);
            var result=new Chest[count];
            var templates=new[]{normal,midBoss,finalBoss};
            var pool=ui.inventory.library.entries
                .Where(e=>e.item && e.model && e.sprite)
                .Select(e=>e.item)
                .Where(d=>d.Data.effectKey is not ("Burn" or "Boost" or "Weaken")).ToList();
            for(int i=0;i<count;i++){
                int tier=rng.Next(3);
                var sample=templates[tier];
                result[i]=new Chest{grade=tier+1,title=sample.title,experience=i==0?xp:0};
            }
            int first=rng.Next(count);
            for(int j=0;j<total;j++){
                var chest=result[(j+first)%count];
                var choices=pool.Where(d=>(int)d.Data.tier==chest.grade-1).ToArray();
                if(choices.Length==0)choices=templates[chest.grade-1].items;
                if(choices.Length==0)continue;
                var item=choices[rng.Next(choices.Length)];
                pool.Remove(item);
                chest.items=chest.items.Append(item).ToArray();
            }
            return result;
        }

        void StartReward()
        {
            if(rewards==null && useTestRewards){
                var type=map.Current.Type;
                var main=type switch{NodeType.FinalBoss=>finalBoss,NodeType.MidBoss=>midBoss,_=>normal};
                var extra=type switch{NodeType.FinalBoss=>extraFinal,NodeType.MidBoss=>extraMid,_=>null};
                var preview=new[]{main}.Concat(extra??Array.Empty<Chest>()).ToArray();
                SupplyChests(battle,randomizeTestChests?RollTestChests(rewardRoll,preview.Sum(c=>c.experience)):preview);
            }
            rewards??=Array.Empty<Chest>();
            offered=rewards.SelectMany(c=>c.items).ToArray();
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
                NodeType.FinalBoss=>"최종 보스 격파", NodeType.MidBoss=>"중간 보스 격파", _=>"전투 승리"};
            view.Bind(caption,counts,xp>0?$"경험치 +{xp}":"");
        }

        void AdvanceReward()
        {
            ui.SampleVictory();
            if(paid || ui.clock<VictoryView.Duration && !Root.reduceMotion || ui.clock<.4f ||
                Pointer.current?.press.isPressed==true)return;
            paid=true;
            Level.AddExp(rewards.Sum(c=>c.experience));
            if(!Bag.IsExpanding && rewards.Length==0){FinishLoot(Array.Empty<int>());return;}
            ui.Show("bag");
            ui.inventory.OpenEncounter(false,OpenChest);
        }

        void OpenChest()
        {
            if(rewards.Length==0){FinishLoot(Array.Empty<int>());return;}
            if(!ui.inventory.OpenRewards(offered,Math.Max(1,offered.Length),FinishLoot))
                throw new InvalidOperationException("보상 데이터와 아이콘 연결을 확인하세요.");
            new LootOpening(ui,lootStage,lootMaterial,coffer,coin,lootAudio,rewards,
                $"제{Floor}층",amount=>Wallet.Deposit(amount),()=>Wallet.Gold).BeginOpening();
        }

        void FinishLoot(int[] picked)
        {
            if(!resolving || !paid)return;
            resolving=false;
            ui.Loot?.EndOpening();
            int left=rewards.Sum(c=>c.gold);
            rewards=null;
            offered=null;
            Wallet.Deposit(left);
            LootConfirmed?.Invoke(fightNumber,picked);
            if(map.IsFinalBossCleared)Result(true);
            else{
                combat.Finish();
                ui.Show("map");
            }
            if(left>0)lootAudio.Play(Root,RunLootAudio.Cue.Purse);
        }
    }
}

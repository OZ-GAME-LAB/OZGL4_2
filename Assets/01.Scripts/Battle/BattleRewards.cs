using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OZGL4.BattleCore
{
    // 한 전투의 보상과 수령 상태. 상자 연출을 다시 열어도 정산은 한 번만 한다.
    public sealed class BattleRewards
    {
        public const int MaxChests = 5;

        [Serializable]
        public sealed class Chest
        {
            [Range(1, 3)] public int grade = 1;
            public string title;
            [Min(0)] public int gold, experience;
            public ItemData[] items = Array.Empty<ItemData>();

            internal int TakeGold()
            {
                int amount = gold;
                gold = 0;
                return amount;
            }
        }

        readonly BattleController owner;
        readonly RunGold wallet;
        readonly float multiplier;
        readonly System.Random rewardRoll = new(), tierRoll = new();
        bool arena, filled;
        internal Chest[] Chests { get; private set; }
        internal bool ExperienceGranted { get; private set; }
        internal int Experience { get; private set; }
        internal (int Before, int Gain, int Maximum) Recovery { get; private set; }

        // 승리 화면과 정산이 같은 값을 쓴다. 상자 수와 레벨업 여부는 회복량에 영향을 주지 않는다.
        internal void PrepareRecovery(PlayerStatus player, Dungeon.MapNode node, bool endless)
        {
            if (arena || owner.Phase != BattlePhase.Won || ExperienceGranted || Recovery.Maximum != 0 ||
                node == null || player.IsDead) return;
            if (node.Type != Dungeon.NodeType.MidBoss && !(endless && node.Type == Dungeon.NodeType.FinalBoss)) return;

            Recovery = RecoveryFor(player.CurrentHp, player.MaxHp);
        }

        internal static (int Before, int Gain, int Maximum) RecoveryFor(int hp, int max) =>
            (hp, Mathf.Min(max - hp, Mathf.RoundToInt(max * .3f)), max);

        internal BattleRewards(BattleController owner, RunGold wallet, float multiplier)
        {
            this.owner = owner;
            this.wallet = wallet;
            this.multiplier = multiplier;
        }

        static string Title(int grade) => grade == 1 ? "나무 상자" : grade == 2 ? "은빛 상자" : "황금 상자";

        internal bool Supply(BattleController source, IReadOnlyList<Chest> list)
        {
            if (source == null || source != owner || source.Phase == BattlePhase.Lost ||
                Chests != null || ExperienceGranted || wallet == null || list == null || list.Count > MaxChests ||
                !(multiplier >= 1 && multiplier <= int.MaxValue)) return false;

            var snapshot = new Chest[list.Count];
            long coins = wallet.Gold, xp = 0;
            for (int i = 0; i < list.Count; i++)
            {
                var chest = list[i];
                if (chest == null || chest.grade is < 1 or > 3 || chest.gold < 0 || chest.experience < 0) return false;
                var items = chest.items ?? Array.Empty<ItemData>();
                if (items.Any(x => !x || x.Data.width < 1 || x.Data.height < 1)) return false;
                int grade = chest.grade;
                int basic = chest.gold > 0 ? chest.gold : grade == 1 ? 10 : grade == 2 ? 22 : 36;
                // 기습 보너스는 상자별 골드에만 한 번 적용한다. 1.3f의 부동소수점 오차로 13이 12가 되지 않게 한다.
                decimal amount = decimal.Truncate(basic * (decimal)multiplier);
                xp += chest.experience;
                if (coins + amount > int.MaxValue || xp > int.MaxValue) return false;
                coins += (int)amount;
                snapshot[i] = new Chest { grade = grade, title = string.IsNullOrEmpty(chest.title) ? Title(grade) : chest.title,
                    gold = (int)amount, experience = chest.experience, items = items.ToArray() };
            }
            Chests = snapshot;
            Experience = (int)xp;
            return true;
        }

        // 투기장은 승수별로 이미 추첨한 상자다. 기본 골드와 일반 전리품을 덧붙이지 않는다.
        internal bool SupplyArena(List<ArenaRun.Rewards.Prize> boxes)
        {
            if (arena || ExperienceGranted || Chests?.Length > 0) return false;
            arena = true;
            Chests = new Chest[boxes?.Count ?? 0];
            for (int i = 0; i < Chests.Length; i++)
            {
                int grade = Math.Min(3, i + 1);
                Chests[i] = new Chest { grade = grade, title = Title(grade),
                    gold = boxes[i].Gold, items = boxes[i].Drops.ToArray() };
            }
            return true;
        }

        internal bool BeginPayment()
        {
            if (Chests == null || ExperienceGranted) return false;
            ExperienceGranted = true;
            return true;
        }

        internal bool Collect(int index)
        {
            if (!ExperienceGranted || Chests == null || index < 0 || index >= Chests.Length) return false;
            int amount = Chests[index].TakeGold();
            if (amount <= 0) return false;
            wallet.Deposit(amount);
            return true;
        }

        internal bool Finish(out int remainder)
        {
            remainder = 0;
            if (!ExperienceGranted || Chests == null) return false;
            foreach (var chest in Chests) remainder += chest.TakeGold();
            Chests = null;
            RandomSlots.Clear();
            wallet.Deposit(remainder);
            return true;
        }

        // 지정된 아이템은 유지하고 나머지만 상자 등급에 맞춰 전투당 총 3~5개
        internal readonly List<(Chest chest,int index)> RandomSlots = new();
        internal void Fill(BagInventory bag, Func<ItemData, bool> available, int pipeCount, float progress, Dungeon.MapNode node)
        {
            if (arena || filled || !ExperienceGranted || Chests == null) return;
            RandomSlots.Clear();
            var rewards = Chests;
            var empty=rewards.Where(c=>c.items.Length==0).ToArray();
            if(empty.Length==0)return;
            var database=DataManager.Instance;
            if(!database){
                Debug.LogError("전리품을 뽑을 DataManager가 없습니다.");
                return;
            }
            filled = true;
            var taken=rewards.SelectMany(c=>c.items).Select(d=>d.Data.FamilyId).ToHashSet();
            var pools=new List<(ItemData item,int weight)>[3];
            foreach(var item in database.AllItems){
                if(!item)continue;
                // 해금하지 않은 아이템은 상자에서 제외
                if(!WeaponTiers.InSupply(item.Data,node?.Floor ?? 0))continue;
                var data=item.Data;
                if(data.category==ItemCategory.Event || data.width<1 || data.height<1 ||
                   !ItemSupplyTable.Loot(data.id,out int grade,out int weight) ||
                   data.Effect==EffectKey.Unknown)continue;
                // 맥동 코어 중복 획득 방지
                if(ItemSupplyTable.CoreOwned(data,bag))continue;
                if(!available(item) || !taken.Add(data.FamilyId))continue;
                (pools[grade-1]??=new()).Add((item,weight));
            }

            // 관은 일반 전리품 후보에서 빼고 추가 지급 후보로만 사용
            var pipes=pools.Where(p=>p!=null).SelectMany(p=>p).Select(e=>e.item)
                .Where(d=>ItemLinks.IsPipe(d.Data.Effect)).ToArray();
            foreach(var pool in pools)pool?.RemoveAll(e=>ItemLinks.IsPipe(e.item.Data.Effect));

            // 첫 바퀴에 상자마다 한 개씩. 같은 등급은 한 줄에서 순서대로 꺼내 중복 방지.
            int count=Math.Max(empty.Length,rewardRoll.Next(3,6)-rewards.Sum(c=>c.items.Length));
            // 영구 강화의 행운: 확률에 따라 전리품 하나 추가
            if(OZGL4.Growth.RunGrowth.RollLuck(rewardRoll))count++;
            int start=rewardRoll.Next(empty.Length);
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
                var item = queue.Dequeue();
                var drop = node == null ? item : WeaponTiers.Supply(item, node.Floor, node.Type, tierRoll);
                RandomSlots.Add((chest,chest.items.Length));
                chest.items=chest.items.Append(drop == item || available(drop) ? drop : item).ToArray();
                skipped=0;
                count--;
            }
            if(count>0)Debug.LogWarning($"상자에 넣을 수 있는 전리품이 {count}개 부족합니다.");
            AddPipes(empty,pipes,bag,pipeCount,progress);
        }

        // 맥동 코어가 있을 때 일반 전리품과 별도로 관을 pipeCount개 추가 지급.
        // 관마다 층 진행도에 따른 티어 확률로 따로 뽑으므로 같은 관이 두 번 나올 수 있다. 담을 상자는 무작위.
        void AddPipes(Chest[] empty,ItemData[] pipes,BagInventory bag,int pipeCount,float progress)
        {
            if(pipes.Length==0 || !ItemSupplyTable.HasCore(bag))return;
            for(int i=0;i<pipeCount;i++){
                var shuffled=pipes.OrderBy(_=>rewardRoll.Next());
                var pipe=MarketCatalog.ShelfOrder(shuffled,progress,rewardRoll).First();
                var chest=empty[rewardRoll.Next(empty.Length)];
                chest.items=chest.items.Append(pipe).ToArray();
            }
        }
    }
}

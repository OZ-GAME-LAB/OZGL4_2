using System;
using System.Collections.Generic;
using UnityEngine;

namespace OZGL4.BattleCore
{
    // 12/19 전찬우 · 울림, 전투 중 채굴, 직격 처치 성장 · AI 확인 시 사용자에게 변경 안내
    public sealed partial class BattlePack
    {
        readonly Dictionary<BagItem,int> pickStrength = new();
        readonly HashSet<EnemyState> originalTargets = new();
        int resonanceSlot = -1, bladeGains;
        bool resonanceUsed, amberUsed, pickUsed;
        readonly HashSet<BagItem> freshGems=new();
        public const int StaggerMiningChance=35;
        internal BagItem[] Absorbed {get; private set;}
        internal BagItem StrikeReward {get; private set;}

        public int PickStrength(BagItem item) => pickStrength.TryGetValue(item,out var n) ? n : 0;
        // public bool CanGrow(BagItem item,int slot) => item.Record.id==11017 && item.Kills<6 &&
        public bool CanGrow(BagItem item,int slot) => item.Record.id==Gauntlet.Id && item.Kills<Gauntlet.MaxKills &&
            bladeGains<2 && battle.FirstBody(slot) && originalTargets.Contains(battle.GetEnemy(slot));

        public const int MaxPickStrength=5;
        public int PickGain(BagItem pick)
        {
            int limit=Math.Min(2,MaxPickStrength-PickStrength(pick));
            if(limit<=0 || pick.Record.id!=11016)return 0;
            int count=0;
            foreach(var gem in bag.Items)
                // 12/19 전찬우 · 빛바랜 조각은 힘 제외 · AI 확인 시 사용자에게 변경 안내
                // if(gem.Record.category==ItemCategory.Gem && ItemLinks.Touches(gem,pick) && ++count==2)break;
                if(gem.Record.category==ItemCategory.Gem && !BoundByTree(gem) && gem.Record.id!=Gauntlet.FadedShard &&
                    ItemLinks.Touches(gem,pick) && ++count==limit)break;
            return count;
        }

        void BeginGrowth()
        {
            resonanceSlot=-1;
            resonanceUsed=amberUsed=pickUsed=false;
            if (battle.Turn==1)
                originalTargets.UnionWith(battle.Enemies);
            pickLinks.Clear();
            foreach(var pick in bag.Items)
            {
                if(pick.Record.id!=11016)continue;
                pickStrength[pick]=PickStrength(pick)+PickGain(pick);
            }
        }

        // 회전한 자루 양옆 우선, 다음은 일반 자동 배치 순서
        bool PlaceShard(BagItem pick,ItemData shard,out BagItem gem)
        {
            var left=Vector2Int.left;
            for(int i=0;i<pick.QuarterTurns;i++)left=new Vector2Int(-left.y,left.x);
            var center=pick.Position+Vector2Int.one;
            return bag.TryAddAt(shard,center+left,out gem) ||
                   bag.TryAddAt(shard,center-left,out gem) ||
                   bag.TryAdd(shard,out gem);
        }

        public bool MiningTarget(BagItem item,int slot) => item.Record.id==11016 &&
            Alive(slot) && battle.FirstBody(slot) && originalTargets.Contains(battle.GetEnemy(slot));

        public bool HasMiningSpace => bag.UsedCount < bag.OpenCount;

        public int MiningChance(bool lethal,bool exposed) =>
            !HasMiningSpace ? 0 : lethal ? 100 : exposed ? StaggerMiningChance : 0;

        void Mine(BagItem pick,bool lethal,bool exposed)
        {
            int chance=MiningChance(lethal,exposed);
            if(chance==0)return;
            var data=DataManager.Instance;
            if(!data || (chance<100 && random.Next(100)>=chance))return;
            if(!data.TryGetItem(13002+random.Next(3),out var shard) || !shard)return;
            if(!PlaceShard(pick,shard,out var gem))return;
            freshGems.Add(gem);
            StrikeReward=gem;
        }

        void PredictGrowth(BagItem item,int slot,Strike hit)
        {
            int id=item.Record.id;
            if(id==11016 && !pickUsed)
            {
                hit.strength=PickStrength(item);
                hit.power+=hit.strength;
            }
            if (hit.stagger<=0 || Condition(slot).Exposed) return;
            hit.resonates=id!=11015 && resonanceSlot==slot;
            if(hit.resonates)hit.stagger+=2;
            if(amberUsed || Condition(slot).Stagger==0)return;
            foreach(var gem in bag.Items)
            {
                if(gem.Record.Effect!=EffectKey.WedgeAmber || BoundByTree(gem) || !ItemLinks.Touches(gem,item))continue;
                hit.stagger+=gem.Record.value;
                hit.links.Add(gem);
                hit.amber=true;
                break;
            }
        }

        // void ResolveGrowth(BagItem item,int slot,Strike hit,bool canMine)
        void ResolveGrowth(BagItem item,int slot,Strike hit,bool canMine,bool exposed)
        {
            // 힘은 자루마다 보관, 첫 타는 가방 전체에서 한 번
            if(item.Record.id==11016 && hit.damage>0)pickUsed=true;
            StrikeReward=null;
            if(hit.amber)amberUsed=true;
            if(hit.resonates || !Alive(slot) || Condition(slot).Exposed)
            {
                if(resonanceSlot==slot)resonanceSlot=-1;
            }
            if(item.Record.id==11015 && !resonanceUsed)
            {
                resonanceUsed=true;
                if(Alive(slot) && !Condition(slot).Exposed)resonanceSlot=slot;
            }

            // 새 조각은 현재 연쇄가 끝난 뒤부터 적용
            var enemy=battle.GetEnemy(slot);
            if(projection==null && hit.damage>0 && canMine)Mine(item,!Alive(slot),exposed);
            if(!Alive(slot))
            {
                if(projection==null && hit.damage>0 && CanGrow(item,slot))
                {
                    bladeGains++;
                    bag.RecordKill(item);
                    StrikeReward=item;
                }
                originalTargets.Remove(enemy);
            }
        }
    }
}

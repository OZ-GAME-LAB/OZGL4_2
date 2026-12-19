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
        // 12/19 전찬우 · 그로기 채굴만 전투당 한 번 · AI 확인 시 사용자에게 변경 안내
        // bool resonanceUsed, amberUsed, pickUsed, mined;
        bool resonanceUsed, amberUsed, pickUsed, staggerMined;
        // BagItem newShard;
        readonly HashSet<BagItem> freshGems=new();
        public const int StaggerMiningChance=35;
        internal BagItem[] Absorbed {get; private set;}
        internal BagItem StrikeReward {get; private set;}

        // public bool Mined => mined;
        public bool StaggerMined => staggerMined;
        public int PickStrength(BagItem item) => pickStrength.TryGetValue(item,out var n) ? n : 0;
        // public bool CanGrow(BagItem item,int slot) => item.Record.id==11017 && item.Kills<6 &&
        public bool CanGrow(BagItem item,int slot) => item.Record.id==Gauntlet.Id && item.Kills<Gauntlet.MaxKills &&
            bladeGains<2 && originalTargets.Contains(battle.GetEnemy(slot));

        void BeginGrowth()
        {
            resonanceSlot=-1;
            resonanceUsed=amberUsed=pickUsed=false;
            if (battle.Turn==1)
                originalTargets.UnionWith(battle.Enemies);
            foreach(var pick in bag.Items)
            {
                if(pick.Record.id!=11016)continue;
                int count=0;
                foreach(var gem in bag.Items)
                    // 12/19 전찬우 · 빛바랜 조각은 힘 제외 · AI 확인 시 사용자에게 변경 안내
                    // if(gem.Record.category==ItemCategory.Gem && ItemLinks.Touches(gem,pick) && ++count==2)break;
                    if(gem.Record.category==ItemCategory.Gem && gem.Record.id!=Gauntlet.FadedShard &&
                        ItemLinks.Touches(gem,pick) && ++count==2)break;
                pickStrength[pick]=Math.Min(5,PickStrength(pick)+count);
            }
        }

        // 자루 가운데의 좌우 두 칸만 검사. 도구 기준 왼쪽부터 회전
        public bool MiningSpace(BagItem pick,out Vector2Int cell)
        {
            var left=Vector2Int.left;
            for(int i=0;i<pick.QuarterTurns;i++)left=new Vector2Int(-left.y,left.x);
            var center=pick.Position+Vector2Int.one;
            cell=center+left;
            if(bag.IsOpen(cell) && bag.ItemAt(cell)==null)return true;
            cell=center-left;
            return bag.IsOpen(cell) && bag.ItemAt(cell)==null;
        }

        // 12/19 전찬우 · 막타 우선, 타격 직전 그로기만 추첨 · AI 확인 시 사용자에게 변경 안내
        // public bool CanMine(BagItem item,int slot) => !mined && item.Record.id==11016 &&
        //     Alive(slot) && originalTargets.Contains(battle.GetEnemy(slot)) && Condition(slot).Exposed &&
        //     MiningSpace(item,out _);
        public bool MiningTarget(BagItem item,int slot) => item.Record.id==11016 &&
            Alive(slot) && originalTargets.Contains(battle.GetEnemy(slot));

        public int MiningChance(bool lethal,bool exposed) =>
            lethal ? 100 : exposed && !staggerMined ? StaggerMiningChance : 0;

        void Mine(BagItem pick,bool lethal,bool exposed)
        {
            int chance=MiningChance(lethal,exposed);
            if(chance==0 || !MiningSpace(pick,out var cell))return;
            var data=DataManager.Instance;
            if(!data || (chance<100 && random.Next(100)>=chance))return;
            if(!data.TryGetItem(13002+random.Next(3),out var shard) ||
                !bag.TryAddAt(shard,cell,out var gem))return;
            if(!lethal)staggerMined=true;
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
                if(gem.Record.Effect!=EffectKey.WedgeAmber || !ItemLinks.Touches(gem,item))continue;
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

            // 새 조각은 다음 사용부터. 현재 코어 연쇄의 후속 타격은 추첨 전 예측과 동일
            var enemy=battle.GetEnemy(slot);
            // if(projection==null && hit.damage>0 && canMine && MiningSpace(item,out var cell))
            // {
            //     var data=DataManager.Instance;
            //     if(data && data.TryGetItem(13002+random.Next(3),out var shard) &&
            //         bag.TryAddAt(shard,cell,out newShard))
            //     {
            //         mined=true;
            //         StrikeReward=newShard;
            //     }
            // }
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

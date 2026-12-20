using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OZGL4.BattleCore
{
    // 12/18 전찬우 추가 · 직격 예측과 실제 공격 계산 공유 · AI 확인 시 사용자에게 변경 안내
    public sealed partial class BattlePack
    {
        // 가방에 맡긴 첫 공격. 미리보기는 복사본에서만 소모한다.
        int borrowedPower;
        internal void LendAttack()=>borrowedPower=5;

        public sealed class Strike
        {
            public int power,damage,stagger;
            public ItemLinks.ProjectilePath path;
            public int TotalStagger => stagger + path.ExtraStagger;
            public bool pierce,magic,bowBonus;
            internal bool twin;
            internal bool amber;
            public bool resonates;
            public int strength;
            public bool combo;
            public readonly List<BagItem> links=new();
        }

        bool Twin(BagItem gem,BagItem item) => !twinBonus && previous!=null &&
            previous.Record.id!=item.Record.id && ItemLinks.Touches(gem,item) && ItemLinks.Touches(gem,previous);

        // 12/19 전찬우 · 각성 타격별 실제 소모량 반영 · AI 확인 시 사용자에게 변경 안내
        // public Strike Predict(BagItem item,int slot,int percent=100)
        public Strike Predict(BagItem item,int slot,int percent=100,int mana=-1)
        {
            var d=item.Record;
            // var hit=new Strike { power=d.value+Math.Max(0,item.Enhancement-1),
            int power=item.Awakened ? Gauntlet.ChargedPower(mana<0?actor.CurrentMp:mana) : d.value;
            var hit=new Strike { power=power+Math.Max(0,item.Enhancement-1),
                pierce=piercing || d.Effect==EffectKey.Pierce,
                magic=d.Effect is EffectKey.ArcaneDamage or EffectKey.Censer };
            if (!Alive(slot)) return hit;
            bool plus=item.Enhancement>0;
            bool fresh=!first.Contains(item);
            hit.stagger=d.id switch {
                11004=>4,11006 or 11007=>2,11009=>3,
                11015=>2,11017=>0,
                11010=>plus && fresh ? 7:6,11012=>plus && fresh ? 4:3,
                11013=>2,11014 or 14005=>0,_=>1
            };
            // 12/19 전찬우 · 새 무기 마력 부여는 단계별 피해 +1 · AI 확인 시 사용자에게 변경 안내
            if(plus && d.id is 11015 or 11016 or 11017)hit.power++;
            PredictGrowth(item,slot,hit);
            if (d.id==11001 && previous==item && slot==previousSlot && !swordBonus)
            {
                hit.power+=plus?4:2;
                hit.combo=true;
            }
            if (d.id==11007) hit.power+=2*Rage(item);
            if (d.Effect==EffectKey.Flail && !flailBonus) hit.power+=Math.Min(lastBlocked,plus?6:4);
            if (d.Effect is EffectKey.WindBow or EffectKey.SteelCrossbow)
            {
                var shot=ItemLinks.Shot(bag,item);
                hit.path=shot;
                if (d.Effect==EffectKey.WindBow)
                {
                    hit.bowBonus=fresh && plus && shot.open>=2;
                    hit.power+=shot.open+(hit.bowBonus?2:0);
                }
            }
            if (plus && d.id==11003 && fresh && enemies.Guarded(slot)) hit.stagger+=2;
            if (!ItemLinks.LeavesEcho(item))
            {
                hit.power+=3*echo;
                if (echoPlus) hit.stagger+=2;
            }
            if (!boosted) hit.power+=boost;
            hit.power+=borrowedPower;
            if (item==lucky)
            {
                var die=Find(EffectKey.GamblerDie);
                hit.power+=die.Record.value;
                hit.links.Add(die);
            }
            if (ItemLinks.Direct(item))
            {
                foreach (var gem in bag.Items)
                {
                    // 12/19 전찬우 · 연쇄 중 새 보석 전부 제외 · AI 확인 시 사용자에게 변경 안내
                    // if (gem==newShard) continue;
                    if (freshGems.Contains(gem)) continue;
                    if (spent.Contains(gem)) continue;
                    var key=gem.Record.Effect;
                    if (key==EffectKey.TwinRuby && !hit.twin && Twin(gem,item)) hit.twin=true;
                    else if (key==EffectKey.AdjacentAttackBonus)
                    {
                        if (!ItemLinks.Trace(bag,gem).Contains(item)) continue;
                    }
                    else if (key!=EffectKey.ColumnAttackBonus || !InventoryActions.Affects(gem,item)) continue;
                    hit.power+=gem.Record.value+gem.Enhancement;
                    hit.links.Add(gem);
                }
            }
            hit.power=battle.Statuses.ModifyPlayerDamage(hit.power);
            hit.damage = projection == null
                ? enemies.DirectHit(slot,hit.power,hit.magic,hit.pierce,percent,true)
                : Math.Clamp(enemies.ProjectPower(slot,hit.power,hit.magic,hit.pierce,percent,
                    Condition(slot).Exposed), 0, projection.Targets[slot].Hp);
            return hit;
        }

        int BasicPower(int amount) => battle.Statuses.ModifyPlayerDamage(amount+echo*3+borrowedPower+(boosted?0:boost));
        internal int Basic(int slot,int amount) =>
            enemies.DirectHit(slot,BasicPower(amount),false,piercing,100,false);

        internal void FinishBasic(int slot)
        {
            previous=null;
            SpendDirect(slot);
        }

        void SpendDirect(int slot)
        {
            borrowedPower=0;
            piercing=false;
            if(boost>0)boosted=true;
            if (mark>=0 && Math.Abs(mark-slot)==1 && Alive(mark))
            {
                Extra(mark,4);
                if(markPlus && Alive(mark)) Condition(mark).AddStagger(2);
            }
            mark=-1;
            if (echoPlus && Alive(slot)) Condition(slot).AddStagger(2);
            echo=storedEcho=0;
            echoPlus=false;
        }

        // ItemLinks.ProjectilePath Attack(BagItem item,int slot,int percent,List<BagItem> links)
        ItemLinks.ProjectilePath Attack(BagItem item,int slot,int percent,List<BagItem> links,int cost)
        {
            var d=item.Record;
            bool plus=item.Enhancement>0;
            // var hit=Predict(item,slot,percent);
            var hit=Predict(item,slot,percent,cost);
            // 12/19 전찬우 · 그로기 진입타 제외, 처치와 추첨 구분 · AI 확인 시 사용자에게 변경 안내
            // bool canMine=projection==null && CanMine(item,slot);
            bool canMine=projection==null && MiningTarget(item,slot);
            bool exposed=canMine && Condition(slot).Exposed;
            bool guard=enemies.Guarded(slot);
            bool maker=ItemLinks.LeavesEcho(item);
            if (projection != null) ProjectHit(slot, hit.damage);
            else
            {
                int applied=enemies.DirectHit(slot,hit.power,hit.magic,hit.pierce,percent,false);
                // 12/19 전찬우 · 실제로 준 피해만 채굴과 처치에 반영 · AI 확인 시 사용자에게 변경 안내
                hit.damage=applied;
                battle.ItemDamage(slot,applied);
            }
            links.AddRange(hit.links);
            spent.UnionWith(hit.links);
            if (lucky==item) lucky=null;
            if (hit.twin) twinBonus=true;
            if (hit.combo) swordBonus=true;
            if (d.Effect==EffectKey.Flail) flailBonus=true;
            if (d.id==11007) anger[item]=plus && Rage(item)==3?1:0;
            previous=item;
            previousSlot=slot;
            if (Alive(slot) && Condition(slot).AddStagger(hit.stagger) && d.id==11004)
                Neighbors(slot,n=>Condition(n).AddStagger(plus?3:2));
            // ResolveGrowth(item,slot,hit,canMine);
            ResolveGrowth(item,slot,hit,canMine,exposed);
            bool keepEcho=echoPlus;
            echoPlus=false;
            int savedEcho=echo, savedCarry=storedEcho;
            SpendDirect(slot);
            if (maker)
            {
                int layers=d.id==11008?2:1;
                var pearl=bag.Items.FirstOrDefault(i=>i.Record.Effect==EffectKey.EchoPearl && ItemLinks.Touches(i,item));
                if (pearl!=null) links.Add(pearl);
                echo=pearl!=null ? Math.Min(3,savedEcho+layers) : Math.Max(savedEcho,layers);
                storedEcho=savedCarry;
                if (plus || layers==2)
                {
                    storedEcho=pearl!=null?Math.Min(3,savedCarry+layers):Math.Max(savedCarry,layers);
                    echoUntil=battle.Turn+1;
                }
                echoPlus=keepEcho || (plus && layers==2);
            }
            if (d.id==11006 && Alive(slot)) {mark=slot;markPlus=plus;}
            if (d.id==11003 && guard) piercing=true;
            if (d.id==11009)
            {
                var local=Vector2Int.one;
                var size=new Vector2Int(2,3);
                for(int i=0;i<item.QuarterTurns;i++)
                {
                    local=BagItem.TurnCell(local,size,1);
                    size=new Vector2Int(size.y,size.x);
                }
                var cell=item.Position+local;
                if (bag.IsOpen(cell) && bag.ItemAt(cell)==null)
                    Neighbors(slot,n=>{Extra(n,4);if(plus && Alive(n))Condition(n).AddStagger(1);});
            }
            if (hit.path.gate!=null && Alive(slot)) ApplyPassage(slot,hit.path);
            if (d.Effect==EffectKey.Censer && Alive(slot) && Condition(slot).Burn>0)
            {
                Extra(slot,Condition(slot).TakeBurn()+(plus && !first.Contains(item)?2:0));
                first.Add(item);
            }
            if(d.Effect!=EffectKey.Censer)first.Add(item);
            return hit.path;
        }

        // 12/18 전찬우 추가 · 무기 직격 후 첫 변환문 효과 1회 · AI 확인 시 사용자에게 변경 안내
        void ApplyPassage(int slot,ItemLinks.ProjectilePath path)
        {
            switch (path.Effect)
            {
                case ItemLinks.Passage.Burn: Status(slot,EffectKey.Burn,2,2); break;
                case ItemLinks.Passage.Stagger: Condition(slot).AddStagger(path.ExtraStagger); break;
                case ItemLinks.Passage.Weaken: Status(slot,EffectKey.Weaken,3,1); break;
            }
        }
    }
}

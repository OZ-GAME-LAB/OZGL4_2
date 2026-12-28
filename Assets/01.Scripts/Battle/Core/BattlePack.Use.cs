using System;
using System.Collections.Generic;
using System.Linq;

namespace OZGL4.BattleCore
{
    // 12/18 전찬우 추가 · 연쇄 실행과 실제 사용분 정산 · AI 확인 시 사용자에게 변경 안내
    public sealed partial class BattlePack
    {
        public sealed class Plan
        {
            public int cost;
            public string error;
            public int MissingMana { get; internal set; }
            public readonly List<BagItem> steps=new();
            public readonly List<BagItem> pipes=new();
            public bool Valid => error==null;
            // 12/19 전찬우 · 코어 경로의 룰렛도 턴당 한 번 · AI 확인 시 사용자에게 변경 안내
            public BagItem Wheel { get; private set; }
            internal List<IGrouping<int,BagItem>> Options { get; private set; }
            public int WheelBonus => Wheel==null ? 0 : WheelPercent(Wheel,Options.Count)-100;

            // 12/19 전찬우 · 일반 장비 비용과 건틀렛당 1마나 확보 · AI 확인 시 사용자에게 변경 안내
            internal int gloves, fixedCost;
            internal BattlePack owner;
            internal bool core;
            internal bool MayAwaken => gloves>0 || Options!=null && Options.Any(g=>g.Any(w=>w.Awakened));

            internal (int minimum,int count,int rebate) Budget(int discount,BagItem rolled)
            {
                int count=gloves+(rolled?.Awakened==true?1:0);
                int normal=fixedCost+(rolled!=null && !rolled.Awakened?owner.ManaCost(rolled,core):0);
                int rebate=steps.Count>1 ? Math.Min(discount,Math.Max(0,normal-(count==0?1:0))) : 0;
                return (normal-rebate+count,count,rebate);
            }

            internal bool AddWheel(BagInventory bag, BagItem wheel)
            {
                if (Wheel!=null) return false;
                var nearby=ItemLinks.NearbyWeapons(bag,wheel);
                if (nearby.Count==0) return false;
                Wheel=wheel;
                steps.Add(wheel);
                Options=GroupWeapons(nearby);
                // 사용 조건은 최대 비용, 실제 차감은 추첨 결과 기준
                // cost+=nearby.Max(w=>w.Record.manaCost);
                return true;
            }
        }

        public static bool NeedsTarget(BagItem item) => item.Record.category==ItemCategory.Weapon ||
            item.Record.Effect is EffectKey.Weaken or EffectKey.Pierce or EffectKey.SealBuff or EffectKey.Ember;

        public Plan Preview(BagItem item,int slot)
        {
            var plan=new Plan { owner=this, core=item?.Record.Effect==EffectKey.PulseCore };
            if (stopped || battle.Phase!=BattlePhase.PlayerTurn || bag.IsExpanding ||
                item==null || bag.Find(item.Uid)!=item) { plan.error="지금은 사용할 수 없어.";return plan; }
            var d=item.Record;
            if (!ItemLinks.CanUse(d)) {plan.error="가방에 두면 효과가 적용돼.";return plan;}
            if (d.Effect==EffectKey.PulseCore)
            {
                if (coreUsed) plan.error="이번 턴에 코어를 이미 썼어.";
                // plan.steps.AddRange(ItemLinks.Trace(bag,item,plan.pipes));
                // plan.cost=plan.steps.Sum(i=>i.Record.manaCost);
                var nodes=ItemLinks.Trace(bag,item,plan.pipes);
                foreach(var node in nodes)
                {
                    if(node.Record.Effect==EffectKey.BladeWheel)
                    {
                        if(!wheelUsed)plan.AddWheel(bag,node);
                        continue;
                    }
                    plan.steps.Add(node);
                    // plan.cost+=node.Record.manaCost;
                    if(node.Awakened)plan.gloves++;
                    else plan.fixedCost+=ManaCost(node,true);
                }
                if (plan.Valid && plan.steps.Count==0)
                    plan.error=nodes.Count==0?"화살촉 앞에 장비나 관을 연결해 줘.":
                        wheelUsed?"이번 턴에 룰렛을 이미 돌렸어.":"룰렛 옆에 직격 무기를 놓아 줘.";
                // if (plan.steps.Count>=2) plan.cost=Math.Max(1,plan.cost-d.value);
            }
            else if (d.Effect==EffectKey.BladeWheel)
            {
                if (wheelUsed) plan.error="이번 턴에 룰렛을 이미 돌렸어.";
                // plan.steps.AddRange(ItemLinks.NearbyWeapons(bag,item));
                // if (plan.steps.Count==0) plan.error="룰렛 옆에 직격 무기를 놓아 줘.";
                // else plan.cost=plan.steps.Max(i=>i.Record.manaCost);
                else if(!plan.AddWheel(bag,item)) plan.error="룰렛 옆에 직격 무기를 놓아 줘.";
            }
            else
            {
                plan.steps.Add(item);
                // plan.cost=d.manaCost;
                if(item.Awakened)plan.gloves++;
                else plan.fixedCost=ManaCost(item);
            }
            // 12/19 전찬우 · 비상 주머니 사용 조건과 미리보기 통일 · AI 확인 시 사용자에게 변경 안내
            if(d.Effect==EffectKey.RemedyPouch)
            {
                if(item.Bottles<=0 || item.HealPerBottle<=0) plan.error="주머니에 회복약이 없어.";
                else if(actor.CurrentHp>=actor.MaxHp) plan.error="이미 체력이 가득 찼어.";
            }
            if(plan.steps.Count>0)
            {
                int discount=d.Effect==EffectKey.PulseCore?d.value:0;
                int minimum=plan.Wheel==null ? plan.Budget(discount,null).minimum :
                    plan.Options.Max(group=>group.Max(w=>plan.Budget(discount,w).minimum));
                plan.cost=plan.MayAwaken?Math.Max(minimum,actor.CurrentMp):minimum;
            }
            if (plan.Valid && (plan.Wheel!=null || plan.steps.Any(NeedsTarget)) && !Alive(battle.ResolveTarget(slot))) plan.error="공격할 대상이 없어.";
            if (plan.Valid && !actor.CanUseMp(plan.cost)){
                plan.MissingMana=plan.cost-actor.CurrentMp;
                plan.error=$"마나가 {plan.MissingMana} 더 필요해.";
            }
            return plan;
        }

        public int Guard(BagItem item,List<BagItem> links=null)
        {
            if (item.Record.id==12010) return InventoryActions.BaseAmount(item) + 3*Heat;
            int amount=InventoryActions.BaseAmount(item) + ShieldBonus(item, false);
            if (item.Record.Effect==EffectKey.Crescent)
                return amount+(guarded?item.Record.value:0);
            if (Dungeon.RunMode.Endless && adventurer == 1 && guarded && talent.swapped && item.Record.Effect == EffectKey.Block)
                amount = Math.Min(amount, 5);
            foreach (var gem in bag.Items)
                // 12/19 전찬우 · 연쇄 도중 새 청옥 발동 보류 · AI 확인 시 사용자에게 변경 안내
                // if (!spent.Contains(gem) && gem.Record.Effect==EffectKey.RowBlockBonus && InventoryActions.Affects(gem,item))
                // 12/19 전찬우 · 연쇄 중 새 보석 전부 제외 · AI 확인 시 사용자에게 변경 안내
                // if (gem!=newShard && !spent.Contains(gem) && gem.Record.Effect==EffectKey.RowBlockBonus && InventoryActions.Affects(gem,item))
                if (!freshGems.Contains(gem) && !spent.Contains(gem) && gem.Record.Effect==EffectKey.RowBlockBonus && InventoryActions.Affects(gem,item))
                {
                    amount+=InventoryActions.BaseAmount(gem);
                    links?.Add(gem);
                }
            return amount;
        }

        public bool TryUse(BagItem item,int slot,out string message)=>TryUse(item,slot,out message,out _);

        internal bool TryUse(BagItem item,int slot,out string message,out int missingMana)
        {
            slot=battle.ResolveTarget(slot);
            Plan plan=Preview(item,slot);
            missingMana=plan.MissingMana;
            message=plan.error;
            if (!plan.Valid || revealing) return false;
            var d=item.Record;
            // if (d.Effect==EffectKey.RemedyPouch)
            // {
                // item.AutoDrink=!item.AutoDrink;
                // message=item.AutoDrink?"자동 회복을 켰어.":"자동 회복을 껐어.";
                // return true;
            // }
            revealing=true;
            try
            {
                int turn=battle.Turn;
                bool core=d.Effect==EffectKey.PulseCore;
                if (core)
                {
                    coreUsed=true;
                    Triggered?.Invoke(item,plan.pipes,default);
                }
                // 12/19 전찬우 · 실제 순서가 왔을 때만 추첨 · AI 확인 시 사용자에게 변경 안내
                // if (d.Effect==EffectKey.BladeWheel)
                // {
                //     wheelUsed=true;
                //     var groups=GroupWeapons(plan.steps);
                //     var chosen=Roll(groups);
                //     percent=WheelPercent(item, groups.Count);
                //     plan.steps.Clear();
                //     plan.steps.Add(chosen);
                //     Triggered?.Invoke(item,plan.steps,default);
                // }
                // return ResolveSteps(item, slot, plan.steps, percent, turn);
                return ResolveSteps(item,slot,plan,turn);
            }
            // 12/19 전찬우 · 채굴한 보석은 다음 사용부터 · AI 확인 시 사용자에게 변경 안내
            // finally { revealing=false; }
            // finally { newShard=null; revealing=false; }
            finally { StrikeMana=0; Absorbed=null; freshGems.Clear(); revealing=false; }
        }

        // 12/19 전찬우 · 예측과 실제 사용 순서 및 비용 공유 · AI 확인 시 사용자에게 변경 안내
        internal int StrikeMana {get;private set;}
        internal int GuardedStrikeSlot {get;private set;} = -1;

        bool ResolveSteps(BagItem source, int slot, Plan plan, int turn)
        {
            int used = 0, paid = 0;
            bool threwDice = false;
            bool core = source.Record.Effect == EffectKey.PulseCore;
            // 건틀렛이 쓰는 마나를 확정할 때만 추첨을 앞당김. 룰렛 사용 처리는 발동 시점에만
            BagItem rolled=projection?.RolledWeapon;
            if(plan.Wheel!=null && plan.MayAwaken)rolled??=Roll(plan.Options);
            var (minimum, gloves, rebate)=plan.Budget(core?source.Record.value:0,rolled);
            bool charged=gloves>0;
            int extra=(projection?.Mp??actor.CurrentMp)-minimum;
            foreach (var node in plan.steps)
            {
                if (stopped || battle.Turn != turn || battle.Phase != BattlePhase.PlayerTurn) break;
                bool roll=node==plan.Wheel;
                if ((roll || NeedsTarget(node)) && !Alive(slot)) continue;
                var step=node;
                if(roll)
                {
                    // 같은 장비가 앞 갈래에서 이미 발동했어도 별도 한 번
                    if(projection!=null)step=projection.RolledWeapon;
                    else
                    {
                        wheelUsed=true;
                        // step=Roll(plan.Options);
                        step=rolled??Roll(plan.Options);
                        Triggered?.Invoke(node,new[]{step},default);
                    }
                }
                // int cost = step.Record.manaCost;
                // if (core && used == 1) cost = Math.Max(1 - paid, cost - source.Record.value);
                int cost=ManaCost(step,core);
                if(step.Awakened)
                {
                    // 같은 건틀렛도 발동당 1마나, 마지막 발동에 잔여분 합산
                    cost=--gloves==0 ? 1+extra : 1;
                }
                else if(charged)
                {
                    int refund=Math.Min(cost,rebate);
                    cost-=refund;
                    rebate-=refund;
                }
                else if(core && used==1)
                {
                    cost=Math.Max(1-paid,cost-source.Record.value);
                }
                if (projection == null)
                {
                    int before = actor.CurrentMp;
                    actor.UseMp(cost);
                    battle.BossRecord?.Step(source.Record.id, source == step, before, actor.CurrentMp);
                }
                else projection.Mp -= cost;
                paid += cost;
                used++;
                var links = new List<BagItem>();
                // 12/19 전찬우 · 3단계 직접 공격만 판정, 코어·룰렛·예측 제외 · AI 확인 시 사용자에게 변경 안내
                bool awaken=projection==null && source==step && step.Record.id==Gauntlet.Id &&
                    step.Kills==Gauntlet.MaxKills && !step.Awakened;
                if (projection == null) GuardedStrikeSlot = -1;
                StrikeFury=0;
                StrikeMana=step.Awakened?cost:0;
                // var path = Apply(step, slot, roll ? 100+plan.WheelBonus : 100, links);
                StrikeBeat = PrepareBeat(step,source==step);
                var path = Apply(step, slot, roll ? 100+plan.WheelBonus : 100, links, cost, source==step, core);
                if (step.Record.category == ItemCategory.Consumable) ArmCitrine(step,links);
                if (step.Record.category == ItemCategory.Weapon)
                {
                    coreWeapon |= core;
                    talent.weaponMana += cost;
                }
                if (projection != null)
                {
                    if (projection.CompleteStep(new StepForecast(node, step, cost, links, path, StrikeBeat), echo, enemies)) break;
                    continue;
                }
                // 이번 타격과 보석 연계 정산 후 각성
                threwDice |= step.Record.id == 11034;
                Absorbed=awaken ? bag.Awaken(step) : null;
                if(Absorbed!=null)StrikeReward=step;
                Triggered?.Invoke(step, links, path);
                if (step.Record.category == ItemCategory.Consumable) bag.Remove(step);
                battle.ItemComplete();
            }
            // 12/26 전찬우 · 코어·룰렛과 건틀렛의 소모량을 확정한 뒤에만 환급. AI 검토 시 사용자에게 공유.
            // 한 번에 결제한 연계는 예고한 눈으로 끝까지 처리한다. 미리보기에서는 난수를 쓰지 않는다.
            if (threwDice && projection == null && battle.Turn == turn && battle.Phase == BattlePhase.PlayerTurn && !stopped)
                RollWager();
            if (refundDue && battle.Turn==turn)
            {
                refundDue=false;
                refundSpent=true;
                if (projection!=null)
                {
                    if (projection.Hp>0) projection.Mp=Math.Min(actor.MaxMp,projection.Mp+1);
                }
                else if (!actor.IsDead) actor.RestoreMp(1);
            }
            return used > 0;
        }

        ItemLinks.ProjectilePath Apply(BagItem item,int slot,int percent,List<BagItem> links,int cost,bool manual,bool core)
        {
            var d=item.Record;
            if (ItemLinks.Direct(item) || d.Effect==EffectKey.Pierce)
                // return Attack(item,slot,percent,links);
                return Attack(item,slot,percent,links,cost,manual,core);
            int amount=InventoryActions.BaseAmount(item);
            switch(d.Effect)
            {
                case EffectKey.Block:
                case EffectKey.Crescent:
                    int block = Guard(item,links);
                    if (d.id==12010) forge.heat=0;
                    else ShieldBonus(item, true);
                    if (projection == null) battle.ItemBlock(block);
                    else projection.Block += block;
                    spent.UnionWith(links);
                    ArmShield(item,links);
                    guarded|=ItemLinks.Shield(item);
                    solar|=d.id==12005;
                    silver|=d.id==12003;
                    break;
                case EffectKey.Burn:
                    if (Condition(slot).Burn>0) Neighbors(slot,n=>Status(n,EffectKey.Burn,2,item.Enhancement>0?3:2));
                    Status(slot,EffectKey.Burn,amount,d.duration);
                    break;
                case EffectKey.Ember:Status(slot,EffectKey.Burn,amount,d.duration);break;
                case EffectKey.Weaken:Status(slot,d.Effect,amount,d.duration);break;
                case EffectKey.MassWeaken:
                    foreach(var enemy in battle.Enemies) Status(enemy.Slot,EffectKey.Weaken,amount,d.duration);
                    break;
                case EffectKey.SealBuff:Condition(slot).SealBuff=true;break;
                case EffectKey.Boost:
                    boost=Math.Max(boost,amount);
                    boostUntil=battle.Turn+d.duration-1;
                    break;
                case EffectKey.RemedyPouch:
                    amount=item.HealPerBottle;
                    if(projection==null) bag.DrinkBottle(item);
                    goto case EffectKey.Heal;
                case EffectKey.Heal:
                    if (projection == null) battle.ItemHeal(amount);
                    else projection.Hp = Math.Min(actor.MaxHp, projection.Hp + amount);
                    break;
                case EffectKey.Mana:
                    if (projection == null)
                    {
                        int before = actor.CurrentMp;
                        actor.RestoreMp(amount);
                        battle.BossRecord?.Recovered(actor.CurrentMp - before);
                    }
                    else projection.Mp = Math.Min(actor.MaxMp, projection.Mp + amount);
                    break;
                default:throw new InvalidOperationException(d.effectKey);
            }
            return default;
        }
    }
}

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

            // 코어 전류가 단계마다 쓰는 양. steps 와 순서가 같다.
            internal readonly List<int> prices=new();
            // 코어 전류가 각 단계에 닿았을 때의 양. steps 와 순서가 같다.
            internal readonly List<int> currents=new();
            // 복제관이 추가한 발동이면 그 복제관, 원래 발동이면 null. 코어를 쓸 때만 채우며 steps 와 순서가 같다.
            internal readonly List<BagItem> copiers=new();
            // 각 단계의 장비에 적용되는 공명관들과 늘어나는 피해나 보호막. 없으면 비어 있다. 코어를 쓸 때만 채우며 steps 와 순서가 같다.
            // 전류를 내보내는 순간의 보석으로 정하므로, 연쇄 도중에 새로 얻은 보석은 세지 않는다.
            internal readonly List<ItemLinks.Bonus> tuners=new();
            // 각 단계의 장비에 적용되는 과열관들과 늘어나는 피해나 보호막. 없으면 비어 있다. 코어를 쓸 때만 채우며 steps 와 순서가 같다.
            internal readonly List<ItemLinks.Bonus> heats=new();
            // 이번 전류를 늘리거나 초기화한 관. 지난 순서대로 담고, 다시 늘리면 또 담는다.
            internal readonly List<BagItem> boosts=new();
            // 이번 전류를 늘려 준 증폭관. 지나지 않으면 null
            // public BagItem Charger => pipes.FirstOrDefault(p=>p.Record.Effect==EffectKey.ChargePipe);
            public BagItem Charger => boosts.FirstOrDefault(p=>p.Record.Effect==EffectKey.ChargePipe);
            // 코어 전류가 지나간 구간과, 남은 전류가 벽에 닿은 자리
            internal readonly List<ItemLinks.CurrentLeg> legs=new();
            internal readonly List<ItemLinks.CurrentEnd> ends=new();
            // 전류의 양이 바뀐 자리와 값. 가방 연출의 숫자에 쓴다.
            internal readonly List<ItemLinks.CurrentLevel> levels=new();
            // 각 단계의 장비로 들어온 구간의 순번(legs 기준). 코어를 쓸 때만 채우며 steps 와 순서가 같다.
            internal readonly List<int> arrivals=new();
            // 갈림관마다 처음 지날 때 첫 갈래와 둘째 갈래로 나뉜 전류
            internal readonly Dictionary<BagItem,(int first,int second)> splits=new();
            // 장비를 모두 지나고 남은 전류. 갈래가 여럿이면 갈래마다 남은 양을 더한다.
            public int Leftover { get; internal set; }
            // 전류가 모자라 발동하지 못하고 지나친 장비가 있는지
            public bool Skipped { get; internal set; }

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

        // 기계기사가 직접 누를 수 없고 맥동 코어 연결로만 발동하는 아이템인지 확인한다.
        // 무기와 방어구, 무기를 대신 발동하는 칼날 룰렛이 해당한다.
        public bool CoreOnly(BagItem item) => adventurer==2 && item!=null &&
            (ItemLinks.Equipment(item) || item.Record.Effect==EffectKey.BladeWheel);

        // 코어에서 남은 전류. 턴을 마칠 때 태엽 방벽을 세우는 데 쓴다.
        int surge;

        // 전류를 흘려 발동할 장비와 순서, 단계별 소모량을 계획에 담는다.
        // 룰렛은 가장 비싼 무기까지 감당할 수 있을 때만 돌고, 뽑힌 무기만큼 전류를 쓴다.
        // 각성한 건틀렛은 닿은 순간 그 갈래에 남은 전류를 모두 쓴다.
        void Discharge(BagItem core,Plan plan,int mana,BagItem rolled)
        {
            int Price(BagItem gear,int power) => gear.Awakened ? power : ManaCost(gear,true);
            plan.Leftover=ItemLinks.Flow(bag,core,mana,(node,power) =>
            {
                // 덩굴에 묶인 장비는 발동하지 않고 전류도 쓰지 않은 채 지나간다.
                if (IsBound(node)) return -1;
                int cost;
                if(node.Record.Effect==EffectKey.BladeWheel)
                {
                    if(wheelUsed || plan.Wheel!=null)return -1;
                    var options=ItemLinks.NearbyWeapons(bag,node);
                    if(options.Count==0)return -1;
                    int highest=options.Max(w=>Price(w,power));
                    cost=highest>power || rolled==null ? highest : Price(rolled,power);
                    if(cost<=power)plan.AddWheel(bag,node);
                }
                else
                {
                    cost=Price(node,power);
                    if(cost<=power)
                    {
                        plan.steps.Add(node);
                        if(node.Awakened)plan.gloves++;
                    }
                }
                if(cost>power)plan.Skipped=true;
                else
                {
                    plan.prices.Add(cost);
                    plan.currents.Add(power);
                    plan.copiers.Add(null);
                    plan.tuners.Add(default);
                    plan.heats.Add(default);
                }
                return cost;
            },plan.pipes,
            leg =>
            {
                plan.legs.Add(leg);
                if(!ItemLinks.IsPipe(leg.to.Record.Effect))plan.arrivals.Add(plan.legs.Count-1);
            },plan.ends.Add,
            (fork,first,second) => plan.splits.TryAdd(fork,(first,second)),
            (gear,copier) =>
            {
                // 방금 발동한 장비를 전류 소모 없이 바로 뒤에 한 번 더 넣는다.
                plan.steps.Add(gear);
                plan.prices.Add(0);
                plan.currents.Add(plan.currents[^1]-plan.prices[^2]);
                plan.copiers.Add(copier);
                // 추가 발동에도 공명관과 과열관의 수치가 들어가며, 원래 위력과 함께 복제관의 비율로 줄어든다.
                plan.tuners.Add(plan.tuners[^1]);
                plan.heats.Add(plan.heats[^1]);
                plan.arrivals.Add(plan.arrivals[^1]);
            },plan.boosts.Add,level:plan.levels.Add,blocked: Captured,
            // 방금 발동한 장비에 공명관의 수치를 더한다.
            tune:(_,bonus) => plan.tuners[^1]=bonus,
            // 방금 발동한 장비에 과열관의 열을 더한다.
            heat:(_,bonus) => plan.heats[^1]=bonus);
        }

        // 밸브관의 열린 갈래를 반대쪽으로 바꾼다. 내 턴에만 바꿀 수 있고 마나와 횟수 제한은 없다.
        internal bool TurnValve(BagItem valve)
        {
            if (stopped || revealing || battle.Phase!=BattlePhase.PlayerTurn || valve==null || IsBound(valve) ||
                valve.Record.Effect!=EffectKey.ValvePipe || bag.Find(valve.Uid)!=valve) return false;
            valve.ValveTurn=1-valve.ValveTurn;
            return true;
        }

        // 전투를 시작하고 끝낼 때 모든 밸브관을 처음 열린 갈래로 되돌린다.
        void ResetValves()
        {
            foreach (var item in bag.Items) item.ValveTurn=0;
        }

        // 지금 발동의 효과 비율(%). 복제관의 추가 발동일 때만 100보다 작다.
        int copyPower=100;
        // 지금 발동하는 무기의 피해나 방패의 보호막에 공명관이 더해 주는 수치. 공명관을 지나지 않았으면 0
        int tuned;
        // 지금 발동하는 무기의 피해나 방패의 보호막에 과열관이 더해 주는 수치. 열이 남아 있지 않으면 0
        int heated;
        // 추가 발동의 수치에 비율을 적용한다. 소수점은 버리고, 원래 효과가 있으면 최소 1을 남긴다.
        int Share(int amount) => copyPower==100 || amount<=0 ? amount : Math.Max(1,amount*copyPower/100);

        // mana 로는 아무것도 발동하지 않을 때, 장비를 하나라도 발동하는 데 필요한 가장 적은 마나를 찾는다.
        // 갈림관에서 전류가 나뉘므로 마나를 1씩 늘려 가며 실제로 흘려본다. 발동할 수 있는 장비가 없으면 0.
        int ManaToFire(BagItem core,int mana)
        {
            const int limit=999;
            if(!ItemLinks.Trace(bag,core,blocked: Captured).Any(gear=>!IsBound(gear) && (gear.Record.Effect!=EffectKey.BladeWheel ||
                !wheelUsed && ItemLinks.NearbyWeapons(bag,gear).Count>0)))return 0;
            while(++mana<limit)
            {
                var plan=new Plan { owner=this };
                Discharge(core,plan,mana,null);
                if(plan.steps.Count>0)break;
            }
            return mana;
        }

        public Plan Preview(BagItem item,int slot)
        {
            var plan=new Plan { owner=this, core=item?.Record.Effect==EffectKey.PulseCore };
            if (stopped || battle.KnightBusy || battle.Phase!=BattlePhase.PlayerTurn || bag.IsExpanding ||
                item==null || bag.Find(item.Uid)!=item) { plan.error="지금은 사용할 수 없어.";return plan; }
            var d=item.Record;
            if (IsBound(item)) { plan.error=BindingHint(item); return plan; }
            if (!ItemLinks.CanUse(d)) {plan.error="이건 가방 안에 놔둬. 자리가 중요해.";return plan;}
            if (d.Effect==EffectKey.PulseCore)
            {
                if (coreUsed) plan.error="이번 턴에 코어를 이미 썼어.";
                // 가진 마나를 전부 전류로 내보낸다. 마나가 없을 때는 필요한 마나를 안내하려고 1로 경로를 잰다.
                int power=Math.Max(1,actor.CurrentMp);
                Discharge(item,plan,power,null);
                // 발동할 수 있는 장비가 없으면 하나라도 발동하는 데 필요한 마나를 보여 준다.
                plan.cost=plan.steps.Count>0 ? power : ManaToFire(item,power);
                if (plan.Valid && plan.steps.Count==0 && plan.cost==0 && ItemLinks.Trace(bag,item).FirstOrDefault(IsBound) is { } held) plan.error=BindingHint(held);
                if (plan.Valid && plan.steps.Count==0 && plan.cost==0)
                    plan.error=ItemLinks.Trace(bag,item,blocked: Captured).Count==0?"전류가 지나갈 길에 장비를 놓아 줘.":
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
            // if(plan.steps.Count>0)
            // 코어의 비용은 위에서 전류로 정했으므로 직접 사용한 장비만 계산한다.
            if(plan.steps.Count>0 && d.Effect!=EffectKey.PulseCore)
            {
                int discount=0;
                int minimum=plan.Wheel==null ? plan.Budget(discount,null).minimum :
                    plan.Options.Max(group=>group.Max(w=>plan.Budget(discount,w).minimum));
                plan.cost=plan.MayAwaken?Math.Max(minimum,actor.CurrentMp):minimum;
            }
            if (plan.Valid && (plan.Wheel!=null || plan.steps.Any(NeedsTarget)) && !Alive(battle.ResolveTarget(slot)) &&
                !(enemies.Knights?.IsSoul(slot) == true && battle.CanTarget(slot) &&
                  (plan.Wheel != null || plan.steps.Any(IsDirect)))) plan.error="공격할 대상이 없어.";
            if (plan.Valid && !actor.CanUseMp(plan.cost)){
                plan.MissingMana=plan.cost-actor.CurrentMp;
                plan.error=$"마나가 {plan.MissingMana} 더 필요해.";
            }
            return plan;
        }

        public int Guard(BagItem item,List<BagItem> links=null)
        {
            if (item.Record.id==12010) return InventoryActions.BaseAmount(item) + 3*Heat;
            int amount=InventoryActions.BaseAmount(item);
            // 여러 나무 방패를 번갈아 써도 한 턴의 사용 횟수를 공유한다. 보석과 직업 보너스는 별도로 더한다.
            if (item.Record.id==12001) amount=Math.Max(1,amount-woodUses);
            amount+=ShieldBonus(item, false);
            if (item.Record.Effect==EffectKey.Crescent)
                return amount+(guarded?item.Record.value:0);
            if (Dungeon.RunMode.Endless && adventurer == 1 && guarded && talent.swapped && item.Record.Effect == EffectKey.Block)
                amount = Math.Min(amount, 5);
            foreach (var gem in bag.Items)
                // 12/19 전찬우 · 연쇄 도중 새 청옥 발동 보류 · AI 확인 시 사용자에게 변경 안내
                // if (!spent.Contains(gem) && gem.Record.Effect==EffectKey.RowBlockBonus && InventoryActions.Affects(gem,item))
                // 12/19 전찬우 · 연쇄 중 새 보석 전부 제외 · AI 확인 시 사용자에게 변경 안내
                // if (gem!=newShard && !spent.Contains(gem) && gem.Record.Effect==EffectKey.RowBlockBonus && InventoryActions.Affects(gem,item))
                if (!freshGems.Contains(gem) && !BoundByTree(gem) && !spent.Contains(gem) && gem.Record.Effect==EffectKey.RowBlockBonus && InventoryActions.Affects(gem,item))
                {
                    amount+=InventoryActions.BaseAmount(gem);
                    links?.Add(gem);
                }
            return amount;
        }

        public bool TryUse(BagItem item,int slot,out string message)=>TryUse(item,slot,out message,out _);

        internal bool TryUse(BagItem item,int slot,out string message,out int missingMana)
        {
            // 코어 전용 장비를 직접 누르면 마나를 쓰지 않고 안내만 돌려준다.
            if (CoreOnly(item))
            {
                missingMana=0;
                message="맥동 코어에 연결하고 코어를 눌러 봐.";
                return false;
            }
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
            finally { StrikeMana=0; Absorbed=null; copyPower=100; tuned=heated=0; freshGems.Clear(); revealing=false; }
        }

        // 12/19 전찬우 · 예측과 실제 사용 순서 및 비용 공유 · AI 확인 시 사용자에게 변경 안내
        internal bool BrokeMelee { get; private set; }
        internal bool StrikeEvaded { get; private set; }
        internal int StrikeMana {get;private set;}
        // 마지막 코어 전류가 벽에 닿은 자리. 가방 연출에 쓴다.
        internal IReadOnlyList<ItemLinks.CurrentEnd> CurrentEnds {get;private set;}
        // 마지막 코어 전류가 지나간 구간. 가방 연출에 쓴다.
        internal IReadOnlyList<ItemLinks.CurrentLeg> CurrentLegs {get;private set;}
        // 마지막 코어 전류의 양이 바뀐 자리와 값. 가방 연출에 쓴다.
        internal IReadOnlyList<ItemLinks.CurrentLevel> CurrentLevels {get;private set;}
        // 지금 발동 중인 장비로 전류가 들어온 구간의 순번. 코어로 발동하지 않았으면 -1
        internal int StrikeLeg {get;private set;} = -1;
        internal int GuardedStrikeSlot {get;private set;} = -1;
        // 지금 발동 중인 장비가 노리는 적의 slot
        internal int StrikeSlot {get;private set;} = -1;

        // 대상이 쓰러졌을 때 이어서 노릴 적을 고른다.
        // 도발 중인 적이 먼저이고, 없으면 살아 있는 적 중 slot 이 가장 앞선 적이다. 미리보기에서는 예상 체력으로 판단한다.
        int NextTarget()
        {
            int first=-1;
            foreach (var enemy in battle.Enemies)
            {
                if (!Alive(enemy.Slot)) continue;
                if (enemies.IsTaunting(enemy.Slot)) return enemy.Slot;
                if (first<0) first=enemy.Slot;
            }
            return first;
        }

        bool IsDirect(BagItem item) => ItemLinks.Direct(item) || item.Record.Effect == EffectKey.Pierce;
        Monsters.Knights.KnightBattle KnightState => projection?.Knights ?? enemies.Knights?.Fight;
        Monsters.Knights.Target knightTarget;
        bool followUp;

        bool ResolveSteps(BagItem source, int slot, Plan plan, int turn)
        {
            BrokeMelee = StrikeEvaded = false;
            int used = 0;
            bool threwDice = false;
            var fight = KnightState;
            followUp = false;
            if (fight != null && fight.CanTarget(slot)) knightTarget = fight.Select(slot);
            bool core = source.Record.Effect == EffectKey.PulseCore;
            // 건틀렛이 쓰는 마나를 확정할 때만 추첨을 앞당김. 룰렛 사용 처리는 발동 시점에만
            BagItem rolled=projection?.RolledWeapon;
            // if(plan.Wheel!=null && plan.MayAwaken)rolled??=Roll(plan.Options);
            // 코어도 뽑힌 무기에 따라 뒤로 흐르는 전류가 달라지므로 먼저 추첨한다.
            if(plan.Wheel!=null && (core || plan.MayAwaken))rolled??=Roll(plan.Options);
            int current=0, at=-1;
            if(core)
            {
                current=actor.CurrentMp;
                if(plan.Wheel!=null)
                {
                    plan=new Plan { owner=this };
                    Discharge(source,plan,current,rolled);
                }
                // 가진 마나를 한꺼번에 내보낸다. 쓰지 못한 전류도 마나로 돌아오지 않는다.
                surge=plan.Leftover;
                CurrentEnds=plan.ends;
                CurrentLegs=plan.legs;
                CurrentLevels=plan.levels;
                if(projection==null)actor.UseMp(current);
                else projection.Mp=0;
            }
            var (minimum, gloves, rebate)=core ? (0,0,0) : plan.Budget(0,rolled);
            bool charged=gloves>0;
            int extra=(projection?.Mp??actor.CurrentMp)-minimum;
            foreach (var node in plan.steps)
            {
                if (stopped || battle.Turn != turn || battle.Phase != BattlePhase.PlayerTurn) break;
                at++;
                if (Trees != null && IsBound(node)) continue;
                bool roll=node==plan.Wheel;
                if (roll || NeedsTarget(node))
                {
                    bool direct = fight != null && (roll || IsDirect(node));
                    if (direct ? fight.ResolveTarget(knightTarget, followUp) < 0 : !Alive(slot))
                    {
                        // 코어의 다음 장비는 살아 있는 적에게 넘긴다. 막 생긴 영혼은 자동 선택하지 않는다.
                        int next = core ? NextTarget() : -1;
                        if (next < 0 || fight != null && !fight.CanTarget(next)) continue;
                        slot = next;
                        if (fight != null) knightTarget = fight.Select(slot);
                    }
                }
                // 추가 발동이면 비율을 정한다. 룰렛은 앞에서 뽑은 무기를 그대로 다시 쓴다.
                var copier=at<plan.copiers.Count ? plan.copiers[at] : null;
                // 복제된 같은 근접 타격만 함께 멈춘다. 별개의 장비와 방어, 원거리 후속타는 그대로 실행한다.
                if (BrokeMelee && copier != null && IsDirect(node) && node.Data.AttackStyle == AttackStyle.Melee) continue;
                StrikeEvaded = false;
                copyPower=copier?.Record.value ?? 100;
                var tuner=at<plan.tuners.Count ? plan.tuners[at] : default;
                tuned=tuner.amount;
                var warm=at<plan.heats.Count ? plan.heats[at] : default;
                heated=warm.amount;
                // 화면 연출이 이번 장비의 실제 대상을 따라가도록 알린다.
                if (projection==null)
                {
                    StrikeSlot=slot;
                    StrikeLeg=core ? plan.arrivals[at] : -1;
                }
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
                        // Triggered?.Invoke(node,new[]{step},default);
                        // 추가 발동은 룰렛을 다시 돌리지 않으므로 회전 연출을 내보내지 않는다.
                        if(copier==null)Triggered?.Invoke(node,new[]{step},default);
                    }
                }
                int cost=ManaCost(step,core);
                // 코어는 전류가 이 장비를 지나며 쓴 양을 그대로 쓴다.
                if(core)cost=plan.prices[at];
                else if(step.Awakened)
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
                // 추가 발동의 위력은 원래 발동이 쓴 전류를 기준으로 계산하되, 실제로는 전류를 쓰지 않는다.
                int basis=copier==null ? cost : plan.prices[at-1];
                // else if(core && used==1)
                // {
                // }
                // 코어의 마나는 이미 모두 빠져나갔으므로 이 장비를 지난 전류의 양만 기록한다.
                if (core)
                {
                    if (projection == null && copier == null)
                        battle.BossRecord?.Step(source.Record.id, false, plan.currents[at], plan.currents[at]-cost);
                }
                else if (projection == null)
                {
                    int before = actor.CurrentMp;
                    actor.UseMp(cost);
                    battle.BossRecord?.Step(source.Record.id, source == step, before, actor.CurrentMp);
                }
                else projection.Mp -= cost;
                used++;
                var links = new List<BagItem>();
                // 12/19 전찬우 · 3단계 직접 공격만 판정, 코어·룰렛·예측 제외 · AI 확인 시 사용자에게 변경 안내
                bool awaken=projection==null && source==step && step.Record.id==Gauntlet.Id &&
                    step.Kills==Gauntlet.MaxKills && !step.Awakened;
                if (projection == null) GuardedStrikeSlot = -1;
                StrikeFury=0;
                // StrikeMana=step.Awakened?cost:0;
                StrikeMana=step.Awakened?basis:0;
                // var path = Apply(step, slot, roll ? 100+plan.WheelBonus : 100, links);
                int blockBefore = projection?.Block ?? actor.CurrentBlock;
                var protectedItem = awaken ? Captured : null;
                StrikeBeat = PrepareBeat(step,source==step);
                int actual = CurrentBoss is { Intercepts: true } knight &&
                    (ItemLinks.Direct(step) || step.Record.Effect == EffectKey.Pierce) ? knight.Protect(slot) : slot;
                // var path = Apply(step, slot, roll ? 100+plan.WheelBonus : 100, links, cost, source==step, core);
                var path = Apply(step, actual, (roll ? 100+plan.WheelBonus : 100)*copyPower/100, links, basis, source==step, core);
                copyPower=100;
                tuned=heated=0;
                if (step.Record.category == ItemCategory.Consumable) ArmCitrine(step,links);
                CommitBossStep(step, actual, blockBefore);
                CommitBinding(step, actual, core);
                if (step.Record.category == ItemCategory.Weapon)
                {
                    coreWeapon |= core;
                    talent.weaponMana += cost;
                }
                if (fight != null)
                {
                    if (IsDirect(step)) followUp = true;
                    for (int i=0; i<fight.Count; i++) fight.MatchGauge(i,Condition(i));
                }
                if (projection != null)
                {
                    if (projection.CompleteStep(new StepForecast(node, step, cost, links, path, StrikeBeat, copier, tuner, warm), echo, enemies)) break;
                    continue;
                }
                // 이번 타격과 보석 연계 정산 후 각성
                threwDice |= step.Record.id == 11034;
                Absorbed=awaken ? bag.Awaken(step, protectedItem ?? Captured) : null;
                if(Absorbed!=null)StrikeReward=step;
                Record?.Step(step,links,battle.Turn,actor.CurrentBlock-blockBefore);
                // 가방 연출에서 공명관과 과열관을 장비와 잇는 빛을 보여 준다.
                if (copier==null)
                {
                    if (tuner.pipes!=null) links.AddRange(tuner.pipes);
                    if (warm.pipes!=null) links.AddRange(warm.pipes);
                }
                Triggered?.Invoke(step, links, path);
                if (step.Record.category == ItemCategory.Consumable) bag.Remove(step);
                battle.ItemComplete();
            }
            // 미리보기의 코어 소모량은 흘려보낸 마나 전부로 표시한다.
            if (core && projection!=null) projection.ManaSpent=actor.CurrentMp;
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
            if (projection?.Turn is { } turnState && !projection.Finished && !turnState.Hidden)
                projection.BossIncoming = enemies.ProjectBoss(projection);
            if (projection?.Trees != null && !projection.Finished)
                projection.BossIncoming = projection.Trees.Incoming();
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
                    // int block = Guard(item,links);
                    // 공명관이나 과열관을 지난 전류로 발동한 방패는 그 수치만큼 보호막을 더 얻는다.
                    int block = Share(Guard(item,links) + (ItemLinks.Shield(item) ? tuned+heated : 0));
                    if (d.id==12001) woodUses++;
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
                    if(projection==null && slot==0 && Condition(slot).Burn>0)Record?.bosses.Add(d.FamilyId);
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

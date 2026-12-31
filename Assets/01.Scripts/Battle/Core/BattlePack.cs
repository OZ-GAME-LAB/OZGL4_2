using System;
using System.Collections.Generic;
using System.Linq;
using OZGL4.Monsters;

namespace OZGL4.BattleCore
{
    // 12/18 전찬우 추가 · 전투별 아이템 발동 기록 · AI 확인 시 사용자에게 변경 안내
    public sealed partial class BattlePack : IDisposable
    {
        readonly BattleController battle;
        readonly BagInventory bag;
        readonly PlayerStatus actor;
        readonly int adventurer;
        bool coreWeapon, spellSpent, drained;
        int recovered;
        int DrainLimit => (int)((long)actor.MaxHp * MaxDrainPercent / 100);
        // 12/26 전찬우 · 무기 인스턴스와 독립적인 전투별 특성. AI 검토 시 사용자에게 공유.
        int fury, lastDirectPower;
        bool woundedThisTurn, refundSpent, refundDue, chainSpent;
        public bool IsBerserker => adventurer == 5;
        public int Fury => fury;
        internal int StrikeFury { get; private set; }
        internal event Action<int,MonsterUnit,int> RiposteQueued;
        internal bool ChainReady => adventurer == 6 && !chainSpent && ChainLead != null;
        internal bool CanChain(BagItem item) => ChainReady && (ChainLead != item || ranks.Active) && ItemLinks.Direct(item);
        internal bool CanPay(BagItem weapon) => actor.CurrentMp >= ManaCost(weapon);

        readonly MonsterEncounter enemies;
        readonly HashSet<BagItem> spent = new();
        readonly HashSet<BagItem> first = new();
        readonly Dictionary<BagItem,int> anger = new();
        readonly System.Random random;
        BagItem previous, feather;
        readonly Dictionary<BagItem,BagItem> rolls;
        readonly HashSet<BagItem> pickLinks;
        bool coreUsed, wheelUsed, guarded, solar, silver, stopped, revealing;
        bool swordBonus, twinBonus, flailBonus, piercing;
        int woodUses;
        int blocked, lastBlocked, lastHit, lastShield, previousSlot=-1;
        int echo, storedEcho, echoUntil, mark=-1, boost, boostUntil;
        bool markPlus, echoPlus, boosted;

        public event Action<BagItem,IReadOnlyList<BagItem>,ItemLinks.ProjectilePath> Triggered;
        public BagInventory Inventory => bag;
        public BagItem ChosenWeapon(BagItem die) => die!=null && !BoundByTree(die) && rolls.TryGetValue(die,out var weapon)?weapon:null;
        internal static bool Repeats(BagItem gear,BagItem source) =>
            gear.Record.id==11016 && source.Record.Effect is EffectKey.AdjacentAttackBonus or EffectKey.ColumnAttackBonus;

        internal bool SpentFor(BagItem source,BagItem gear)=>!Repeats(gear,source) && Spent(source);
        internal bool Boosts(BagItem gem,BagItem gear) => !BoundByTree(gem) && ItemLinks.Direct(gear) && gem.Record.Effect switch {
            EffectKey.AdjacentAttackBonus=>ItemLinks.Trace(bag,gem,blocked: Captured).Contains(gear),
            EffectKey.ColumnAttackBonus=>InventoryActions.Affects(gem,gear),
            _=>false
        };
        // 12/19 전찬우 · 쐐기 황옥 공용 횟수 · AI 확인 시 사용자에게 변경 안내
        // public bool Spent(BagItem gem) => spent.Contains(gem);
        public bool Spent(BagItem gem) => spent.Contains(gem) || (amberUsed && gem.Record.Effect==EffectKey.WedgeAmber);
        // public int Rage(BagItem item) => anger.TryGetValue(item,out int stacks) ? stacks : 0;
        public int Rage(BagItem item) => IsBerserker
            ? (ItemLinks.Direct(item) && (item.Record.FamilyId == 11007 || fury == 3 || EarlyRage) ? fury : 0)
            : anger.TryGetValue(item,out int stacks) ? stacks : 0;
        public int Echo => echo;
        internal bool TurnSpent(BagItem item,EffectKey effect) => effect switch {
            EffectKey.PulseCore=>coreUsed,
            EffectKey.BladeWheel=>wheelUsed,
            _=>Spent(item) && !pickLinks.Contains(item)
        };
        // public int ManaRefill => 3 + (Find(EffectKey.Moonwell)?.Record.value ?? 0);
        // 턴당 마나 회복량: 현재 최대 마나 + 달샘 등불의 추가 회복
        public int ManaRefill => actor.MaxMp + LanternMana;
        // 달샘 등불이 턴마다 더해 주는 마나 (등불이 없으면 0)
        int LanternMana => Find(EffectKey.Moonwell)?.Record.value ?? 0;
        // 등불을 뺀 턴당 기본 마나 회복량 (현재 최대 마나와 같다)
        internal int BaseManaRefill => ManaRefill - LanternMana;
        // 등불의 추가 회복이 적용되는 동안만 true. 화면이 등불 발동을 구분하는 데 쓴다
        internal bool LanternCharging { get; private set; }
        // 달샘 등불의 추가 마나 회복 (최대 MP 까지)
        internal void RestoreLanternMana(IBattlePlayer target)
        {
            int amount = LanternMana;
            if (amount <= 0) return;
            LanternCharging = true;
            try { target.RestoreMp(amount); }
            finally { LanternCharging = false; }
        }
        internal int CarryBlock => solar ? Math.Min(5,Math.Max(0,actor.CurrentBlock - talent.veil)) : 0;
        public MonsterCondition Condition(int slot) => projection == null ? enemies.Condition(slot) :
            slot >= 0 && slot < projection.Targets.Count ? projection.Targets[slot].Condition : null;
        BagItem Find(EffectKey key) => bag.Items.FirstOrDefault(x=>x.Record.Effect==key && !BoundByTree(x));
        bool Alive(int slot) => slot >= 0 && (projection == null
            ? battle.GetEnemy(slot) is { IsDead:false }
            : slot < projection.Targets.Count && projection.Targets[slot].Hp > 0);

        internal BattlePack(BattleController owner,BagInventory inventory,PlayerStatus player,MonsterEncounter encounter)
        {
            battle=owner;
            bag=inventory;
            actor=player;
            adventurer = Dungeon.RunMode.Endless && player && player.TryGetComponent(out PlayerAnimation visual)
                ? visual.Adventurer : 1;
            enemies=encounter;
            rolls=new Dictionary<BagItem,BagItem>();
            pickLinks=new HashSet<BagItem>();
            random = new System.Random();
            actor.Damaged+=Damaged;
            ResetValves();
            if (enemies.Knights != null) enemies.Knights.Forecast = KnightDamage;
            if (enemies.Fish != null) enemies.Fish.PlayerForecast = FishmanDamage;
        }

        public void Dispose()
        {
            if(stopped)return;
            stopped=true;
            actor.Damaged-=Damaged;
            ResetValves();
            if (enemies.Knights != null) enemies.Knights.Forecast = null;
            if (enemies.Fish != null) enemies.Fish.PlayerForecast = null;
        }

        void Damaged(int absorbed,int hp)
        {
            if (enemies.Fish is { } fish && (fish.Reacting ||
                battle.Phase == BattlePhase.EnemyTurn && fish.LastWasStone)) return;
            if (projection == null)
            {
                RecordAbsorption(absorbed, hp);
                if(battle.Phase==BattlePhase.EnemyTurn)Record?.Block(battle.Turn,absorbed,hp);
            }
            if (battle.Phase==BattlePhase.EnemyTurn)
            {
                blocked+=absorbed;
                // 12/26 전찬우 · 한 행동에 여러 타가 들어와도 행동 단위로 정산. AI 검토 시 사용자에게 공유.
                // lastHit=hp;
                // lastShield=absorbed;
                lastHit+=hp;
                lastShield+=absorbed;
            }
            // if (hp<=0) return;
            if (IsBerserker || hp<=0) return;
            foreach(var item in bag.Items)
                if(item.Record.FamilyId==11007) anger[item]=Math.Min(3,Rage(item)+1);
        }

        internal void BeginTurn()
        {
            if(projection==null)Record?.NextTurn();
            StartMasteryTurn();
            spent.Clear();
            first.Clear();
            BeginGrowth();
            coreWeapon=spellSpent=drained=false;
            refundSpent=refundDue=chainSpent=false;
            lastDirectPower=0;
            woodUses=0;
            coreUsed=wheelUsed=guarded=solar=silver=false;
            surge=0;
            swordBonus=twinBonus=flailBonus=piercing=boosted=false;
            mark=previousSlot=-1;
            previous=null;
            rolls.Clear();
            lastBlocked=blocked;
            blocked=0;
            if (battle.Turn>boostUntil) boost=0;
            echo=battle.Turn<=echoUntil?storedEcho:0;
            storedEcho=0;
            if(echo==0)echoPlus=false;
            BeginForge();
            PrepareBindings();
            if (battle.Turn==1)
                feather=bag.Items.FirstOrDefault(i=>i.Record.Effect==EffectKey.Feather && ItemLinks.HasSpace(bag,i));
            foreach(var die in bag.Items)
            {
                if(die.Record.Effect!=EffectKey.GamblerDie)continue;
                var choices=GroupWeapons(ItemLinks.NearbyWeapons(bag,die));
                if(choices.Count>=2)rolls.Add(die,Roll(choices));
            }
        }

        static List<IGrouping<int,BagItem>> GroupWeapons(IEnumerable<BagItem> weapons) =>
            weapons.GroupBy(i=>i.Record.FamilyId).ToList();

        static int WheelPercent(BagItem wheel, int types) => 100 + wheel.Record.value * (types - 1);
        BagItem Roll(List<IGrouping<int,BagItem>> options)
        {
            var group=options[random.Next(options.Count)];
            return group.ElementAt(random.Next(group.Count()));
        }

        internal void BeforeEnemy()
        {
            // 화상이나 반동으로 마지막 동료가 사라져도 약속한 방벽이 갑자기 공격으로 바뀌지 않는다.
            enemies.Trees?.CommitCover();
            lastHit=lastShield=0;
            woundedThisTurn=false;
            forge.counter=0;
            talent.emptyMana = actor.CurrentMp == 0;
            WindBarrier();
            foreach (var target in battle.Enemies)
            {
                if (target.IsDead) continue;
                int slot=target.Slot;
                BurnTick(slot,Condition(slot).TakeBurn());
            }
            battle.CollectCompanions();
            if (feather!=null && !BoundByTree(feather) && battle.Enemies.Any(e=>!e.IsDead && enemies.Preview(e.Slot)?.Strike==true))
            {
                actor.AddBlock(feather.Record.value);
                Triggered?.Invoke(feather,Array.Empty<BagItem>(),default);
                feather=null;
            }
        }

        internal void AfterEnemy(EnemyTurnStep step)
        {
            if (enemies.Fish?.LastWasStone == true)
            {
                lastHit = lastShield = 0;
                return;
            }
            // 적의 직격만 센다. 반사, 자해, 턴 종료 지속 피해는 행동 밖에서 처리된다.
            ForgeAfterEnemy(step);
            talent.struck |= lastHit > 0 || lastShield > 0;
            if (IsBerserker && lastHit > 0 && step.PlayerDamage > 0)
            {
                fury = Math.Min(3, fury + (woundedThisTurn ? 1 : 2));
                woundedThisTurn = true;
            }
            if (silver && lastShield>0 && lastHit==0 && enemies.Spell(step.Slot))
            {
                silver=false;
                Extra(step.Slot,Math.Min(lastShield,4), Monsters.Knights.Origin.Reflect);
            }
            // 은매 방패의 반사를 먼저 계산하고 남은 체력으로 반격 피해를 제한한다.
            if (adventurer == 6 && lastShield > 0 && lastHit == 0 && !actor.IsDead)
            {
                int damage=enemies.Riposte(step.Slot, RiposteQueued);
                if (damage > 0) battle.ItemDamage(step.Slot,damage);
            }
            lastShield=lastHit=0;
            // 12/19 전찬우 · 적 행동 후 자동 복용 해제 · AI 확인 시 사용자에게 변경 안내
            // if (potionUsed || actor.IsDead || actor.CurrentHp*10>actor.MaxHp*3) return;
            // var pouch=Find(EffectKey.RemedyPouch);
            // if (pouch==null || !pouch.AutoDrink || pouch.Bottles==0) return;
            // potionUsed=true;
            // pouch.Bottles--;
            // battle.ItemHeal(pouch.HealPerBottle);
            // Triggered?.Invoke(pouch,Array.Empty<BagItem>(),default);
        }

        void Extra(int slot,int amount, Monsters.Knights.Origin source = Monsters.Knights.Origin.Splash)
        {
            if (amount <= 0 || !Alive(slot) || CurrentBoss?.Role(slot).IsEcho() == true) return;
            // 복제관의 추가 발동이면 비율만큼만 준다.
            amount = Share(amount);
            if (projection == null) battle.ItemDamage(slot, enemies.ExtraHit(slot, amount, source));
            else if (projection.Hp > 0)
            {
                int power = MonsterEncounter.ExtraPower(amount, Condition(slot).Exposed);
                projection.Knights?.Indirect(slot, power, source);
                projection.Targets[slot].Hit(projection.Turn?.Absorb(slot, power, true) ?? Trees?.Absorb(slot, power, true, false) ?? power, false);
            }
        }
        void Status(int slot,EffectKey key,int amount,int turns)
        {
            // 복제관의 추가 발동이면 상태 수치도 비율만큼만 건다.
            amount = Share(amount);
            if (!Alive(slot) || !BattleStatus.TryCreate(key,amount,turns,out var status)) return;
            if (projection == null)
            {
                int before=Condition(slot).Weakness;
                battle.Statuses.Apply(status,slot,out _);
                if(key==EffectKey.Weaken && Condition(slot).Weakness>before && battle.GetEnemy(slot).Attack>before)
                    Record?.Weak(slot);
            }
            else if (projection.Hp > 0 && enemies.Accepts(key)) Condition(slot).Apply(status);
        }
        void Neighbors(int slot,Action<int> apply)
        {
            if (CurrentBoss?.HasTargets == true)
            {
                for (int i = 0; i < battle.Enemies.Count; i++)
                    if (Adjacent(slot, i, true) && Alive(i)) apply(i);
                return;
            }
            if(Alive(slot-1)) apply(slot-1);
            if(Alive(slot+1)) apply(slot+1);
        }
    }
}

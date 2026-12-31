using System;
using System.Collections.Generic;
using System.Linq;
using OZGL4.Monsters;

namespace OZGL4.BattleCore
{
    public sealed partial class BattlePack
    {
        // 턴을 시작할 때와 사슬 주사위를 던진 다음에 굴린다. 가방과 전투 예측은 같은 두 눈을 쓴다.
        internal readonly struct Dice
        {
            internal readonly int red, ivory;
            internal int Power => 1 + 2 * red;
            internal int Mana => ivory == 6 ? 1 : ivory >= 3 ? 2 : 3;
            internal const int Tickets = 36;
            internal int Grade => Power >= 11 * Mana ? 3 : Power >= 5 * Mana ? 2 : Power >= 3 * Mana ? 1 : 0;
            internal string Name => Grade switch { 3 => "대박", 2 => "이득", 1 => "본전", _ => "쪽박" };
            internal Dice(int face, int ticket)
            {
                red = face;
                // 1마나 확률은 빨강 1~4에서 1/3, 5~6에서 1/6이다. 같은 비용 안에서는 각 눈의 확률이 같다.
                int cheap = face >= 5 ? 6 : 12;
                ivory = ticket < cheap ? 6 :
                    ticket < 24 ? 5 - (ticket - cheap) / ((24 - cheap) / 3) :
                    ticket < 30 ? 2 : 1;
            }
        }

        internal struct ItemBeat
        {
            internal Dice dice;
            internal int face, stone, layers, bonus, block, burn, weaken, splinter;
            internal BagItem cut, wedge;
            internal bool flip, firstMeal, discount;
            internal ItemCategory? meal;
        }

        // 예측 사본에는 값만 복사한다. 가방 참조는 읽기 전용이며 실제 소모는 확정 시 한 번만 한다.
        struct ForgeState
        {
            internal Dice dice;
            internal int face, heat, counter, bloodUntil;
            internal bool flipped, dagger, spear, stones, meal, ember, bellows, diceUsed;
            internal bool jadeUsed, opalUsed, citrineUsed, garnetUsed, crystalUsed, wedgeUsed;
            internal BagItem pin, moon, opalSource, bloodSource, bloodGem;
            internal EnemyState attacker;
            internal BagItem[] jade, opals, citrine;
        }

        ForgeState forge;
        internal ItemBeat StrikeBeat { get; private set; }
        internal Dice Wager => forge.dice;
        internal int RollTurn => battle.Turn;
        internal int WagerRoll { get; private set; }

        void RollWager()
        {
            forge.dice = new Dice(random.Next(1,7), random.Next(Dice.Tickets));
            WagerRoll++;
        }
        internal bool UsedLink(int id) => id switch {
            11021 => forge.wedgeUsed, 11023 => forge.bellows, 11026 => forge.ember,
            13015 => forge.opalUsed, 13016 => forge.jadeUsed, 13017 => forge.garnetUsed,
            13021 => forge.crystalUsed, 13024 => forge.citrineUsed, _ => false
        };
        internal int DaggerFace => forge.dagger ? 3 : forge.face;
        internal bool CanFlip => forge.face > 0 && !forge.dagger && !forge.flipped;
        internal bool StonesReady => !forge.stones;
        internal int Heat => forge.heat;
        internal int Counter => forge.counter;
        internal bool HasMeal => !forge.meal;
        internal bool SpearReady => !forge.spear;
        internal bool EmberReady => !forge.ember;
        internal static (int power, int stagger) Stone(int n) => n switch { 1 => (3,5), 2 => (9,2), 3 => (15,1), _ => (7,1) };

        void BeginForge()
        {
            EndGuardAction();
            var old = forge;
            forge = new ForgeState { heat = old.heat, counter = old.counter, meal = old.meal };
            if (old.bloodUntil >= battle.Turn)
            {
                forge.bloodSource = old.bloodSource;
                forge.bloodGem = old.bloodGem;
                forge.bloodUntil = old.bloodUntil;
            }
            foreach (var item in bag.Items)
            {
                if (item.Record.id == 11018 && forge.face == 0) forge.face = random.Next(1,5) * 2;
                if (item.Record.id == 11034 && forge.dice.red == 0) RollWager();
            }
            if (echo == 0 && old.moon != null && !BoundByTree(old.moon)) { echo = 1; echoPlus = false; }
            if (old.attacker is { IsDead:false } enemy && battle.GetEnemy(enemy.Slot) == enemy)
                Status(enemy.Slot,EffectKey.Weaken,2,1);
        }

        int continuingSlot = -1;
        bool blockedAction, woundedAction;
        void EndGuardAction()
        {
            if (blockedAction && !woundedAction && bag.Items.Any(i => i.Record.id == 11031))
                forge.counter = Math.Min(2,forge.counter + 1);
            continuingSlot = -1;
            blockedAction = woundedAction = false;
        }

        void ForgeAfterEnemy(EnemyTurnStep step)
        {
            // 연타가 끝나기 전에 같은 적이 이어서 때리면 한 번의 행동으로 센다.
            if (continuingSlot != step.Slot) EndGuardAction();
            continuingSlot = enemies.Acted(step.Slot) ? -1 : step.Slot;
            blockedAction |= lastShield > 0;
            woundedAction |= lastHit > 0;
            if (lastShield > 0 && forge.pin != null && !BoundByTree(forge.pin) && actor.CurrentBlock == 0)
            {
                forge.attacker = battle.GetEnemy(step.Slot);
                forge.pin = null;
            }
        }

        internal int RawMana(BagItem item) => item.Record.id == 11034 && Wager.red > 0 ? Wager.Mana : item.Record.manaCost;
        internal int ManaCost(BagItem item, bool core = false)
        {
            if (item.Awakened) return 1;
            int raw = RawMana(item);
            return !core && raw >= 2 && OpalFor(item) != null ? raw - 1 : raw;
        }

        int TargetHealth(int slot) => projection?.Targets[slot].Hp ?? battle.GetEnemy(slot).Hp;
        void BurnTick(int slot, int amount, BagItem censer = null, List<BagItem> links = null)
        {
            if (amount <= 0 || !Alive(slot)) return;
            int before = TargetHealth(slot);
            Extra(slot,amount, Monsters.Knights.Origin.Burn);
            if (TargetHealth(slot) >= before || forge.heat >= 2 || !bag.Items.Any(i => i.Record.id is 11030 or 12010 && !BoundByTree(i))) return;
            forge.heat++;
            if (censer == null || forge.heat == 2 || forge.garnetUsed) return;
            var gem = bag.Items.FirstOrDefault(g => g.Record.id == 13017 && !BoundByTree(g) && ItemLinks.Touches(g,censer));
            if (gem == null) return;
            forge.garnetUsed = true;
            forge.heat++;
            links.Add(gem);
            spent.Add(gem);
        }

        internal ItemBeat PrepareBeat(BagItem item, bool manual = true)
        {
            var beat = new ItemBeat();
            switch (item.Record.id)
            {
                case 11018: beat.face = DaggerFace; break;
                case 11019:
                    if (manual && ItemLinks.Pocket(bag,item) is { } bottle && !BoundByTree(bottle)) beat.cut = bottle;
                    break;
                case 11020: beat.bonus = forge.spear ? 0 : 4; break;
                case 11025: beat.firstMeal = !forge.meal; beat.meal = bag.LastMeal; break;
                case 11027: beat.layers = ItemLinks.Wall(bag,item); break;
                case 11029: beat.layers = echo; break;
                case 11030: case 12010: beat.layers = Heat; break;
                case 11031: beat.layers = Counter; break;
                case 11034: beat.dice = Wager; break;
            }
            beat.flip = CanFlip && ItemLinks.Direct(item) && item.Record.id != 11018;
            return beat;
        }

        void PredictForge(BagItem item, int slot, Strike hit, bool manual, int stone, int cost, bool paid)
        {
            var beat = PrepareBeat(item,manual);
            switch (item.Record.id)
            {
                case 11018: hit.power = beat.face + item.Enhancement; break;
                case 11019: hit.stagger = 2; if (beat.cut != null) hit.power += 8; break;
                case 11020: hit.power += beat.bonus; break;
                case 11023:
                    if (!forge.bellows) beat.burn = Math.Min(3,Condition(slot).Weakness);
                    break;
                case 11024:
                    beat.stone = forge.stones ? 0 : stone;
                    var pair = Stone(beat.stone);
                    hit.power = pair.power + item.Enhancement;
                    hit.stagger = pair.stagger;
                    break;
                case 11025:
                    if (!beat.firstMeal) break;
                    switch (beat.meal)
                    {
                        case null: hit.power++; break;
                        case ItemCategory.Weapon: hit.power += 3; break;
                        case ItemCategory.Armor: beat.block = 3; break;
                        case ItemCategory.Gem: hit.stagger = 3; break;
                        case ItemCategory.Consumable: case ItemCategory.Support: beat.weaken = 2; break;
                    }
                    break;
                case 11026:
                    if (!forge.ember && cost == 1 && (projection?.Mp ?? actor.CurrentMp) == (paid ? 0 : cost)) beat.block = 4;
                    break;
                case 11027: hit.power += beat.layers; break;
                case 11029: beat.splinter = Math.Min(4,2 * echo); break;
                case 11030: hit.power += 2 * Heat; break;
                case 11031: hit.power += 2 * Counter; hit.stagger = 2 + Counter; break;
                case 11034: hit.power = beat.dice.Power + item.Enhancement; break;
            }
            hit.beat = beat;
        }

        void CommitForge(BagItem item, int slot, Strike hit, List<BagItem> links, int rage, bool broke)
        {
            if (!ItemLinks.Direct(item)) return;
            var beat = hit.beat;
            if (beat.flip)
            {
                forge.face = 10 - forge.face;
                forge.flipped = true;
            }
            ResolveGems(item,hit,links,rage);
            switch (item.Record.id)
            {
                case 11018: forge.dagger = true; break;
                case 11019:
                    if (beat.cut != null)
                    {
                        if (projection == null && !bag.Remove(beat.cut)) throw new InvalidOperationException("절단할 소모품이 없습니다.");
                        ArmCitrine(beat.cut,links);
                    }
                    break;
                case 11020: forge.spear = true; break;
                case 11023:
                    if (beat.burn > 0 && Alive(slot)) { Status(slot,EffectKey.Burn,beat.burn,2); forge.bellows = true; }
                    break;
                case 11024: forge.stones = true; break;
                case 11025:
                    forge.meal = true;
                    if (beat.weaken > 0) Status(slot,EffectKey.Weaken,beat.weaken,1);
                    break;
                case 11026: forge.ember |= beat.block > 0; break;
                case 11029:
                    if (beat.splinter > 0) Neighbors(slot,n => Extra(n,beat.splinter));
                    break;
                case 11030: forge.heat = 0; break;
                case 11031: forge.counter = 0; break;
                case 11034: forge.diceUsed = true; break;
            }
            if (beat.block > 0 && (projection?.Hp ?? actor.CurrentHp) > 0) AddArmor(beat.block);
            if (broke && Alive(slot) && item.Record.id != 11021 && !forge.wedgeUsed)
            {
                beat.wedge = bag.Items.FirstOrDefault(w => w.Record.id == 11021 && ItemLinks.Beside(w,item));
                if (beat.wedge != null)
                {
                    forge.wedgeUsed = true;
                    links.Add(beat.wedge);
                    Extra(slot,4);
                }
            }
            StrikeBeat = beat;
        }
    }
}

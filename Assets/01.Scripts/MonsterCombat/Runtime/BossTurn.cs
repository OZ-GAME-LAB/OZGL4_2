using System;
using UnityEngine;

namespace OZGL4.Monsters
{
    // Quake replaces the following action. Hatch and bloom are changes of the existing targets.
    internal enum BossMove
    {
        None, Grove, Sap, Roots, Pitch, Slam, Fog, Bark, Drain,
        Nest, Altar, Dive, Wing, Mirror, Heat, Rain, Eclipse, Quake,
        TwinCut, Rush, Gate, Kindle, Falling, Memory, Watch, Prayer, Draw, Overlap, Muster, Brand, Rally
    }

    internal enum BossAlly
    {
        None, Bud, Thorn, Shell, Flower, Spines,
        FireEgg, AshEgg, Ember, Ash, Flame, Scale, Fireball,
        BladeEcho, LanceEcho, GreatEcho, StaffEcho, Ethan, Roth, Bram, Ine
    }

    internal static class BossNames
    {
        internal static string Name(this BossMove move) => move switch
        {
            BossMove.Grove => "묘목 삼총사", BossMove.Sap => "수액과 가시",
            BossMove.Roots => "뿌리 옥죄기", BossMove.Pitch => "껍질 투척",
            BossMove.Slam => "거목 내려찍기", BossMove.Quake => "여진",
            BossMove.Fog => "안개 속 기척", BossMove.Bark => "송진 갑옷", BossMove.Drain => "수액 강탈",
            BossMove.Nest => "쌍둥이 알", BossMove.Altar => "흑요 제단",
            BossMove.Dive => "급강하", BossMove.Wing => "날개 후려치기",
            BossMove.Mirror => "거울 날개", BossMove.Heat => "달아오른 역린",
            BossMove.Rain => "불비", BossMove.Eclipse => "검은 일식",
            BossMove.TwinCut => "두 번 베기", BossMove.Rush => "방패 돌진",
            BossMove.Gate => "성문 가르기", BossMove.Kindle => "혼불 점화",
            BossMove.Falling => "뒤따르는 대검", BossMove.Memory => "칼의 기억",
            BossMove.Watch => "망루의 창", BossMove.Prayer => "진혼의 기도",
            BossMove.Draw => "방패 속 발도", BossMove.Overlap => "포개진 칼날",
            BossMove.Muster => "마지막 점호", BossMove.Brand => "낙인의 돌격",
            BossMove.Rally => "기사단 집결", _ => ""
        };

        internal static string Name(this BossAlly ally) => ally switch
        {
            BossAlly.Bud => "꽃지기", BossAlly.Thorn => "가시묘목", BossAlly.Shell => "껍질지기",
            BossAlly.Flower => "치유 토템", BossAlly.Spines => "가시 토템",
            BossAlly.FireEgg => "불씨 알", BossAlly.AshEgg => "잿빛 알",
            BossAlly.Ember => "불씨용", BossAlly.Ash => "잿빛용",
            BossAlly.Fireball => "불덩이",
            BossAlly.Flame => "화염 제단", BossAlly.Scale => "비늘 제단",
            BossAlly.BladeEcho => "장검의 잔영", BossAlly.LanceEcho => "망루의 창",
            BossAlly.GreatEcho => "대검의 잔영", BossAlly.StaffEcho => "기도의 지팡이",
            BossAlly.Ethan => "에단의 장검", BossAlly.Roth => "로트의 창과 방패",
            BossAlly.Bram => "브람의 대검", BossAlly.Ine => "이네의 지팡이", _ => ""
        };
    }

    // Only value fields and an immutable identity for the first piece of gear.
    // The targeting forecast works on an independent copy of this same turn.
    internal sealed partial class BossTurn
    {
        // Companion HP is per target. Only attack values scale with the run.
        internal static int Health(BossAlly role) => role switch
        {
            BossAlly.Bud or BossAlly.Thorn or BossAlly.Shell => 18,
            BossAlly.Flower => 30,
            BossAlly.Spines => 20,
            BossAlly.FireEgg or BossAlly.AshEgg => 15,
            BossAlly.Ember => 12,
            BossAlly.Ash => 14,
            BossAlly.Fireball => 5,
            BossAlly.Flame => 10,
            BossAlly.Scale => 8,
            BossAlly.Ethan => 5, BossAlly.Roth => 8, BossAlly.Bram => 12, BossAlly.Ine => 7,
            _ when role.IsEcho() => 1,
            _ => 4
        };

        internal static int Attack(BossAlly role) => role switch
        {
            BossAlly.Bud => 2, BossAlly.Thorn => 3, BossAlly.Shell => 4,
            BossAlly.Ember => 8, BossAlly.Spines => 6,
            BossAlly.Ethan or BossAlly.Roth or BossAlly.BladeEcho => 4, BossAlly.Bram => 18,
            BossAlly.GreatEcho or BossAlly.LanceEcho => 12, _ => 0
        };

        internal static int Protection(BossAlly role) =>
            role == BossAlly.Ash ? 8 : role == BossAlly.Shell ? 4 : 0;

        const int BaseBreath = 20, FlamePower = 14;
        int AltarDamage(bool charged) => Mathf.RoundToInt((BaseBreath + (charged ? FlamePower : 0)) * Scale);
        internal bool Charged => Move == BossMove.Altar && Alive(1);
        internal int FlameBonus => AltarDamage(true) - AltarDamage(false);

        internal readonly BossMove Move;
        internal readonly int Round, StartStagger;
        internal readonly float Scale;
        internal readonly BossAlly Left, Right, Middle;
        internal readonly int Covered;
        internal readonly bool Bloom, Hatched;
        internal bool HeatedHit { get; private set; }
        internal int Direct { get; private set; }
        internal bool ReturningHit { get; set; }
        internal int Shield { get; private set; }
        internal int Gear { get; private set; }
        // Bits 0..2 are stable world slots, left to right. A gap never closes.
        internal int RainMask => Move == BossMove.Rain ? 7 & ~(cleared >> 1) : 0;
        internal int Rain => (RainMask & 1) + ((RainMask >> 1) & 1) + ((RainMask >> 2) & 1);

        // Both the preview and the live encounter use the same chain. Break each
        // core before spreading, so a back edge cannot charge a second melee hit.
        internal int Detonate(int dead, int meleeSlot, Func<int, int, bool> splash)
        {
            if (Move != BossMove.Rain) return 0;
            int pending = dead & (RainMask << 1);
            int recoil = (pending & (1 << meleeSlot)) != 0 ? 3 : 0;
            while (pending != 0)
            {
                int i = (pending & 2) != 0 ? 1 : (pending & 4) != 0 ? 2 : 3;
                pending &= ~(1 << i);
                if (Break(i) != BossAlly.Fireball) continue;
                for (int j = i - 1; j <= i + 1; j += 2)
                    if (Alive(j) && (pending & (1 << j)) == 0 && splash(j, 2))
                        pending |= 1 << j;
            }
            return recoil;
        }
        internal bool Cut { get; private set; }
        internal bool Revealed { get; private set; }
        internal bool Spent { get; private set; }
        internal bool Delivered, Breath;
        internal int NextShield;
        int cleared;
        BagItem first, bound;
        internal BagItem FirstGear => first;
        internal int ManaDrained { get; private set; }
        bool drained;
        internal void HatchCost(PlayerStatus hero)
        {
            if (Move != BossMove.Nest || drained) return;
            drained = true;
            ManaDrained = Math.Min(2, hero.CurrentMp);
            if (ManaDrained > 0) hero.UseMp(ManaDrained);
        }

        // The original instance, never an item ID. Breaking the thorn also frees it
        // in the cloned outcome used by the hover preview.
        internal BagItem BoundItem => Right == BossAlly.Thorn && Alive(2) ? bound : null;
        internal void BindVine(BagItem item)
        {
            if (Move == BossMove.Grove && bound == null && item != null &&
                item.Record.category != ItemCategory.Weapon && ItemLinks.CanUse(item.Record)) bound = item;
        }

        internal BossTurn Copy() => (BossTurn)MemberwiseClone();
        internal bool Hidden => Move == BossMove.Fog && !Revealed;
        internal bool ReplacesAction => Move is not (BossMove.None or BossMove.Fog or BossMove.Heat);
        internal bool Spawns => Move is BossMove.Grove or BossMove.Sap or BossMove.Nest or BossMove.Altar;
        internal bool HasTargets => Left != BossAlly.None || Right != BossAlly.None || Middle != BossAlly.None || Fourth != BossAlly.None;
        internal BossAlly Role(int slot) => slot switch { 1 => Left, 2 => Right, 3 => Middle, 4 => Fourth, _ => BossAlly.None };
        internal bool Alive(int slot) => Role(slot) != BossAlly.None && (cleared & (1 << slot)) == 0;
        internal bool ExtraStrike => (Alive(1) && Left is BossAlly.FireEgg or BossAlly.Ember) ||
                                     (Alive(1) && Left == BossAlly.Bud) ||
                                     (Alive(2) && Right == BossAlly.Thorn) ||
                                     (Alive(3) && Middle == BossAlly.Shell);
        internal bool Broken(MonsterCondition main) => main.SkipAction || main.Stagger - StartStagger >= 3;
        internal int Ward(int slot, MonsterCondition main) => Move switch
        {
            BossMove.Bark when slot == 0 && Direct < 2 => 50,
            BossMove.Wing when (slot == 0 || slot == Covered) && !Broken(main) => 50,
            _ => 0
        };
        internal bool Sleeps(int slot, MonsterCondition main) =>
            Move == BossMove.Wing && slot > 0 && slot == Covered && Broken(main);
        internal int Bonus(int slot, bool gear) => slot != 0 ? 0 : Move switch
        {
            BossMove.Mirror when Direct == 1 => 4,
            BossMove.Heat when gear && Gear == 0 => 10,
            _ => 0
        };
        internal int ReturnRate(int slot) => slot == 0 && Move == BossMove.Mirror && Direct == 0 ? 50 : 0;

        internal BossTurn(BossMove move, int round, int stagger, BossTurn previous, float scale)
        {
            Move = move;
            Round = round;
            Scale = scale;
            StartStagger = stagger;
            Shield = previous?.NextShield ?? 0;
            if (move == BossMove.Grove) (Left, Right, Middle) = (BossAlly.Bud, BossAlly.Thorn, BossAlly.Shell);
            else if (move == BossMove.Sap) (Left, Right) = (BossAlly.Flower, BossAlly.Spines);
            else if (move == BossMove.Rain) Left = Right = Middle = BossAlly.Fireball;
            else if (move == BossMove.Nest) (Left, Right) = (BossAlly.FireEgg, BossAlly.AshEgg);
            else if (move == BossMove.Altar) (Left, Right) = (BossAlly.Flame, BossAlly.Scale);
            else if (previous != null)
            {
                Left = previous.Survivor(1);
                Right = previous.Survivor(2);
                Middle = previous.Survivor(3);
                bound = previous.BoundItem;
                Bloom = Left == BossAlly.Flower;
                Hatched = previous.Move == BossMove.Nest && (Left == BossAlly.Ember || Right == BossAlly.Ash);
            }
            if (move == BossMove.Wing)
                Covered = Left == BossAlly.Ember ? 1 : Right == BossAlly.Ash ? 2 : 0;
        }

        BossAlly Survivor(int slot) => !Alive(slot) ? BossAlly.None : Role(slot) switch
        {
            BossAlly.FireEgg => BossAlly.Ember, BossAlly.AshEgg => BossAlly.Ash,
            BossAlly.Flame or BossAlly.Scale or BossAlly.Spines or BossAlly.Fireball => BossAlly.None,
            BossAlly.Flower when Bloom => BossAlly.None,
            _ => Role(slot)
        };

        internal int Absorb(int slot, int amount, bool commit)
        {
            if (slot != 0 || Shield <= 0) return amount;
            int used = Math.Min(Shield, amount);
            if (commit) Shield -= used;
            return amount - used;
        }

        internal void Hit(int slot, MonsterCondition main, bool weapon)
        {
            if (slot != 0) return;
            Direct++;
            if (Move == BossMove.Bark && Direct == 2) main.AddStagger(3);
            if (Move == BossMove.Fog && Revealed && !Spent && weapon)
            {
                Spent = true;
                main.AddStagger(2);
            }
        }

        // Called after the individual equipment effect, before the tenth-use turn lock.
        internal void Used(BagItem item, bool direct, bool gainedBlock)
        {
            if (Move == BossMove.Heat && Gear == 0)
            {
                first = item;
                HeatedHit = direct;
            }
            if (Bern) Remember(item, direct);
            Gear++;
            if (Move == BossMove.Roots)
            {
                if (first == null) first = item;
                else if (first != item) Cut = true;
            }
            if (Move == BossMove.Fog && gainedBlock &&
                item.Record.Effect is EffectKey.Block or EffectKey.Crescent) Revealed = true;
        }

        internal (int hurt, int heal, int block, int stagger) Collect(int outOfHealth)
        {
            int hurt = 0, heal = 0, block = 0, stagger = 0;
            for (int i = 1; i <= 4; i++)
            {
                if ((outOfHealth & (1 << i)) == 0) continue;
                switch (Break(i))
                {
                    case BossAlly.Flower:
                        heal = Bloom ? 12 : 8;
                        stagger = Bloom ? 3 : 0;
                        break;
                    case BossAlly.Spines: hurt = 6; break;
                    case BossAlly.Flame: hurt = 10; break;
                    case BossAlly.Scale: block = 14; break;
                }
            }
            return (hurt, heal, block, stagger);
        }

        BossAlly Break(int slot)
        {
            if (!Alive(slot)) return BossAlly.None;
            cleared |= 1 << slot;
            return Role(slot);
        }

        internal int Parts => Move switch
        {
            BossMove.Roots => Cut ? 1 : 2,
            BossMove.Pitch or BossMove.Dive => 2,
            BossMove.Altar when Charged => 3,
            BossMove.Rain => Rain, _ => 1
        };

        internal int Raw(int slot, int part, MonsterCondition main, int mp, int maxMp)
        {
            if (slot == 0 && Move == BossMove.Altar)
            {
                // Split the scaled total without losing a point to rounding on endless runs.
                // The first two waves carry the normal jet. The altar feeds the third.
                int baseHit = AltarDamage(false);
                if (!Charged) return baseHit;
                return part switch { 0 => baseHit / 2, 1 => baseHit - baseHit / 2, _ => FlameBonus };
            }
            int damage = slot > 0 ? Attack(Role(slot)) : Move switch
            {
                BossMove.Roots => 8, BossMove.Pitch => part == 0 ? 5 : 12,
                BossMove.Slam or BossMove.Quake or BossMove.Bark => 12,
                BossMove.Drain or BossMove.Dive => 10,
                BossMove.Wing => Broken(main) ? 6 : 12,
                BossMove.Rain => Rain > 0 ? 6 : 0,
                BossMove.Eclipse => Math.Max(0, Math.Min(3, maxMp) - mp) * 10,
                _ => 0
            };
            return Mathf.RoundToInt(damage * Scale);
        }
    }
}

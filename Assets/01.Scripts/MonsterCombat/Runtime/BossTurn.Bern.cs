using System;
using static OZGL4.Monsters.BossMove;
using static OZGL4.Monsters.BossAlly;

namespace OZGL4.Monsters
{
    internal enum BernBlow
    {
        Wait, Cut, ReturnCut, Charge, Thrust, Cleave, Rumble, Ignition, Bash,
        ThinBlade, Plunge, Flare, Spear, Restore, Aim
    }

    // 한 동작마다 타격 시점이 따로 있다. 1타 방어로 건너뛴 2타는 다음 방패 밀치기에 영향을 주지 않는다.
    internal readonly struct BernStrike
    {
        internal readonly BernBlow Blow;
        internal readonly int Power;
        internal bool Healing => Blow == BernBlow.Restore;
        internal bool Heavy => Blow is BernBlow.Cleave or BernBlow.Plunge or BernBlow.Charge or BernBlow.Ignition;
        internal BernStrike(BernBlow blow, int power) => (Blow, Power) = (blow, power);
    }

    internal sealed partial class BossTurn
    {
        internal bool Bern => Move.IsBern();
        internal BernArm Arm => Move.Weapon();
        internal bool Linked => Move >= Falling && Move <= Brand;
        internal bool Bond => Move >= Draw && Move <= Brand;
        internal bool Aiming => Move == Watch && Alive(1);
        internal bool DelayedLance => Move == TwinCut && Left == LanceEcho;
        internal bool Intercepts => Move == Rally && Alive(2) && !intercepted;
        internal bool Opened { get; private set; }
        internal bool LastHit { get; private set; }
        internal readonly int Wave;
        internal readonly BossAlly Fourth;
        bool intercepted;

        internal BossTurn(BossMove move, int round, int stagger, BossTurn prior, bool interrupted)
        {
            Move = move;
            Round = round;
            Scale = 1;
            StartStagger = stagger;
            if (move == Rally)
            {
                Wave = prior?.Move == Rally ? 2 : 1;
                if (Wave == 1) (Left, Right, Middle, Fourth) = (Ethan, Roth, Bram, Ine);
                else (Left, Right, Middle, Fourth) = (prior.Survivor(1), prior.Survivor(2), prior.Survivor(3), prior.Survivor(4));
                return;
            }
            Left = move switch
            {
                Falling => GreatEcho, Memory => BladeEcho, Watch => LanceEcho, Prayer => StaffEcho,
                TwinCut when !interrupted && prior?.Aiming == true => LanceEcho,
                _ => BossAlly.None
            };
        }

        // 적이 행동하기 직전의 체력을 읽는다. 잔영은 직접 맞혀야 사라지므로 화상을 받지 않는다.
        internal int AfterBurn(int slot, int hp, MonsterCondition status)
        {
            if (hp <= 0 || status.BurnsLeft == 0 || Role(slot).IsEcho()) return hp;
            int burn = MonsterEncounter.ExtraPower(status.Burn, status.Exposed);
            return Math.Max(0, hp - Absorb(slot, burn, false));
        }

        internal bool KeepsArm(int slot) => (Wave == 2 || DelayedLance) && Alive(slot);

        internal int Protect(int slot)
        {
            if (slot != 0 || !Intercepts) return slot;
            intercepted = true;
            return 2;
        }

        void Remember(BagItem item, bool direct)
        {
            if (Gear == 0)
            {
                first = item;
                Opened = direct;
            }
            else if (first != item) Cut = true;
            LastHit = direct;
        }

        internal bool OffBalance(MonsterCondition main) => main.Exposed || Broken(main);

        internal int Following(int slot, int hit, bool blocked)
        {
            if (slot > 0)
            {
                if (hit != 0) return -1;
                return Role(slot) == Ethan || Role(slot) == BladeEcho && Direct >= 2 ? 1 : -1;
            }
            if (hit == 0 && Arm == BernArm.Sword && Move != Rally && !blocked) return 1;
            if (Move == Draw && hit < 2 && !Opened) return 2;
            if (hit == 0 && (Move == Overlap && !Cut || Move == Brand && !LastHit)) return 1;
            return -1;
        }

        internal BernStrike Contact(int slot, int hit, MonsterCondition main, int mp)
        {
            if (slot > 0)
            {
                if (!Alive(slot)) return default;
                return Role(slot) switch
                {
                    Ethan => Slash(hit),
                    Roth => new(BernBlow.Thrust, 4),
                    Bram when Wave == 1 => new(BernBlow.Aim, 0),
                    Bram => new(BernBlow.Plunge, 18),
                    Ine => new(BernBlow.Restore, 10),
                    BladeEcho when Direct > hit => Slash(hit),
                    GreatEcho => new(BernBlow.Plunge, 12),
                    LanceEcho when DelayedLance => new(BernBlow.Spear, 12),
                    LanceEcho => new(BernBlow.Aim, 0),
                    StaffEcho => new(BernBlow.Restore, 12),
                    _ => default
                };
            }
            if (Move == Rally) return default;
            if (Move == Draw && hit == 2) return new(BernBlow.Bash, 10);
            if (Move == Overlap && hit == 1) return new(BernBlow.ThinBlade, 6);
            if (Move == Brand && hit == 1) return new(BernBlow.Flare, 8);
            if (Move == Muster && mp >= 2) return new(BernBlow.Plunge, 10);
            return Arm switch
            {
                BernArm.Sword => Slash(hit),
                BernArm.Lance => Direct < 2 ? new(BernBlow.Charge, 10) : new(BernBlow.Thrust, 4),
                BernArm.Greatsword => OffBalance(main) ? new(BernBlow.Rumble, 8) : new(BernBlow.Cleave, 16),
                BernArm.Staff when mp == 0 => new(BernBlow.Ignition, 16),
                _ => default
            };
            static BernStrike Slash(int hit) => new(hit == 0 ? BernBlow.Cut : BernBlow.ReturnCut, 4);
        }
    }
}

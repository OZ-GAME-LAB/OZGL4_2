using System;
using static OZGL4.Monsters.BossMove;

namespace OZGL4.Monsters
{
    internal enum BernArm { Sword, Lance, Greatsword, Staff }

    // 베른이 손에 쥔 무기는 다음 연계기의 출발점이다. 다른 전투의 추첨과 난수를 공유하지 않는다.
    internal sealed class BernPattern
    {
        internal const int Id = 55001;
        static readonly BossMove[] Basic = { TwinCut, Rush, Gate, Kindle };
        static readonly BossMove[,] Links =
        {
            { Memory, Overlap }, { Watch, Draw }, { Falling, Muster }, { Prayer, Brand }
        };
        int seen, count;
        bool rallied;
        internal bool SecondPhase { get; private set; }
#if UNITY_EDITOR
        internal BossMove Rehearsal;
#endif
        internal BossTurn Prepare(int round, MonsterUnit owner, MonsterCondition status, BossTurn prior, bool interrupted)
        {
            bool shift = !SecondPhase && !interrupted && owner.CurrentHp * 2 <= owner.MaxHp;
            SecondPhase |= shift;
            var move = Choose(prior, shift, interrupted);
#if UNITY_EDITOR
            if (round == 1 && owner.TryGetComponent<BernKnight>(out var knight) && knight.Practice != None)
            {
                Rehearsal = knight.Practice;
                owner.Health.BeginAtHalfHealth();
                move = Basic[(int)Rehearsal.Echo()];
            }
            else if (Rehearsal != None && !interrupted)
            {
                move = Rehearsal;
                if (move >= Falling) SecondPhase = true;
                Rehearsal = None;
            }
#endif
            rallied |= move == Rally;
            return new BossTurn(move, round, status.Stagger, prior, interrupted);
        }

        BossMove Choose(BossTurn last, bool shift, bool interrupted)
        {
            if (last == null) return TwinCut;
            if (!SecondPhase) return Basic[((int)last.Arm + 1) % 4];
            if (last.Move == Rally)
            {
                if (!interrupted)
                    for (int i = 1; i <= 4; i++)
                        if (last.Alive(i)) return last.Wave == 1 ? Rally : Basic[i - 1];
                return TwinCut;
            }
            if (last.Linked)
            {
                if (Unused(last.Move))
                {
                    seen |= Mask(last.Move);
                    count++;
                }
                if (last.Move == Watch) return TwinCut;
                int best = -1, next = 0;
                for (int i = 0; i < 4; i++)
                {
                    int arm = (i - last.Round % 4 + 4) % 4;
                    if (arm == (int)last.Arm) continue;
                    int unused = (Unused(Links[arm, 0]) ? 1 : 0) + (Unused(Links[arm, 1]) ? 1 : 0);
                    if (unused <= best) continue;
                    if (rallied && count < Links.Length && !CanStart(seen, arm)) continue;
                    (best, next) = (unused, arm);
                }
                return Basic[next];
            }
            if (!rallied && count > 0) return Rally;
            if (count == Links.Length) seen = count = 0;
            var a = Links[(int)last.Arm, 0];
            var b = Links[(int)last.Arm, 1];
            if (Unused(a) != Unused(b)) return Unused(a) ? a : b;
            bool first = shift || count % 2 == 0;
            var pick = first ? a : b;
            if (!rallied || count == 0 || CanFollow(seen, pick)) return pick;
            return first ? b : a;
        }

        // 망루의 창 다음에는 반드시 장검을 쓴다. 나머지 연계 뒤에는 무기를 바꾼다.
        // 두 조건을 지키면서 남은 연계를 한 번씩 다 쓸 수 있는지 최대 여덟 수까지 본다.
        static bool CanStart(int used, int arm) =>
            CanFollow(used, Links[arm, 0]) || CanFollow(used, Links[arm, 1]);

        static bool CanFollow(int used, BossMove link)
        {
            int bit = Mask(link);
            if ((used & bit) != 0) return false;
            used |= bit;
            if (used == (1 << Links.Length) - 1) return true;
            if (link == Watch) return CanStart(used, (int)BernArm.Sword);
            for (int arm = 0; arm < Basic.Length; arm++)
                if ((int)link.Weapon() != arm && CanStart(used, arm)) return true;
            return false;
        }

        bool Unused(BossMove move) => (seen & Mask(move)) == 0;
        static int Mask(BossMove move) => 1 << (move - Falling);
    }

    internal static class BernArms
    {
        internal static bool IsBern(this BossMove move) => move >= TwinCut && move <= Rally;
        internal static bool IsArm(this BossAlly role) => role >= BossAlly.BladeEcho && role <= BossAlly.Ine;
        internal static bool IsEcho(this BossAlly role) => role >= BossAlly.BladeEcho && role <= BossAlly.StaffEcho;
        internal static BernArm Weapon(this BossAlly role) => role switch
        {
            BossAlly.LanceEcho or BossAlly.Roth => BernArm.Lance,
            BossAlly.GreatEcho or BossAlly.Bram => BernArm.Greatsword,
            BossAlly.StaffEcho or BossAlly.Ine => BernArm.Staff,
            _ => BernArm.Sword
        };
        internal static BernArm Weapon(this BossMove move) => move switch
        {
            Rush or Memory or Brand => BernArm.Lance,
            Gate or Prayer or Overlap => BernArm.Greatsword,
            Kindle or Watch or Muster => BernArm.Staff,
            _ => BernArm.Sword
        };
        internal static BernArm Echo(this BossMove move) => move switch
        {
            Draw or Watch => BernArm.Lance,
            Falling or Muster => BernArm.Greatsword,
            Prayer or Brand => BernArm.Staff,
            _ => BernArm.Sword
        };
        internal static string Name(this BernArm arm) => arm switch
        {
            BernArm.Lance => "창과 방패", BernArm.Greatsword => "대검", BernArm.Staff => "지팡이", _ => "장검"
        };
    }
}

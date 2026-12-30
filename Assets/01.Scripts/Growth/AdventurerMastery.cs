using System;

namespace OZGL4.Growth
{
    // 12월 27일 전찬우 · 모험가별 영구 레벨. 인게임 가방 레벨과 공용 재봉실 강화는 독립적이다.
    [Serializable]
    public struct MasteryRanks
    {
        public int first, second, third;

        public int this[int row] => row switch { 0 => first, 1 => second, 2 => third, 3 => Passive, _ => 0 };
        public int Passive => Spent / 3;
        public bool Active => first + second + third > 0;
        public int Spent => Total(0, first) + Total(1, second) + Total(2, third);
        internal static int BraceRate(int rank) => rank switch { 1 => 40, 2 => 60, 3 => 100, _ => 0 };
        internal static int TensionTurns(int rank) => rank >= 3 ? 4 : 2;
        internal static int ReserveRate(int rank, int tension) => rank > 0 ? 10 + 20 * rank : tension > 0 ? 20 : 0;
        internal static int ResonanceRate(int rank) => Math.Min(35, 10 * rank);
        internal static int DrainCap(int rank) => rank == 3 ? 17 : 12 + rank;
        internal static int FuryRate(int rank) => 30 + 2 * rank;
        internal static int FuryDivisor(int rank) => rank == 4 ? 18 : 16;
        internal static int ChainMinimum(int rank) => 9 + 3 * rank;
        internal static int ChainRate(int rank) => 30 + 5 * rank;

        public static int Cap(int row) => row == 0 ? 4 : 3;
        public static int Total(int row, int rank) => row switch
        {
            0 => rank,
            1 => rank == 3 ? 4 : rank,
            2 => rank == 0 ? 0 : rank * 2 - 1,
            _ => 0
        };

        public static int Price(int row, int rank) => row < 0 || row >= 3 || rank < 0 || rank >= Cap(row)
            ? 0 : Total(row, rank + 1) - Total(row, rank);

        public bool Valid(int points) => first is >= 0 and <= 4 && second is >= 0 and <= 3 &&
            third is >= 0 and <= 3 && Spent <= points;

        public bool Shift(int row, int delta, int points)
        {
            if (row is < 0 or > 2 || (delta != 1 && delta != -1)) return false;
            var trial = this;
            if (row == 0) trial.first += delta;
            else if (row == 1) trial.second += delta;
            else trial.third += delta;
            if (!trial.Valid(points)) return false;
            this = trial;
            return true;
        }
    }

    [Serializable]
    internal struct AdventurerMastery
    {
        internal const int MaxLevel = 10, MaxXp = 900;
        public int experience;
        public MasteryRanks ranks;
        public string run;
        public int startXp, paidLoop, paidFloor;

        internal int Level => LevelAt(experience);
        internal int Points => Level - 1;
        internal int Remaining => Points - ranks.Spent;
        internal bool Valid => experience is >= 0 and <= MaxXp && ranks.Valid(Points) &&
            startXp >= 0 && startXp <= experience && paidLoop >= 0 && paidFloor >= 0;
        internal static int Threshold(int level) => level switch
        {
            2 => 12,
            3 => 45,
            _ => 10 * (level - 1) * level
        };
        internal static int LevelAt(int xp)
        {
            int level = 1;
            while (level < MaxLevel && xp >= Threshold(level + 1)) level++;
            return level;
        }

        internal int Before(string id) => !string.IsNullOrEmpty(id) && run == id ? startXp : experience;

        internal bool Earn(string id, int loop, int floor, int xp)
        {
            if (xp <= 0 || experience >= MaxXp || loop < 1 || floor < 1 || string.IsNullOrEmpty(id)) return false;
            // 보상 직후 강제 종료하고 이전 지도를 불러와도 같은 판·회차·층은 다시 적립하지 않는다.
            if (run == id && (loop < paidLoop || loop == paidLoop && floor <= paidFloor)) return false;
            if (run != id) startXp = experience;
            run = id;
            paidLoop = loop;
            paidFloor = floor;
            experience += Math.Min(xp, MaxXp - experience);
            return true;
        }
    }
}

using Dungeon;

// 획득처에서 계열을 먼저 뽑고, 뽑힌 무기의 티어만 결정한다.
public static class WeaponTiers
{
    public static int Id(int family, int rank) => family + 100 * rank;
    public static int First(WeaponType type) => type switch
    {
        WeaponType.AllTiers => 1,
        WeaponType.FromTier2 => 2,
        WeaponType.Tier3Only => 3,
        _ => 0
    };

    // 해금 기록은 원형 번호 하나만 쓴다. 가방과 저장에 쓰는 티어별 번호는 유지한다.
    public static int UnlockId(int itemId)
    {
        var data = DataManager.Instance;
        return data && data.TryGetItem(itemId, out var item) && item ? item.Data.FamilyId : itemId;
    }

    // 계열마다 후보 하나만 넣어 티어 수가 많은 무기의 가중치가 늘지 않게 한다.
    // 독립형 무기는 원형이나 다른 티어를 생성하지 않는다.
    internal static int SingleRank(int id) => id switch { 11027 => 2, 11029 or 11031 => 3, _ => 0 };
    public static bool InSupply(ItemRecord item, int floor = 0)
    {
        if (item.IsTierWeapon) return false;
        int rank = SingleRank(item.id);
        if (rank == 0) return true;
        long depth = (RunMode.Loop - 1L) * 15 + floor;
        return RunMode.Endless && floor > 0 && depth >= (rank == 2 ? 4 : 11);
    }

    internal static ItemData Supply(ItemData source, int floor, NodeType node, System.Random random)
    {
        var row = source.Data;
        if (!RunMode.Endless || !row.HasWeaponTiers || row.IsTierWeapon || floor <= 0 ||
            node is not (NodeType.Fight or NodeType.Elite or NodeType.Shop or NodeType.MidBoss)) return source;
        long depth = (RunMode.Loop - 1) * 15L + floor;
        if (depth < 8) return source;
        int rank = Rank(depth, node, random.Next(100));
        while(rank>0 && !OZGL4.Growth.RunGrowth.TierAllowed(Id(row.id,rank)))rank--;
        if (rank < First(row.weaponType)) return source;
        var data = DataManager.Instance;
        return data && data.TryGetItem(Id(row.id, rank), out var item) && item &&
            item.Data.FamilyId == row.id && item.Data.WeaponTier == rank ? item : source;
    }

    internal static int Rank(long depth, NodeType node, int roll)
    {
        if (depth < 8) return 0;
        if (node == NodeType.MidBoss) return depth >= 37 || roll < 40 ? 3 : 2;
        bool elite = node == NodeType.Elite;
        if (depth < 22)
        {
            int chance = depth < 16 ? 30 : 60;
            return roll < chance + (elite ? 20 : 0) ? 2 : 1;
        }
        int top = depth switch
        {
            <= 30 => elite ? 40 : 20,
            <= 45 => elite ? 60 : 40,
            <= 60 => elite ? 80 : 60,
            _ => elite ? 90 : 80
        };
        return roll < top ? 3 : 2;
    }
}

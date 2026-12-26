// 티어별 아이템 번호와 무기 종류별 최소 티어. 등장 시점과 확률은 미정이다.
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

    // 지급 규칙이 정해질 때까지 기존 아이템만 일반 획득 후보에 넣는다.
    public static bool InSupply(ItemRecord item) => !item.IsTierWeapon;
}

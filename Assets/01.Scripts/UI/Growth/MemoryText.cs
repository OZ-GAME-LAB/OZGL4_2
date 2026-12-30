namespace GameLab.UI
{
    internal static class MemoryText
    {
        internal static readonly string[] Names={
            "최대 체력","직격 피해","그로기 누적량","무료 상품 교체","시작 칸 수","최대 마나","추가 마력 부여","행운","바늘 솜씨","두 번째 자수"
        };
        internal static readonly string[] Details={
            "늘어난 만큼 체력을 채우고 시작",
            "무기로 주는 직격 피해 증가",
            "공격 시 그로기 추가 누적",
            "한 판당 무료 교체 횟수",
            "가방 오른쪽에 한 칸 추가",
            // "시작 마나 증가 · 턴마다 3 회복",
            // 최대 마나 강화 설명
            "시작 마나 증가 · 턴마다 최대치까지 회복",
            "휴식처에서 한 판에 한 번 더 사용",
            "전리품을 하나 더 얻을 확률",
            "가방 한 칸에 자수 효과 부여",
            "다른 칸에 새 무늬 추가"
        };
        internal static readonly string[] Motifs={"칼끝","덧댐","균열","여백"};

        internal static string Format(int i, long value) => (MemoryUpgrade)i switch
        {
            MemoryUpgrade.Health => "+" + value,
            MemoryUpgrade.DirectDamage or MemoryUpgrade.Stagger => "+" + value + "%",
            MemoryUpgrade.ShopRefresh or MemoryUpgrade.Enchant => value + "회",
            MemoryUpgrade.BagCells => value + "칸",
            MemoryUpgrade.Luck => value + "%",
            MemoryUpgrade.Needlework => value + "단계",
            MemoryUpgrade.SecondStitch => value + "자리",
            _ => value.ToString()
        };

        internal static string Effect(MemoryGrowthView view, MemoryPattern pattern)
        {
            var text = pattern switch
            {
                MemoryPattern.Blade => "첫 직격 피해 +",
                MemoryPattern.Padding => "첫 방어도 +",
                MemoryPattern.Fracture => "첫 그로기 +",
                _ => "시작 방어도 +"
            };
            return text + view.Bonuses[pattern];
        }

        internal static string Hint(MemoryGrowthView view, int index)
        {
            if (view.Stitches.Count == 0) return "바늘 솜씨를 올리면 무늬를 고를 수 있습니다.";
            var mark = view.Stitches[index];
            if (mark.Target == MemoryTarget.Duplicate) return "한 장비에 자수가 두 개면 첫 번째만 발동합니다.";
            if (mark.Target == MemoryTarget.Mismatch) return mark.Pattern switch
            {
                MemoryPattern.Padding => "방패가 놓인 칸을 선택하세요.",
                MemoryPattern.Space => "비어 있는 칸을 선택하세요.",
                _ => "무기가 놓인 칸을 선택하세요."
            };
            var item = mark.Target switch
            {
                MemoryTarget.Sword => "연습용 검", MemoryTarget.Shield => "나무 방패", _ => "빈칸"
            };
            return item + "   ·   " + Effect(view, mark.Pattern);
        }
    }
}

using System.Collections.Generic;

namespace GameLab.UI
{
    // 타이틀의 영구 강화 화면 한 개당 편집 세션 한 개
    public interface IMemoryGrowth
    {
        // 저장값에서 시작. 준비 전에는 null
        MemoryGrowthView BeginEdit();

        // 임시 변경만 반영. 거절 시 기존 상태 유지 후 null
        MemoryGrowthView Preview(MemoryEdit edit);

        // 최종 확인 시에만 호출. 실패 시 편집 유지, 사유는 한 줄
        bool TryApply(out long remaining, out string reason);

        // 저장 없이 편집 종료
        void Cancel();
    }

    public enum MemoryUpgrade
    {
        Health, DirectDamage, Stagger, ShopRefresh, BagCells, Mana, Enchant, Luck
    }
    public enum MemoryAction { Increase, Decrease, Reset = 4 }

    public readonly struct MemoryEdit
    {
        public MemoryAction Action { get; }
        public MemoryUpgrade Upgrade { get; }
        internal MemoryEdit(MemoryAction action, MemoryUpgrade upgrade = default)
        {
            Action = action;
            Upgrade = upgrade;
        }
    }

    public struct MemoryOffer
    {
        public int Rank, Limit; // Limit 0은 무제한
        public long Current, Next, Price; // 효과 수치와 다음 한 단계의 비용. 백분율 5%는 5
        public bool Locked, Pending; // Pending은 이번 편집에서 올린 단계
    }

    public sealed class MemoryGrowthView
    {
        public long Balance, Spent;
        public long Remaining => Balance - Spent;
        public readonly Dictionary<MemoryUpgrade, MemoryOffer> Offers = new();
    }
}

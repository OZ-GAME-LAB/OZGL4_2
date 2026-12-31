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
        Health, DirectDamage, Stagger, ShopRefresh, BagCells, Mana, Enchant, Luck, Needlework, SecondStitch
    }
    public enum MemoryPattern { Blade, Padding, Fracture, Space }
    public enum MemoryTarget { Sword, Shield, Empty, Mismatch, Duplicate }
    public enum MemoryAction { Increase, Decrease, SelectPattern, SelectCell, Reset }

    public readonly struct MemoryEdit
    {
        public MemoryAction Action { get; }
        public MemoryUpgrade Upgrade { get; }
        public int Stitch { get; } // 0 또는 1
        public MemoryPattern Pattern { get; }
        public int Cell { get; } // 기본 4×3, 좌상단 0부터 행 우선

        internal MemoryEdit(MemoryAction action, MemoryUpgrade upgrade = default, int stitch = 0,
            MemoryPattern pattern = default, int cell = 0)
        {
            Action = action;
            Upgrade = upgrade;
            Stitch = stitch;
            Pattern = pattern;
            Cell = cell;
        }
    }

    public struct MemoryOffer
    {
        public int Rank, Limit; // Limit 0은 무제한
        public long Current, Next, Price; // 효과 수치와 다음 한 단계의 비용. 백분율 5%는 5
        public bool Locked, Pending; // Pending은 이번 편집에서 올린 단계
    }

    public struct MemoryPlacement
    {
        public int Cell;
        public MemoryPattern Pattern;
        public MemoryTarget Target;
        public bool Changed; // 신규 개방 포함
    }

    public sealed class MemoryGrowthView
    {
        public long Balance, Spent;
        public long Remaining => Balance - Spent;
        public readonly Dictionary<MemoryUpgrade, MemoryOffer> Offers = new();
        public readonly Dictionary<MemoryPattern, int> Bonuses = new();
        public readonly List<MemoryPlacement> Stitches = new(2);

        internal MemoryOffer this[int i] => Offers[(MemoryUpgrade)i];

        internal bool Dirty
        {
            get
            {
                foreach (var offer in Offers.Values) if (offer.Pending) return true;
                foreach (var mark in Stitches) if (mark.Changed) return true;
                return false;
            }
        }

        internal bool Valid(bool catalogue = false)
        {
            if (Spent < 0 || Balance < Spent || Stitches.Count > 2) return false;
            for (int i = 0; i < (catalogue ? 8 : 10); ++i)
            {
                if (!Offers.TryGetValue((MemoryUpgrade)i, out var row) || row.Rank < 0 || row.Limit < 0 ||
                    (row.Limit > 0 && row.Rank > row.Limit) || row.Price < 0) return false;
            }
            long cells = Offers[MemoryUpgrade.BagCells].Current;
            if (cells < 12 || cells > 12 + OZGL4.Growth.AdventurePreparation.MaxExtraCells ||
                Offers[MemoryUpgrade.Mana].Current < 1 ||
                Offers[MemoryUpgrade.Mana].Current > int.MaxValue) return false;
            if (catalogue) return Stitches.Count == 0 && (Spent == 0 || Dirty);
            for (int i = 0; i < 4; ++i) if (!Bonuses.ContainsKey((MemoryPattern)i)) return false;
            foreach (var mark in Stitches)
                if (mark.Cell is < 0 or >= 12 || (uint)mark.Pattern >= 4 || (uint)mark.Target > (uint)MemoryTarget.Duplicate) return false;
            if (Stitches.Count == 2 && (Stitches[0].Cell == Stitches[1].Cell || Stitches[0].Pattern == Stitches[1].Pattern)) return false;
            return Spent == 0 || Dirty;
        }
    }
}

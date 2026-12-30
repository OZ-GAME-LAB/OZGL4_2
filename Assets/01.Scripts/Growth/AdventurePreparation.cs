using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OZGL4.Growth
{
    // 아이템 도감의 해금 상태와 별개로 이 두 개만 지급한다.
    internal readonly struct AdventurerKit
    {
        public readonly int First, Second, Health, Mana;
        public readonly Vector2Int FirstCell, SecondCell;
        public readonly string Trait;

        AdventurerKit(int first, int x1, int second, int x2, int health, int mana, string trait)
        {
            First = first;
            Second = second;
            FirstCell = new Vector2Int(x1, 0);
            SecondCell = new Vector2Int(x2, 0);
            Health = health;
            Mana = mana;
            Trait = trait;
        }

        public int Weapon => First == 15001 ? Second : First;
        public static int NextTier(int number, int level) => level >= 8 ? 0 : level < 4 && number != 5 ? 4 : 8;

        // 12월 27일 전찬우 · 기계기사는 코어를 보존하고 광전사는 중간 티어를 건너뛴다.
        public static AdventurerKit At(int number, int level)
        {
            var kit = For(number);
            int tier = level >= 8 ? 3 : level >= 4 && number != 5 ? 2 : 1;
            if (tier == 1) return kit;
            int weapon = WeaponTiers.Id(kit.Weapon, tier);
            return new AdventurerKit(number == 2 ? kit.First : weapon, kit.FirstCell.x,
                number == 2 ? weapon : kit.Second, kit.SecondCell.x, kit.Health, kit.Mana, kit.Trait);
        }

        public static AdventurerKit For(int number) => number switch
        {
            2 => new AdventurerKit(15001, 0, 11013, 1, 12, 0, "태엽 방벽"),
            3 => new AdventurerKit(11004, 0, 11002, 1, -16, 1, "마력 공명"),
            4 => new AdventurerKit(11011, 3, 11003, 0, -16, 1, "피의 갈증"),
            5 => new AdventurerKit(11007, 0, 12001, 2, 20, 0, "끓는 피"),
            6 => new AdventurerKit(11006, 0, 11003, 1, -8, 0, "그림자 연격"),
            _ => new AdventurerKit(11001, 0, 12001, 1, -4, 0, "공방일체")
        };
    }

    // 무한 모드의 출발 시점에 확정된 단계만 사용
    public readonly struct AdventurePreparation
    {
        internal const int MaxExtraCells = 6;
        public readonly int ExtraCells, FreeRefreshes, Health, Mana;
        public readonly bool Enchant;
        public AdventurePreparation(int extraCells, int freeRefreshes, bool enchant, int health = 0, int mana = 0)
        {
            ExtraCells = Mathf.Clamp(extraCells, 0, MaxExtraCells);
            FreeRefreshes = Mathf.Clamp(freeRefreshes, 0, 3);
            Enchant = enchant;
            Health = health;
            Mana = mana;
        }

        internal IEnumerable<Vector2Int> StartCells(Vector2Int[] cells, int maxWidth, int maxHeight)
        {
            if (ExtraCells == 0 || cells.Length == 0) return cells;
            BagInventory.GetBounds(cells, out var lo, out var hi);
            int width = hi.x - lo.x + 1, rows = hi.y - lo.y + 1;
            if ((maxHeight > 0 && rows > maxHeight) || cells.Count(c => c.x == hi.x) != rows) return cells;
            int count = maxWidth > 0 ? Mathf.Min(ExtraCells, Mathf.Max(0, maxWidth - width) * rows) : ExtraCells;
            return cells.Concat(Enumerable.Range(0, count)
                .Select(i => new Vector2Int(hi.x + 1 + i / rows, lo.y + i % rows)));
        }
    }
}

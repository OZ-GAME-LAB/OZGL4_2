using System.Collections.Generic;
using System.Linq;
using OZGL4.Growth;
using UnityEngine;

namespace GameLab.UI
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
            3 => new AdventurerKit(11004, 0, 11002, 1, -8, 1, "마력 공명"),
            4 => new AdventurerKit(11011, 3, 11003, 0, -16, 0, "피의 갈증"),
            5 => new AdventurerKit(11007, 0, 12001, 2, 20, 0, "끓는 피"),
            6 => new AdventurerKit(11006, 0, 11003, 1, -8, 0, "그림자 연격"),
            _ => new AdventurerKit(11001, 0, 12001, 1, 0, 0, "공방일체")
        };
    }

    // 무한 모드의 출발 시점에 확정된 단계만 사용
    public readonly struct AdventurePreparation
    {
        public readonly int ExtraCells, FreeRefreshes, Health, Mana;
        public readonly bool Enchant;
        public AdventurePreparation(int extraCells, int freeRefreshes, bool enchant, int health = 0, int mana = 0)
        {
            ExtraCells = Mathf.Clamp(extraCells, 0, 3);
            FreeRefreshes = Mathf.Clamp(freeRefreshes, 0, 3);
            Enchant = enchant;
            Health = health;
            Mana = mana;
        }

        internal IEnumerable<Vector2Int> StartCells(Vector2Int[] cells, int maxWidth, int maxHeight)
        {
            if (ExtraCells == 0 || cells.Length == 0) return cells;
            int right = cells.Max(c => c.x) + 1;
            int top = cells.Min(c => c.y);
            int rows = cells.Max(c => c.y) - top + 1;
            if ((maxWidth > 0 && right - cells.Min(c => c.x) >= maxWidth) ||
                (maxHeight > 0 && rows > maxHeight)) return cells;
            int extra = ExtraCells;
            return cells.Concat(Enumerable.Range(top, rows).Where(y => cells.Contains(new Vector2Int(right-1,y)))
                .Take(extra).Select(y => new Vector2Int(right,y)));
        }
    }

    public sealed partial class RunSession
    {
        AdventurePreparation preparation;
        MasteryRanks adventureRanks;
        int adventureNumber = 1;
        AdventurerMastery Profile(int number) => Threads?.Mastery(number) ?? default;
        internal AdventurerMastery JourneyMastery => Profile(adventureNumber);
        internal int JourneyHero => adventureNumber;

        public bool Endless { get; private set; }
        public int RefreshesLeft { get; private set; }

        int firstFightNumber;

        public bool BeginEndless(AdventurePreparation saved) => BeginEndless(saved, 1);

        internal bool BeginEndless(AdventurePreparation saved, int adventurer)
        {
            if (!isActiveAndEnabled || initialCells == null || Route != "title" || Root.CapturesGameInput) return false;
            bool permitted = EndlessUnlocked;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // F1 연습 지갑으로만 잠금 예외
            permitted |= practiceThreads != null && Threads == practiceThreads;
#endif
            return permitted && BeginAdventure(true, saved, adventurer);
        }

        internal bool CanEquip(int number, AdventurePreparation saved)
        {
            if (number is < 1 or > 6 || initialCells == null || !PlayerAnimation.Available(number)) return false;
            var trial = TrialBag();
            trial.ResetGrid(saved.StartCells(initialCells, Bag.MaxWidth, Bag.MaxHeight));
            return EquipStarter(trial, number, Profile(number).Level);
        }

        bool EquipStarter(BagInventory target, int number, int level)
        {
            if (number == 1 && level < 4)
            {
                if (initialItems.Length == 0) return false;
                foreach (var item in initialItems)
                    if (!item.data || !target.TryAddAt(item.data, item.cell, out _)) return false;
                return true;
            }
            var kit = AdventurerKit.At(number, level);
            var first = FindGear(kit.First);
            var second = FindGear(kit.Second);
            return first && second && target.TryAddAt(first, kit.FirstCell, out _) &&
                target.TryAddAt(second, kit.SecondCell, out _);
        }

        void NewGame() => BeginAdventure(false, default);

        void PrepareBag(bool endless, AdventurePreparation saved)
        {
            Endless = endless;
            preparation = endless ? saved : default;
            RefreshesLeft = preparation.FreeRefreshes;
            ExtraEnchants = preparation.Enchant ? 1 : 0;
            Bag.ResetGrid(preparation.StartCells(initialCells, Bag.MaxWidth, Bag.MaxHeight));
        }
    }
}

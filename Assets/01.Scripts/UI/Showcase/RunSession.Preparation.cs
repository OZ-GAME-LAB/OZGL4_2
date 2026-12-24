using System;
using System.Collections.Generic;
using System.Linq;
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

        public static AdventurerKit For(int number) => number switch
        {
            2 => new AdventurerKit(15001, 0, 11013, 1, 12, 0, "자동 방어"),
            3 => new AdventurerKit(11004, 0, 11002, 1, -8, 1, "마력 공명"),
            4 => new AdventurerKit(11011, 3, 11003, 0, -16, 0, "갈증"),
            _ => new AdventurerKit(11001, 0, 12001, 1, 0, 0, "시작 장비")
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
        public bool Endless { get; private set; }
        public int RefreshesLeft { get; private set; }

        internal bool OpeningEnchant { get; private set; }
        bool enchantOffered;
        BagItem[] starterGear = Array.Empty<BagItem>();

        internal bool CanEnchant(BagItem item) => !OpeningEnchant || Array.IndexOf(starterGear, item) >= 0;

        bool OfferEnchant()
        {
            if (!preparation.Enchant || enchantOffered || fightNumber != firstFightNumber || Floor > 0) return false;
            enchantOffered = true;
            if (!starterGear.Any(it => Bag.Find(it.Uid)==it && it.Enhancement < InventoryActions.MaxEnhancement)) return false;
            OpeningEnchant = true;
            Attempts = 1;
            lastForged = null;
            ui.Show("forge");
            return true;
        }

        int firstFightNumber;
        void RememberGear()
        {
            firstFightNumber = fightNumber;
            starterGear = Bag.Items.Where(x => ItemLinks.CanEnhance(x.Record)).ToArray();
        }

        void DepartEnchant()
        {
            OpeningEnchant = false;
            Attempts = 0;
            lastForged = null;
            ui.Show("map");
        }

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
            if (number is < 1 or > 4 || initialCells == null || !PlayerAnimation.Available(number)) return false;
            var trial = TrialBag();
            trial.ResetGrid(saved.StartCells(initialCells, Bag.MaxWidth, Bag.MaxHeight));
            return EquipStarter(trial, number);
        }

        bool EquipStarter(BagInventory target, int number)
        {
            if (number == 1)
            {
                if (initialItems.Length == 0) return false;
                foreach (var item in initialItems)
                    if (!item.data || !target.TryAddAt(item.data, item.cell, out _)) return false;
                return true;
            }
            var kit = AdventurerKit.For(number);
            var first = FindGear(kit.First);
            var second = FindGear(kit.Second);
            return first && second && target.TryAddAt(first, kit.FirstCell, out _) &&
                target.TryAddAt(second, kit.SecondCell, out _);
        }

        void NewGame() => BeginAdventure(false, default);

        void PrepareBag(bool endless, AdventurePreparation saved)
        {
            enchantOffered = OpeningEnchant = false;
            Attempts = 0;
            Endless = endless;
            preparation = endless ? saved : default;
            RefreshesLeft = preparation.FreeRefreshes;
            Bag.ResetGrid(preparation.StartCells(initialCells, Bag.MaxWidth, Bag.MaxHeight));
        }
    }
}

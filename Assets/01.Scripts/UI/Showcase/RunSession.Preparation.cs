using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameLab.UI
{
    // 무한 모드의 출발 시점에 확정된 단계만 사용
    public readonly struct AdventurePreparation
    {
        public readonly int ExtraCells, FreeRefreshes;
        public readonly bool Enchant;
        public AdventurePreparation(int extraCells, int freeRefreshes, bool enchant)
        {
            ExtraCells = Mathf.Clamp(extraCells, 0, 3);
            FreeRefreshes = Mathf.Clamp(freeRefreshes, 0, 3);
            Enchant = enchant;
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
            starterGear = Bag.Items.Where(x => x.Record.id is 11001 or 12001).ToArray();
        }

        void DepartEnchant()
        {
            OpeningEnchant = false;
            Attempts = 0;
            lastForged = null;
            ui.Show("map");
        }

        public bool BeginEndless(AdventurePreparation saved)
        {
            if (!isActiveAndEnabled || initialCells == null || Route != "title" || Root.CapturesGameInput) return false;
            bool permitted = EndlessUnlocked;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // F1 연습 지갑으로만 잠금 예외
            permitted |= practiceThreads != null && Threads == practiceThreads;
#endif
            if (!permitted) return false;
            BeginAdventure(true, saved);
            return true;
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

using OZGL4.Growth;
using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        AdventurerMastery Profile(int number) => Threads?.Mastery(number) ?? default;
        internal AdventurerMastery JourneyMastery => Profile(JourneyHero);
        internal int JourneyHero => Progress.Hero;
        public bool Endless => rooms && Progress.Endless;
        public int RefreshesLeft => Progress.RefreshesLeft;

        public bool BeginEndless(AdventurePreparation saved) => BeginEndless(saved, 1);

        internal bool BeginEndless(AdventurePreparation saved, int adventurer)
        {
            if (!isActiveAndEnabled || initialCells == null || Route != "title" || Root.CapturesGameInput) return false;
            bool permitted = EndlessUnlocked;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // F1 연습 지갑으로만 잠금 예외
            permitted |= PracticeRun;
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

        void NewGame()
        {
            ui.PlayStoryOpening(() => {
                if (!BeginAdventure(false, default)) ui.Show("title");
            });
            Resources.LoadAsync<GameObject>("GameLab/Story/StoryStage");
        }

    }
}

using System.Collections.Generic;
using System.Linq;
using OZGL4.BattleCore;
using OZGL4.Growth;
using OZGL4.Save;
using UnityEngine;

namespace Dungeon
{
    // 한 판의 진행 기록. 타이틀과 지도 복원 중에는 새 층에 들어온 것으로 세지 않는다.
    internal sealed class RunProgress
    {
        internal PlayerBag Pack { get; private set; }
        internal PlayerLevel Level { get; private set; }
        internal Vector2Int[] InitialCells { get; private set; }
        internal (ItemData data, Vector2Int cell)[] InitialItems { get; private set; }
        internal int StartingHealth { get; private set; }
        internal int StartingMana { get; private set; }
        int startingGold;

        internal bool Active { get; set; }
        internal bool Endless => Active && RunMode.Endless;
        internal int Hero { get; private set; } = 1;
        internal MasteryRanks Ranks { get; private set; }
        internal AdventurePreparation Preparation { get; private set; }
        internal int RefreshesLeft { get; private set; }
        internal int ExtraEnchants { get; private set; }
        internal int RestEnchants { get; private set; }
        internal int Attempts => RestEnchants + ExtraEnchants;

        internal int FightNumber { get; private set; }
        internal int Wins { get; private set; }
        internal int Kills { get; private set; }
        internal int Loop { get; private set; } = 1;
        internal int ReachedLoop { get; private set; }
        internal int ReachedFloor { get; private set; }
        internal int PreviousLoop { get; private set; }
        internal int PreviousFloor { get; private set; }
        internal bool NewBest => ReachedFloor > 0 && (ReachedLoop > PreviousLoop ||
            ReachedLoop == PreviousLoop && ReachedFloor > PreviousFloor);
        int practiceBestLoop, practiceBestFloor;
        readonly HashSet<EnemyState> counted = new();
        BattleController battle;

        internal void Bind(PlayerStatus player, RunGold gold)
        {
            Pack = player.GetComponentInChildren<PlayerBag>(true);
            Level = player.GetComponentInChildren<PlayerLevel>(true);
            InitialCells = Pack.Inventory.OpenCells.ToArray();
            InitialItems = Pack.Inventory.Items.Select(i => (i.Data, i.Position)).ToArray();
            StartingHealth = player.MaxHp;
            StartingMana = player.MaxMp;
            startingGold = gold.Gold;
        }

        internal void Begin(int hero, MasteryRanks ranks, AdventurePreparation saved)
        {
            Active = true;
            Hero = Endless ? hero : 1;
            Ranks = Endless ? ranks : default;
            Preparation = Endless ? saved : default;
            RefreshesLeft = Preparation.FreeRefreshes;
            ExtraEnchants = Preparation.Enchant ? 1 : 0;
            RestEnchants = Wins = Kills = ReachedFloor = 0;
            PreviousLoop = PreviousFloor = 0;
            Loop = ReachedLoop = 1;
            Track(null);
        }

        internal void ResetGold(RunGold wallet)
        {
            wallet.WithdrawUpTo(wallet.Gold);
            wallet.Deposit(startingGold);
        }

        internal void RememberBest(bool practice)
        {
            if (!Endless) return;
            PreviousLoop = practice ? practiceBestLoop : RunMode.BestLoop;
            PreviousFloor = practice ? practiceBestFloor : RunMode.BestFloor;
        }

        internal void ClearPractice() => practiceBestLoop = practiceBestFloor = 0;

        internal bool Reach(int floor, bool practice)
        {
            if (!Endless || floor <= 0 || ReachedLoop == Loop && ReachedFloor >= floor) return false;
            ReachedLoop = Loop;
            ReachedFloor = floor;
            if (practice && NewBest)
            {
                practiceBestLoop = ReachedLoop;
                practiceBestFloor = ReachedFloor;
            }
            return true;
        }

        // 결과 화면에서는 RunMode.EndRun 이후에도 마지막 회차를 보여 준다.
        internal void NextLoop() => Loop = RunMode.Loop;
        internal void BeginFight() => FightNumber++;
        internal void Win() => Wins++;

        void Count(EnemyState enemy)
        {
            if (enemy != null && enemy.IsDead && counted.Add(enemy)) Kills++;
        }

        void EnemyDied(int slot) => Count(battle?.GetEnemy(slot));

        internal void Track(BattleController next)
        {
            if (battle != null) battle.EnemyDied -= EnemyDied;
            counted.Clear();
            battle = Endless ? next : null;
            if (battle != null) battle.EnemyDied += EnemyDied;
        }

        internal void FinishFight()
        {
            if (battle != null)
                foreach (var enemy in battle.Enemies)
                    if (!battle.IsCompanion(enemy.Slot)) Count(enemy);
            Track(null);
        }

        internal bool PayVictory(BattleRewards loot, RunThreads payments, MapNode node, PlayerStatus player)
        {
            if (!loot.BeginPayment()) return false;
            if (loot.Recovery.Gain > 0) player.Heal(loot.Recovery.Gain);
            if (Endless && node != null) payments.Experience(Hero, Loop, node.Floor, loot.Experience);
            Level.AddExp(loot.Experience);
            return true;
        }

        internal bool SpendRefresh()
        {
            if (RefreshesLeft <= 0) return false;
            RefreshesLeft--;
            return true;
        }

        internal void BeginRest(int count) => RestEnchants = Mathf.Max(1, count);
        internal void EndRest() => RestEnchants = 0;

        internal bool Enhance(BagItem item)
        {
            if (Attempts <= 0 || !Pack.Inventory.TryEnhance(item, InventoryActions.MaxEnhancement)) return false;
            if (RestEnchants > 0) RestEnchants--;
            else ExtraEnchants--;
            return true;
        }

        internal void Capture(RunSaveData data)
        {
            data.endless = Endless;
            data.adventurer = Hero;
            data.adventureRanks = Ranks;
            data.loop = Loop;
            data.reachedLoop = ReachedLoop;
            data.reachedFloor = ReachedFloor;
            data.previousLoop = PreviousLoop;
            data.previousFloor = PreviousFloor;
            data.won = Wins;
            data.kills = Kills;
            data.fightNumber = FightNumber;
            data.extraCells = Preparation.ExtraCells;
            data.freeRefreshes = Preparation.FreeRefreshes;
            data.enchant = Preparation.Enchant;
            data.extraEnchants = ExtraEnchants;
            data.refreshesLeft = RefreshesLeft;
        }

        internal void Restore(RunSaveData data)
        {
            Active = false;
            Track(null);
            Hero = data.endless ? data.adventurer : 1;
            Ranks = data.endless && data.adventureRanks.Valid(9) ? data.adventureRanks : default;
            Preparation = new AdventurePreparation(data.extraCells, data.freeRefreshes, data.enchant);
            RefreshesLeft = data.refreshesLeft;
            ExtraEnchants = data.endless && data.enchant ? Mathf.Clamp(data.extraEnchants, 0, 1) : 0;
            RestEnchants = 0;
            Loop = data.loop;
            ReachedLoop = data.reachedLoop;
            ReachedFloor = data.reachedFloor;
            PreviousLoop = data.previousLoop;
            PreviousFloor = data.previousFloor;
            Wins = data.won;
            Kills = data.kills;
            FightNumber = data.fightNumber;
        }
    }
}

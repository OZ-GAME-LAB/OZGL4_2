using System.Collections.Generic;
using Dungeon;
using OZGL4.BattleCore;
using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        readonly HashSet<EnemyState> countedEnemies = new();
        int loop, reachedLoop, reachedFloor, previousLoop, previousFloor, kills;
        int practiceBestLoop, practiceBestFloor;
        bool awaitingLoop, abandoned;
        bool PracticeRun => Threads != ThreadWallet.Shared;
        bool NewBest => reachedFloor > 0 && (reachedLoop > previousLoop ||
            reachedLoop == previousLoop && reachedFloor > previousFloor);

        void StartRecords()
        {
            loop = reachedLoop = 1;
            reachedFloor = kills = 0;
            countedEnemies.Clear();
            awaitingLoop = abandoned = false;
            if (!Endless) return;
            // RunMode.Record 호출 전의 최고 기록. 연습은 메모리만 사용
            previousLoop = PracticeRun ? practiceBestLoop : RunMode.BestLoop;
            previousFloor = PracticeRun ? practiceBestFloor : RunMode.BestFloor;
        }

        void EnteredFloor(MapNode node)
        {
            if (!Endless || terminal || node == null || node.Floor <= 0) return;
            if (reachedLoop == loop && reachedFloor >= node.Floor) return;
            reachedLoop = loop;
            reachedFloor = node.Floor;
            BagArrival(node);
            if (PracticeRun && NewBest)
            {
                practiceBestLoop = reachedLoop;
                practiceBestFloor = reachedFloor;
            }
        }

        void NewLoopMap(MapData data)
        {
            if (Endless && !terminal && data != null)
                ChallengePaths.PlaceElites(data, DataManager.Instance);
            if (!Endless || terminal || !awaitingLoop || data == null) return;
            awaitingLoop = false;
            if (RunMode.Loop <= loop) return;
            showLoop = loop = RunMode.Loop;
        }

        // 경기 결과를 넘기기 전에는 Wins가 직전 경기까지의 승수다.
        bool ReplayingArenaWin => Endless && arena && arena.Running && awardedLoop == loop &&
            journal != null && !journal.CanCountWin(Floor, arena.Wins + 1);

        void CountEnemy(int slot)
        {
            if (ReplayingArenaWin) return;
            var enemy = battle?.GetEnemy(slot);
            if (enemy != null && enemy.IsDead && countedEnemies.Add(enemy)) kills++;
        }

        void TrackEnemies(BattleController next)
        {
            if (battle != null) battle.EnemyDied -= CountEnemy;
            countedEnemies.Clear();
            if (next == null) return;
            if (Endless) next.EnemyDied += CountEnemy;
            PresentRoundGain();
        }

        // 전투 종료 시 마지막 동시 처치까지 집계
        void CloseBattleRecord()
        {
            if (Endless && !ReplayingArenaWin)
                foreach (var enemy in battle.Enemies)
                    if (enemy.IsDead && countedEnemies.Add(enemy)) kills++;
            TrackEnemies(null);
        }

        void ClearTerminal()
        {
            if (!terminal) return;
            DeferThreads();
            // 종료 콜백에서 화면 이동이 다시 들어와도 전투는 한 번만 닫는다.
            bool finishBattle = hasBattleToClose;
            hasBattleToClose = false;
            if (finishBattle) combat.Finish();
            terminal = false;
        }
    }
}

using System;
using Dungeon;
using OZGL4.BattleCore;
using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        [Header("무한 모드 재봉실 · 층 완료와 추가 보상 범위")]
        [SerializeField, Min(1)] int floorThreads = 1;
        [SerializeField] Vector2Int eventThreads = new(0, 2), eliteThreads = new(1, 3),
            bossThreads = new(3, 6), arenaThreads = new(1, 3);
        [SerializeField] ArenaRun arena;
        readonly System.Random threadRoll = new();
        string threadMap, threadArena;
        MapData awardedMap;
        public ThreadWallet Threads { get; private set; }

        void BindThreads()
        {
            Threads ??= ThreadWallet.Shared;
            if (!arena) arena = combat.GetComponent<ArenaRun>();
            if (arena) { arena.FightWon += ArenaWon; arena.Ended += ArenaFinished; }
        }

        void UnbindThreads()
        {
            if (arena) { arena.FightWon -= ArenaWon; arena.Ended -= ArenaFinished; }
        }

        int Roll(Vector2Int range)
        {
            int min = Mathf.Clamp(range.x, 0, 1000000);
            return threadRoll.Next(min, Mathf.Clamp(range.y, min, 1000000) + 1);
        }

        void ArenaFinished(bool wonArena, int wins) => threadArena = null;

        void ArenaWon(int wins)
        {
            if (!Endless || wins <= 0) return;
            threadArena ??= Guid.NewGuid().ToString("N");
            Threads.Reward(threadArena, wins, true, Roll(arenaThreads));
        }

        void AwardFloor(BattleSetup setup = null)
        {
            if (!Endless || map.Current == null || (arena && arena.Running)) return;
            if (awardedMap != map.Data)
            {
                awardedMap = map.Data;
                threadMap = Guid.NewGuid().ToString("N");
            }
            int amount = Mathf.Clamp(floorThreads, 1, 1000000);
            if (map.Current.Type == NodeType.Random) amount += Roll(eventThreads);
            if (map.Current.Type is NodeType.MidBoss or NodeType.FinalBoss ||
                setup?.Grade is MonsterGrade.MidBoss or MonsterGrade.FinalBoss)
                amount += Roll(bossThreads);
            else if (HasElite(setup)) amount += Roll(eliteThreads);
            Threads.Reward(threadMap, Floor, false, amount);
        }

        static bool HasElite(BattleSetup setup)
        {
            if (setup?.Grade == MonsterGrade.Elite) return true;
            var db = DataManager.Instance;
            if (!db || setup?.Enemies == null) return false;
            foreach (var enemy in setup.Enemies)
                if (db.TryGetMonsterRecord(enemy.MonsterId, out var row) && row.grade == MonsterGrade.Elite)
                    return true;
            return false;
        }
    }
}

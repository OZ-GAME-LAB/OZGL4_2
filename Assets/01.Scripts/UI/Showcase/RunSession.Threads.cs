using System;
using System.Collections.Generic;
using Dungeon;
using OZGL4.BattleCore;
using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        [Header("무한 모드 재봉실 · 층 완료 1개 외 추가 지급")]
        [SerializeField] Vector2Int eventExtra = new(0, 1), eliteExtra = new(2, 4),
            midBossExtra = new(3, 4), finalBossExtra = new(6, 7);
        [SerializeField] Vector2Int firstWin = new(1, 2), secondWin = new(2, 3), thirdWin = new(3, 4);
        readonly System.Random threadRoll = new();
        ThreadJournal journal;
        int awardedLoop;
        bool redrawEventMap;
        MapNode arenaNode;
        float nextSave, nextDeferred;
        ThreadWallet pendingWallet;
        readonly Queue<(ThreadJournal record, ThreadWallet wallet)> deferred = new();
        long shownThreads;
        ThreadBadge threadMap, roundNotice;
        int showLoop;
        bool explained;

        long UnshownThreads()
        {
            long delta = journal.Earned - shownThreads;
            shownThreads = journal.Earned;
            return delta;
        }

        bool FirstThreadHint()
        {
            if (explained) return false;
            explained = true;
            return true;
        }

        void PresentRoundGain()
        {
            if (roundNotice) roundNotice.gameObject.SetActive(false);
            if (!Endless || !arena || !arena.Running || journal == null || journal.Last.Source != ThreadSource.Arena) return;
            var delta = UnshownThreads();
            if (delta <= 0) return;
            if (!roundNotice) roundNotice = ThreadBadge.Create("ThreadRound", battlePanel.transform);
            roundNotice.gameObject.SetActive(true);
            roundNotice.ShowBalance(Root, Threads.Balance, journal, delta, FirstThreadHint(), 0);
        }

        void PresentBalance(UiWidget hud, bool layout = true)
        {
            if (ui.active.screen != "map") return;
            redrawEventMap = false;
            if (!Endless || journal == null || hud == null || !Threads.Available)
            {
                if (threadMap) threadMap.gameObject.SetActive(false);
                return;
            }
            if (!threadMap) threadMap = ThreadBadge.Create("ThreadBalance", hud.anchor);
            if (layout)
            {
                // 지도 삽화보다 위에 표시. 헤더 이동과 함께 툴팁도 이동
                hud.anchor.anchoredPosition += Vector2.left * 131;
                hud.anchor.SetAsLastSibling();
            }
            threadMap.gameObject.SetActive(true);
            long delta = UnshownThreads();
            threadMap.ShowBalance(Root, Threads.Balance, journal, delta, delta > 0 && FirstThreadHint(), showLoop);
            showLoop = 0;
        }
        public ThreadWallet Threads { get; private set; }

        void BindThreads()
        {
            Threads ??= ThreadWallet.Shared;
            map.AvailableChanged += EventCompleted;
            if (!arena) arena = combat.GetComponent<ArenaRun>();
            if (arena) { arena.CanRecordWins = () => !PracticeRun; arena.FightWon += ArenaWon; arena.Ended += ArenaFinished; }
        }

        void UnbindThreads()
        {
            map.AvailableChanged -= EventCompleted;
            if (arena) { arena.CanRecordWins = null; arena.FightWon -= ArenaWon; arena.Ended -= ArenaFinished; }
        }

        void NewJournal()
        {
            DeferThreads();
            journal = Endless ? new ThreadJournal() : null;
            awardedLoop = 0;
            redrawEventMap = false;
            arenaNode = null;
            shownThreads = 0;
            showLoop = 0;
            explained = Threads != null && Threads.Revision > 0;
            nextSave = 0;
        }

        bool CurrentJournal()
        {
            if (!Endless || journal == null || map.Current == null || map.Data == null || terminal) return false;
            if (awardedLoop != loop)
            {
                awardedLoop = loop;
                arenaNode = null;
                journal.NextMap();
            }
            return true;
        }

        // 선택지 표시와 전투 시작은 제외. 다음 경로가 열리는 시점만 사용
        void EventCompleted(IReadOnlyList<MapNode> paths)
        {
            if (!Endless || !rooms.isActiveAndEnabled || paths.Count == 0 || map.Current?.Type != NodeType.Random ||
                terminal || resolving || fighting || finishRoom != null || journal == null) return;
            AwardFloor();
            redrawEventMap = ui.Current == "map";
        }

        void SaveThreads()
        {
            pendingWallet ??= Threads;
            journal.Flush(pendingWallet);
            if (!journal.Pending) pendingWallet = null;
            if (terminal && report && report.isActiveAndEnabled) report.RefreshTotal(Threads.Balance);
            nextSave = Time.unscaledTime + 2;
        }

        // 미지급분은 원래 지갑에만 재시도. 다음 판의 획득량과 분리
        void DeferThreads()
        {
            if (journal?.Pending != true || pendingWallet == null) return;
            deferred.Enqueue((journal, pendingWallet));
            pendingWallet = null;
            journal = null;
        }

        void RetryThreads()
        {
            if (deferred.Count > 0 && Time.unscaledTime >= nextDeferred)
            {
                nextDeferred = Time.unscaledTime + 2;
                var item = deferred.Dequeue();
                item.record.Flush(item.wallet);
                if (item.record.Pending) deferred.Enqueue(item);
                if (item.wallet == Threads && Endless && journal != null)
                {
                    if (terminal && report && report.isActiveAndEnabled) report.RefreshTotal(Threads.Balance);
                    else if (ui.Current == "map" && Page && !fighting)
                        PresentBalance(Widget("panel_j-hud_0"), false);
                }
            }
            if (!Endless || journal == null) return;
            if (redrawEventMap)
            {
                redrawEventMap = false;
                if (ui.Current == "map" && !terminal && !Root.HasModal) ui.Show("map");
            }
            if (!journal.Pending || Time.unscaledTime < nextSave) return;
            SaveThreads();
            if (journal.Earned > shownThreads && ui.Current == "map" && Page && !fighting && !terminal)
                PresentBalance(Widget("panel_j-hud_0"), false);
        }

        int Roll(Vector2Int range)
        {
            int min = Mathf.Clamp(range.x, 0, 1000000);
            return threadRoll.Next(min, Mathf.Clamp(range.y, min, 1000000) + 1);
        }

        int ArenaRoll(int wins) => Roll(wins == 1 ? firstWin : wins == 2 ? secondWin : thirdWin);

        void ArenaFinished(bool wonArena, int wins)
        {
            if (wonArena && arenaNode != null && arenaNode == map.Current) AwardFloor();
        }

        void ArenaWon(int wins)
        {
            if (!CurrentJournal() || wins <= 0 || wins > 3) return;
            arenaNode = map.Current;
            if (journal.Arena(Floor, wins, () => ArenaRoll(wins))) SaveThreads();
        }

        void AwardFloor(BattleSetup setup = null)
        {
            if (!CurrentJournal() || (arena && arena.Running)) return;
            if (journal.Floor(Floor, () => DrawFloor(setup))) SaveThreads();
        }

        ThreadGrant DrawFloor(BattleSetup setup)
        {
            const int amount = 1;
            if (map.Current == arenaNode) return new ThreadGrant(ThreadSource.Floor, amount, 0);
            if (map.Current.Type == NodeType.FinalBoss || setup?.Grade == MonsterGrade.FinalBoss)
                return new ThreadGrant(ThreadSource.Boss, amount, Roll(finalBossExtra));
            if (map.Current.Type == NodeType.MidBoss || setup?.Grade == MonsterGrade.MidBoss)
                return new ThreadGrant(ThreadSource.Boss, amount, Roll(midBossExtra));
            if (HasElite(setup)) return new ThreadGrant(ThreadSource.Elite, amount, Roll(eliteExtra));
            if (map.Current.Type == NodeType.Random)
                return new ThreadGrant(ThreadSource.Event, amount, Roll(eventExtra));
            return new ThreadGrant(ThreadSource.Floor, amount, 0);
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

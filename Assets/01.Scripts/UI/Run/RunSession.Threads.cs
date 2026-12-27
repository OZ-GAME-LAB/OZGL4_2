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
        ThreadBadge roundNotice;
        int arenaVictories;
        int showLoop;

        long UnshownThreads()
        {
            long delta = journal.Earned - shownThreads;
            shownThreads = journal.Earned;
            return delta;
        }

        void PresentRoundGain()
        {
            if (roundNotice) roundNotice.gameObject.SetActive(false);
            if (!Endless || !arena || !arena.Running || journal == null || journal.Last.Source != ThreadSource.Arena) return;
            var delta = UnshownThreads();
            if (delta <= 0) return;
            if (!roundNotice) roundNotice = ThreadBadge.Create("ThreadRound", battlePanel.transform);
            roundNotice.gameObject.SetActive(true);
            roundNotice.ShowBalance(Root, Threads.Balance, journal, delta);
        }

        void PresentBalance(UiWidget hud, bool layout = true)
        {
            if (ui.active.screen != "map") return;
            redrawEventMap = false;
            if (!Endless || journal == null || hud == null || !journey) return;
            if (layout) hud.anchor.SetAsLastSibling();
            journey.ShowThreads(Threads,journal,Threads.Available ? UnshownThreads() : 0);
            if (showLoop>0 && Page.TryGetComponent<MapAscent>(out var arrival))
                arrival.Play(Root,showLoop,RunMode.EnemyScale);
            showLoop = 0;
        }
        public ThreadWallet Threads { get; private set; }

        void BindThreads()
        {
            Threads ??= ThreadWallet.Shared;
            map.AvailableChanged += EventCompleted;
            if (!arena) arena = combat.GetComponent<ArenaRun>();
            if (arena) { arena.CanRecordWins = CanCountArenaWin; arena.FightWon += ArenaWon; arena.Ended += ArenaFinished; }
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
            arenaVictories = 0;
            showLoop = 0;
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
            // 이전 판을 먼저 정산해야 지갑의 마지막 지급 번호가 뒤로 돌아가지 않는다.
            if (deferred.Count == 0 || pendingWallet != ThreadWallet.Shared) journal.Flush(pendingWallet);
            if (!journal.Pending) pendingWallet = null;
            if (terminal && report && report.isActiveAndEnabled) report.RefreshTotal(Threads.Balance);
            nextSave = Time.unscaledTime + 2;
        }

        internal OZGL4.Save.ThreadSave[] CaptureDeferred(bool finishing)
        {
            var unpaid = new List<OZGL4.Save.ThreadSave>();
            foreach (var item in deferred)
                if (item.wallet == ThreadWallet.Shared && item.record.Pending) unpaid.Add(item.record.Capture());
            if (finishing && pendingWallet == ThreadWallet.Shared && journal?.Pending == true)
                unpaid.Add(journal.Capture());
            return unpaid.ToArray();
        }

        int deferredRevision;
        internal void RestoreDeferred(OZGL4.Save.ThreadSave[] saves, string activeRun)
        {
            var wallet = ThreadWallet.Shared;
            if (saves == null || wallet.HasPayment(activeRun)) return;
            // 앞 판부터 정산한다. 지갑이 뒤의 판까지 진행했으면, 앞 판의 오래된 대기는 건너뛴다.
            int start = Array.FindLastIndex(saves, state => wallet.HasPayment(state?.run));
            var seen = new HashSet<string>();
            for (int i = Math.Max(0, start); i < saves.Length; i++)
            {
                var record = saves[i];
                if (record?.pending == null || record.pending.Length == 0 || !seen.Add(record.run)) continue;
                int adventurer = Array.Find(record.pending, grant => grant.xp > 0).adventurer;
                if (!ThreadJournal.ValidPayments(record, int.MaxValue, record.loop, adventurer)) continue;
                deferred.Enqueue((new ThreadJournal(record, wallet), wallet));
            }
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
                var item = deferred.Peek();
                int before = item.record.SaveRevision;
                item.record.Flush(item.wallet);
                if (item.record.SaveRevision != before) deferredRevision++;
                if (!item.record.Pending) deferred.Dequeue();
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
            bool banked = arena.State == ArenaRun.ArenaState.Retreated && wins > 0 && map.Current?.Type == NodeType.Arena;
            if ((wonArena || banked) && arenaNode != null && arenaNode == map.Current) AwardFloor();
        }

        // 누적 승수도 입장 전 지도를 다시 열었을 때 같은 판·회차·경기를 두 번 세지 않는다.
        bool CanCountArenaWin() => !PracticeRun &&
            (!Endless || CurrentJournal() && journal.CanCountWin(Floor, arena.Wins));

        void ArenaWon(int wins)
        {
            if (!CurrentJournal() || wins <= 0 || wins > 3) return;
            arenaNode = map.Current;
            if (journal.Arena(Floor, wins, () => ArenaRoll(wins)))
            {
                arenaVictories++;
                SaveThreads();
            }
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

using System;
using System.Collections.Generic;
using Dungeon;
using OZGL4.BattleCore;
using OZGL4.Save;
using UnityEngine;

namespace OZGL4.Growth
{
    [Serializable]
    internal sealed class RunThreads
    {
        [Header("무한 모드 재봉실 · 층 완료 1개 외 추가 지급")]
        [SerializeField] Vector2Int eventExtra = new(0, 1), eliteExtra = new(2, 4),
            midBossExtra = new(3, 4), finalBossExtra = new(6, 7);
        [SerializeField] Vector2Int firstWin = new(1, 2), secondWin = new(2, 3), thirdWin = new(3, 4);
        readonly System.Random threadRoll = new();

        ThreadJournal journal;
        ThreadWallet wallet, pendingWallet;
        readonly Queue<(ThreadJournal record, ThreadWallet wallet)> deferred = new();
        int awardedLoop;
        MapNode arenaNode;
        float nextSave, nextDeferred;

        internal ThreadWallet Wallet => wallet ??= ThreadWallet.Shared;
        internal bool IsPractice => Wallet != ThreadWallet.Shared;
        internal ThreadJournal Journal => journal;
        internal int ArenaVictories { get; private set; }
        internal int Revision => deferredRevision + (journal?.SaveRevision ?? 0);

        internal void Begin(bool endless, RunSaveData data = null)
        {
            Defer();
            journal = !endless ? null : data == null ? new ThreadJournal() : new ThreadJournal(data.threads, Wallet);
            if (journal?.Pending == true) pendingWallet = Wallet;
            awardedLoop = journal == null || data == null ? 0 :
                journal.Loop > data.threads.loop ? data.loop : data.threads.awardedLoop;
            ArenaVictories = endless && data != null ? data.threads.arenaVictories : 0;
            arenaNode = null;
            nextSave = 0;
        }

        internal ThreadSave Capture()
        {
            var save = journal?.Capture() ?? new ThreadSave();
            save.awardedLoop = awardedLoop;
            save.arenaVictories = ArenaVictories;
            return save;
        }

        internal void UseAccount() => wallet = ThreadWallet.Shared;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        ThreadWallet practiceThreads;

        internal void EndPractice()
        {
            UseAccount();
            practiceThreads = null;
        }

        internal void Practice()
        {
            if (practiceThreads == null)
                practiceThreads = new ThreadWallet("", _ => { });
            // 일반 판의 미지급분은 원래 지갑에서만 정산하고, 연습에는 진행 기록만 넘긴다.
            if (!IsPractice && journal?.Pending == true && pendingWallet == ThreadWallet.Shared)
            {
                var progress = journal.Capture();
                progress.pending = null;
                Defer();
                journal = new ThreadJournal(progress, practiceThreads);
            }
            wallet = practiceThreads;
        }

#endif

        internal void Experience(int hero, int loop, int floor, int amount)
        {
            if (journal == null || IsPractice || amount <= 0) return;
            journal.Experience(hero, loop, floor, amount);
            Save();
        }

        internal void AwardEvent(int floor, int amount)
        {
            if (journal.Floor(floor, () => new ThreadGrant(ThreadSource.Event, 0, amount))) Save();
        }

        internal void FlushPending()
        {
            if (journal?.Pending == true) Save();
        }

        void Save()
        {
            pendingWallet ??= Wallet;
            // 12/27 · 이전 판이 밀렸으면 그 판부터 처리한다. 연습 지갑은 독립적이다.
            if (deferred.Count == 0 || pendingWallet != ThreadWallet.Shared) journal.Flush(pendingWallet);
            if (!journal.Pending) pendingWallet = null;
            nextSave = Time.unscaledTime + 2;
        }

        internal ThreadSave[] CaptureDeferred(bool finishing)
        {
            var unpaid = new List<ThreadSave>();
            foreach (var item in deferred)
                if (item.wallet == ThreadWallet.Shared && item.record.Pending) unpaid.Add(item.record.Capture());
            if (finishing && pendingWallet == ThreadWallet.Shared && journal?.Pending == true)
                unpaid.Add(journal.Capture());
            return unpaid.ToArray();
        }

        int deferredRevision;
        internal void RestoreDeferred(ThreadSave[] saves, string activeRun)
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
        internal void Defer()
        {
            if (journal?.Pending != true || pendingWallet == null) return;
            deferred.Enqueue((journal, pendingWallet));
            pendingWallet = null;
            journal = null;
        }

        internal bool Retry(bool active)
        {
            bool changed = false;
            if (deferred.Count > 0 && Time.unscaledTime >= nextDeferred)
            {
                nextDeferred = Time.unscaledTime + 2;
                var item = deferred.Peek();
                int before = item.record.SaveRevision;
                item.record.Flush(item.wallet);
                if (item.record.SaveRevision != before)
                {
                    deferredRevision++;
                    changed = item.wallet == Wallet;
                }
                if (!item.record.Pending) deferred.Dequeue();
            }
            if (active && journal?.Pending == true && Time.unscaledTime >= nextSave)
            {
                int before = journal.SaveRevision;
                Save();
                changed |= journal.SaveRevision != before;
            }
            return changed;
        }

        internal bool AtLoop(int loop)
        {
            if (journal == null) return false;
            if (awardedLoop != loop)
            {
                awardedLoop = loop;
                arenaNode = null;
                journal.NextMap();
            }
            return true;
        }

        internal bool RecordedWin(int loop, int floor, int wins) =>
            awardedLoop == loop && journal != null && !journal.CanCountWin(floor, wins);

        internal bool IsArenaNode(MapNode node) => node != null && arenaNode == node;

        internal void WinArena(MapNode node, int wins)
        {
            if (wins < 1 || wins > 3) return;
            arenaNode = node;
            if (journal.Arena(node.Floor, wins, () => ArenaRoll(wins)))
            {
                ArenaVictories++;
                Save();
            }
        }

        internal void AwardFloor(MapNode node, BattleSetup setup)
        {
            if (journal.Floor(node.Floor, () => DrawFloor(node, setup))) Save();
        }

        int Roll(Vector2Int range)
        {
            int min = Mathf.Clamp(range.x, 0, 1000000);
            return threadRoll.Next(min, Mathf.Clamp(range.y, min, 1000000) + 1);
        }

        int ArenaRoll(int wins) => Roll(wins == 1 ? firstWin : wins == 2 ? secondWin : thirdWin);

        ThreadGrant DrawFloor(MapNode node, BattleSetup setup)
        {
            const int amount = 1;
            if (node == arenaNode) return new ThreadGrant(ThreadSource.Floor, amount, 0);
            if (node.Type == NodeType.FinalBoss || setup?.Grade == MonsterGrade.FinalBoss)
                return new ThreadGrant(ThreadSource.Boss, amount, Roll(finalBossExtra));
            if (node.Type == NodeType.MidBoss || setup?.Grade == MonsterGrade.MidBoss)
                return new ThreadGrant(ThreadSource.Boss, amount, Roll(midBossExtra));
            if (HasElite(setup)) return new ThreadGrant(ThreadSource.Elite, amount, Roll(eliteExtra));
            if (node.Type == NodeType.Random)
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

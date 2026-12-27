using System;
using System.Collections.Generic;
using System.Linq;
using Dungeon;
using OZGL4.BattleCore;
using OZGL4.Growth;
using OZGL4.Save;
using UnityEngine;

namespace GameLab.UI
{
    // 진행 중인 판의 상태를 저장 데이터로 만들고, 저장 데이터로 판을 다시 연다. 파일과 저장 시점은 RunAutosave 담당
    public sealed partial class RunSession
    {
        internal BagInventory SaveBag => Bag;
        internal bool SaveSourcesReady => initialCells != null && player && map && combat && combat.Gold != null && ui.testBag;
        internal bool IsPracticeRun => PracticeRun;
        internal bool ReadingStory => Reading;
        internal bool OwnsCheckpoint(RunSaveData data) =>
            data.endless == Endless && (Endless ? data.threads?.run == journal?.RunId :
                !Collecting || BagRunId(data) == departure.runId);
        internal int ThreadRevision => deferredRevision + (journal?.SaveRevision ?? 0);

        // 결과가 정해진 판. 패배는 결과 화면이 뜨기 전의 연출 중에도 끝난 것으로 본다
        internal bool RunOver => terminal || (fighting || resolving) && battle != null && battle.Phase == BattlePhase.Lost;

        // 시설 처리가 끝나면 복귀 연출 중에도 장비와 보상을 함께 저장한다. 다음 방으로 이동할 때는 이전 지도를 유지한다.
        internal bool CanCheckpoint => Route == "map" && !terminal && !resolving && finishRoom == null &&
            !Reading && map.Available.Count > 0 && (!routes.Entering || routes.gate && routes.gate.Returning);

        // 지도에서 또는 첫 대화를 마치고 전투 칸에 들어가기 직전에 부른다.
        internal RunSaveData CaptureRun()
        {
            return new RunSaveData
            {
                endless = Endless,
                adventurer = Endless && player.TryGetComponent(out PlayerAnimation visual) ? visual.Adventurer : 1,
                adventureRanks = Endless ? adventureRanks : default,
                practice = PracticeRun,
                loop = loop,
                reachedLoop = reachedLoop,
                reachedFloor = reachedFloor,
                previousLoop = previousLoop,
                previousFloor = previousFloor,
                won = won,
                kills = kills,
                fightNumber = fightNumber,
                firstFightNumber = firstFightNumber,
                hp = player.CurrentHp,
                maxHp = player.MaxHp,
                mp = player.CurrentMp,
                maxMp = player.MaxMp,
                level = Level.Level,
                exp = Level.Exp,
                gold = Wallet.Gold,
                extraCells = preparation.ExtraCells,
                freeRefreshes = preparation.FreeRefreshes,
                enchant = preparation.Enchant,
                extraEnchants = ExtraEnchants,
                beforeFirstBattle = !Endless && map.Current == null && map.Available.Count == 1 && story?.Read(1) == true,
                refreshesLeft = RefreshesLeft,
                arenaUnlocked = arena && arena.UnlockedThisRun,
                arenaUsed = arena && arena.UsedThisRun,
                map = CaptureMap(map.Data, map.Current),
                bag = Bag.CaptureRun(),
                growth = RunGrowth.CaptureRun(),
                bagProgress = Collecting ? departure.Copy() : null,
                threads = CaptureThreads(),
                story = CaptureStory()
            };
        }

        internal void UpdateCheckpointRewards(RunSaveData data)
        {
            // 입장 전 지도에서 이어도 확정한 투기장 승리와 처치는 모험 일지에 남긴다.
            if (arenaVictories > data.threads.arenaVictories)
            {
                data.won = won;
                data.kills = kills;
            }
            data.threads = CaptureThreads();
        }

        internal ThreadSave CaptureThreads()
        {
            var save = journal?.Capture() ?? new ThreadSave();
            save.awardedLoop = awardedLoop;
            save.arenaVictories = arenaVictories;
            return save;
        }

        StorySave CaptureStory()
        {
            var save = story?.Capture() ?? new StorySave();
            save.heard = heard.Select(stop => (int)stop).ToArray();
            save.lastStop = lastStop;
            save.seenBlood = seenBlood;
            return save;
        }

        // ───────────── 지도 ─────────────

        // 투기장 길처럼 진행 중에 바뀐 칸도 있으므로 시드가 아니라 칸 전체를 저장한다
        static MapSave CaptureMap(MapData data, MapNode current)
        {
            var all = data.Floors.SelectMany(row => row).ToList();
            var index = new Dictionary<MapNode, int>();
            for (int i = 0; i < all.Count; i++) index[all[i]] = i;
            return new MapSave
            {
                seed = data.Seed,
                backdropSeed = data.BackdropSeed,
                backdropCount = data.BackdropCount,
                current = current != null ? index[current] : -1,
                nodes = all.Select(node => new NodeSave
                {
                    floor = node.Floor,
                    lane = node.Lane,
                    type = (int)node.Type,
                    visited = node.Visited,
                    roadEvent = node.RoadEvent,
                    next = node.Next.Select(n => index[n]).ToArray()
                }).ToArray()
            };
        }

        /// <summary>저장된 칸으로 지도를 다시 만든다. 층이나 연결이 맞지 않으면 false</summary>
        static bool BuildMap(MapSave save, out MapData data, out MapNode current)
        {
            data = null;
            current = null;
            if (save?.nodes == null || save.nodes.Length == 0) return false;
            int count = save.nodes.Length;
            if (save.current < -1 || save.current >= count) return false;

            var result = new MapData { Seed = save.seed };
            var all = new List<MapNode>(count);
            foreach (var node in save.nodes)
            {
                if (node == null) return false;
                // 칸은 1층부터 빠짐없이 이어져 있어야 한다
                if (node.floor == result.FloorCount + 1) result.Floors.Add(new List<MapNode>());
                if (node.floor < 1 || node.floor != result.FloorCount || !Enum.IsDefined(typeof(NodeType), node.type)) return false;
                var made = new MapNode { Floor = node.floor, Lane = node.lane, Type = (NodeType)node.type, Visited = node.visited, RoadEvent = node.roadEvent };
                result.Floors[node.floor - 1].Add(made);
                all.Add(made);
            }
            for (int i = 0; i < count; i++)
                foreach (int next in save.nodes[i].next ?? Array.Empty<int>())
                {
                    if (next < 0 || next >= count || all[next].Floor != all[i].Floor + 1) return false;
                    all[i].Next.Add(all[next]);
                }

            // 이전 저장에는 배경 순서가 없다. 현재 지도의 방문한 전투 칸부터 센다.
            bool legacy = save.backdropSeed == 0 && save.backdropCount == 0;
            result.BackdropSeed = legacy ? save.seed : save.backdropSeed;
            result.BackdropCount = legacy
                ? all.Count(n => n.Visited && (n.Type == NodeType.Fight || n.Type == NodeType.Elite))
                : Math.Max(0, save.backdropCount);
            var from = save.current >= 0 ? all[save.current] : null;
            // 모든 선택지가 마지막 보스까지 이어져야 한다. 지나온 갈림길의 다른 쪽은 검사 대상에서 뺀다.
            var complete = new HashSet<MapNode>();
            for (int i = count - 1; i >= 0; i--)
            {
                var node = all[i];
                if (node.Type == NodeType.FinalBoss
                    ? node.Floor == result.FloorCount
                    : node.Next.Count > 0 && node.Next.All(complete.Contains))
                    complete.Add(node);
            }
            var available = from != null ? from.Next : result.Floors[0];
            if (from?.Type == NodeType.FinalBoss || available.Count == 0 || !available.All(complete.Contains)) return false;
            data = result;
            current = from;
            return true;
        }

        // ───────────── 이어하기 ─────────────

        /// <summary>이 저장으로 판을 열 수 있는지. 지금 판과 가방에는 손대지 않는다</summary>
        internal bool CanRestore(RunSaveData data) => TryPrepareRestore(data, out _, out _);

        // 이어하기에서도 다시 검사하고, 그때 검증한 지도와 현재 칸을 바로 사용한다.
        bool TryPrepareRestore(RunSaveData data, out MapData savedMap, out MapNode current)
        {
            savedMap = null;
            current = null;
            // 전찬우 · 자동 진입 전에 복원에 필요한 목록까지 확인해야 손상된 본문 대신 백업을 열 수 있다.
            if (data == null || data.finished || data.story?.read == null || data.story.heard == null ||
                data.growth?.locked == null || data.threads?.amounts == null ||
                data.bag?.items == null || data.bag.items.Any(entry => entry == null)) return false;
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
            if (data.practice) return false;
#endif
            if (ClosedBagRun(data) || !ValidDeparture(data)) return false;
            if (data.hp < 1 || data.maxHp < data.hp || data.maxMp < 1 || data.mp < 0 || data.mp > data.maxMp ||
                data.level < 1 || data.exp < 0 || data.gold < 0 || data.loop < 1 ||
                data.endless && (string.IsNullOrEmpty(data.threads.run) || !PlayerAnimation.Available(data.adventurer))) return false;
            if (!BuildMap(data.map, out var mapData, out var node) ||
                !ThreadJournal.ValidPending(data, mapData.FloorCount) ||
                !TrialBag().RestoreRun(data.bag, FindGear)) return false;

            if (data.beforeFirstBattle && (data.endless || node != null || !data.story.active ||
                !data.story.read.Contains(1) || mapData.Floors[0].Count != 1 || mapData.Floors[0][0].Type != NodeType.Fight))
                return false;
            savedMap = mapData;
            current = node;
            return true;
        }

        // 저장된 배치를 미리 놓아 보는 가방
        BagInventory TrialBag()
        {
            var trial = new BagInventory { MaxWidth = Bag.MaxWidth, MaxHeight = Bag.MaxHeight, ExpansionBatch = Bag.ExpansionBatch };
            trial.PlacementRules.AddRange(Bag.PlacementRules);
            return trial;
        }

        static ItemData FindGear(int id) =>
            DataManager.Instance && DataManager.Instance.TryGetItem(id, out var item) ? item : null;

        /// <summary>
        /// 타이틀에서 저장된 판을 지도 화면으로 연다.
        /// 열 수 없으면 아무것도 바꾸지 않고 false
        /// </summary>
        internal bool ContinueRun(RunSaveData data)
        {
            if (SavingBags || !isActiveAndEnabled || initialCells == null || Route != "title" || Root.CapturesGameInput ||
                !TryPrepareRestore(data, out var savedMap, out var current)) return false;

            // 복원이 끝날 때까지 스토리 판으로 두어 새 무한 판의 강화와 엘리트 배치가 끼어들지 않게 한다
            StopObservingAwards();
            Endless = false;
            ui.Park();
            ClearTerminal();
            RunMode.BeginStory();
            RestoreWallet(data.practice);
            finishRoom = recover = null;
            arenaTitle = arenaBody = null;
            resolving = false;
            ui.testBag.Close();

            ExtraEnchants = data.endless && data.enchant ? Mathf.Clamp(data.extraEnchants, 0, 1) : 0;
            preparation = new AdventurePreparation(data.extraCells, data.freeRefreshes, data.enchant);
            RefreshesLeft = data.refreshesLeft;

            Bag.RestoreRun(data.bag, FindGear);
            Level.RestoreRun(data.level, data.exp);
            Wallet.WithdrawUpTo(Wallet.Gold);
            Wallet.Deposit(data.gold);
            ResetServices();
            RestoreStory(data);
            RestoreThreads(data);

            StartRecords();
            loop = data.loop;
            reachedLoop = data.reachedLoop;
            reachedFloor = data.reachedFloor;
            previousLoop = data.previousLoop;
            previousFloor = data.previousFloor;
            won = data.won;
            kills = data.kills;
            fightNumber = data.fightNumber;
            firstFightNumber = data.firstFightNumber;

            // 플레이어와 투기장을 새 판 상태로 만든 뒤 저장된 값을 얹는다
            flow.NewGame(showMap: !data.beforeFirstBattle);
            if (data.endless) RunMode.RestoreEndless(data.loop);
            // 영구 강화를 연결한 씬에서만 강화 효과를 되돌린다
            if (Unlocks is RunItemFilter) RunGrowth.RestoreRun(data.growth);
            adventureNumber = data.endless ? data.adventurer : 1;
            adventureRanks = data.endless && data.adventureRanks.Valid(9) ? data.adventureRanks : default;
            PlayerAnimation.SelectAdventurer(player, adventureNumber);
            player.RestoreRun(data.hp, data.maxHp, data.mp, data.maxMp);
            if (arena) arena.RestoreRun(data.arenaUnlocked, data.arenaUsed);
            map.RestoreRun(savedMap, current);

            Endless = data.endless;
            RestoreBagProgress(data);
            ObserveBagAwards();
            if (data.beforeFirstBattle) map.Select(map.Available[0]);
            else ui.Show("map");
            return true;
        }

        // 연습 판은 연습용 재봉실로, 일반 판은 실제 재봉실로 잇는다
        void RestoreWallet(bool practice)
        {
            if (PracticeRun) Root.RestoreSound();
            Threads = ThreadWallet.Shared;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            mutedStory = null;
            silentStart = false;
            if (practice) Practice();
#endif
        }

        void RestoreStory(RunSaveData data)
        {
            RestartStory();
            if (data.story.active)
            {
                story.Restore(data.story);
                DressBag();
            }
            else story = null;
            heard.UnionWith(data.story.heard.Select(stop => (Stop)stop));
            lastStop = data.story.lastStop;
            seenBlood = data.story.seenBlood;
        }

        void RestoreThreads(RunSaveData data)
        {
            NewJournal();
            if (!data.endless) return;
            journal = new ThreadJournal(data.threads, Threads);
            if (journal.Pending) pendingWallet = Threads;
            arenaVictories = data.threads.arenaVictories;
            // 저장 뒤에 이번 회차의 재봉실을 받았으면 회차 기록도 거기에 맞춘다
            awardedLoop = journal.Loop > data.threads.loop ? data.loop : data.threads.awardedLoop;
            shownThreads = journal.Earned;
        }
    }
}

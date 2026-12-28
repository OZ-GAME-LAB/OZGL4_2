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
        // 맵과 플레이어가 모두 준비된 뒤 자동 저장을 연결한다.
        internal bool SaveSourcesReady => initialCells != null && player && map && combat && combat.Gold != null && Progress.Pack && Level;
        internal bool IsPracticeRun => PracticeRun;
        internal bool ReadingStory => Reading;
        internal bool OwnsCheckpoint(RunSaveData data) =>
            data.endless == Endless && (Endless ? data.threads?.run == journal?.RunId :
                !Collecting || BagRunId(data) == departure.runId);

        // 결과가 정해진 판. 패배는 결과 화면이 뜨기 전의 연출 중에도 끝난 것으로 본다
        internal bool RunOver => terminal || (fighting || resolving) && battle != null && battle.Phase == BattlePhase.Lost;

        // 시설 처리가 끝나면 복귀 연출 중에도 장비와 보상을 함께 저장한다. 다음 방으로 이동할 때는 이전 지도를 유지한다.
        internal bool CanCheckpoint => Route == "map" && !terminal && !resolving && finishRoom == null &&
            !Reading && map.Available.Count > 0 && (!routes.Entering || routes.gate && routes.gate.Returning);

        // 지도에서 또는 첫 대화를 마치고 전투 칸에 들어가기 직전에 부른다.
        internal RunSaveData CaptureRun()
        {
            var data = new RunSaveData
            {
                practice = PracticeRun,
                hp = player.CurrentHp,
                maxHp = player.MaxHp,
                mp = player.CurrentMp,
                maxMp = player.MaxMp,
                level = Level.Level,
                exp = Level.Exp,
                gold = Wallet.Gold,
                beforeFirstBattle = !Endless && map.Current == null && map.Available.Count == 1 && story?.Read(1) == true,
                arenaUnlocked = arena && arena.UnlockedThisRun,
                arenaUsed = arena && arena.UsedThisRun,
                map = MapSave.Capture(map.Data, map.Current),
                bag = Bag.CaptureRun(),
                growth = RunGrowth.CaptureRun(),
                bagProgress = Collecting ? departure.Copy() : null,
                threads = Payments.Capture(),
                story = CaptureStory()
            };
            Progress.Capture(data);
            return data;
        }

        internal void UpdateCheckpointRewards(RunSaveData data)
        {
            // 입장 전 지도에서 이어도 확정한 투기장 승리와 처치는 모험 일지에 남긴다.
            if (Payments.ArenaVictories > data.threads.arenaVictories)
            {
                data.won = Progress.Wins;
                data.kills = Progress.Kills;
            }
            data.threads = Payments.Capture();
        }

        StorySave CaptureStory()
        {
            var save = story?.Capture() ?? new StorySave();
            save.heard = heard.Select(stop => (int)stop).ToArray();
            save.lastStop = lastStop;
            save.seenBlood = seenBlood;
            return save;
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
                data.growth?.locked == null || !RunGrowth.ValidItems(data.growth) || data.threads?.amounts == null ||
                data.bag?.items == null || data.bag.items.Any(entry => entry == null)) return false;
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
            if (data.practice) return false;
#endif
            if (ClosedBagRun(data) || !ValidDeparture(data)) return false;
            if (data.hp < 1 || data.maxHp < data.hp || data.maxMp < 1 || data.mp < 0 || data.mp > data.maxMp ||
                data.level < 1 || data.exp < 0 || data.gold < 0 || data.loop < 1 ||
                data.endless && (string.IsNullOrEmpty(data.threads.run) || !PlayerAnimation.Available(data.adventurer))) return false;
            if (!map || data.map == null || !data.map.TryRestore(map.Rules, out var mapData, out var node) ||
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
            Progress.Active = false;
            ui.Park();
            ClearTerminal();
            RunMode.BeginStory();
            RestoreWallet(data.practice);
            finishRoom = recover = null;
            arenaTitle = arenaBody = null;
            resolving = false;
            Progress.Pack.Close();
            Progress.Restore(data);

            Bag.RestoreRun(data.bag, FindGear);
            Level.RestoreRun(data.level, data.exp, !data.endless);
            Wallet.WithdrawUpTo(Wallet.Gold);
            Wallet.Deposit(data.gold);
            ResetServices();
            RestoreStory(data);
            NewJournal(data);

            awaitingLoop = abandoned = false;

            // 플레이어와 투기장을 새 판 상태로 만든 뒤 저장된 값을 얹는다
            flow.NewGame(showMap: !data.beforeFirstBattle);
            if (data.endless) RunMode.RestoreEndless(data.loop);
            // 영구 강화를 연결한 씬에서만 강화 효과를 되돌린다
            if (Unlocks is RunItemFilter) RunGrowth.RestoreRun(data.growth);
            PlayerAnimation.SelectAdventurer(player, JourneyHero);
            player.RestoreRun(data.hp, data.maxHp, data.mp, data.maxMp);
            if (arena) arena.RestoreRun(data.arenaUnlocked, data.arenaUsed);
            map.RestoreRun(savedMap, current);

            Progress.Active = true;
            RestoreUnlocks(data);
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
            Payments.UseAccount();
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

    }
}

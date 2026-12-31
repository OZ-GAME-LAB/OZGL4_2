using OZGL4.BattleCore;
using OZGL4.Save;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        AdventureReport report;
        bool hasBattleToClose;

        void PresentReport()
        {
            if (!Endless || journal == null)
            {
                if (report) report.gameObject.SetActive(false);
                return;
            }
            foreach (var widget in Page.widgets) widget.anchor.gameObject.SetActive(false);
            if (!report)
                report = Instantiate(Resources.Load<AdventureReport>("GameLab/AdventureReport"), Page.transform, false);
            var stats = new AdventureRecord(PracticeRun, abandoned, Progress.NewBest, Progress.ReachedLoop,
                Progress.ReachedFloor, Progress.PreviousLoop, Progress.PreviousFloor, Progress.Wins, Progress.Kills);
            report.Show(Root, stats, journal, Threads, JourneyHero, retry => Command(retry ? "new" : "go:title"),
                openingThreadRun == journal.RunId ? openingThreadCount : null);
        }

        bool HoldReport()
        {
            if (!Endless || !report || !report.isActiveAndEnabled) return false;
            return report.Skip();
        }

        // 방 진입과 스토리 선택은 확정한 채, 전투 안에서 바뀌는 값만 메모리에 보관한다.
        sealed class StoryAttempt
        {
            readonly int hp, maxHp, mp, maxMp, gold;
            readonly BagSave bag;
            readonly Dungeon.MapNode node;

            internal StoryAttempt(RunSession run)
            {
                node = run.map.Current;
                hp = run.player.CurrentHp;
                maxHp = run.player.MaxHp;
                mp = run.player.CurrentMp;
                maxMp = run.player.MaxMp;
                gold = run.Wallet.Gold;
                bag = run.Bag.CaptureRun();
            }

            internal bool Ready(RunSession run) => node == run.map.Current && run.TrialBag().RestoreRun(bag, FindGear);

            internal void Restore(RunSession run)
            {
                run.Bag.RestoreRun(bag, FindGear);
                run.player.RestoreRun(hp, maxHp, mp, maxMp);
                var delta = gold - run.Wallet.Gold;
                if (delta > 0) run.Wallet.Deposit(delta);
                if (delta < 0) run.Wallet.WithdrawUpTo(-delta);
            }
        }

        StoryAttempt storyAttempt;
        bool CanForfeit => inMenu && !fighting && !terminal && !resolving && !combat.IsTrial &&
            battle != null && combat.Battle == battle && battle.Phase == BattlePhase.PlayerTurn &&
            (Endless || storyAttempt != null);

        void ForfeitBattle()
        {
            if (!CanForfeit || ui.active?.screen != "settings") return;
            if (Endless)
            {
                // 지도에서의 모험 포기와 달리 전투 패배로 기록한다.
                battle.Concede();
                return;
            }
            var attempt = storyAttempt;
            if (!attempt.Ready(this))
            {
                Resume();
                battlePanel.bag.Say("전투 전 가방을 복원할 수 없어요.");
                return;
            }
            Resume();
            StopGuide(false);
            StopSequence();
            HideBattlePanel();
            combat.RetryStoryBattle(rooms.RewardMultiplier, () => attempt.Restore(this));
        }

        void PresentRetire()
        {
            var retire = ui.RetirePrompt;
            if (CanForfeit)
            {
                retire.gameObject.SetActive(true);
                retire.Show(Root, ForfeitBattle, PracticeRun, Floor, Endless);
                return;
            }
            bool show = Endless && !terminal && !inMenu && !resolving && !fighting && finishRoom == null &&
                (!arena || !arena.Running);
            retire.gameObject.SetActive(show);
            if (show) retire.Show(Root, Retire, PracticeRun);
        }

        void Retire()
        {
            if (!Endless || terminal || resolving || fighting || inMenu || ui.active?.screen != "settings") return;
            abandoned = true;
            Result(false);
        }
    }
}

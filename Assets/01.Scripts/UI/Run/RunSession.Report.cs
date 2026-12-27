using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        AdventureReport report;
        AdventureRetire retire;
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

        void PresentRetire()
        {
            bool show = Endless && !terminal && !inMenu && !resolving && !fighting && finishRoom == null &&
                (!arena || !arena.Running);
            if (!show) { if (retire) retire.gameObject.SetActive(false); return; }
            if (!retire)
                retire = Instantiate(Resources.Load<AdventureRetire>("GameLab/AdventureRetire"), Page.transform, false);
            retire.Show(Root, Retire, PracticeRun);
        }

        void Retire()
        {
            if (!Endless || terminal || resolving || fighting || inMenu || ui.active?.screen != "settings") return;
            abandoned = true;
            Result(false);
        }
    }
}

using OZGL4.Growth;
using System.Collections.Generic;
using Dungeon;
using OZGL4.BattleCore;
using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        internal RunThreads Payments => rooms.Payments;
        public ThreadWallet Threads => Payments.Wallet;
        ThreadJournal journal => Payments.Journal;
        bool redrawEventMap;
        long shownThreads;
        ThreadBadge roundNotice;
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
        void BindThreads()
        {
            map.AvailableChanged += EventCompleted;
            if (!arena) arena = combat.GetComponent<ArenaRun>();
            if (arena) { arena.CanRecordWins = CanCountArenaWin; arena.FightWon += ArenaWon; arena.Ended += ArenaFinished; }
        }

        void UnbindThreads()
        {
            map.AvailableChanged -= EventCompleted;
            if (arena) { arena.CanRecordWins = null; arena.FightWon -= ArenaWon; arena.Ended -= ArenaFinished; }
        }

        string openingThreadRun;
        long? openingThreadCount;

        void NewJournal(OZGL4.Save.RunSaveData data = null)
        {
            Payments.Begin(data?.endless ?? Endless, data);
            // A continued journey may predate this session. Do not infer a starting
            // balance from earnings when the player may have unlocked an item.
            if (data == null && journal != null && !PracticeRun && Threads.Available)
            {
                openingThreadRun = journal.RunId;
                openingThreadCount = Threads.Balance;
            }
            else if (journal != null && journal.RunId != openingThreadRun)
            {
                openingThreadRun = null;
                openingThreadCount = null;
            }
            redrawEventMap = false;
            shownThreads = journal?.Earned ?? 0;
            showLoop = 0;
        }

        bool CurrentJournal() => Endless && map.Current != null && map.Data != null &&
            !terminal && Payments.AtLoop(loop);

        void EventCompleted(IReadOnlyList<MapNode> paths)
        {
            if (!Endless || !rooms.isActiveAndEnabled || paths.Count == 0 || map.Current?.Type != NodeType.Random ||
                terminal || resolving || fighting || finishRoom != null || journal == null) return;
            AwardFloor();
            redrawEventMap = ui.Current == "map";
        }

        void RetryThreads()
        {
            bool changed = Payments.Retry(Endless);
            if (!Endless || journal == null) return;
            if (redrawEventMap)
            {
                redrawEventMap = false;
                if (ui.Current == "map" && !terminal && !Root.HasModal) ui.Show("map");
            }
            if (!changed) return;
            if (terminal && report && report.isActiveAndEnabled) report.RefreshTotal(Threads.Balance);
            else if (ui.Current == "map" && Page && !fighting && !terminal)
                PresentBalance(Widget("panel_j-hud_0"), false);
        }

        void ArenaFinished(bool wonArena, int wins)
        {
            CompleteArenaItems(wonArena,wins);
            bool banked = arena.State == ArenaRun.ArenaState.Retreated && wins > 0 && map.Current?.Type == NodeType.Arena;
            if ((wonArena || banked) && Payments.IsArenaNode(map.Current)) AwardFloor();
        }

        // 누적 승수도 입장 전 지도를 다시 열었을 때 같은 판·회차·경기를 두 번 세지 않는다.
        bool CanCountArenaWin() => !PracticeRun &&
            (!Endless || CurrentJournal() && journal.CanCountWin(Floor, arena.Wins));

        void ArenaWon(int wins)
        {
            if (!CurrentJournal())return;
            Payments.WinArena(map.Current, wins);
            if(wins==1 && Payments.IsArenaNode(map.Current) && Payments.RecordedWin(loop,Floor,wins))
                RecordItems(s=>!s.arena && (s.arena=true));
        }

        void AwardFloor(BattleSetup setup = null)
        {
            if (CurrentJournal() && (!arena || !arena.Running)) Payments.AwardFloor(map.Current, setup);
        }
    }
}

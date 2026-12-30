using OZGL4.Growth;
using Dungeon;
using OZGL4.BattleCore;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        int loop => Progress.Loop;
        bool awaitingLoop, abandoned;
        bool PracticeRun => Payments.IsPractice;

        void EnteredFloor(MapNode node)
        {
            if (!terminal && node != null && Progress.Reach(node.Floor, PracticeRun)) BagArrival(node);
        }

        void NewLoopMap(MapData data)
        {
            if (Endless && !terminal && data != null)
                ChallengePaths.PlaceElites(data, DataManager.Instance);
            if (!Endless || terminal || !awaitingLoop || data == null) return;
            awaitingLoop = false;
            if (RunMode.Loop <= loop) return;
            Progress.NextLoop();
            showLoop = loop;
        }

        // 경기 결과가 확정되기 전이라 Wins는 직전 경기까지의 승수다.
        bool ReplayingArenaWin => Endless && arena && arena.Running &&
            Payments.RecordedWin(loop, Floor, arena.Wins + 1);

        void TrackEnemies(BattleController next)
        {
            // 입장 전 지도를 다시 열어 치르는 경기는 처치 수에도 다시 넣지 않는다.
            Progress.Track(next != null && ReplayingArenaWin ? null : next);
            if (next != null) PresentRoundGain();
        }

        void CloseBattleRecord() => Progress.FinishFight();

        void ClearTerminal()
        {
            if (!terminal) return;
            Payments.Defer();
            // 종료 콜백에서 화면 이동이 다시 들어와도 전투는 한 번만 닫는다.
            bool finishBattle = hasBattleToClose;
            hasBattleToClose = false;
            if (finishBattle) combat.Finish();
            terminal = false;
        }
    }
}

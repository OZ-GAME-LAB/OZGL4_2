using OZGL4.BattleCore;
using OZGL4.Monsters;
using UnityEngine;

namespace GameLab.UI
{
    internal sealed partial class BossField
    {
        readonly BernKnight knight;
        BossWarning edict;

        // 카메라와 날씨는 전용 무대가 맡고, 다른 보스와 같은 나침반에 수치와 대응법을 표시한다.
        void AnnounceKnight()
        {
            shift = knight.Changing ? actors.BossShiftTime : -1;
            // 전환을 건너뛰어도 판정 시간은 유지한다. 남은 자세와 다음 예고는 다른 보스처럼 줄여서 보여 준다.
            if (shift >= 0 && shift < 4.26f && hud.isActiveAndEnabled && !run.InBossShot)
                skipped = battle.Turn;
            still = ShortCast();
            second = encounter.IsSecondPhase(0);
            if (turn != battle.Turn)
            {
                FinishCue();
                turn = battle.Turn;
            }
            bool clear = shift < 0 && !root.HasModal && hud.isActiveAndEnabled && !root.CapturesGameInput &&
                !run.InBossShot && compass.AvailableForForecast;
            if (!clear)
            {
                Suppress();
                return;
            }
            bool mine = battle.Phase == BattlePhase.PlayerTurn && !actors.PlayingActions &&
                !hud.turnBanner.ShowingEnemy && !(hud.itemCue && hud.itemCue.Presenting);
            var cast = knight.Sign;
            if (RepeatedAction(cast.tag)) cast = default;
            if (performing != cast) FinishAction();
            if (!mine || !VisibleRow)
            {
                FinishCue();
                if (cast.name != null)
                {
                    performing = cast;
                    castAge += BattleOrnament.FrameStep;
                    compass.ShowAction(cast.tag, cast.name, castAge, 1, still, null, 0, 0);
                    panelInUse = true;
                }
                else if (panelInUse) Suppress();
                return;
            }
            FinishAction();
            if (!showing) StartCue(true);
            if (!showing) return;
            RefreshWarning();
            if (knight.Chapel)
                knight.Chapel.Inscribe(actors.AdventurerHome, edict, encounter, lastAim, run.player.CurrentMp, notice, still);
            compass.Forecast(notice, still, row.graphic.rectTransform, null, 0, -1, 0, 0, second);
            panelInUse = true;
            notice += BattleOrnament.FrameStep;
        }
    }
}

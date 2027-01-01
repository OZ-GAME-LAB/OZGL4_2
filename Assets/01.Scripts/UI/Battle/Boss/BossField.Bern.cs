using OZGL4.BattleCore;
using OZGL4.Monsters;
using UnityEngine;
using static UnityEngine.Mathf;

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
                    float strength = knight.FinalStroke ? 1 - Ease(-1.64f, -1.21f, knight.OathTime) :
                        1 - Ease(.69f, .953f, knight.Calling);
                    compass.ShowAction(cast.tag, cast.name, castAge, strength, still, null, 0, 0);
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

        // The tree crowns behind the choir and the tall bush in front cross
        // the blade during the low shot. Only mask them for this camera pass.
        readonly System.Collections.Generic.List<Renderer> crossing = new();
        readonly System.Collections.Generic.List<Renderer> hidden = new();
        bool foundTrees;
        void UncoverGate()
        {
            if (!knight.Chapel) return;
            if (!foundTrees)
            {
                foreach (var r in knight.Chapel.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var trunk = r.transform.parent;
                    if (!trunk || r.bounds.center.x<=boss.position.x) continue;
                    bool tree = trunk.parent && trunk.parent.name=="Forest beyond" &&
                        r.bounds.size.y>7 && r.bounds.center.z<boss.position.z+10.41f;
                    bool bush = trunk.name=="Forest beyond" && r.bounds.size.y>4 &&
                        r.bounds.center.z<boss.position.z-4.27f;
                    if (tree || bush) crossing.Add(r);
                }
                foundTrees = true;
            }
            foreach (var r in crossing)
            {
                if (!r || r.forceRenderingOff) continue;
                r.forceRenderingOff = true;
                hidden.Add(r);
            }
        }
        void RestoreAisle()
        {
            foreach (var r in hidden) if (r) r.forceRenderingOff = false;
            hidden.Clear();
        }

        CinematicBars chapelBars;
        CanvasGroup chapelHud, callout;
        bool separate;
        float hudOpacity;
        bool temporaryGroup;

        void OpenChapel(float fade)
        {
            if (!chapelHud)
            {
                temporaryGroup = !run.battlePanel.TryGetComponent(out chapelHud);
                if (temporaryGroup) chapelHud = run.battlePanel.gameObject.AddComponent<CanvasGroup>();
                hudOpacity = chapelHud.alpha;
                if (compass.TryGetComponent(out callout))
                {
                    separate = callout.ignoreParentGroups;
                    callout.ignoreParentGroups = true;
                }
            }
            chapelHud.alpha = hudOpacity * (1 - fade);
            // screens is the 16:9 design area. The bars must follow the full
            // viewport on 5:4 and ultrawide displays as well.
            chapelBars ??= new CinematicBars(root.popupLayer);
            chapelBars.Draw(.069f * fade);
        }

        void CloseChapel(bool release)
        {
            if (callout)
            {
                callout.ignoreParentGroups = separate;
                callout = null;
            }
            if (chapelHud)
            {
                chapelHud.alpha = hudOpacity;
                if (temporaryGroup) Object.Destroy(chapelHud);
                chapelHud = null;
            }
            if (release)
            {
                chapelBars?.Release();
                chapelBars = null;
            }
            else chapelBars?.Draw(0);
        }

        // Keep the stage camera untouched outside rendering. UI, targeting and the next
        // action continue to project through the tactical view.
        void FrameOath()
        {
            if (!knight)
            {
                if (chapelHud || callout) CloseChapel(false);
                return;
            }
            float t = knight.OathTime;
            if (!knight.FinalStroke || t >= -.105f || still || run.InBossShot || !hud.isActiveAndEnabled)
            {
                if (chapelHud || callout) CloseChapel(false);
                if (!still && !run.InBossShot && hud.isActiveAndEnabled && root.ScreenShake && Abs(knight.OathShock) > .001f)
                {
                    FrameCamera();
                    // A heavy downward kick and a smaller return as the paving buckles.
                    // Translation is render-only, so the UI, aim and horizon stay still.
                    var local = new Vector3(.116f, -.204f, .257f) * knight.OathShock;
                    lens.transform.position = viewHome + cameraHome * local;
                }
                return;
            }

            // Only Bram gets a cutaway. Hold the same axis through the catch and
            // pull-back. The last part of the downswing lands in the normal view.
            FrameCamera();
            Vector3 hero = actors.AdventurerHome;
            Vector3 foot = boss.position;
            foot.y = hero.y;
            Vector3 toward = Vector3.ProjectOnPlane(foot - hero, Vector3.up).normalized;
            float yaw = Quaternion.LookRotation(toward).eulerAngles.y;
            float fit = Max(1f, 1.66f / Max(1, lens.aspect)) /
                Max(.72f, Tan(.5f * lens.fieldOfView * Deg2Rad) / .33f);
            float take = 1 - Ease(-.307f, -.105f, t);
            float reveal = Ease(-2.136f, -.952f, t);
            float grip = Ease(-3.03f, -2.201f, t);
            OpenChapel(take);
            if (t > -2.263f) UncoverGate();

            var rot = Quaternion.Euler(-5.17f, yaw - 46f, 0);
            var hand = foot - toward*.47f + Vector3.up*2.112f;
            var high = foot + toward*3.619f + Vector3.up*6.451f;
            var centre = Vector3.Lerp(hand, high, reveal);
            float dist = Lerp(7.166f - 1.431f*grip, 28.416f, reveal)*fit;
            var position = centre - rot*Vector3.forward*dist;
            lens.transform.SetPositionAndRotation(Vector3.Lerp(viewHome, position, take),
                Quaternion.Slerp(cameraHome, rot, take));
        }
    }
}

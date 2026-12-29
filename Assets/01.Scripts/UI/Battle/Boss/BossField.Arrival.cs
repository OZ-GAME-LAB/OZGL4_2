using OZGL4.Monsters;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossField
    {
        // The next turn may already exist while the previous attack is still playing.
        // Keep its cost and the trapped item out of the HUD until the second gesture connects.
        BossTurn incomingTurn;
        BagItem captive;
        BagItemView tile;
        ItemAppearance heldArt;
        int drainCount;
        bool reachedBag, settled, shotOriginSet;
        float frameDelta;
        Vector3 bagPoint, launchSocket, breast, playerCenter, cameraRight;
        readonly Color fresh = new(.58f, .94f, .18f), frost = new(.24f, .76f, 1.1f);
        readonly HashSet<Accent> actionAccents = new();
        static float Ease(float from, float to, float value) => SmoothStep(0, 1, InverseLerp(from, to, value));
        void AccentOnce(Accent soundId, float gain)
        {
            if (actionAccents.Add(soundId))
                Sound(Cue(soundId), gain);
        }

        bool HoldingVine(BossTurn state) => !still && state?.BoundItem != null && state != reportedVine && (actors.PatternBeat is not { Entrance: true, Move: BossMove.Grove } opening || opening.DelaysResult);
        internal int ShownMana(PlayerStatus player)
        {
            var state = encounter.Boss;
            if (!ShortCast() && state is { Move: BossMove.Nest, ManaDrained: > 0 } && state != reportedDrain)
                return Min(player.MaxMp, player.CurrentMp + state.ManaDrained);
            return player.CurrentMp;
        }

        void PrepareArrival()
        {
            var state = encounter.Boss;
            if (returningItem && (still || state != incomingTurn))
            {
                EndVine();
                returningItem = false;
            }

            if (state != incomingTurn)
            {
                EndVine();
                tile = null;
                heldArt = null;
                incomingTurn = state;
                captive = state?.BoundItem;
                drainCount = state?.ManaDrained ?? 0;
                reachedBag = settled = false;
            }

            hud.bagStatus.PendingVine = HoldingVine(state) ? state.BoundItem : null;
            if (state == null || settled)
                return;
            if (state.BoundItem != null && captive == null)
                captive = state.BoundItem;
            if (drainCount == 0)
                drainCount = state.ManaDrained;
            if (drainCount > 0 && run.player && hud.panel.bag && hud.panel.bag.mana)
            {
                var strip = hud.panel.bag.mana;
                int mana = ShownMana(run.player);
                if (strip.Value != mana)
                    strip.Display(mana, run.player.MaxMp, 0);
            }

            if (still && reachedBag)
                EndVine();
        }

        void PrepareCasting(float dt)
        {
            frameDelta = dt;
            playerCenter = actors.player.position + Vector3.up * .91f;
            cameraRight = lens.transform.right;
            breast = (heart ? heart.position : origin + Vector3.up * 1.72f) + stageEye * .48f;
        }

        void DescribeBeat(ref (string tag, string name) label, out float seconds, out float fade)
        {
            seconds = -1;
            fade = 1;
            var next = actors.PatternBeat;
            if (next == null)
            {
                if (dragon && Feeding)
                {
                    label = ("흡수", "화염 제단");
                    seconds = actors.Airborne.OfferingTime;
                    fade = 1 - Ease(.849f, 1.034f, seconds);
                }

                return;
            }

            if (next.Entrance && next.Following && next.FollowTime >= .065f)
            {
                bool vine = next.Move == BossMove.Grove;
                label = vine ? ("봉인", "가시묘목의 덩굴") : ("발동", "마나 흡수");
                seconds = next.FollowTime - .06f;
                fade = 1 - (vine ? Ease(1.957f, 2.16f, next.FollowTime) : Ease(1.23f, 1.397f, next.FollowTime));
            }
            else if (next.IsSupport)
            {
                bool shot = next.StrikingSupport;
                if (shot && next.FollowTime < 0)
                {
                    label = ("공격", next.Ally.Name());
                    seconds = next.Elapsed;
                    fade = 1 - Ease(.813f, .968f, next.Phase);
                }
                else if (next.HasGift)
                {
                    label = (BossTurn.Protection(next.Ally) > 0 ? "보호" : "회복", next.Ally.Name());
                    seconds = (shot ? next.FollowTime : next.Elapsed) + .013f;
                    fade = 1 - Ease(shot ? .83f : .97f, shot ? 1.047f : 1.164f, seconds);
                }
            }
            else if (next.Move == BossMove.Wing && next.Ally == BossAlly.None)
            {
                label = (next.Soft ? "약화" : "발동", "날개 후려치기");
                seconds = next.Elapsed;
                fade = 1 - Ease(.886f, 1, next.Phase);
            }
        }

        void DisposeArrival()
        {
            EndVine();
            DisposeVine();
            DisposeStreaks();
        }
    }
}

using OZGL4.Monsters;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossField
    {
        Heartwood heartwood;
        bool darkened, tightening;
        Transform treantLabel;

        // The head is below the raised fists and briefly underground on the way
        // back. Follow a point beside them just for this move, using normal HUD bounds.
        Transform TreePlate()
        {
            if (!head || !actors || !stage || !lens || closing || ShortCast() ||
                actors.PlayingKey != MonsterActionKey.HeavyAttack || actors.PlayingMove != BossMove.Slam ||
                actors.SpellImpact <= 0) return head;
            float u = actors.SpellFrame / actors.SpellImpact;
            if (u<.146f || u>2.222f) return head;
            if (!treantLabel)
            {
                treantLabel = new GameObject("Treant label").transform;
                treantLabel.SetParent(stage.transform, false);
            }
            float lift = Ease(.158f, .472f, u) * (1 - Ease(1.037f, 1.445f, u));
            float under = Ease(1.198f, 1.519f, u) * (1 - Ease(1.938f, 2.213f, u));
            var anchor = head.position + lens.transform.right * (4.719f*lift);
            anchor.y = Lerp(anchor.y, Max(anchor.y, origin.y + 3.76f), under);
            treantLabel.position = anchor;
            return treantLabel;
        }

        static readonly Vector3 TreeFrame = new(-2,3.18f,-2.84f);
        // Keep the tactical axis and the battle HUD. Let the arms lead the camera,
        // then finish the move before the next item can be aimed.
        Vector3 TreeOffset()
        {
            if (heartwood is not { Ready: true }) return Vector3.zero;
            float width = Clamp(lens.aspect / 1.77778f, .72f, 1);
            if (actors.PlayingKey == MonsterActionKey.HeavyAttack && actors.PlayingMove == BossMove.Slam &&
                actors.SpellImpact > 0)
            {
                float u = actors.SpellFrame / actors.SpellImpact;
                var overhead = CameraOffset(.812f, 2.15f, .22f) * Ease(0, .57f, u);
                var impact = CameraOffset(-1.76f, -2.21f, -2.33f * width);
                return Vector3.Lerp(overhead, impact, Ease(.766f, 1.033f, u)) * (1 - Ease(1.39f, 2.31f, u));
            }
            if (actors.PatternBeat is { Move: BossMove.Quake, Ally: BossAlly.None } beat)
            {
                float u = beat.Phase;
                return CameraOffset(-1.24f, -1.257f, -2.16f * width)
                    * (Ease(.016f, .478f, u) * (1 - Ease(.704f, .996f, u)));
            }
            return Vector3.zero;
        }

        AudioClip tension, treeBlow, rootBurst;

        void PrepareHeartwood()
        {
            if (heartwood!=null) return;
            heartwood = new Heartwood(lens,floor,heroAnchor,origin);
            tension = Resources.Load<AudioClip>("GameLab/Boss/Resonance/TwistingHeart");
            treeBlow = Resources.Load<AudioClip>("GameLab/Boss/Resonance/BrokenStrata");
            rootBurst = Resources.Load<AudioClip>("GameLab/Boss/Resonance/RivenRoots");
        }

        void TreeHit(bool blocked)
        {
            if (!second || dragon || closing || !floor || root.HasModal) return;
            bool quake = actors.PatternBeat is { Move: BossMove.Quake, Ally: BossAlly.None };
            if (!quake && !(actors.PatternBeat == null && actors.PlayingMove == BossMove.Slam && actors.PlayingKey == MonsterActionKey.HeavyAttack)) return;
            PrepareHeartwood();
            heartwood.Contact(quake,blocked);
            Sound(quake ? rootBurst : treeBlow, (blocked ? .53f : .84f));
            if (!quake) Shake(heroAnchor, blocked ? .77f : 1.27f, .987f, true, true, Heartwood.SlamScale);
        }

        void TreeLight(float intensity)
        {
            if (!darkened && intensity<=0) return;
            darkened = intensity>0;
            if (grade.TryGet(out ColorAdjustments tint))
            {
                tint.postExposure.value = -.35f - .207f*intensity;
                tint.colorFilter.value = Color.Lerp(new Color(.71f,.94f,1),new Color(.771f,.913f,.981f),intensity);
            }
            if (grade.TryGet(out Vignette edge)) edge.intensity.value = .41f + .086f*intensity;
            if (grade.TryGet(out Bloom bloom)) bloom.intensity.value = .28f + .284f*intensity;
        }

        void GrowTree(bool active, float dt)
        {
            if (!active || !head || !leftHand || !rightHand || !floor)
            {
                TreeLight(0);
                if (heartwood!=null)
                {
                    rim.transform.position=origin+facing*TreeFrame;
                    tightening=false;
                    heartwood.Stop();
                    // Playback is over. The result keeps the forest alive for a
                    // little longer, but it no longer uses the two attack batches.
                    if (closing)
                    {
                        heartwood.Dispose();
                        heartwood=null;
                    }
                }
                return;
            }
            var step=actors.PatternBeat;
            bool slam=actors.PlayingMove == BossMove.Slam && actors.PlayingKey == MonsterActionKey.HeavyAttack &&
                actors.SpellImpact>0;
            bool quake=step is { Move: BossMove.Quake, Ally: BossAlly.None };
            bool pending = quake && !step.Landed ||
                (encounter.Boss?.Move == BossMove.Quake && encounter.Condition(0)?.SkipAction != true);
            if (heartwood==null)
            {
                if (!slam && !quake && (actors.PlayingActions || encounter.Boss?.Move != BossMove.Slam)) return;
                PrepareHeartwood();
            }
            if (slam && !tightening) Sound(tension, .91f);
            tightening=slam;
            float phase=slam?actors.SpellFrame/actors.SpellImpact:-1;
            float approach=quake && !step.Landed ? InverseLerp(.035f,step.ContactAt,step.Phase) : -1;
            var offset=TreeOffset();
            if (offset!=Vector3.zero) Reframe(offset);
            heartwood.Paint(clock,dt,actors.ActionSpeed,phase,leftHand,rightHand,pending,approach);
            TreeLight(heartwood.Dusk);
            if (heartwood.Force<=0)
            {
                rim.transform.position=origin+facing*TreeFrame;
                return;
            }
            bool canopy = heartwood.Mode == Heartwood.Stage.Quake;
            var sap = canopy ? new Color(.115f,1,.631f) :
                Color.Lerp(new Color(1,.431f,.053f), new Color(.112f,1,.492f), .84f * Ease(.089f,.581f,phase)*(1-Ease(.831f,.993f,phase)));
            Vector3 at = heartwood.Light;
            if (phase>=0 && phase<.61f)
                at=Vector3.Lerp(head.position+stageEye*1.81f,at,Ease(.48f,.61f,phase));
            Illuminate(at, sap, Min(118,heartwood.Force*71));
            if (phase>=0 && phase<1)
            {
                rim.transform.position=head.position+Vector3.up*1.84f+stageRight*2.31f;
                rim.intensity+=heartwood.Dusk*149;
                if(fill) fill.intensity+=heartwood.Dusk*59;
            }
            else rim.transform.position=origin+facing*TreeFrame;
        }
    }
}

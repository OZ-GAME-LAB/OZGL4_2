using UnityEngine;

namespace OZGL4.Monsters
{
    public sealed partial class FishmanMotion
    {
        [SerializeField] Renderer buckler;
        [SerializeField] AnimationClip raiseShield, repel;
        internal bool ConcealStance { get; set; }
        bool castingStance, riposting;
        float poseAge, brace, showFrame;
        System.Action answer;
        Vector3 contactPoint;
        const float ReadyFrame = 14, SettleFrame = 35, ThrustFrame = 7, RecoverFrame = 25;

        void BindStance()
        {
            if (pattern == null || !unit.IsElite || (!Coupled && !Slinging)) return;
            if (Coupled)
            {
                view.AddPresentationClip(raiseShield);
                view.AddPresentationClip(repel);
                view.AddPresentationClip(art.attack.clip);
            }
        }

        void ClearStance()
        {
            castingStance = riposting = ConcealStance = false;
            ownerSwing = null;
            answer = null;
            poseAge = brace = 0;
        }

        void CancelStance()
        {
            if (!castingStance && !riposting && brace <= 0) return;
            var finish = answer;
            ClearStance();
            finish?.Invoke();
        }

        internal void StartStance()
        {
            if (!isActiveAndEnabled || !unit || unit.IsDead || !view || view.IsGroggy || view.Dying ||
                pattern == null || !(pattern.CanParry(slot) || pattern.CanDodge(slot)))
            {
                ConcealStance = false;
                return;
            }
            poseAge = 0;
            castingStance = true;
            ownerSwing = null;
            brace = 0;
        }

        // 수치는 이미 한 번 처리됐다. 방패가 맞을 때 시작하고 창이 닿을 때만 결과를 내보낸다.
        internal bool Riposte(System.Action strike)
        {
            if (!isActiveAndEnabled || !stage || !view || view.IsGroggy || view.Dying || !Coupled || !repel)
                return false;
            if (view.Reacting) view.RecoverForFishmanVolley();
            if (!view.AddPresentationClip(art.attack.clip)) return false;
            ownerSwing = null;
            castingStance = ConcealStance = false;
            brace = 0;
            poseAge = 0;
            riposting = true;
            answer = strike;
            foley?.Deflect(stage.CombatAudio);
            return true;
        }

        bool SampleStance(float step)
        {
            if (castingStance)
            {
                float previous = poseAge;
                poseAge += step;
                if (poseAge <= 0) return false;
                if (previous <= 0) foley?.Ready(stage.CombatAudio, false);
                bool peak = previous < ReadyFrame && poseAge >= ReadyFrame;
                showFrame = peak ? ReadyFrame : poseAge;
                float rise = Mathf.SmoothStep(0, 1, showFrame / ReadyFrame);
                float ease = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(19, SettleFrame, showFrame));
                float hold = Mathf.SmoothStep(0, 1, showFrame / 7f) * ease;
                if (Coupled && raiseShield)
                {
                    view.SamplePresentation(null, 0, 0, raiseShield, (.08f + .91f * rise) * raiseShield.length,
                        hold, Vector3.zero);
                }
                else if (Slinging && evade)
                {
                    // 회피 직전의 체중 이동만 사용한다. 이때는 아직 자리를 피하지 않는다.
                    view.SamplePresentation(null, 0, 0, evade, evade.length * (.025f + .123f * rise),
                        .88f * hold, Vector3.zero);
                }
                if (peak)
                {
                    ConcealStance = false;
                    foley?.Ready(stage.CombatAudio, true);
                    stage.RevealStance(slot);
                }
                if (poseAge >= SettleFrame) castingStance = false;
                return true;
            }
            if (riposting)
            {
                SampleRiposte(step);
                return true;
            }
            if (!Coupled || !raiseShield || (!ownerSwing && brace <= 0)) return false;
            float progress = ownerSwing && ownerSwing.IsPlayingAction ? ownerSwing.SwingProgress : 0;
            float target = Mathf.InverseLerp(.26f, .90f, progress);
            brace = Mathf.MoveTowards(brace, target, step / (target > brace ? 8f : 6f));
            if (brace <= 0)
            {
                if (ownerSwing && !ownerSwing.IsPlayingAction) ownerSwing = null;
                return false;
            }
            float lift = Mathf.SmoothStep(0, 1, brace);
            view.SamplePresentation(null, 0, 0, raiseShield, raiseShield.length * lift,
                Mathf.Min(1, lift * 2.2f), Vector3.zero);
            return true;
        }

        void SampleRiposte(float step)
        {
            float t = poseAge;
            poseAge += step;
            if (answer != null && t >= ThrustFrame) t = ThrustFrame;
            showFrame = t;
            if (t < 3 && poseAge >= 3) foley?.Answer(stage.CombatAudio, false);
            var jab = art.attack;
            float shift = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.5f, ThrustFrame, t));
            float release = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(12, RecoverFrame, t));
            float age = -10 * (1 - shift) + Mathf.Clamp(t - ThrustFrame, 0, 13);
            float blade = shift * release;
            float follow = Beat(t, 2, ThrustFrame + 1, 18);
            float kick = Beat(t, ThrustFrame, 11, 21);
            float push = .082f * follow - .022f * Beat(t, 0, 2, 5);
            view.SamplePresentation(repel, repel.length * Mathf.Clamp01(t / 13f), 1 - shift, jab.clip,
                (jab.contact + age) / FishmanArt.FramesPerSecond, blade, facing * Vector3.forward * (push * scale));
            if (blade > 0)
            {
                hands?.Action(style, view.Facing, jab, jab.contact + age, null, blade * poseWeight);
                hands?.Thrust(view.Facing, tip, true, follow, kick, kick, blade * poseWeight);
                if (tip && chest && stage.player)
                {
                    var tilt = Quaternion.FromToRotation(tip.position - chest.position, PlayerChest() - chest.position);
                    chest.rotation = Quaternion.RotateTowards(Quaternion.identity, tilt, 16 * blade) * chest.rotation;
                }
            }
            if (t >= ThrustFrame && answer != null)
            {
                var hit = answer;
                answer = null;
                contactPoint = PlayerChest();
                foley?.Answer(stage.CombatAudio, true);
                hit();
            }
            if (t >= RecoverFrame) riposting = false;
        }

        Vector3 PlayerChest()
        {
            if (!stage.player) return tip.position;
            var center = stage.player.position;
            float height = body && body.bounds.size.y > 0 ? body.bounds.size.y * .55f : .99f;
            return center + Vector3.up * height + Vector3.ProjectOnPlane(source - center, Vector3.up).normalized * .16f;
        }

        void ShowStanceEffects()
        {
            if ((!castingStance && !riposting) || !CanSpray()) return;
            var spray = effects.BeginSpray(tideCamera);
            if (Coupled && buckler)
            {
                var face = buckler.bounds;
                float radius = Mathf.Max(face.extents.x, face.extents.y, face.extents.z);
                spray.Buckler(face.center, facing * Vector3.forward, radius, showFrame, riposting);
                if (riposting && tip && chest)
                {
                    var axis = (tip.position - chest.position).normalized;
                    float at = showFrame - ThrustFrame;
                    if (showFrame >= 3) spray.Thrust(tip.position, axis, at, scale * .87f, false, false);
                    if (at >= 0) spray.Impact(style, contactPoint, axis, at, .82f * scale, false, false);
                }
            }
            else if (Slinging)
                spray.Slipstream(StanceCenter, facing, showFrame, scale);
            spray.Flush(wake);
        }
    }
}

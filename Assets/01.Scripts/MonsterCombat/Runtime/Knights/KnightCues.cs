using UnityEngine;

namespace OZGL4.Monsters.Knights
{
    internal sealed partial class KnightPlayback
    {
        void Sound(AudioClip clip,float level)
        {
            var ui=view.CombatAudio ? view.CombatAudio : view.MotionUi;
            if (!ui || ui.HasModal || !clip || Time.timeScale<=0) return;
            float weight=Mathf.Lerp(1,.67f,Mathf.InverseLerp(1.25f,3,Time.timeScale*view.ActionSpeed));
            ui.PlayAccent(clip,level*weight);
        }

        (BernBlow blow, Vector3 direction, bool summoned)? impact;
        int beforeStrike;
        // 피격 손실이 확정된 순간에만 노출한다. 반동은 베른의 소환 무기와 같은 약한 크기로 제한한다.
        internal (BernBlow blow, Vector3 direction, bool summoned)? WeaponContact =>
            impact.HasValue && fight.Health < beforeStrike ? impact : null;

        static BernBlow Kind(KnightPose pose, int swing) => pose switch
        {
            KnightPose.ShieldRush when swing == 1 => BernBlow.Bash,
            KnightPose.Thrust or KnightPose.ShieldRush => BernBlow.Spear,
            KnightPose.Flurry when swing == 3 => BernBlow.Thrust,
            KnightPose.Cleave => BernBlow.Cleave,
            KnightPose.Lift or KnightPose.Short => BernBlow.ReturnCut,
            KnightPose.Spark => BernBlow.Flare,
            _ => swing == 1 ? BernBlow.Cut : BernBlow.ReturnCut
        };

        void ArmContact(Visual.NativeActor actor, KnightTiming t, int swing, int hp)
        {
            var blow = Kind(t.Pose, swing);
            var direction = actor.Face.forward;
            if (blow == BernBlow.Flare && actor.destination)
                direction = actor.destination.position + Vector3.up * 1.12f - actor.focus;
            else if (blow is BernBlow.Cut or BernBlow.ReturnCut or BernBlow.Cleave)
            {
                var trail = actor.cutPose;
                var edge = trail[t.Contact];
                // 배속과 프레임 간격이 달라도 이번 타수의 마지막 검끝 이동을 따라간다.
                for (int i = t.Contact - 1; edge.valid && i >= Mathf.Max(t.Start, t.Contact - 6); i--)
                {
                    if (!trail[i].valid) continue;
                    var movement = edge.tip - trail[i].tip;
                    if (movement.sqrMagnitude < .0001f) continue;
                    direction = movement;
                    break;
                }
            }
            beforeStrike = hp;
            // 두 손 베기의 반동만 묵직한 전진 타격으로 보낸다. 칼의 방향과 효과음은 원래 베기에서 받는다.
            // 공용 피격 처리가 완전 방어, 흔들림 끄기, 동작 줄이기를 판별하므로 별도 카메라를 움직이지 않는다.
            bool sweep = t.Pose is KnightPose.Lift or KnightPose.Short;
            impact = (sweep ? BernBlow.Charge : blow, direction.normalized, true);
        }

        // 무기가 통과하는 소리와 피해가 들어가는 소리를 분리한다. 후자는 방어 결과가 나온 뒤 한 번만 재생한다.
        void Ring(KnightArsenal kit, KnightPose pose, int swing, bool pierced, bool drained)
        {
            if (pose==KnightPose.Lift)
                Sound(kit.riseImpact ? kit.riseImpact : kit.cleft,pierced?.278f:.386f);
            else if (pose==KnightPose.Short)
                Sound(kit.shortImpact ? kit.shortImpact : kit.returnImpact,pierced?.22f:.297f);
            else
            {
                var (clip,gain)=Kind(pose,swing) switch
                {
                    BernBlow.Bash => (kit.shield,.473f),
                    BernBlow.Spear => (kit.stab,.395f),
                    BernBlow.Thrust => (kit.finishThrust ? kit.finishThrust : kit.stab, .349f),
                    BernBlow.Cut => (kit.metal,.315f),
                    BernBlow.ReturnCut => (kit.returnImpact ? kit.returnImpact : kit.metal,.32f),
                    // 흡마가 실제로 발동한 강타에서만 잔향을 줄여 마나를 거두는 소리를 남긴다.
                    BernBlow.Cleave => (drained && kit.drainImpact ? kit.drainImpact : kit.cleft,.477f),
                    BernBlow.Flare => (kit.sear,.393f),
                    _ => ((AudioClip)null,0f)
                };
                Sound(clip,gain*(pierced?.71f:1));
            }
        }

        // 앞뒤 발이 땅을 떠나거나 닿는 시점은 걸음별로 다르다. 연타 중에는 첫발과 마지막 착지만 쓴다.
        void Footsteps(Visual.NativeActor actor, KnightArsenal kit, KnightTiming t, int last, int now, bool measured)
        {
            if (actor.reducedMotion || actor.take.reach<=0) return;
            bool quick=actor.spec.Arm==Weapon.Sword;
            bool heavy=actor.spec.Arm==Weapon.Greatsword;
            if (measured)
            {
                int launch=Mathf.Max(0,actor.LiftOff-2);
                if (last<launch && now>=launch)
                    Sound(heavy?kit.rush:kit.spurStep, quick?.115f:.163f);
                int landing=actor.Home-1;
                if (last<landing && now>=landing)
                    Sound(quick?kit.softLanding:heavy?kit.greaveLanding:kit.ironLanding,quick?.093f:heavy?.142f:.119f);
            }
            int leaving=actor.BackOff-1;
            if (last<leaving && now>=leaving)
                Sound(kit.slip,(heavy?.17f:quick?.117f:.143f)*(measured?1:.685f));
        }

        // 목적지와 손이 떨어지는 시점을 기준으로 음원마다 다른 준비음을 맞춘다.
        void Cues(Visual.NativeActor actor, KnightArsenal kit, KnightTiming t, int swing, int last, int now)
        {
            float rate = Mathf.Clamp(Time.timeScale, .5f, 3);
            float speed = view.ActionSpeed;
            bool slow = rate * speed < 2.25f;
            void Cue(float at, AudioClip clip, float gain, float ahead = 0)
            {
                if (last>=at || !clip) return;
                float fire = Mathf.Max(t.Start, at - t.Lead(ahead * rate, speed));
                if (last < fire && fire <= now) Sound(clip, gain);
            }
            int hit = t.Contact;
            if (t.Pose == KnightPose.Benediction)
            {
                Cue(12, kit.mend, .402f);
                Cue(hit, kit.solace, .427f);
                return;
            }
            Footsteps(actor,kit,t,last,now,slow);
            if (t.Pose==KnightPose.Lift)
            {
                Cue(hit,kit.rising ? kit.rising : kit.backhand,.406f,9.3f);
                if (slow) Cue(hit+11,kit.heave,.251f);
                return;
            }
            if (t.Pose==KnightPose.Short)
            {
                Cue(hit,kit.downswing ? kit.downswing : kit.cut,.345f,8.07f);
                return;
            }
            switch (Kind(t.Pose, swing))
            {
                case BernBlow.Bash:
                    Cue(hit,kit.bash,.44f,8.1f);
                    break;
                case BernBlow.Spear:
                    Cue(hit, kit.thrust, swing == 1 ? .40f : .36f, 6.95f);
                    break;
                case BernBlow.Thrust:
                    Cue(hit, kit.thrust, .338f, 6.29f);
                    break;
                case BernBlow.Cut:
                    Cue(hit,kit.cut,.366f,8.05f);
                    break;
                case BernBlow.ReturnCut:
                    Cue(hit,kit.backhand,.37f,6.87f);
                    break;
                case BernBlow.Cleave:
                    if (slow) Cue(4,kit.heave,.245f);
                    Cue(hit,kit.split,.547f,12.21f);
                    break;
                case BernBlow.Flare:
                    if (slow) Cue(7,kit.ignite,.316f);
                    Cue(t.Release,kit.cast,.39f,6.42f);
                    break;
            }
        }
    }
}

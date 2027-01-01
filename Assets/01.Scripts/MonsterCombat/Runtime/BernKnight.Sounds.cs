using GameLab.UI;
using UnityEngine;
using static OZGL4.Monsters.BernCue;

namespace OZGL4.Monsters
{
    public sealed partial class BernKnight
    {
        public BernFoley foley;
        BernCue? sweep;
        AudioClip toll, draw, collapse;
        void LoadOathSounds()
        {
            toll ??= Resources.Load<AudioClip>("GameLab/Boss/Resonance/VowBell");
            draw ??= Resources.Load<AudioClip>("GameLab/Boss/Resonance/VowDraw");
            collapse ??= Resources.Load<AudioClip>("GameLab/Boss/Resonance/VowRuin");

        }
        float sounding;

        void Listen()
        {
            if (foley == null) return;
            if (stage.MotionUi) foley.Assign(stage.MotionUi);
            foley.Update(Time.timeScale <= 0);
        }

        void CallArm(BossTurn next, bool echo)
        {
            if (foley == null || next.Wave == 2 || summoning) return;
            if (echo) foley.Play(Echo);
            if (Equipped != next.Arm || Gathering)
                foley.Play(next.Arm switch
                {
                    BernArm.Lance => Lance,
                    BernArm.Greatsword => Greatsword,
                    BernArm.Staff => Staff,
                    _ => Sword
                });
        }

        void PrepareSound()
        {
            sweep = null;
            if (foley == null) return;
            if (FinalStroke)
            {
                LoadOathSounds();
                if (stage.ActionSpeed > 1.56f) foley.Play(Heave,1.14f);
                else foley.Accent(draw,stage.ActionSpeed);
            }
            bool ally = spirit;
            BernCue? preparation = ticket.Blow switch
            {
                BernBlow.Wait => BernCue.Bind,
                BernBlow.Aim => Draw,
                BernBlow.Cut when !ally => Lunge,
                BernBlow.Charge => March,
                BernBlow.Cleave or BernBlow.Rumble => Heave,
                BernBlow.Ignition => Cinder,
                BernBlow.Plunge when !ally => Draw,
                BernBlow.Restore => Mend,
                _ => null
            };
            if (preparation.HasValue && (!still || !ticket.Strike)) foley.Play(preparation.Value);
            if (still) return;
            (sweep, sounding) = ticket.Blow switch
            {
                BernBlow.Cut or BernBlow.ThinBlade => (Forehand, .163f),
                BernBlow.ReturnCut => (Backhand, .144f),
                BernBlow.Charge or BernBlow.Bash => (Breach, .166f),
                BernBlow.Spear or BernBlow.Thrust => (Sting, .131f),
                BernBlow.Cleave or BernBlow.Rumble or BernBlow.Plunge => (Sunder, .226f),
                BernBlow.Ignition or BernBlow.Flare => (Ember, .197f),
                _ => ((BernCue?)null, 0f)
            };
        }

        // 명중 직전에 배속을 풀어 주는 BattlePace의 구간을 포함해 휘두르는 소리를 미리 낸다.
        void SwingSound()
        {
            if (!sweep.HasValue) return;
            float speed = stage.ActionSpeed;
            float margin = sounding + Mathf.Max(0, speed - 1) * Mathf.Max(0, sounding - .096f);
            if (WeaponMoment - seconds > margin) return;
            if (seconds < WeaponMoment) foley.Play(sweep.Value);
            sweep = null;
        }

        // 땅을 찍어 파동을 보낼 때와 모험가에게 도착했을 때는 서로 다른 소리를 낸다.
        void ReleaseSound()
        {
            if (!still && ticket.Blow == BernBlow.Rumble) foley?.Play(Fissure);
        }

        void ContactSound()
        {
            if (foley == null) return;
            if (ticket.Blow == BernBlow.Restore)
            {
                if (ticket.BossHpChange > 0) foley.Play(Solace);
                return;
            }
            if (!ticket.Strike) return;
            if (FinalStroke && !ticket.FullyBlocked) foley.Accent(collapse);
            // 피격과 방패의 첫 소리는 BattleImpact가 담당한다. 잔향만 무기에 맞춘다.
            float pitch = ticket.FullyBlocked ? 1 : ticket.Blow switch
            {
                BernBlow.Cut => spirit ? 1.044f : .967f,
                BernBlow.ReturnCut => spirit ? 1.113f : 1.052f,
                BernBlow.ThinBlade => 1.128f,
                BernBlow.Spear => .923f,
                BernBlow.Thrust when spirit => 1.075f,
                BernBlow.Rumble => 1.066f,
                _ => 1
            };
            foley.Play(ticket.FullyBlocked ? Deflect : ticket.Blow switch
            {
                BernBlow.Cleave or BernBlow.Rumble or BernBlow.Plunge => Crags,
                BernBlow.Charge or BernBlow.Bash => Rampart,
                BernBlow.Thrust or BernBlow.Spear => Pierce,
                BernBlow.Ignition or BernBlow.Flare => Burn,
                _ => Steel
            }, pitch);
        }

        internal AudioClip Score(BossShot shot) => foley?.Get(shot switch
        {
            BossShot.Intro => Vesper,
            BossShot.Shift => Vigil,
            BossShot.Triumph => Salute,
            _ => Vanishing
        });
    }
}

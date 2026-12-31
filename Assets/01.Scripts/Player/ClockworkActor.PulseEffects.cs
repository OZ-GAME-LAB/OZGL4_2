using GameLab.UI;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using System.Collections.Generic;
using Object = UnityEngine.Object;

public sealed partial class ClockworkActor
{
    sealed partial class Meridian
    {
        static readonly string[] valves =
        {
            "CoreEngage",
            "SwordRatchet",
            "ShotRatchet",
            "SpellRatchet",
            "CoreVent",
            "ReturnCut",
            "ReverseCut",
            "Rewind",
            "PortBlade",
            "PortBow",
            "PortSpire",
            "SlowBleed",
            "ValveCatch",
            "Intake"
        };
        void Mechanism(int id, float volume) => owner.Sound(valves[id], volume);
        void EscapementSound(int i)
        {
            var st = banks[i];
            if (Crossed(1))
                Mechanism(0, .19f);
            if (i > 0 && Crossed(banks[i - 1].hit + 1))
                Mechanism(8 + (i % 3), .043f);
            if (i > 0 && Crossed(st.launch - (st.kind == 2 ? 13 : 14)))
                Mechanism(1 + st.kind, .142f);
            if (doneTick > 0 && Crossed(st.hit + 5))
                Mechanism(4, .118f);
            if (doneTick > 0 && st.near && Crossed(doneTick - 24))
                Mechanism(7, .133f);
            // The short exhaust is timed to the vent lever. The slow bleed starts only on the return.
            if (Crossed(st.launch - 7) && st.clip == "Heavy")
                Mechanism(13, .073f);
            if (Crossed(st.launch - 5) && st.clip != "Heavy")
                Mechanism(12, .046f);
            if (Crossed(st.launch + 1))
                Mechanism(8 + st.kind, st.kind == 1 ? .035f : .050f);
            if (doneTick > 0 && Crossed(st.hit + 8))
                Mechanism(11, .067f);
            if (st.clip == "Gyro" && Crossed(st.hit - 7))
                Mechanism(6, .5f);
            if (st.clip == "Attack" && Crossed(st.hit - 6))
                Mechanism(5, .48f);
        }

        void NativeFx(int i)
        {
            var st = banks[i];
            float f = ActionFrame(i);
            if (i != fxIndex)
            {
                previousPhase = 0;
                fxIndex = i;
                effects.ResetBlade();
            }

            bool Cross(float mark) => previousPhase < mark && f >= mark;
            var n = st.kind;
            if (st.clip == "Heavy" && Cross(24.1f))
                owner.Sound("Sweep", .85f);
            if (n == 1)
            {
                if (Cross(5))
                    owner.Sound("Wind", .61f);
                if (Cross(10))
                    owner.Sound("Notch1", .47f);
                if (Cross(15))
                    owner.Sound("Notch2", .49f);
                if (Cross(20))
                    owner.Sound("Notch3", .57f);
                if (Cross(25))
                    owner.Sound("Volley", .88f);
            }

            if (n == 2 && Cross(8))
                owner.Sound("Dial", .78f);
            if (st.clip == "Heavy" && Crossed(st.hit - 31))
                owner.Sound("Slide", .61f);
            if (doneTick > 0 && st.near)
            {
                if (Crossed(st.hit + (int)ReturnHead(i) + 1))
                    owner.Sound("Recoil", .74f);
                // 뒷발이 닿고 앞발까지 내려오는 사이에 금속 착지음을 한 번만 낸다.
                if (Crossed(st.hit + ReturnHead(i) + 17))
                    owner.Sound("Land", .52f);
            }

            effects.Draw(Time.deltaTime, owner.ui && owner.ui.reduceMotion, bladeHand.position, bladeHand.TransformPoint(edgeLocal), owner.ShieldPoint, upperBody.position, st.goal, f, st.kind == Blade ? Move.Cut : st.kind == Shot ? Move.Volley : Move.Spire, 0f);
            previousPhase = f;
        }

        void Design(int i)
        {
            var s = banks[i];
            float k = nowTick;
            float t = k - s.launch;
            float h = k - s.hit;
            float prev = i > 0 ? k - banks[i - 1].hit : 120;
            float j = doneTick == 0 ? 0 : nowTick - doneTick;
            float last = doneTick > 0 ? 1 - Ramp(j, -24, -1) : 1;
            float pulse = Pulse(t, -10, 0, .6f, 5);
            float motor = Ramp(k, -1, 5) * last;
            flywheelValue = Ramp(k, -.5f, 9) * (doneTick > 0 ? 1 - Ramp(h, 7, 23) : 1);
            traveller = beamPhase * (1 - Ramp(t, 0, 6));
            float latch = Mathf.Max(pulse, Pulse(prev, -1, 0, 1, 7) * .32f);
            float impact = Mathf.Max(Pulse(h, -1.5f, 0, 1, 8), Pulse(prev, -1.5f, 0, 1, 8));
            motor *= 1 - .48f * impact;
            releaseTrail = Pulse(t, -2, 0, 1, 6);
            surge = Pulse(t, -14, -8, -2, 2);
            float amp = Ramp(t, -15, .25f) * (1 - Ramp(h, 0, 9));
            float bolt = s.clip == "Heavy" ? Pulse(h, -34, -29, -21, -15) : 0;
            if (doneTick > 0 && s.near)
                bolt = Mathf.Max(bolt, Pulse(ReturnAge(i), 1, 5, 13, 18));
            TurnWheel(i);
            DrawDial(k / 8f, motor, bolt, latch, impact, amp, s.kind);
        }
    }
}

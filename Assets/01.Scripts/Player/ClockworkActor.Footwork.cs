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
        // Targets use toe contact, preserving the animated ankle orientation and knee pole.
        void StepTo(Transform toe, Vector3 next)
        {
            Vector3 off = Vector3.ClampMagnitude(next - toe.position, .24f);
            if (off.sqrMagnitude < .000001f)
                return;
            var foot = toe.parent;
            var knee = foot.parent;
            var thigh = knee.parent;
            var ankleRotation = foot.rotation;
            var from = knee.position - thigh.position;
            var old = foot.position - thigh.position;
            float u = from.magnitude, l = Vector3.Distance(knee.position, foot.position);
            var dest = old + off;
            var direction = dest.normalized;
            var pole = Vector3.ProjectOnPlane(Quaternion.FromToRotation(old, dest) * from, direction);
            if (pole.sqrMagnitude < .0000001f)
                return;
            float size = Mathf.Clamp(dest.magnitude, Mathf.Abs(l - u) + .0002f, u + l - .0002f);
            float k = (u * u - l * l + size * size) / (size * 2f);
            var pivot = direction * k + pole.normalized * Mathf.Sqrt(Mathf.Max(0, u * u - k * k));
            thigh.rotation = Quaternion.FromToRotation(from, pivot) * thigh.rotation;
            knee.rotation = Quaternion.FromToRotation(foot.position - knee.position, direction * size - pivot) * knee.rotation;
            foot.rotation = ankleRotation;
        }

        float SineStep(float a, float b, float x)
        {
            float s = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(a, b, x));
            return Mathf.Max(0, s);
        }

        void SetFeet(int i)
        {
            var st = banks[i];
            float f = Local(i);
            float e = nowTick - Reload(i);
            float gap = (i > 0 ? st.hit - st.reload : 0);
            bool link = i > 0 && e < 23;
            string outgoing = i > 0 ? banks[i - 1].clip : "";
            bool dash = st.clip == "Heavy";
            float soar = dash ? Pulse(f, -32, -28, -21, -17.5f) : 0;
            float jump = (st.clip == "Sighting" ? Pulse(LimbPhase(i), 4.5f, 7.6f, 9.4f, 12.5f) + Pulse(LimbPhase(i), 52, 54.5f, 59, 61.5f) : 0);
            hipsJoint.position += groundUp * (.09f * soar + .061f * jump);
            for (int j = 0; j < 2; j++)
            {
                var t = soles[j];
                var next = t.position;
                float height = next.y - home.y;
                float floorLevel = .007f;
                float lift = 0;
                if (dash)
                {
                    float r = ActionFrame(i);
                    // Separate toe-off and landing; the forward sole catches the dash first.
                    if (f < -10)
                    {
                        var plant = st.origin + st.face * (j == 0 ? new Vector3(-.28f, 0, .94f) : new Vector3(.332f, 0, .341f));
                        float weight = j == 0 ? Pulse(f, -16.4f, -15.2f, -13, -11.1f) : Pulse(f, -20, -18.3f, -13, -11.3f);
                        next += Flat(plant - next) * weight;
                    }

                    if (j == 0)
                    {
                        lift = Mathf.Max(lift, .084f * Pulse(f, -20.7f, -18.2f, -16.8f, -14.7f));
                        lift = Mathf.Max(lift, .083f * Pulse(r, 4.6f, 7.4f, 11, 14));
                    }
                    else
                    {
                        lift = Mathf.Max(lift, .073f * Pulse(r, 4.7f, 7, 12.6f, 16));
                        lift = Mathf.Max(lift, .081f * Pulse(r, 16, 21, 30, 32.77f));
                        if (f > -3.8f && f < 24)
                        {
                            float land = Pulse(r, 30, 33.3f, 51, 67);
                            var where = st.origin + st.face * new Vector3(.333f, 0, 1.48f);
                            next += Flat(where - next) * land;
                        }
                    }

                    if (f > 0 && j == 0)
                    {
                        lift = Mathf.Max(lift, .122f * Pulse(r, 38, 40.7f, 42.4f, 45.8f));
                        lift = Mathf.Max(lift, .077f * Pulse(r, 58, 61, 65, 69));
                    }
                }

                if (st.clip == "Gyro")
                {
                    var r = LimbPhase(i);
                    lift = Mathf.Max(lift, j == 0 ? .062f * Pulse(r, 8, 12, 18, 22) : .087f * Pulse(r, 18, 22, 41, 54));
                }

                if (st.clip == "Attack")
                {
                    float r = LimbPhase(i);
                    if (j == 1)
                    {
                        lift = Mathf.Max(lift, .070f * Pulse(r, 31.7f, 32.45f, 35.2f, 36.5f));
                        lift = Mathf.Max(lift, .074f * Pulse(r, 14, 17, 27, 31));
                        lift = Mathf.Max(lift, .103f * Pulse(r, 45, 51, 58, 63));
                    }
                    else
                        lift = Mathf.Max(lift, .076f * Pulse(r, 54, 57, 61, 65));
                }

                if (link)
                {
                    float t0 = outgoing == "Heavy" ? 6 : 4;
                    float t1 = st.kind == 1 ? gap - (st.hit - st.launch) - 6 : st.kind == 0 ? gap - 12 : gap - 11;
                    float u = Map(e, t0, t1, 0, 1);
                    // The support foot remains on the ground through the blade's follow-through.
                    if (outgoing == "Heavy" && j == 0)
                    {
                        lift = Mathf.Max(lift, .119f * Pulse(e, 5.7f, 8.1f, Mathf.Max(10, t1 - 2.7f), t1 + .7f));
                    }

                    if (outgoing == "Heavy" && j == 1 && st.clip == "Gyro")
                    {
                        lift = Mathf.Max(lift, .116f * Pulse(e, 8, 9.9f, t1 - 1, t1 + 2));
                    }

                    if (st.clip == "Gyro" && outgoing != "Heavy" && outgoing != "Attack")
                    {
                        // Stagger the weight shift into the reverse arc.
                        if (j == 1)
                            lift = Mathf.Max(lift, .086f * Pulse(e, 5, 8, t1 - 1, t1 + 2));
                        else
                            lift = Mathf.Max(lift, .074f * Pulse(e, 9, 12, t1, t1 + 4));
                    }

                    if (st.clip == "Attack" && outgoing != "Gyro")
                    {
                        // Collect the trailing foot before changing from the casting stance to a lunge.
                        if (j == 0)
                        {
                            var landing = st.origin + st.face * new Vector3(-.226f, 0, .37f);
                            next += Flat(landing - next) * Pulse(e, 7, 11, 16, 20);
                            lift = Mathf.Max(lift, .111f * Pulse(e, 4, 6, 11, 13.6f));
                        }
                        else
                        {
                            var rear = LandingOf(i - 1) + banks[i - 1].face * new Vector3(.331f, 0, -.23f);
                            next += Flat(rear - next) * Pulse(e, 2, 4, 7, 10);
                            lift = Mathf.Max(lift, .127f * Pulse(e, 6, 8.2f, 15, 19));
                        }
                    }

                    if (outgoing == "Gyro")
                    {
                        if (j == 1)
                            lift = Mathf.Max(lift, .105f * Pulse(e, 2, 4, t1 - 2, t1 + 1));
                        else if (st.clip == "Attack")
                        {
                            var where = banks[i - 1].origin + banks[i - 1].face * new Vector3(-.216f, 0, .561f);
                            next += Flat(where - next) * Pulse(e, 4, 6, t1 - 4, t1 + 2);
                            floorLevel = .011f;
                            float shift = Flat(where - (st.origin + st.face * new Vector3(-.221f, 0, .366f))).magnitude;
                            lift = Mathf.Max(lift, .118f * Pulse(e, 10, 12.2f, 18.2f, 20.6f) * Ramp(shift, .14f, .33f));
                        }
                        else
                            lift = Mathf.Max(lift, .052f * Pulse(e, 4.5f, 7.1f, t1 - 1, t1 + 2));
                    }

                    if (outgoing == "Attack")
                    {
                        if (j == 1)
                            lift = Mathf.Max(lift, .143f * Pulse(e, 6.5f, 9, t1 - 2, t1 + 1));
                        else
                            lift = Mathf.Max(lift, .088f * Pulse(e, 4, 6.8f, t1 - 4, t1));
                    }

                    if (outgoing == "Sighting")
                    {
                        lift = Mathf.Max(lift, (j == 1 ? .119f : .149f) * Pulse(u, 0, .21f, .82f, 1));
                    }
                }

                if (st.clip == "Sighting")
                    lift = Mathf.Max(lift, .092f * jump);
                if (doneTick > 0 && st.near)
                {
                    float back = ReturnAge(i);
                    if (st.clip == "Gyro")
                        lift = Mathf.Max(lift, .095f * Pulse(back, -1, 1, 3.9f, 6));
                    if (j == 1)
                        lift = Mathf.Max(lift, .079f * Pulse(back, 3, 5, 13, 16));
                    if (j == 0)
                        lift = Mathf.Max(lift, .089f * Pulse(back, 3.7f, 6.6f, 13.7f, 16.7f));
                }

                next.y = home.y + Mathf.Max(floorLevel, Mathf.Max(height, lift));
                StepTo(t, next);
            }
        }
    }
}

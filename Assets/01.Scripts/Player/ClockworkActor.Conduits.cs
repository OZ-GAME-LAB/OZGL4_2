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
        void Ladder(Vector3 a, Vector3 b, int count, float phaseValue, float power, Color color, float thickness = .018f)
        {
            var normal = Vector3.Cross(b - a, eye).normalized;
            for (int k = 0; k < count; k++)
            {
                float x = (k + .5f) / count;
                float accent = Mathf.Clamp01(1 - Mathf.Abs(x - phaseValue) * 2.18f);
                float v = power * (.13f + .87f * accent);
                Vector3 aa = Vector3.Lerp(a, b, (k + .05f) / count), bb = Vector3.Lerp(a, b, (k + .84f) / count);
                Rail(aa, bb, color, thickness, v);
                if (k % 2 == 0)
                    Rail(aa + normal * .017f, bb + normal * .017f, amber, .0105f, v * .63f);
            }
        }

        void Actuator(Transform hum, Transform fore, Transform wrist, float charge, float level, float snap)
        {
            Vector3 a = hum.position + eye * .105f, b = fore.position + eye * .074f, c = wrist.position + eye * .057f;
            Ladder(a, b, 4, 2f * charge, level, volt);
            Ladder(b, c, 4, 2f * charge - 1, level, ice);
            Jewel(Vector3.Lerp(b, c, .67f), amber, .083f, (.12f + snap) * level, .37f);
            Vector3 axis = (b - c).normalized;
            var tx = Vector3.ProjectOnPlane(fore.right, axis).normalized;
            var ty = Vector3.Cross(axis, tx);
            Lens(Vector3.Lerp(b, c, .28f) - eye * .064f, tx, ty, angleClock, Tau * .74f, .067f, .015f, volt, .62f * level, 13);
        }

        void WireUp(Vector3 basePt, Vector3 arm1, Vector3 arm2, Vector3 hand, float energy, float power, int mode)
        {
            var pts = path;
            pts[0] = basePt;
            pts[1] = Vector3.Lerp(basePt, arm1, .54f) - axisUp * .063f + axisBack * .049f;
            pts[2] = arm1 + eye * .104f;
            pts[3] = Vector3.Lerp(arm1, arm2, .57f) + eye * .102f;
            pts[4] = arm2 + eye * .079f;
            pts[5] = hand + eye * .06f;
            float fill = energy * 5;
            for (int i = 0; i < 5; i++)
            {
                float f = C(fill - i);
                if (f <= .004f)
                    continue;
                var start = pts[i];
                var end = Vector3.Lerp(start, pts[i + 1], f);
                var dx = Vector3.Cross(eye, end - start).normalized * .023f;
                float value = power * (.37f + .78f * C(1 - Mathf.Abs(i + .75f - fill) * .41f));
                Rail(start, end, lightBlue, .035f, value, .61f);
                Rail(start + dx, end + dx, amber, .012f, value * .82f);
                if (f < 1)
                    Jewel(end, ice, .148f, 1.2f * power, .62f);
            }
        }

        void Conduct(int style, float level, float charge, float lockValue, float flare)
        {
            var hand = bladeHand.position;
            var point = bladeHand.TransformPoint(edgeLocal);
            var line = (point - hand).normalized;
            var p = hand + line * .14f + eye * .035f;
            var tip = point + eye * .021f;
            float live = level * (style == 0 ? 1 : style == 2 ? .42f : .66f);
            float gain = live * (.1f + .27f * traveller + .60f * lockValue + .02f * flare);
            if (level < .01f)
                return;
            var b = Vector3.Lerp(p, tip, C((charge - .28f) * 1.57f));
            var e = Vector3.Cross(line, eye).normalized;
            Rail(p, tip, fluxBlue, .026f, gain * .87f);
            if ((b - p).sqrMagnitude > .001f)
            {
                Rail(p, b, ice, .020f, gain * 1.08f);
                Rail(p + e * .021f, b + e * .016f, hotWire, .012f, gain * .76f);
                Jewel(b, ice, .105f, gain, .74f);
            }

            if (style == 0)
            {
                var dir = Vector3.Cross(line, eye).normalized;
                var up = Vector3.Cross(line, dir);
                Lens(p, dir, up, angleClock, 4.4f, .111f, .020f, hotWire, gain, 12);
                Jewel(p, ice, .182f, live * (.34f + lockValue * .86f), .76f);
            }
        }

        void EnergyPath(Vector3 hub, int mode, float t, float level)
        {
            if (level < .035f || !Active || stroke < 0)
                return;
            var power = Mathf.Min(level, 1f);
            // Only one bright point travels toward the loading hand.
            float fill = C((t + .05f) * 1.14f);
            Vector3 origin = hub + eye * .058f;
            Vector3 joint = (mode == 0 ? rShoulder : lShoulder).position + eye * .115f;
            Vector3 elbow = (mode == 0 ? rElbow : lElbow).position + eye * .083f;
            Vector3 tip = (mode == 0 ? bladeHand : brace).position + eye * .059f;
            var pt = Vector3.Lerp(origin, joint, C(fill * 2.08f));
            pt = Vector3.Lerp(pt, elbow, C((fill - .48f) * 3.55f));
            pt = Vector3.Lerp(pt, tip, C((fill - .76f) * 4.17f));
            Jewel(pt, lightBlue, .251f, power * .61f, .65f);
            Jewel(pt, ice, .112f, power * 1.13f, .81f);
        }

        // Two thin bus bars follow the breastplate and split toward the bracers.
        void FaceLines(float t, float power, float ignition, int kind)
        {
            if (power < .03f)
                return;
            var rootUp = (neckJoint.position - midBody.position).normalized;
            var band = Vector3.ProjectOnPlane(rShoulder.position - lShoulder.position, rootUp).normalized;
            var side = Vector3.Cross(rootUp, band);
            var front = -side;
            var facing = Ramp(Vector3.Dot(front, eye), .06f, .41f);
            var origin = upperBody.position + front * .164f + rootUp * .008f;
            var bevel = origin - rootUp * .094f;
            float q = power * (.28f + ignition * .53f + surge * .61f);
            float light = facing * q;
            if (facing > .08f)
            {
                for (int j = -1; j <= 1; j += 2)
                {
                    var sidePoint = origin + band * (j * .077f) + rootUp * .052f;
                    var pin = sidePoint + band * (j * .08f);
                    Rail(bevel, sidePoint, volt, .024f, light * .78f);
                    Rail(sidePoint, pin, hotWire, .021f, light);
                    Rail(pin, pin + rootUp * .028f, ice, .022f, light);
                    var slide = Vector3.Lerp(bevel, sidePoint, C(t * 2));
                    Jewel(slide, lightBlue, .064f, light, .61f);
                }

                Jewel(origin, hotWire, .097f, light, .26f);
            }

            for (int j = 0; j < 2; j++)
            {
                Vector3 fore = (j == 0 ? rElbow : lElbow).position, palm = (j == 0 ? bladeHand : brace).position;
                var axis = (palm - fore).normalized;
                var rim = Vector3.ProjectOnPlane((j == 0 ? rElbow : lElbow).right, axis).normalized;
                var plane = Vector3.Cross(axis, rim);
                float gain = q * (kind == 0 && j == 1 ? .29f : kind == 2 && j == 0 ? .54f : .96f);
                var housing = Vector3.Lerp(fore, palm, .63f);
                Rim(housing, rim, plane, .054f, .066f, .017f, 0, Tau, true, 9);
                Rim(housing - axis * .047f, rim, plane, .066f, .073f, .011f, 0, Tau, false, 9);
                var off = Vector3.ProjectOnPlane(eye, axis).normalized * .074f;
                Rail(housing - axis * .06f + off, housing + axis * .059f + off, volt, .032f, gain);
                Jewel(housing + off, lightBlue, .131f, gain * .65f, .4f);
                Lens(housing - axis * .017f, rim, plane, angleClock + j, 5.16f, .071f, .019f, ice, gain, 14);
            }
        }

        // Condensing vapour. Store the release point once. Each puff loses speed and rises
        // independently of the wearer's later turns, with its own fine spray at the nozzle.
        readonly List<(Vector3 p, Vector3 v, Vector3 lateral, float born, int seed, float speed)> haze = new(56);
        void Purge(Vector3 tip, Vector3 direction, Vector3 support, float pressure, int seed)
        {
            if (pressure < .045f)
                return;
            var u = direction.normalized;
            var d = Vector3.ProjectOnPlane(support, u).normalized;
            if (d.sqrMagnitude < .01f)
                d = Vector3.Cross(u, Vector3.up).normalized;
            haze.Add((tip, u, d, steamAge - (nowTick - spray), seed * 79 + spray * 7, pressure));
        }

        void ExhaustClouds(Vector3 right, Vector3 up)
        {
            for (int k = haze.Count - 1; k >= 0; k--)
            {
                var q = haze[k];
                float ticks = steamAge - q.born;
                if (ticks < 0 || ticks > 37)
                {
                    haze.RemoveAt(k);
                    continue;
                }

                float force = q.speed;
                var tangent = Vector3.Cross(q.v, q.lateral);
                for (int j = 0; j < 7; j++)
                {
                    int key = q.seed + 37 * j;
                    float a = SoleRand(key), b = SoleRand(key + 1), c = SoleRand(key + 2), d = SoleRand(key + 3), s = SoleRand(key + 4);
                    float t = (ticks + .51f - c * 1.27f) / 60f;
                    float life = .164f + .189f * force + .106f * s;
                    float age = t / life;
                    if (t < 0 || age >= 1)
                        continue;
                    float size = (.010f + .019f * force + .085f * age + .070f * age * force) * (.72f + .57f * c);
                    float step = 1 - Mathf.Exp(-t * (12f - 4.8f * d));
                    float span = (.153f + .336f * force) * step * (.61f + .68f * a);
                    float wave = (.41f + age * 1.17f) * (.072f + .149f * force);
                    var w = q.lateral * ((b - .5f) * wave * step) + tangent * ((d - .5f) * wave * step);
                    var dir = q.v * span;
                    var x = q.p + dir + w + Vector3.up * (t * (.21f + .31f * b) + t * t * 1.34f);
                    x += size * (q.lateral * Mathf.Sin(a * 6.2832f + t * 18) + tangent * Mathf.Cos(a * 6.2832f + t * 13)) * (.19f + .25f * age);
                    float angle = (a - .5f) * 6.2832f + t * (b - .5f) * 8;
                    var ax = Mathf.Cos(angle) * right + Mathf.Sin(angle) * up;
                    var ay = Mathf.Cos(angle) * up - Mathf.Sin(angle) * right;
                    float hot = Mathf.Clamp01(.83f - .77f * age + .31f * (s - .41f));
                    float alpha = (.193f + .233f * force) * (1 - Mathf.SmoothStep(0, 1, age)) * (.64f + .39f * d);
                    var col = Color.Lerp(new Color(.276f, .313f, .351f), new Color(.855f, .86f, .837f), hot);
                    col.a = alpha;
                    DustSprite(x, ax * size, ay * size * .87f, col, j % 3 == 0 ? 6 : 7, .46f * b + t * .847f);
                }

                if (ticks < 5)
                {
                    float closeness = 1 - ticks / 5f;
                    var ve = Vector3.ProjectOnPlane(q.v, Vector3.Cross(right, up)).normalized;
                    var wy = Vector3.Cross(ve, Vector3.Cross(right, up));
                    var col = new Color(.86f, .825f, .744f, .30f * force * closeness);
                    DustSprite(q.p + q.v * (.042f + .017f * ticks), ve * (.079f + .019f * ticks) * force, wy * (.0195f + .008f * ticks), col, 6, .01f * ticks);
                }
            }
        }

        float SoleRand(int q)
        {
            unchecked
            {
                uint u = (uint)(q * 16241137 + 571133);
                u = (u ^ (u >> 15)) * 2246822519u;
                u ^= u >> 16;
                return (u & 65535) / 65535f;
            }
        }

        void DustSprite(Vector3 p, Vector3 dx, Vector3 dy, Color color, float kind, float age)
        {
            if (color.a < .003f)
                return;
            int o = dustPos.Count;
            dustPos.Add(p - dx - dy);
            dustPos.Add(p + dx - dy);
            dustPos.Add(p + dx + dy);
            dustPos.Add(p - dx + dy);
            for (int i = 0; i < 4; i++)
                dustCol.Add(color);
            dustTex.Add(new Vector4(-1, -1, kind, age));
            dustTex.Add(new Vector4(1, -1, kind, age));
            dustTex.Add(new Vector4(1, 1, kind, age));
            dustTex.Add(new Vector4(-1, 1, kind, age));
            dustIx.Add(o);
            dustIx.Add(o + 1);
            dustIx.Add(o + 2);
            dustIx.Add(o + 2);
            dustIx.Add(o + 3);
            dustIx.Add(o);
        }

        void PressurePorts(float energy, float flight)
        {
            if (!Active || driveIndex < 0)
                return;
            var st = banks[driveIndex];
            float t = nowTick - st.launch;
            bool last = doneTick > 0;
            float catchOpen = Pulse(t, -6, -2, 1, 5);
            // Puffs from the lower manifold, not smoke tracked to a screen coordinate.
            for (int j = 0; j < 2; j++)
            {
                var s = j == 0 ? -1 : 1;
                var nozzle = valvePorts[j];
                var vent = ventAxes[j];
                var dir = (vent + groundUp * .25f + axisL * s * .13f).normalized;
                // 한 번 지난 키에서는 높은 주사율에서도 분사를 반복하지 않는다.
                for (spray = Mathf.Max(Mathf.FloorToInt(lastTick) + 1, Mathf.FloorToInt(nowTick) - 5); spray <= nowTick; spray++)
                {
                    float release = spray - st.launch, h = spray - st.hit;
                    float drift = HitAge(driveIndex, h) - ReturnHead(driveIndex);
                    bool returnStroke = last && st.near && drift >= 0;
                    bool dash = st.clip == "Heavy" && h < 0;
                    if (dash && h >= -31 && h <= -28)
                        Purge(nozzle, dir, axisUp, .63f - .09f * (h + 31), 54 + j);
                    if (j == WorkingVent(driveIndex) && release >= 0 && release <= (st.kind == 2 ? 2 : 1))
                    {
                        float load = st.kind == 0 ? .77f : st.kind == 1 ? .67f : .61f;
                        Purge(nozzle, dir, axisUp, (load - .143f * release) * portLift[j], 72 + j);
                    }

                    // The pressure from a stopped stroke trips the other relief valve after the impulse
                    // jet has subsided. No new light flare. The cloud stays at its world release point.
                    float sinceImpact = driveIndex > 0 ? spray - banks[driveIndex - 1].hit : 50;
                    if (sinceImpact >= 1 && sinceImpact <= 4 && driveIndex > 0 && j != WorkingVent(driveIndex - 1))
                    {
                        var plume = (vent * .77f + axisL * (s * .15f) + Vector3.up * .54f).normalized;
                        Purge(nozzle, plume, axisUp, (1f - .111f * sinceImpact) * (.54f + .46f * portLift[j]), 122 + j);
                    }

                    if (last && h >= 8 && h <= 13)
                    {
                        float term = Pulse(h, 7, 8.6f, 10, 14) * (.38f + .62f * portLift[j]);
                        Purge(nozzle, (dir + groundUp * .61f).normalized, axisUp, (j == 0 ? .82f : .72f) * term, 83 + j);
                    }

                    if (returnStroke && drift >= 4 && drift < 6.25f)
                        Purge(nozzle, dir, axisUp, .57f, 97 + j);
                }

                // Preserve the blue and gold glow of the paired impulse nozzles.
                float burst = flywheelValue * Mathf.Max(flight, releaseTrail * .84f);
                if (burst > .027f)
                {
                    var flow = (vent * .68f - kt.forward * .49f + groundUp * (.09f * s - .046f)).normalized;
                    Vector3 point = nozzle + flow * (.102f + .485f * burst);
                    Rail(point, nozzle, fluxBlue, .059f, burst * 1.4f, .01f);
                    Rail(Vector3.Lerp(nozzle, point, .62f), nozzle, ice, .022f, burst, .02f);
                    Jewel(nozzle, ice, .148f, burst * 1.35f, .58f);
                    for (int m = 0; m < 4; m++)
                    {
                        float age = Mathf.Repeat((nowTick + 3.287f * m + .96f * s) / 8f, 1);
                        Vector3 q = Vector3.LerpUnclamped(nozzle, point, .3f + .94f * age) + axisUp * (.076f * Mathf.Sin((m + 1) * 3.9f) * age);
                        Rail(q + flow * .078f, q, hotWire, .012f, burst * .85f * (1 - age), .024f);
                    }
                }
            }

            // A small valve on the existing wrist band opens with the working arm, leaving
            // the hand, silhouette and skin of the weapon unmodified.
            int selected = st.kind == 0 || st.clip == "Sighting" ? 1 : 0;
            for (int j = 0; j < 2; j++)
            {
                var wrist = j == 1 ? bladeHand : brace;
                var elbow = j == 1 ? rElbow : lElbow;
                var u = (wrist.position - elbow.position).normalized;
                var v = Vector3.ProjectOnPlane(elbow.forward, u).normalized;
                var a0 = Vector3.Lerp(elbow.position, wrist.position, .53f) + v * .054f;
                float lift = j == selected ? catchOpen : 0;
                var a1 = a0 + v * (.018f + .019f * lift);
                if (energy > .02f)
                {
                    Drum(a0, v, u, .004f, .016f, .018f + .012f * lift, 0, 1, 8);
                    Drum(a1, v, u, .002f, .011f, .012f, 1, 2, 8);
                }

                if (j == selected)
                    for (spray = st.launch - 6; spray <= st.launch - 5; spray++)
                        if (Crossed(spray))
                            Purge(a1, (v * .76f - u * .54f + groundUp * .27f).normalized, axisL, .49f, 40 + driveIndex);
            }
        }
    }
}

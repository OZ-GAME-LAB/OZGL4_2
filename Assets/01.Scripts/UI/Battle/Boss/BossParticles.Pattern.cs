using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossParticles
    {
        internal static readonly Color Nectar = new(1.53f, 2.28f, .38f);
        internal static readonly Color Amber = new(2.55f, .74f, .12f);
        internal static readonly Color Cinder = new(3.1f, .28f, .037f);
        internal static readonly Color Glacier = new(.32f, 1.27f, 2.43f);
        internal static readonly Color Iris = new(1.45f, .65f, 2.36f);

        // Small, tilted patches of light graze a curved surface, leaving the centre clear.
        internal void Rime(Vector3 center, float radius, float gain, float time)
        {
            if (gain < .012f) return;
            var v = Vector3.up;
            for (int i = 0; i < 3; ++i)
            {
                float seed = i * 2.0944f;
                float angle = seed + .63f * time + .18f * Sin(seed + time * 1.29f);
                float lift = .23f * Sin(1.69f * time + seed);
                float shine = .69f + .26f * Cos(2.38f * time + seed);
                Color tint = Opacity(new Color(.31f, .85f, 1.28f), gain * shine);
                Vector3 Strip(float u, float y)
                {
                    float azimuth = angle + .94f * (u - .5f) + .079f * y;
                    float pitch = lift + .155f * (u - .5f) + .23f * y;
                    return center + (Radial(azimuth) * Cos(pitch) + v * Sin(pitch)) * radius;
                }

                var low = Strip(0, -1);
                var high = Strip(0, 1);
                const int steps = 12;
                for (int j = 1; j <= steps; ++j)
                {
                    float u = j / (float)steps;
                    float prior = (j - 1) / (float)steps;
                    var a = Strip(u, -1);
                    var b = Strip(u, 1);
                    Point(low, prior, -1, 30, seed, tint);
                    Point(high, prior, 1, 30, seed, tint);
                    Point(a, u, -1, 30, seed, tint);
                    Point(b, u, 1, 30, seed, tint);
                    Face();
                    low = a;
                    high = b;
                }
            }
        }

        internal void Opening(Vector3 center, float t, Color tint, float power)
        {
            if (t < 0 || t > 1) return;
            float w = (1 - t) * power;
            float outwards = 1 - (1 - t) * (1 - t);
            Flare(center, .39f + .45f * t, tint, w);
            for (int i = 0; i < 23; i++)
            {
                float k = i * 3.147f;
                var dir = (Radial(i * 2.4f) + Vector3.up * Rand(k + 1)).normalized;
                var p = center + dir * ((.17f + outwards * .95f) * (.38f + Rand(k) * .69f)) -
                    Vector3.up * (.43f * t * t);
                Ray(p, p - dir * (.05f + .15f * w), .008f + .026f * Rand(k - 8), Opacity(tint, w));
                if (i % 3 == 0)
                    Puff(p, .061f, Opacity(Color.Lerp(tint, Color.white, .37f), w), 20, k);
            }
        }

        static Vector3 Bend(Vector3 a, Vector3 b, Vector3 axis, float u, float lift, float phase)
        {
            float arch = Sin(PI * u);
            return Vector3.Lerp(a, b, u) + Vector3.up * (lift * arch) +
                axis * (arch * (.13f * Sin(phase + u * 6.5f) + .048f * Cos(phase - u * 12.1f)));
        }

        internal void Transfer(Vector3 start, Vector3 end, float t, Color tint, float gain, float lift = .43f)
        {
            if (gain <= .005f) return;
            var right = Vector3.Cross(Vector3.up, end - start).normalized;
            for (int line = 0; line < 2; line++)
            {
                Vector3 edge = default, prior = start;
                float phase = t * 2.05f + line * 3.74f;
                for (int j = 1; j <= 16; j++)
                {
                    float u = j / 16f;
                    var next = Bend(start, end, right, u, lift - line * .13f, phase);
                    Strand(prior, next, u - 1f / 16, u, ref edge, line == 0 ? .121f : .053f,
                        line + 16, Opacity(tint, gain * (.134f + .102f * Cos(14 * u - t * 8))));
                    prior = next;
                }
                for (int j = 0; j < 9; j++)
                {
                    float k = 10 + line * 13.2f + j * 1.11f;
                    float u = Repeat(t * (.58f + .38f * Rand(k)) + .13f * j, 1);
                    var p = Bend(start, end, right, u, lift - line * .13f, phase);
                    var q = Bend(start, end, right, Max(0, u - .074f), lift - line * .13f, phase);
                    float w = gain * Sin(PI * u);
                    Ray(q, p, .014f, Opacity(tint, .57f * w));
                    Puff(p, .043f + .046f * Rand(k + 9), Opacity(tint, w), 2, k);
                }
            }
            Flare(end, .26f + .04f * Sin(11 * t), tint, .57f * gain);
        }

        // A one-shot transfer goes from the broken object to the actual recipient.
        // Advancing the head of the trail makes the direction visible at combat zoom.
        internal void Reward(Vector3 source, Vector3 target, float age, Color tint, int slot)
        {
            float tip = InverseLerp(.038f, .624f, age);
            float tail = InverseLerp(.177f, .84f, age);
            if (tip <= tail) return;
            var across = Vector3.Cross(Vector3.up, target - source).normalized;
            Vector3 Path(float u) => Vector3.Lerp(source, target, u) +
                (Vector3.up * .78f + across * (slot % 2 == 1 ? .35f : -.35f)) * Sin(PI * u);
            var head = Path(tip);
            float glow = 1 - SmoothStep(0, 1, InverseLerp(.58f, .826f, age));
            var last = head;
            Vector3 edge = default;
            for (int j = 1; j <= 11; ++j)
            {
                float step = j / 11f;
                var current = Path(Lerp(tip, tail, step));
                WakeSegment(last, current, step - 1 / 11f, step, ref edge, .154f, slot, Opacity(tint, glow * .94f));
                last = current;
            }
            var pearl = Color.Lerp(tint, Color.white, .38f);
            Puff(head, .347f, Opacity(tint, glow * .63f), 2);
            Puff(head, .137f, Opacity(pearl, glow), 2);
        }

        internal void Fissure(Vector3 at, Quaternion yaw, float t, float gain)
        {
            for (int line = 0; line < 6; line++)
            {
                var d = yaw * Radial(line * 1.0472f);
                var side = Vector3.Cross(Vector3.up, d);
                var prior = at;
                prior.y = Ground(at) + .052f;
                for (int j = 1; j <= 7; j++)
                {
                    float k = line * 19.31f + j * 3.76f;
                    var p = at + d * (j * .34f) + side * ((Rand(k) - .5f) * .51f);
                    p.y = Ground(p) + .051f;
                    float w = (1 - j / 8f) * gain;
                    Ray(prior, p, .08f * w, new Color(.048f, .017f, .005f, .94f));
                    Ray(prior + Vector3.up * .006f, p + Vector3.up * .006f, .024f * w,
                        Opacity(Amber, (.59f + .26f * Sin(t * 6 - j)) * gain));
                    prior = p;
                }
            }
        }

        internal void Sweep(Vector3 center, Quaternion facing, float t, bool wing, float strength)
        {
            float enter = Ramp(.08f, .35f, t) * (1 - Ramp(.59f, .96f, t)) * strength;
            if (enter <= .002f) return;
            var side = facing * Vector3.right;
            var axis = facing * Vector3.forward;
            for (int arc = 0; arc < 4; arc++)
            {
                Vector3 edge = default, prior = default;
                for (int j = 0; j <= 17; j++)
                {
                    float f = j / 17f;
                    float a = -1.67f + t * 3.2f + f * 1.82f + arc * .18f;
                    float w = (wing ? 2.34f : 1.85f) + .17f * arc;
                    var p = center + side * (Sin(a) * w) + axis * ((1 - Cos(a)) * .79f)
                        + Vector3.up * (.25f + arc * .21f + .39f * Cos(a * 1.4f));
                    if (j > 0)
                        Strand(prior, p, f - 1f / 17, f, ref edge, arc == 1 ? .113f : .045f,
                            arc, Opacity(wing ? Glacier : Amber, enter * Sin(PI * f)));
                    prior = p;
                }
            }
        }

        internal void PyreMarker(Vector3 at, float t, int index, float gain)
        {
            at.y = Ground(at) + .043f;
            Pyre(at, .22f, t, index * 17.83f + 2, gain, .05f);
        }

        // Sample the arc analytically: consecutive fireballs can overlap in flight.
        // Sharing the claw's motion-history buffer would join them into one ribbon.
        internal Vector3 Fireball(Vector3 from, Vector3 to, Vector3 bend, float age, float gain)
        {
            Vector3 At(float t)
            {
                float u = Clamp01(t);
                return Vector3.Lerp(from, to, u * (.39f + .61f * u)) + bend * (4 * u * (1 - u));
            }
            var tip = At(age);
            if (age <= 0 || gain < .002f) return tip;
            Vector3 last = tip, edge = default;
            float end = Min(1, age);
            for (int i = 1; i <= 10; i++)
            {
                float f = i * .1f;
                var back = At(age - .49f * f);
                WakeSegment(last, back, f - .1f, f, ref edge, .32f - .11f * f, 5.3f,
                    Opacity(Amber, gain * (.93f - .56f * f) * Clamp01(end * 7)));
                last = back;
                if (age <= .49f * f) break;
            }
            return tip;
        }

        internal void Meteor(Vector3 p, float t, float k, float gain, Vector3 wake = default)
        {
            if (gain <= .004f) return;
            var eye = TowardEye(p);
            var x = camera.transform.right;
            var y = camera.transform.up;
            var trail = wake.sqrMagnitude > .001f ? wake.normalized : Vector3.up;
            var rise = Vector3.ProjectOnPlane(trail, eye);
            if (rise.sqrMagnitude > .001f) y = rise.normalized;
            var side = Vector3.Cross(y, eye);
            var drift = x * (.19f * Sin(3.7f * t + k));
            float size = k >= 3 ? .7f : 1;
            float length = wake.sqrMagnitude > .001f ? 1.49f : 1;
            Puff(p, .86f * size, Opacity(Cinder, gain * .51f), 2);
            if (litBed)
            {
                var axis = (y + drift).normalized;
                for (int i = -1; i <= 1; i++)
                {
                    var at = p + (side * (i * .164f) + axis * (.47f * length) - eye * .117f) * size;
                    Quad(at, side * ((i == 0 ? .66f : -.54f) * size), axis * ((i == 0 ? 1.22f : .87f) * size * length),
                        new Color(1.33f, .95f, i == 0 ? 1 : 0, gain * .91f), 13, Repeat(t * (28 + i * 3) + k * 18.71f + i * 12.2f, 64));
                }
                var flank = p + eye * (.18f * size) + axis * (.19f * size) + side * (.23f * Cos(4.3f * t + k) * size);
                Quad(flank, side * (.57f * size), axis * (.75f * length * size), new Color(.97f,.88f,0,.57f*gain), 13, Repeat(24*t + k*12.19f,64));
            }
            for (int i = 0; i < 16; i++)
            {
                float seed = i + k * 7f;
                float f = Repeat(t * (1.08f + .81f * Rand(seed)) + .17f * i, 1);
                var q = p + (Radial(seed * 2.4f) * (.33f + .11f * f) + trail * (.93f * f * length)) * size;
                Ray(q, q - y * (.124f * length), .013f + .013f * Rand(seed), Opacity(Amber, (1 - f) * gain));
            }
        }

        // A short fire front backed by the same two flipbooks as the furnace.
        internal void CinderBlast(Vector3 at, float age, int slot, float gain, bool landed)
        {
            float u = age / (landed ? .389f : .63f);
            if (u < 0 || u >= 1) return;
            var eye = TowardEye(at);
            var right = camera.transform.right;
            var sky = camera.transform.up;
            var up = Vector3.up;
            float ground = Ground(at) + .039f;
            float push = 1 - Exp(-14 * age);
            float flash = Exp(-21 * age);
            float strength = gain * (1 - SmoothStep(0, 1, u));
            float reach = (.215f + .73f * push) * Sqrt(gain);
            var warm = at + up * (landed ? .21f : .03f);
            var floorPoint = new Vector3(at.x, ground, at.z);
            Quad(floorPoint, Vector3.right * (1.6f * reach), Vector3.forward * (1.6f * reach),
                new Color(2.66f,.34f,.041f,.56f * strength), 2, slot);
            Puff(warm, 1.54f * reach, new Color(3.28f,.44f,.054f,.64f * strength), 2);
            // Roll the darker edge out before drawing the fire, keeping the centre legible on lava.
            for (int j = 0; j < 4; j++)
            {
                float k = j * 41.42f + slot * 15.24f + (landed ? 6 : 17);
                float spin = j * 1.57f + slot + .33f * Rand(k);
                float rise = u * (.38f + .49f * Rand(k + 6));
                float haze = Sin(PI * InverseLerp(.025f, 1, u));
                float size = reach * (.66f + .53f * u);
                var baseSmoke = warm + Radial(spin) * (reach * (.63f + .48f * u)) + up * rise;
                Quad(baseSmoke, right * size, sky * (size * (.81f + .37f * u)),
                    new Color(.17f,.055f,.023f, (landed ? .37f : .53f) * gain * haze), 14, k);
            }

            if (litBed)
            {
                for (int j = 0; j < 8; j++)
                {
                    float k = j * 14.42f + slot * 27.71f + (landed ? 3 : 13);
                    bool pillar = j < 2;
                    bool plume = j < 5;
                    float dt = age - (pillar ? 0 : Rand(k) * .06f);
                    if (dt < 0) continue;
                    float thrust = 1 - Exp(-16 * dt);
                    float flicker = 1 - SmoothStep(0, 1, InverseLerp(.18f, .67f + .31f * Rand(k + 2), u));
                    float spin = (j * 2.39996f + slot) + .32f * Rand(k + 1);
                    var dir = Radial(spin);
                    // Aerial fragments can travel down. Ground impacts fan out along the floor.
                    var drift = Vector3.ProjectOnPlane(dir, eye);
                    var aim = pillar ? sky + right * (j == 0 ? -.38f : .42f) :
                        drift * 1.51f + sky * (landed ? .78f : .01f + .74f * Rand(k + 11));
                    var axis = aim.normalized;
                    var side = Vector3.Cross(axis, eye).normalized;
                    float expansion = pillar ? .09f : .47f + .46f * Rand(k + 3);
                    var origin = warm + dir * (reach * expansion) + up * (pillar ? .22f * u :
                        (landed ? .06f : -.28f) * thrust);
                    origin.y = Max(ground + .04f, origin.y);
                    float size = (.31f + 1.31f * thrust) * gain * (.84f + .29f * Rand(k + 7));
                    float length = size * (pillar ? 1.24f : plume ? .87f : .77f);
                    float width = size * (pillar ? .71f : .78f);
                    float power = flicker * SmoothStep(0, 1, dt * 38 + .28f);
                    var tint = new Color(1.36f, 1.11f, pillar ? 1 : 0, (plume ? .94f : .78f) * power);
                    Quad(origin + axis * ((pillar ? .72f : .59f) * length), side * width, axis * length, tint, 13,
                        Repeat(64 * Rand(k + 9) + dt * (44 + 15 * Rand(k + 5)), 64));
                }
            }
            Puff(warm + eye * .45f, (.43f + .72f * push) * gain,
                new Color(5.4f,2.42f,.63f,1.1f * (flash + .21f * strength)), 2);

            for (int j = 0; j < 26; ++j)
            {
                float k = 1.014f * j + slot * 43.51f;
                float dt = age - .053f * Rand(k - 1);
                if (dt < 0) continue;
                float fade = 1 - SmoothStep(0, 1, InverseLerp(.15f, .58f + .42f * Rand(k + 3), u));
                var speed = (Radial(j * 2.39996f + slot) * (2.55f + 6.26f * Rand(k)) +
                    up * ((landed ? 1.86f : -1.54f) + 5.74f * Rand(k + 5))) * gain;
                var p = warm + speed * ((1 - Exp(-2.87f * dt)) * .3484f) - up * (4.94f * dt * dt);
                if (p.y < ground) continue;
                var trail = speed * Exp(-2.87f * dt) - up * (9.88f * dt);
                float hot = Exp(-6.2f * age);
                var color = new Color(3.78f, .55f + 1.76f * hot, .054f + .42f * hot, .88f * gain * fade);
                Ray(p, p - trail * (.017f + .036f * hot), .009f + .017f * Rand(k + 4), color);
                if (j % 4 == 0) Puff(p, .061f * gain, color, 2);
            }
        }

        // Only the surviving neighbours that actually took splash damage catch these sparks.
        internal void EmberSpray(Vector3 from, Vector3 target, float age, int seed)
        {
            for (int j = 0; j < 6; ++j)
            {
                float k = seed * 19f + j;
                float t = InverseLerp(.042f * Rand(k), .109f + .068f * Rand(k + 8), age);
                if (t <= 0 || t >= 1) continue;
                var axis = (target - from).normalized;
                var drift = Vector3.Cross(axis, Vector3.up).normalized;
                var spot = Vector3.Lerp(from, target, t) + Sin(PI * t) *
                    (drift * (.49f * Rand(k + 17) - .245f) + Vector3.up * (.14f + .39f * Rand(k + 12)));
                var tint = new Color(4.2f, 1.41f, .18f, Sin(PI * t));
                Ray(spot, spot - axis * (.14f + .19f * Rand(k + 4)), .011f + .016f * Rand(k + 3), tint);
                Puff(spot, .086f, tint, 2);
            }
            float catchFire = Sin(PI * InverseLerp(.07f, .306f, age));
            if (catchFire > 0)
                Puff(target + TowardEye(target) * .31f, .621f, Opacity(Amber, .61f * catchFire), 2);
        }

        internal void Shock(Vector3 at, float u, float radius, Color hue, float strength)
        {
            if (u < 0 || u >= 1 || strength <= 0) return;
            at.y = Ground(at) + .063f;
            float progress = 1 - (1 - u) * (1 - u);
            Quad(at, Vector3.right * radius, Vector3.forward * radius,
                Opacity(hue, strength * (1 - u)), 23, progress);
        }

        internal void Sanctuary(Vector3 at, float radius, float t, int slot, Color hue, float alpha)
        {
            at.y = Ground(at) + .057f;
            Quad(at, Vector3.right * radius, Vector3.forward * radius, Opacity(hue, alpha * .71f), 24, slot);
            for (int i = 0; i < 13; i++)
            {
                float k = slot * 19 + i * 2.17f;
                float f = Repeat(t * (.43f + .27f * Rand(k + 3)) + i * .077f, 1);
                var q = at + Radial(i * 2.417f + slot + f * 1.1f) * radius * (.51f + .4f * Rand(k));
                q += Vector3.up * ((.43f + .52f * Rand(k - 4)) * f);
                float power = alpha * Sin(f * PI);
                Puff(q, .052f, Opacity(hue, .58f * power), 2);
                Ray(q, q - Vector3.up * .067f, .02f, Opacity(hue, .7f * power));
            }
        }

        internal void Occult(Vector3 at, float t, float gain)
        {
            if (gain < .005f) return;
            float scale = Sqrt(gain);
            var x = camera.transform.right;
            var y = camera.transform.up;
            Puff(at, 1.946f * scale, new Color(.45f, .14f, .6f, gain * .87f), 22);
            for (int i = 0; i < 41; ++i)
            {
                float u = Repeat(t * .43f + i * .371f, 1);
                float a = i * 1.912f + 1.34f * u;
                var axis = x * Cos(a) + y * Sin(a);
                var p = at + axis * ((1.84f - .79f * u) * scale);
                var velocity = (x * -Sin(a) + y * Cos(a)) * .12f - axis * .064f;
                Ray(p, p - velocity, .012f + .011f * Rand(i), Opacity(i % 3 == 0 ? Iris : Amber, gain * u));
            }
        }

        // Kept in world space so the tail can turn away while its wake continues to dissipate.
        readonly Vector3[] arc = new Vector3[28];
        readonly float[] stamp = new float[28];
        int arcSize;

        internal void ResetWake() => arcSize = 0;

        void WakeSegment(Vector3 a, Vector3 b, float lo, float hi, ref Vector3 edge, float size, float k, Color tint)
        {
            if ((a - b).sqrMagnitude < .00001f) return;
            var w = Vector3.Cross(b - a, camera.transform.forward).normalized * size;
            if (edge.sqrMagnitude < .000001f) edge = w;
            if (Vector3.Dot(edge, w) < 0) w = -w;
            Point(a - edge, lo, -1, 26, k, tint);
            Point(a + edge, lo, 1, 26, k, tint);
            Point(b - w, hi, -1, 26, k, tint);
            Point(b + w, hi, 1, 26, k, tint);
            Face();
            edge = w;
        }

        internal void Wake(Vector3 p, float u, Color hue, float duration, float size, float strength)
        {
            if (strength < .002f) { ResetWake(); return; }
            if (arcSize == 0 || u - stamp[0] > .002f)
            {
                int last = Min(arcSize, arc.Length - 1);
                for (int i = last; i > 0; --i)
                {
                    arc[i] = arc[i - 1];
                    stamp[i] = stamp[i - 1];
                }
                arcSize = Min(arcSize + 1, arc.Length);
            }
            arc[0] = p;
            stamp[0] = u;
            Vector3 edge = default;
            for (int i = 1; i < arcSize; ++i)
            {
                float a = (u - stamp[i - 1]) / duration;
                float b = (u - stamp[i]) / duration;
                if (a >= 1) break;
                var tip = arc[i - 1];
                var end = arc[i];
                float speed = Clamp01((tip - end).magnitude / Max(.001f, (b - a) * 1.74f));
                float gain = speed * strength;
                WakeSegment(tip, end, a, b, ref edge, size * (.71f + b * .61f), 5.3f, Opacity(hue, gain));
                if (i % 3 == 1)
                    Puff(end, .83f * size, Opacity(hue, gain * .17f * (1 - a)), 2);
            }
        }

        internal void DrawIn(Vector3 p, Color color, float t, float power, float radius)
        {
            if (power < .006f) return;
            var up = Vector3.up;
            var front = TowardEye(p);
            var glow = p + front * Min(.35f, radius * .39f);
            Puff(glow, radius, Opacity(color, .57f * power), 2);
            Puff(glow, radius * .27f, Opacity(Color.Lerp(color, Color.white, .56f), .89f * power), 2);
            for (int j = 0; j < 22; ++j)
            {
                float k = j * 2.399963f;
                float life = Repeat(Rand(k) + t * (.81f + 1.12f * Rand(k + 1)), 1);
                var n = Radial(k + life * .93f);
                var dir = (n + up * (-.72f + 1.93f * Rand(k - 4))).normalized;
                var at = p + dir * (radius * (1 - life * life) * (1.06f + .59f * Rand(k + 2)));
                float w = Sin(PI * life) * power;
                Ray(at, at - (dir + Vector3.Cross(n, up) * .31f) * (radius * .35f * life), .017f + .023f * life, Opacity(color, w));
                if (j % 4 == 0) Puff(at, .08f, Opacity(color, w), 2);
            }
        }

        internal void Loam(Vector3 origin, Vector3 heading, float u, float size, Color tint, float intensity)
        {
            if (u < 0 || u > 1 || intensity <= .001f) return;
            var side = Vector3.Cross(Vector3.up, heading).normalized;
            for (int j = 0; j < 16; j++)
            {
                float k = j * 7.713f;
                float life = (u - Rand(k) * .153f) / (.61f + .23f * Rand(k - 1));
                if (life < 0 || life > 1) continue;
                float fade = intensity * (1 - life) * SmoothStep(0, 1, life * 8);
                float d = 1 - (1 - life) * (1 - life);
                var direction = side * ((j % 2 == 0 ? -1 : 1) * (.49f + Rand(k) * .73f))
                    + heading * (Rand(k + 4) * 1.66f - .48f);
                var p = origin + direction * ((.13f + d * 1.32f) * size);
                p.y = Ground(p) + (.16f + life * (.74f + Rand(k - 4) * .57f)) * size;
                Puff(p, (.33f + d * .8f) * (.69f + Rand(k + 6)) * size, Opacity(tint, fade), 27, k);
            }
        }

        // Transverse strips use a surface normal derived from the motion, so the
        // leading edge crosses the stage instead of tracking a target on screen.
        void Shear(Vector3 a, Vector3 b, Vector3 ha, Vector3 hb, float lo, float hi, float k, Color tint)
        {
            float seed = refract ? k : -k;
            Point(a-ha,lo,-1,31,seed,tint);
            Point(a+ha,lo,1,31,seed,tint);
            Point(b-hb,hi,-1,31,seed,tint);
            Point(b+hb,hi,1,31,seed,tint);
            Face();
        }

        static readonly Color Pearl = new(.87f, 1.54f, 1.93f);
        static readonly Color Silt = new(.39f,.32f,.28f);

        internal void WingDraft(Vector3 root, Vector3 wing, Vector3 heading, int side, float t, float draw, float snap)
        {
            if (draw < .002f) return;
            var up = Vector3.up;
            var across = (wing - root).normalized;
            var stream = (heading + up * (.27f - 1.05f * snap)).normalized;
            var edge = wing + up * .24f + heading * .37f;
            for (int j = 0; j < 3; j++)
            {
                float k = 6 + j * 3.12f + side;
                float u = Repeat(.78f*t + k*.24f, 1);
                float alpha = (.23f + snap * .56f) * draw * Sin(u*PI);
                Vector3 last = default, width = default;
                for(int i=0; i<=16; i++)
                {
                    float f = i / 16f;
                    float arc = Sin(f*PI);
                    var drift = stream * (.55f + snap * 1.3f + .32f * j) + up * (.78f - .39f * j);
                    var at = Vector3.Lerp(root, edge, f) + drift * arc * (1 - .76f*u)
                        + across * (f * .91f + .32f*u) + up * (.08f * Sin(f*8 + t*3 + k));
                    var half = (up * .37f + heading * .56f) * (.71f + arc*.48f);
                    if (i > 0) Shear(last, at, width, half, 2*f-1.125f, 2*f-1, k, Opacity(Pearl, alpha));
                    last=at; width=half;
                }
            }
            // Pull a few of the hot cinders inwards during lift.
            for (int i=0; i<15; i++)
            {
                float k = i*2.39f + side;
                float life = Repeat(t*(.88f+.41f*Rand(k))+Rand(k+2),1);
                var limb = Vector3.Lerp(root, wing, .16f+.84f*Rand(k-1));
                var delta = heading * (1+Rand(k-2)*1.42f) + up * (Rand(k+3)*1.66f-1.44f);
                var pos = limb + delta*(1-life) + across * Sin(PI*life);
                Ray(pos, pos + delta*(.073f+.056f*snap), .019f,
                    Opacity(i%3 == 0 ? Amber : Pearl, draw * Sin(PI*life)*.79f));
            }
        }

        // Curl a sheet of vapour off each palm. The lower end peels away
        // from the trailing edge and joins the gust at ground level.
        internal void Downstroke(Vector3 palm, Vector3 chest, Vector3 origin, Vector3 target,
            float stroke, float advance, float strength)
        {
            if (stroke <= 0 || stroke >= 1) return;
            var up = Vector3.up;
            var forward = Vector3.ProjectOnPlane(target-origin,up).normalized;
            var side = Vector3.Cross(up,forward);
            float sign = Vector3.Dot(side,palm-chest) < 0 ? -1 : 1;
            var flank = side * sign;
            float weight = strength * Sin(PI*stroke);
            float reach = SmoothStep(0,1,stroke*2.12f);
            var basePoint = Vector3.Lerp(origin,target,advance*.73f) + flank*((2.33f + .52f*advance)*strength);
            basePoint.y = Ground(basePoint) + .74f;
            for (int j=0; j<3; j++)
            {
                var head = Vector3.Lerp(chest, palm, .77f + .18f*j) + forward*(.36f + .23f*j);
                var toe = basePoint + flank*(.48f*j-.19f) - forward*(j*.63f);
                var control = head + (flank*(1.38f+.29f*j) + forward*(1.63f+.66f*advance) - up*.89f)*strength;
                Vector3 last=default, width=default;
                float k = j*5.13f + sign + 3.21f;
                for(int i=0; i<=24; i++)
                {
                    float u=i/24f, f=u*reach, m=1-f;
                    var p = head*(m*m)+control*(2*m*f)+toe*(f*f);
                    p += flank * (.13f*Sin(7*f+stroke*5+k));
                    var tangent = (control-head)*m + (toe-control)*f;
                    var half = Vector3.Cross(camera.transform.forward,tangent).normalized;
                    if (Vector3.Dot(half,width)<0) half=-half;
                    half *= (.44f+.65f*Sin(PI*u))*(1-.22f*j);
                    if(i>0) Shear(last,p,width,half,2*u-1-1/12f,2*u-1,k,
                        Opacity(j==0 ? Pearl : new Color(.53f,.84f,1.29f), weight*(.66f-.13f*j)));
                    last=p;
                    width=half;
                }
            }
        }

        internal void Gale(Vector3 origin, Vector3 target, float travel, float power, float span)
        {
            if (power < .004f) return;
            var up = Vector3.up;
            var delta = Vector3.ProjectOnPlane(target-origin, up);
            var dir = delta.normalized;
            var side = Vector3.Cross(up,dir);
            float low = SmoothStep(0, 1, travel*1.38f);
            float spread = (2.36f + 1.58f*travel)*span;
            var front = origin + delta*travel;
            front.y = Ground(front)+Lerp(2.26f,.77f,low);

            // Bowed compression front, lower trailing fold and two rolling wingtips.
            for (int j = 0; j < 4; j++)
            {
                bool tip = j >= 2;
                float sign = j==2 ? -1 : 1;
                float gain = power * (j==0 ? 1.23f : j==1 ? .62f : .67f);
                Vector3 prev=default, extent=default;
                for(int i=0;i<=36;i++)
                {
                    float x = (i-18)/18f;
                    float phase = x*3.05f + travel*4.45f + sign*.51f;
                    float reach = tip ? sign*(.66f + .22f*Cos(phase) + .13f*x) : x;
                    float wake = tip ? 1.85f - x*1.97f : reach*reach*(1.85f + travel*.71f) + .84f*j;
                    float y = tip ? .73f*Sin(phase) + .41f - .35f*x :
                        reach*reach*1.19f - .39f*j + .13f*Sin(phase*1.79f);
                    var pos = front + side*(reach*spread) - dir*wake + up*y;
                    var normal = tip ? up*Cos(phase) + side*(sign*Sin(phase)) :
                        dir + side*(reach*.66f) - up*(.41f + .27f*j);
                    // Let the lip roll up rather than disappearing edge-on on the near side.
                    var tangent = side * spread - dir * (x * (3.7f + 1.42f*travel)) + up * (2.38f*x);
                    var width = Vector3.Cross(camera.transform.forward, tangent).normalized;
                    if (Vector3.Dot(width, dir) < 0) width = -width;
                    var half = tip ? normal * .69f : Vector3.Lerp(normal,width,.77f) * (1.46f - j*.42f);
                    if(i>0) Shear(prev,pos,extent,half,x-1/18f,x,1.82f+j*7.53f,
                        Opacity(j==0 ? Pearl : new Color(.39f,.91f,1.43f),gain));
                    prev=pos; extent=half;
                }
            }
            for(int i=0; i<54; i++)
            {
                float k=i*2.3999f;
                float x=Rand(k)*2-1;
                float f=travel-.59f*Rand(k-4)-x*x*.19f;
                if(f<=0) continue;
                float lift = Min(1,f*4)*power;
                var p = origin + delta*f + side*x*spread;
                float eddy = k + f*5;
                p.y=Ground(p)+.17f+Abs(x)*.39f;
                if (i%2==0)
                {
                    Puff(p, .59f+Rand(k+1)*.85f, Opacity(Silt,lift*.81f),27,k);
                }
                var wind = dir + side*(.36f*x) + up*(.31f*Cos(eddy));
                p += (up*(.87f+Sin(eddy)*.73f) + side*.33f*Cos(eddy))*(.3f+.83f*Rand(k+7));
                Ray(p, p-wind*(.19f+Rand(k-2)*.7f), .012f+.017f*Rand(k+5),
                    Opacity(i%3==1 ? Pearl : new Color(3.73f,.97f,.14f), lift*(.31f+.71f*Rand(k-1))));
                if (i%4 == 0) Puff(p,.081f,Opacity(Amber,lift*.73f),2);
            }
        }
    }
}

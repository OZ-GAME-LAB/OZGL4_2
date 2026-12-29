using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace GameLab.UI
{
    internal sealed partial class BossMatter
    {
        internal void Meteor(Vector3 at, float seed, float gain, float radius = .338f)
        {
            if (gain < .006f) return;
            radius *= Sqrt(gain);
            var rotation = Quaternion.Euler(41 * now + seed * 97, now * 68 + seed * 32, 28 * now);
            Orb(at, radius, rotation, Surface.Magma, new Color(.12f,.041f,.013f,1.32f), seed, 10);
            for (int j = 0; j < 9; j++)
            {
                float k = j * 2.4f + seed * 3.6f;
                var axis = Radial(k);
                var n = rotation * Unit(axis + up * (2.71f * Noise(k) - 1.35f), up);
                var tangent = rotation * Radial(k + PI * .5f);
                var start = at + n * (radius * .91f);
                float w = radius * (.19f + .18f * Noise(k + 7));
                Carve(start - tangent * w, start + n * (1.5f * w), start + tangent * w,
                    Cross(tangent, n), w, w * .71f, Surface.Stone, k, new Color(.082f,.023f,.01f,.61f), 3);
            }
        }

        internal void Singularity(Vector3 at, int remaining, float gain, Vector3 xAxis, float pull)
        {
            if (gain <= .006f) return;
            float s = Sqrt(gain) * (.97f + .026f * Sin(now * 3.86f));
            var x = xAxis.normalized;
            var z = Cross(x, up);
            var y = Unit(z - up * .38f, forward);
            var n = Cross(x, y);
            var spin = Quaternion.AngleAxis(-18, z);
            x = spin * x;
            y = spin * y;
            n = spin * n;
            var star = new Color(.023f, .006f, .042f, .76f + remaining * .18f);
            Orb(at, s, Quaternion.Euler(9, -17 * now, 24), Surface.Eclipse, star, 2, 18);
            for (int arc = 0; arc < 4; arc++)
            {
                float seed = arc * 3.76f;
                float radius = (1.12f + arc * .128f) * s;
                float shade = .81f + .19f * Sin(now * 2 + seed);
                var glow = arc % 2 == 0 ? new Color(1.42f,.31f,.038f,shade) : new Color(.38f,.084f,.72f,shade);
                var axis = n;
                const int steps = 29;
                for (int j = 0; j <= steps; j++)
                {
                    float f = j / (float)steps;
                    float a = (2.47f + .37f * arc) * now + pull * 4.2f + seed - f * (PI * 1.43f);
                    var outward = x * Cos(a) + y * Sin(a);
                    var tangent = x * Sin(a) - y * Cos(a);
                    float width = s * (.021f + arc * .003f) * Sin(PI * f);
                    var p = at + outward * (radius + Sin(3 * a + seed) * .055f * s) + n * (Cos(a * 2 + seed) * s * .137f);
                    Section(p, tangent, ref axis, width * .74f, width * 1.28f, f, Surface.Vein, seed, glow);
                }
            }
            for (int i = 0; i < 22; i++)
            {
                float seed = 2.4f * i;
                float a = seed + now * (1.46f + .46f * Noise(seed)) + pull * 3;
                var outward = x * Cos(a) + y * Sin(a);
                var travel = x * -Sin(a) + y * Cos(a);
                var p = at + s * (outward * (1.26f + .59f * Noise(seed)) + n * (.31f * Sin(a * 4 + seed)));
                float size = s * (.039f + .066f * Noise(seed + 3));
                var tilt = Quaternion.AngleAxis(164 * now + i * 36, outward) * n;
                Carve(p - travel * size, p + tilt * size, p + travel * size, outward, size * .74f,
                    size * .56f, Surface.Stone, seed, new Color(.074f, .027f, .18f, .34f), 3);
            }
            // Satellites show the player's remaining mana before the turn advances.
            for (int i = 0; i < remaining; i++)
            {
                float a = now * 1.26f + i * (2 * PI / 3) + pull * 2;
                var p = at + s * (x * Cos(a) + (up * .87f + z * .49f) * Sin(a)) * 1.47f;
                var normal = Unit(p - at, up);
                var tangent = x * -Sin(a) + (up * .87f + z * .49f) * Cos(a);
                var dye = new Color(.14f,.33f,.79f,1.49f);
                Carve(p - normal * (.17f * s), p + normal * .047f, p + normal * (.19f * s), tangent,
                    .108f * s, .079f * s, Surface.Scale, i * 3, dye, 4);
                var tail = p - tangent * (.49f * s) - normal * (.12f * s);
                Strand(p, p - tangent * (.23f * s), tail, .022f * s, new Color(.45f,.95f,2.52f,1.1f), i);
            }
        }

        internal void AmberFlecks(Vector3 at, float radius, float gain)
        {
            if (gain < .02f) return;
            for (int j = 0; j < 9; j++)
            {
                float k = j * 2.39996f;
                float f = Repeat(now * .86f + Noise(k), 1);
                float angle = k + f * .96f;
                var radial = Radial(angle);
                var side = Cross(radial, up);
                var offset = radial * (.74f + .34f * Noise(k + 1)) + up * (f * 1.53f - 1.14f);
                var p = at + offset * radius;
                float w = (.027f + .042f * Noise(k + 2)) * gain * Max(0, Sin(f * PI));
                var tail = p - (up + side * .72f) * (w * 3.71f);
                Carve(p, p + radial * w, tail, side, w * .63f, w * .49f, Surface.Vein, k, Resin(gain), 4);
            }
        }
    }
}

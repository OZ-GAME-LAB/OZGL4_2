using System.Collections.Generic;
using OZGL4.Monsters;
using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace GameLab.UI
{
    internal sealed partial class BossMatter
    {
        readonly struct Burst
        {
            internal readonly Vector3 start;
            internal readonly float time, floor, force;
            internal readonly Surface kind;

            internal Burst(Vector3 origin, float level, float moment, float speed, Surface surface)
            {
                start = origin;
                time = moment;
                floor = level;
                force = speed;
                kind = surface;
            }
        }

        readonly List<Burst> bursts = new(10);

        internal void Break(Vector3 from, BossMove move, float force = 1)
        {
            var surface = move switch
            {
                BossMove.Rain => Surface.Magma,
                BossMove.Mirror or BossMove.Eclipse => Surface.Mirror,
                BossMove.Wing => Surface.Scale,
                BossMove.Sap or BossMove.Grove or BossMove.Fog or BossMove.Drain => Surface.Leaf,
                BossMove.Bark or BossMove.Roots or BossMove.Pitch => Surface.Wood,
                _ => Surface.Stone
            };
            if (bursts.Count >= 10) bursts.RemoveAt(0);
            bursts.Add(new Burst(from, Ground(from).y, now, force, surface));
        }

        void Drift()
        {
            for (int id = bursts.Count - 1; id >= 0; id--)
            {
                var b = bursts[id];
                float age = now - b.time;
                if (age > 1.32f || age < 0)
                {
                    bursts.RemoveAt(id);
                    continue;
                }
                bool frost = b.kind == Surface.Scale;
                bool leaf = b.kind == Surface.Leaf;
                bool rock = b.kind is Surface.Stone or Surface.Magma;
                for (int i = 0; i < (frost ? 9 : 14); i++)
                {
                    float k = i * 35.16f + b.start.x * 3;
                    float u = age - .06f * Noise(k);
                    if (u <= 0) continue;
                    float v = u / ((frost ? .39f : .71f) + (frost ? .16f : .57f) * Noise(k + 3));
                    if (v > 1) continue;
                    float radius = (.052f + .115f * Noise(k + 1.9f)) * b.force;
                    float width = radius * (frost ? .42f : 1) * (1 - SmoothStep(0, 1, InverseLerp(.59f, 1, v)));
                    if (width < .011f) continue;
                    float size = width * (rock ? 1.42f : 2.1f);
                    var spin = Radial(i * 2.39996f);
                    float depth = rock ? .84f : leaf ? .19f : .46f;
                    float vertical = (.36f + 3.7f * Noise(k + 1)) * b.force;
                    float gravity = leaf ? 5.36f : 15.3f;
                    float height = Max(0, b.start.y - b.floor - radius * depth);
                    float speed = Sqrt(vertical * vertical + 2 * gravity * height);
                    float flight = (vertical + speed) / gravity;
                    float air = Min(u, flight);
                    // One damped rebound. Leaves have no restitution and stop drifting on contact.
                    float rebound = leaf ? 0 : Min(1.84f, speed * (rock ? .24f : .32f));
                    float bounce = Clamp(u - flight, 0, 2 * rebound / gravity);
                    float drift = air * (1 - .31f * air) + bounce * .27f;
                    var p = b.start + spin * ((.84f + 2.51f * Noise(k + 6)) * b.force * drift);
                    if (leaf) p += Radial(k + 7 * air) * (.57f * air);
                    float y = height + (vertical - .5f * gravity * air) * air +
                        (rebound - .5f * gravity * bounce) * bounce;
                    var axis = Quaternion.AngleAxis((131 + 340 * Noise(k + 2)) * (air + .63f * bounce) + k, spin) * up;
                    var flat = Cross(up, spin);
                    if (Dot(axis, flat) < 0) flat = -flat;
                    axis = Unit(Vector3.Lerp(flat, axis, SmoothStep(0, 1, y / size)), flat);
                    p.y = Ground(p).y + width * depth + Max(0, y);
                    var dye = b.kind switch
                    {
                        Surface.Magma => new Color(.115f,.028f,.012f,1.62f * (1 - SmoothStep(0, 1, v))),
                        Surface.Wood => Bark(k, 1 - v),
                        Surface.Leaf => Moss(k),
                        Surface.Mirror => new Color(.19f,.071f,.39f,1 - v),
                        Surface.Scale => new Color(.083f,.24f,.51f,1 - v),
                        _ => new Color(.093f,.032f,.015f,1.74f * (1 - v))
                    };
                    Carve(p - axis * size, p + spin * width, p + axis * size, spin, width,
                        width * depth, b.kind, k, dye, 3);
                }
            }
        }

        internal void Spall(Vector3 at, float age, bool fire, float size)
        {
            if (age >= .84f) return;
            for (int i = 0; i < 13; i++)
            {
                float k = i * 2.39996f;
                float u = age - Noise(k) * .125f;
                if (u < 0 || u >= .71f) continue;
                float w = size * SmoothStep(0, 1, u * 9.4f) * (1 - SmoothStep(0, 1, InverseLerp(.25f,.71f,u)));
                var dir = Radial(k);
                var baseAt = Ground(at + dir * ((.62f + .9f * Noise(k + 3)) * size)) - up * .09f;
                var tip = baseAt + (dir * .53f + up * (.28f + .67f * Noise(k + 7))) * w;
                var dye = new Color(.10f,.052f,.028f,fire ? 1.68f : .43f);
                Carve(baseAt - dir * .19f, baseAt + up * (.46f * w), tip, Radial(k + PI * .5f),
                    .35f * w, .296f * w, Surface.Stone, k, dye, 4);
            }
        }

        internal void Talons(Vector3 at, Quaternion yaw, float phase, bool wing, float power)
        {
            float w = Sin(PI * InverseLerp(.11f, .92f, phase)) * power;
            if (w < .007f) return;
            var side = yaw * right;
            var ahead = yaw * forward;
            for (int i = -1; i <= 1; i++)
            {
                var center = at + up * (.94f + .28f * i) + side * (.23f * i);
                var axis = up;
                var dye = wing ? new Color(.059f,.39f,.8f,w) : new Color(1.16f,.26f,.052f,w);
                for (int j = 0; j <= 14; j++)
                {
                    float f = j / 14f;
                    float a = phase * 4.37f - 1.24f - (1 - f) * 2.19f + i * .081f;
                    var n = side * Sin(a) + ahead * Cos(a);
                    var p = center + n * (wing ? 1.92f : 1.54f) - ahead * 1.12f + up * (.41f * Sin(2.1f * a));
                    var tangent = side * Cos(a) - ahead * Sin(a) + up * (.5f * Cos(2.1f * a));
                    float span = Sin(f * PI) * (.064f + .051f * f) * w;
                    Section(p, tangent, ref axis, span, span * .39f, f, wing ? Surface.Scale : Surface.Vein, i, dye);
                }
            }
        }
    }
}

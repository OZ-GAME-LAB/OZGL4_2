using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossParticles
    {
        static readonly int CanopyCenter = Shader.PropertyToID("_Canopy");

        internal void CanopyMist(Vector3 chest, float t, float cleared, float gain)
        {
            if (!material || gain < .003f || cleared >= 1) return;
            var center = chest + Vector3.up * (-.32f + .1f * Sin(t * 1.28f) + cleared * .41f);
            material.SetVector(CanopyCenter, new Vector4(center.x, center.y, center.z, 1.34f * gain));
            var lens = camera.transform;
            float depth = Vector3.Dot(center - lens.position, lens.forward);
            if (depth < camera.nearClipPlane) return;
            float radius = 3.55f + cleared * .76f;
            float near = Min(radius, depth - camera.nearClipPlane - .02f);
            var face = camera.orthographic ? center - lens.forward * near
                : Vector3.Lerp(center, lens.position, near / depth);
            Quad(face, lens.right * radius, lens.up * radius, Color.white, 25, cleared);
            Hush(chest - Vector3.up * 1.43f, t * .83f, .48f * (1 - cleared) * gain, true);
            float gust = SmoothStep(0, 1, cleared);
            for (int j = 0; j < 36; ++j)
            {
                float k = j * 2.39996f;
                float life = Repeat(Rand(k + 3) + t * (.23f + Rand(k) * .26f), 1);
                float twist = k + life * 1.62f + gust * 1.74f;
                var n = Radial(twist);
                var p = chest + n * (1.31f + 1.16f * Rand(k + 1) + 1.86f * gust);
                p.y += (3.34f + gust * 2.07f) * life - 1.83f + .12f * Sin(t * 4 + k);
                float fade = Sin(life * PI) * (1 - cleared) * gain;
                var color = Color.Lerp(new Color(.113f,.713f,.754f), Nectar, gust + .19f * Rand(k));
                if (j % 3 == 0)
                    Puff(p, .633f + life * .53f, new Color(.057f,.302f,.337f,.41f * fade), 27, k);
                Puff(p, .239f, Opacity(color,.281f * fade), 2);
                Ray(p, p - (Vector3.Cross(Vector3.up,n) + Vector3.up * .74f) * (.042f + .134f * gust),
                    .021f, Opacity(color,.92f * fade));
            }
        }

        internal void ArcLight(Vector3 start, Vector3 target, float t, float gain)
        {
            if (gain < .004f || (target - start).sqrMagnitude < .012f) return;
            var axis = (target - start).normalized;
            var view = camera.orthographic ? -camera.transform.forward : camera.transform.position - start;
            var span = Vector3.Cross(view, axis).normalized;
            if (span.sqrMagnitude < .01f) span = camera.transform.right;
            for (int j = 0; j < 2; j++)
            {
                var width = Quaternion.AngleAxis(j == 0 ? 0 : 52, axis) * span;
                var dye = new Color(.82f, .44f, 1.68f, gain * (j == 0 ? .8f : .52f));
                const int cuts = 12;
                for (int i = 0; i <= cuts; i++)
                {
                    float f = i / (float)cuts;
                    float pulse = Sin(f * 14 - t * 22 + j);
                    var p = Vector3.Lerp(start, target, f);
                    var radius = width * (.19f + .54f * SmoothStep(0, 1, f * 4.8f) + .23f * f + pulse * .076f);
                    int n = points.Count;
                    Point(p - radius, f, -1, 29, j * 2.4f, dye);
                    Point(p + radius, f, 1, 29, j * 2.4f, dye);
                    if (i == 0) continue;
                    indices.Add(n - 2); indices.Add(n - 1); indices.Add(n);
                    indices.Add(n - 1); indices.Add(n + 1); indices.Add(n);
                }
            }
            var side = Vector3.Cross(axis, Vector3.up).normalized;
            var rise = Vector3.Cross(axis, side);
            for (int j = 0; j < 29; j++)
            {
                float k = j * 2.39996f;
                float f = Repeat(2.6f * t + j / 29f, 1);
                var center = Vector3.Lerp(start, target, f);
                var heat = gain * Sin(f * PI);
                var n = side * Cos(k) + rise * Sin(k);
                Puff(center, .47f + .23f * Rand(k), Opacity(Iris, .208f * heat), 2);
                var p = center + n * (.21f + .46f * Rand(k)) * Min(1, f * 5);
                if (j % 3 == 0) Puff(p, .47f, new Color(.56f,.071f,.98f, .464f * heat), 27, k);
                Ray(p, p - axis * (.19f + .54f * Rand(k + 4)), .021f, Opacity(j % 3 == 1 ? Cinder : Iris, .69f * heat));
            }
        }

        internal void Kindling(Vector3 at, float t, float gain)
        {
            Puff(at, .83f, Opacity(Cinder, .78f * gain), 2);
            for (int j = 0; j < 22; j++)
            {
                float k = j * 2.39996f;
                float u = Repeat(j * .17f + t * (.73f + .82f * Rand(k)), 1);
                var drift = Radial(k + u * .87f) * (.32f + u * .23f);
                var p = at + drift + Vector3.up * (u * .78f);
                Ray(p, p - (drift + Vector3.up) * .087f, .022f, Opacity(Amber, Sin(PI * u) * gain));
            }
        }

        internal void Offering(Vector3 p, float t, Color tint, bool fire, float gain)
        {
            if (fire) Meteor(p, t, 7, gain * .53f);
            else Puff(p, .37f, Opacity(tint, .41f * gain), 2);
        }

        internal void Comet(Vector3 p, Vector3 velocity, float t, Color hue, float size, int seed)
        {
            if (size < .002f || velocity.sqrMagnitude < .0001f) return;
            var axis = velocity.normalized;
            var x = Vector3.Cross(axis, Mathf.Abs(axis.y) > .95f ? Vector3.forward : Vector3.up).normalized;
            var y = Vector3.Cross(x, axis);
            Puff(p, .73f * size, Opacity(hue, .49f * size), 2);
            for (int i = 0; i < 13; i++)
            {
                float k = i * 2.39996f + seed;
                float u = Repeat(t * (2.1f + Rand(k)) + Rand(k + 3), 1);
                float a = k + 2.31f * u;
                var n = x * Cos(a) + y * Sin(a);
                var mote = p - axis * (u * (1.22f + .49f * Rand(k + 4)) * size)
                    + n * ((.14f + Rand(k + 7) * .27f) * size * (1 - .65f * u));
                Ray(mote, mote - axis * .19f, .029f * size, Opacity(hue, size * (1 - u)));
                if (i % 3 == 0) Puff(mote, .217f * size, Opacity(hue, .31f * (1 - u) * size), 2);
            }
        }

        // A convex sliver of the environment, suspended between the attack and the dragon.
        // The surface stays in the arena as the camera moves. Only its highlights slide.
        internal void MirrorWings(Vector3 center, Vector3 normal, float t, float gain,
            float open, float release, float flash)
        {
            var right = Vector3.Cross(Vector3.up, normal).normalized;
            var high = Vector3.Cross(normal, right);
            float breath = Sin(t * 2.27f);
            float span = (.78f + .22f * gain) * (1 - .085f * open + .063f * flash);
            var state = new Color(open, flash, release, gain * (1 - release));
            const int cols = 10, rows = 18;
            for (int j = 0; j <= rows; ++j)
            {
                float y = 2f * j / rows - 1;
                for (int i = 0; i <= cols; ++i)
                {
                    float x = 2f * i / cols - 1;
                    float yaw = x * (.897f + .037f * breath);
                    float arc = .53f * y * y + .07f * y;
                    var p = center + (right * (1.17f * Sin(yaw) + arc) +
                        high * (1.34f * y - .153f * x) + Vector3.up * (.077f * breath) +
                        normal * (.91f * (Cos(yaw) - 1) - .388f * y * y)) * span;
                    int n = points.Count;
                    Point(p, x, y, 28, refract ? 1 : -1, state);
                    if (i == 0 || j == 0) continue;
                    int a = n - cols - 2;
                    indices.Add(a); indices.Add(a + 1); indices.Add(n - 1);
                    indices.Add(a + 1); indices.Add(n); indices.Add(n - 1);
                }
            }
            if (flash > .004f)
                Puff(center, .49f, Opacity(Color.Lerp(Iris, Amber, open), .71f * flash * gain), 2);
            if (release <= 0 || release >= 1) return;
            for (int i = 0; i < 11; ++i)
            {
                float a = i * 2.39996f;
                var n = right * Cos(a) + high * Sin(a);
                float v = Sqrt(release);
                var spot = center + n * (.27f + v * (.34f + .68f * Rand(i))) -
                    Vector3.up * (release * release * .53f);
                var swing = n * Cos(a + v * 4.2f) + normal * Sin(a + v * 4.2f);
                float size = (.034f + .097f * Rand(i + 11)) * (1 - release);
                var hue = Color.Lerp(new Color(1.52f,.86f,.33f), Color.white, Rand(i + 19));
                Ray(spot, spot + swing * size, size * .34f, Opacity(hue, gain * (1 - release)));
            }
        }

        internal void Ricochet(Vector3 from, Vector3 target, float age)
        {
            float lead = InverseLerp(.017f, .232f, age);
            float tail = InverseLerp(.078f, .305f, age);
            float strength = 1 - SmoothStep(0, 1, InverseLerp(.183f, .344f, age));
            var color = new Color(1.68f, 1.37f, 2.76f, strength);
            Vector3 Path(float u) => Vector3.Lerp(from, target, u) + Vector3.up * (.22f * Sin(PI * u));
            Vector3 edge = default;
            var last = Path(lead);
            for (int j = 1; j <= 8; j++)
            {
                float v = j * .125f;
                var next = Path(Lerp(lead, tail, v));
                WakeSegment(last, next, v - .125f, v, ref edge, .163f, .37f, color);
                last = next;
            }
            Puff(Path(lead), .255f, color, 2);
        }
    }
}

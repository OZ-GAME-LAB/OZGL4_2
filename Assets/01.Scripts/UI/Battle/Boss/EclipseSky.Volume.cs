using OZGL4.Monsters;
using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class EclipseSky
    {

        // Use a convex bound only. The shader intersects the ellipsoid exactly, so the
        // depth and turbulence never follow the edges of a tessellated sphere.
        static readonly int[] box =
        {
            0,1,2, 2,1,3, 4,6,5, 5,6,7, 0,2,4, 4,2,6,
            1,5,3, 3,5,7, 0,4,1, 1,4,5, 2,3,6, 6,3,7
        };

        void Billow(Vector3 center, float r, float aspect, float seed, float weight, bool dust)
        {
            if (weight < .004f || r < .023f) return;
            var scale = new Vector3(r, r * aspect, r);
            var parameters = new Color(r, aspect, seed, weight);
            int start = points.Count;
            for (int i = 0; i < 8; i++)
            {
                var v = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
                Vertex(center + Vector3.Scale(v, scale), v, dust ? 14 : 1, parameters);
            }
            foreach (int j in box) indices.Add(start + j);
        }

        void CloudBank(float t, float night, Vector3 center)
        {
            var east = Vector3.ProjectOnPlane(right, Vector3.up).normalized;
            var north = Vector3.Cross(east, Vector3.up);
            float veil = S(.13f, 1.13f, t) * night;
            for (int i = 0; i < 18; i++)
            {
                bool distant = i < 9;
                float k = i * 2.39996f;
                float h = Rand(k + 1.53f);
                float x = (i % 9 - 4) * 4.07f + (distant ? -.41f : 1.43f);
                float drift = t * (distant ? -.44f : .78f) + 1.32f * Sin(.86f * t + k);
                float z = (distant ? 8.31f : 5.23f) + 1.8f * Rand(2.4f + k);
                float y = (distant ? 7.21f : 6.11f) + .91f * Cos(k + t * .84f);
                y += 3.8f * (1 - veil) - .06f * Abs(x);
                var c = center + east * (x + drift) + north * z + Vector3.up * y;
                float scale = (distant ? 5.29f : 4.24f) + 1.42f * h;
                Billow(c, scale, .61f + .29f * h, k, veil * (distant ? 1 : .91f), false);
            }
        }

        void Ash(Vector3 floor, float t, float age)
        {
            if (t < .01f || age > 1.39f) return;
            float falloff = 1 - S(.42f, 1.34f, age);
            for (int i = 0; i < 14; i++)
            {
                float k = 2.39996f * i;
                float h = Rand(k + 5);
                float u = Repeat(t * (.58f + .38f * h) + Rand(k + 3.2f), 1);
                float a = k + u * .93f;
                var dir = new Vector3(Cos(a), 0, Sin(a));
                var p = floor + dir * (.74f + u * (2.34f + h * 1.32f));
                p.y += .24f + u * (.69f + h * .88f);
                float w = Sin(PI * u) * S(.01f, .36f, t) * falloff;
                Billow(p, .57f + u * 1.3f, .54f + .28f * h, k, w * .62f, true);
            }
            if (age < 0) return;
            // The pressure front lifts the dust once, then the dust rolls and disperses.
            for (int j = 0; j < 21; j++)
            {
                float k = j * 2.39996f;
                float h = Rand(k + 11);
                float u = age - .146f * h;
                if (u <= 0) continue;
                float progress = 1 - Exp(-4.31f * u);
                var axis = new Vector3(Cos(k), 0, Sin(k));
                var p = floor + axis * (.43f + (3.16f + 2.41f * Rand(k + .56f)) * progress);
                p.y += .14f + u * (.82f + 1.24f * h) + .29f * Sin(progress * PI);
                float w = S(0, .11f, u) * (1 - S(.36f, .83f + .45f * h, u));
                Billow(p, .61f + (.88f + h) * progress, .52f + .19f * progress, k, w * .79f, true);
            }
        }


        // Hot, curved splashes crawl along the direction of impact, across the floor.
        void Spindrift(Vector3 at, Vector3 aim, Color hue, float t, float strength)
        {
            var outward = Vector3.ProjectOnPlane(aim, Vector3.up).normalized;
            var side = Vector3.Cross(outward, Vector3.up);
            for (int i = 0; i < 24; i++)
            {
                float k = 2.39996f * i;
                float phase = Repeat(t * (1.33f + Rand(k + 17)) + k, 1);
                float reach = 1.06f + Rand(k + 2.39f) * 3.93f;
                var dir = (outward + side * (.78f * Cos(k))).normalized;
                var normal = Vector3.Cross(dir, Vector3.up);
                var bevel = normal * Sin(k) + Vector3.up * Cos(k);
                float swell = .14f + Rand(k) * .76f;
                for (int j = 0; j <= 12; j++)
                {
                    float u = j / 12f, x = phase * u;
                    float y = Max(.08f, .62f - 1.15f * x + swell * Sin(x * PI));
                    var p = at + dir * (reach * x) + Vector3.up * y;
                    p += normal * (Sin(7*x + k - 4*t) * .17f * x);
                    float width = .63f * (1 - u * .63f);
                    Section(p, bevel * width, u, hue, strength * Sin(phase*PI) * (1-.64f*x), k);
                }
            }
        }

        void Uplift(Vector3 floor, float dt, Color colour, float power)
        {
            float progress = 1 - Exp(-6.41f * dt);
            float height = (.74f + 7.61f * progress) * (1 - .28f * S(.14f, .74f, dt));
            var tip = floor + Vector3.up * height;
            float radius = 2.12f + 1.47f * progress;
            material.SetVector("_Plume", new Vector4(floor.x, floor.y, floor.z, height));
            Column(floor, tip, radius, 13, colour, power);
            for (int i = 0; i < 19; i++)
            {
                float k = i * 2.39996f;
                float h = Rand(k+1.05f), delay = .16f * Rand(k + 27);
                float u = S(delay, .249f + delay, dt);
                if (u < .001f) continue;
                var side = new Vector3(Cos(k), 0, Sin(k));
                var cross = Vector3.Cross(Vector3.up, side);
                float fade = 1 - S(.13f + delay, .45f + .36f * h, dt);
                float width = (.46f + .66f * h) * S(0,.11f,u);
                float bounce = .23f + (.63f + .16f * h) * progress;
                for (int j = 0; j <= 18; j++)
                {
                    float v = j / 18f, q = u * v;
                    float lift = q * (height * (.42f + .49f * h) - q * (1-h) * 3.79f);
                    float w = .27f + (1.56f + 3.04f * (1-h)) * bounce * q;
                    var at = floor + side * w + Vector3.up * lift + cross * (.17f * q * Sin(k + q * 12 - dt * 5));
                    var span = (cross * .69f + side * .61f) * width * (1 - .7f * v);
                    Section(at, span, v, colour, fade * (.64f + h), k);
                }
            }
        }


        // Closed proxy for a ray integral. Only the entry face contributes in the shader.
        void Vertex(Vector3 p, Vector3 normal, int mode, Color color)
        {
            points.Add(p);
            data.Add(new Vector4(normal.x, normal.y, mode, normal.z));
            tint.Add(color);
        }

        void Stitch(int previous, int current)
        {
            indices.Add(previous); indices.Add(current); indices.Add(previous + 1);
            indices.Add(previous + 1); indices.Add(current); indices.Add(current + 1);
        }

        static void Basis(Vector3 axis, out Vector3 side, out Vector3 normal)
        {
            side = Vector3.Cross(axis, Abs(axis.y) < .98f ? Vector3.up : Vector3.right).normalized;
            normal = Vector3.Cross(side, axis);
        }

        void Column(Vector3 a, Vector3 b, float radius, int mode, Color color, float gain)
        {
            var axis = (b - a).normalized;
            if (gain <= .001f || axis.sqrMagnitude < .5f) return;
            Basis(axis, out var side, out var normal);
            color.a = gain;
            const int steps = 20;
            int start = points.Count;
            for (int j = 0; j <= steps; j++)
            {
                float angle = (j % steps) * (2 * PI / steps);
                var n = side * Cos(angle) + normal * Sin(angle);
                var v = n * radius;
                Vertex(a + v, n, mode, color);
                Vertex(b + v, n, mode, color);
                Vertex(a + v, -axis, mode, color);
                Vertex(b + v, axis, mode, color);
                if (j == 0) continue;
                int index = start + 4 * j;
                Stitch(index - 4, index);
                if (j == 1 || j == steps) continue;
                indices.Add(start + 2); indices.Add(index + 2); indices.Add(index - 2);
                indices.Add(start + 3); indices.Add(index - 1); indices.Add(index + 3);
            }
        }

        // A short crest is overtaken by the next turn of a helix. Gaps between the turns
        // leave the opposite face and streaks of compressed plasma visible through it.
        void Vortex(Vector3 center, Vector3 axis, float radius, float seed, float gain, float t)
        {
            if (gain < .015f || radius <= .01f) return;
            Basis(axis, out var side, out var normal);
            for (int i = 0; i < 4; i++)
            {
                float k = seed + i * 1.570796f, w = Rand(k + 8.12f);
                float rotation = (i == 3 ? -5.4f : 4.91f) * t + k;
                float pitch = (.21f + .38f * w) * radius;
                const int steps = 26;
                for (int j = 0; j <= steps; j++)
                {
                    float u = j / (float)steps;
                    float a = rotation + u * (2.66f + w * 1.86f);
                    var outwards = side * Cos(a) + normal * Sin(a);
                    float spiral = .47f + .23f * u + .14f * w + .047f * Sin(4 * a + k + t);
                    float drift = .58f - u + .26f * Sin(1.84f * a + k);
                    var p = center + outwards * (radius * spiral) + axis * (pitch * drift);
                    const int sides = 8;
                    float taper = Sin(PI * u);
                    float width = radius * (.043f + .077f * w) * taper;
                    width *= .88f + .26f * Cos(3 * a + 1.07f * t) + .18f * Sin(7 * a - 2 * t);
                    var colour = Color.Lerp(Cold, new Color(.94f,.37f,2.31f), .75f * w);
                    colour.a = gain * (.30f + .34f * w);
                    for (int h = 0; h <= sides; h++)
                    {
                        float v = h / (float)sides;
                        float angle = h % sides * (2 * PI / sides);
                        int index = points.Count;
                        points.Add(p + width * (outwards * Cos(angle) + axis * (Sin(angle) * 1.69f)));
                        data.Add(new Vector4(u, v, 8, k));
                        tint.Add(colour);
                        if (j > 0 && h > 0) Stitch(index - sides - 2, index - 1);
                    }
                }
            }
        }

        void Beam(Vector3 mouth, Vector3 tip, float t, float power)
        {
            var dir = tip - mouth;
            if (dir.sqrMagnitude < .001f) return;
            float radius = (2.59f + .54f * power) * Min(1, .34f + dir.magnitude * .25f);
            material.SetVector("_Tip", new Vector4(tip.x, tip.y, tip.z, radius));
            Column(mouth, tip, radius, 3, Cold, power);
            var aim = dir.normalized;
            Basis(aim, out var side, out var normal);
            for (int i = 0; i < 11; i++)
            {
                float k = 2.39996f * i, h = Rand(k + 7.63f);
                float speed = i % 3 == 0 ? -1 : 1;
                float begin = Repeat(t * (1.28f + .54f * h) + h, 1);
                const int steps = 31;
                for (int j = 0; j <= steps; j++)
                {
                    float u = j / (float)steps;
                    float x = Lerp(0, 1.48f, begin) - .51f * u;
                    float phase = k + speed * (t * 6.11f - 7.83f * x + .31f * Sin(23 * x - 9 * t));
                    var outwards = side * Cos(phase) + normal * Sin(phase);
                    float width = (.46f + .87f * h + .063f * Sin(12 * phase + 7 * t)) * Min(1.35f, power);
                    var p = mouth + dir * Clamp01(x) + outwards * (width * Sin(PI * Clamp01(x)));
                    var span = outwards * (.099f + .29f * h);
                    var color = Color.Lerp(Cold, new Color(1.67f,.22f,2.34f), S(.32f, .94f, x));
                    Section(p, span, u, color, power * (1.7f - h) * S(0, .15f, x) * (1 - S(.83f, 1, x)), k);
                }
            }
        }


        // A section has two edges in space. Connect it to the previous section, except at a new strip.
        void Section(Vector3 p, Vector3 span, float u, Color color, float power, float seed, int kind = 11)
        {
            int j = points.Count;
            points.Add(p - span);
            points.Add(p + span);
            data.Add(new Vector4(u, 0, kind, seed));
            data.Add(new Vector4(u, 1, kind, seed));
            color.a = power;
            tint.Add(color);
            tint.Add(color);
            if (u <= 0) return;
            indices.Add(j - 2); indices.Add(j - 1); indices.Add(j);
            indices.Add(j); indices.Add(j - 1); indices.Add(j + 1);
        }

        // The star is an opaque body in BossMatter. Its equatorial wind and magnetic loops pass
        // behind it and in front of it, including during the last few centimetres between the teeth.
        // 입 안쪽을 따라 길게 새는 빛. 이빨과 주둥이가 띠의 앞뒤를 가린다.
        void JawLight(Vector3 skull, Vector3 lips, float t)
        {
            var jaw = lips - skull;
            if (jaw.sqrMagnitude < .001f) return;
            Basis(jaw.normalized, out var side, out var normal);
            float gather = S(1.87f, 2.28f, t);
            float power = gather * (1.19f - .76f * Silence(t) + 1.77f * S(2.39f, BossBeat.RayLaunch, t));
            for (int i = 0; i < 9; i++)
            {
                float k = i * 2.4f;
                float width = .046f + .09f * Rand(13 + k);
                for (int j = 0; j <= 12; j++)
                {
                    float u = j / 12f;
                    float a = k - 4 * t + 1.92f * u;
                    var outward = side * Cos(a) + normal * Sin(a);
                    var p = skull + jaw * (.21f + (.56f + .26f * gather) * u);
                    p += outward * ((.158f + .027f * Sin(9 * u + k + 11 * t)) * Sin(PI * u));
                    var tint = Color.Lerp(new Color(2.11f,.27f,.093f), Cold, S(1.89f, 2.28f, t) * (.64f + .36f * u));
                    Section(p, outward * width, u, tint, power, k);
                }
            }
        }

        void SolarWind(Vector3 center, float radius, float t)
        {
            if (radius < .081f) return;
            float heat = S(-.693f, -.28f, t) * S(.083f, .48f, radius);
            if (heat < .002f) return;
            var east = Vector3.ProjectOnPlane(right, Vector3.up).normalized;
            var drift = Vector3.Cross(east, Vector3.up);
            var tilt = Quaternion.AngleAxis(-21 + 12 * Sin(t * 2.4f), drift);
            var x = tilt * east;
            var y = tilt * (drift - Vector3.up * .36f).normalized;
            var n = Vector3.Cross(x, y);
            var ember = new Color(2.97f, .29f, .048f);
            var dusk = new Color(.73f, .17f, 2.24f);
            const int steps = 32;
            for (int i = 0; i < 14; i++)
            {
                float k = i * 2.39996f, h = Rand(k + 3.87f);
                float r = 1.08f + h * .89f;
                float phase = k + t * (1.2f + 2.1f / (r * r));
                float length = 1.67f + 2.04f * Rand(k + 17.31f);
                var dye = Color.Lerp(ember, dusk, h * h);
                for (int j = 0; j <= steps; j++)
                {
                    float u = j / (float)steps, a = phase - length * u;
                    var outwards = x * Cos(a) + y * Sin(a);
                    float wave = Sin(4 * a + k + 2 * t);
                    float scale = r - .184f * (1 - u) + .045f * wave;
                    var normal = outwards * .63f + n * (.53f + .47f * wave);
                    var p = center + (outwards * scale + n * (.15f * Sin(a * 2 + k) + .067f * wave)) * radius;
                    var span = normal * (radius * (.091f + .21f * h) * (.59f + .63f * u));
                    Section(p, span, u, dye, heat * (.65f - .33f * h), k);
                }
            }
            for (int i = 0; i < 28; i++)
            {
                float k = i * 2.39996f;
                float latitude = (i + .5f) * (2f / 28) - 1;
                float parallel = Sqrt(1 - latitude * latitude), a = k + 1.69f * t;
                var outwards = (x * Cos(a) + y * Sin(a)) * parallel + n * latitude;
                var tangent = x * -Sin(a) + y * Cos(a);
                var axis = Vector3.Cross(outwards, tangent);
                float life = Repeat(t * (.96f + .47f * Rand(k)) + k, 1);
                float flare = Sin(PI * life);
                float height = .19f + .49f * Rand(k + 1.4f);
                var dye = Color.Lerp(dusk, Hot, S(-.8f, .58f, outwards.y));
                for (int j = 0; j <= 13; j++)
                {
                    float u = j / 13f, v = PI * u;
                    float bend = .068f * Sin(13 * u + k + 5.6f * t) * Sin(v);
                    float altitude = .83f + (height * flare + .19f + bend) * Sin(v);
                    var p = outwards * altitude + tangent * (.4f * Cos(v) - .29f * Sin(v) * life);
                    p += axis * (.17f * Sin(2 * v + k) + bend);
                    var span = (outwards + axis * Cos(v)) * (.125f * radius);
                    Section(center + p * radius, span, u, dye, heat * flare * .97f, k);
                }
            }
            // The outer rim vanishes with the last glimpse of the disk between the teeth.
            var accent = center + radius * (right * .67f + up * .59f + eye * .48f);
            float size = radius * 1.31f;
            Quad(accent, right * size, up * size * .65f, 12, 0, Hot, heat * .34f);
        }
    }
}

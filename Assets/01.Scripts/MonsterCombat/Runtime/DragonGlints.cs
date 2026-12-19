using UnityEngine;
using System;
using System.Collections.Generic;
using U = UnityEngine.Object;
using Art = OZGL4.Monsters.DragonTechnique;

namespace OZGL4.Monsters
{
    internal sealed class DragonGlints : IDisposable
    {
        readonly Mesh mesh; readonly GameObject go;
        readonly List<Vector3> xyz = new(); readonly List<Color> colors = new();
        readonly List<Vector4> uv = new(), extra = new(); readonly List<int> tris = new();
        readonly DragonMist mist;
        readonly float[] profile;
        readonly Material fx;
        Vector3 right, above, fwd;
        Color tone, hot;
        public DragonGlints(Transform parent, DragonVfx library)
        {
            profile = library.aperture;
            mist = new DragonMist(parent, library);
            mesh = new Mesh();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.MarkDynamic();
            go = new GameObject("Dragon sparks");
            go.transform.SetParent(parent, true);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            fx = new Material(library.light);
            go.SetActive(false);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = fx;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }
        static float S(float lo, float hi, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(lo, hi, x));
        static float Seed(int i) => Mathf.Repeat(Mathf.Sin(i * 37.013f + 1.7f) * 3957.13f, 1);
        void Dot(Vector3 p, Vector3 x, Vector3 y, Color c, float a)
        {
            if (a < .0002f)
                return;
            a *= .88f;
            const int count = 14;
            int idx = xyz.Count;
            void Vertex(Vector3 pos, float falloff)
            {
                xyz.Add(pos);
                uv.Add(new Vector4(.5f, .5f, 0, 0));
                extra.Add(Vector4.zero);
                colors.Add(new Color(c.r, c.g, c.b, a * falloff));
            }
            Vertex(p, 1);
            for (int j = 0; j < 4; j++)
            {
                float r = (j + 1) * .25f;
                int start = idx + 1 + j * count;
                for (int i = 0; i < count; i++)
                {
                    float phi = i * (Mathf.PI * 2 / count);
                    Vertex(p + (x * Mathf.Cos(phi) + y * Mathf.Sin(phi)) * (.5f * r), Mathf.Pow(1 - r * r, 3.55f));
                    int curr = start + i, next = start + (i + 1) % count;
                    if (j == 0)
                    {
                        tris.Add(idx);
                        tris.Add(curr);
                        tris.Add(next);
                    }
                    else
                    {
                        tris.Add(curr - count);
                        tris.Add(curr);
                        tris.Add(next);
                        tris.Add(next);
                        tris.Add(next - count);
                        tris.Add(curr - count);
                    }
                }
            }
        }
        public void Clear()
        {
            go.SetActive(false);
            mist.ResetCloud();
        }
        public void Dispose()
        {
            mist.Dispose();
            U.Destroy(mesh);
            U.Destroy(fx);
            U.Destroy(go);
        }
        void Trace(Func<float, Vector3> path, float start, float end, float width, float bright, Color color, int count = 19, float head = 0)
        {
            start = Mathf.Clamp01(start);
            end = Mathf.Clamp01(end);
            if (end - start < .012f || bright < .01f)
                return;
            var pt = path(start);
            var last = pt;
            int idx = xyz.Count;
            for (int n = 0; n <= count; n++)
            {
                float t = n / (float)count;
                float s = Mathf.Lerp(start, end, t);
                var next = n == count ? pt : path(Mathf.Lerp(start, end, (n + 1f) / count));
                var normal = Vector3.Cross(fwd, next - last).normalized;
                var k = Mathf.Max(.0f, Mathf.Sin(Mathf.PI * t));
                var power = bright * Mathf.Sqrt(k) * (1 + head * (2 * t - 1));
                float w = width * (.26f + .74f * k);
                void Edge(float u, float a, Color col)
                {
                    int q = xyz.Count;
                    xyz.Add(pt + normal * (u * w));
                    uv.Add(Vector4.zero);
                    extra.Add(Vector4.zero);
                    colors.Add(new Color(col.r, col.g, col.b, power * a));
                    if (n > 0 && (q - idx) % 7 != 0)
                    {
                        tris.Add(q - 1);
                        tris.Add(q);
                        tris.Add(q - 8);
                        tris.Add(q);
                        tris.Add(q - 7);
                        tris.Add(q - 8);
                    }
                }
                Edge(-3, 0, color);
                Edge(-1, .125f, color);
                Edge(-.37f, .35f, color);
                Edge(0, 1.04f, Color.Lerp(color, Color.white, .29f));
                Edge(.37f, .35f, color);
                Edge(1, .125f, color);
                Edge(3, 0, color);
                last = pt;
                pt = next;
            }
        }
        void Sliver(Vector3 at, Vector3 dir, float length, float width, Color color, float opacity)
        {
            if (opacity < .01f)
                return;
            var dx = dir.normalized * length;
            Trace(t => at + dx * (t - .5f), 0, 1, width, opacity, color, 5);
        }
        void Star(Vector3 p, float sz, Color color, float weight)
        {
            Sliver(p, above, sz, .024f, color, weight);
            Sliver(p, right, sz * .65f, .022f, color, weight * .86f);
        }
        static float Ease(float t) => Mathf.SmoothStep(0, 1, Mathf.Clamp01(t));
        Vector3 x => right;
        Vector3 y => above;
        static readonly Vector3 up = Vector3.up;
        float Wave(float t) => Mathf.Max(0, Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI));
        float SeedSign(int j) => Seed(j) * 2 - 1;
        void Burst(Vector3 center, float phase, float radius, int count, float amp, bool fallBack = false)
        {
            if (phase < 0 || phase >= 1.24f)
                return;
            for (int j = 0; j < count; j++)
            {
                float t = (phase - Seed(j + 6) * .15f) / (.48f + Seed(j + 130) * .61f);
                if (t <= 0 || t >= 1)
                    continue;
                float a = j * 2.4f;
                var d = (x * Mathf.Cos(a) + y * (Mathf.Sin(a) * .84f) + fwd * .46f * SeedSign(j + 19)).normalized;
                var speed = radius * (.52f + .57f * Seed(j + 142));
                var lift = y * radius * (fallBack ? .23f : .45f);
                var p = center + (d * speed * (1.72f - t * .75f) + lift * (1 - 1.44f * t)) * t;
                var dir = (d * speed * (1.72f - 1.5f * t) + lift * (1 - 2.88f * t)).normalized;
                float a1 = amp * Wave(Mathf.Pow(t, .65f));
                float length = (.12f + Seed(j + 64) * .35f) * (1 - t * .76f) * radius;
                Sliver(p, dir, length, .03f + .011f * Seed(j), j % 4 == 0 ? hot : tone, a1);
                if (j % 5 == 0)
                    Star(p, .175f * radius, tone, a1 * .68f);
            }
        }
        void Fog(Vector3 p, float extent, float t, float spin, Color color, float weight, float ratio = 1)
        {
            var ax = x * Mathf.Cos(spin) + y * Mathf.Sin(spin);
            var ay = y * Mathf.Cos(spin) - x * Mathf.Sin(spin);
            mist.Puff(p, ax * extent * ratio, ay * extent, t, Mathf.Repeat(spin * 3.7f, 1), color, weight * Wave(t));
        }
        void Flake(Vector3 p, Vector3 longAxis, Vector3 width, Color color, float weight, int sides = 5)
        {
            int m = xyz.Count;
            void Add(Vector3 wp, float bright, Color c)
            {
                xyz.Add(wp);
                uv.Add(Vector4.zero);
                extra.Add(Vector4.zero);
                colors.Add(new Color(c.r, c.g, c.b, bright * weight));
            }
            Add(p, .96f, Color.Lerp(color, Color.white, .43f));
            for (int j = 0; j < sides; j++)
            {
                float a = (j + .5f) * 6.283185f / sides;
                Add(p + longAxis * Mathf.Cos(a) + width * Mathf.Sin(a), .18f + .39f * Mathf.Max(0, Mathf.Sin(a)), color);
                tris.Add(m);
                tris.Add(m + 1 + j);
                tris.Add(m + 1 + (j + 1) % sides);
            }
        }
        public void Compose(DragonCast cast, float i, Vector3 mouth, Vector3 chest, Vector3 goal, Vector3 ally, Vector3 axis, Vector3 rightWing, Vector3 hips, float progress, Transform camera)
        {
            Clear();
            xyz.Clear();
            colors.Clear();
            tris.Clear();
            uv.Clear();
            extra.Clear();
            right = camera.right;
            above = camera.up;
            fwd = camera.forward;
            tone = cast.tint;
            hot = Color.Lerp(tone, Color.white, .44f);
            float age = i - cast.eventFrame;
            switch (cast.kind)
            {
                case Art.ChargedBolt:
                    Charged(i, age, i - cast.hitFrame, mouth, goal, progress);
                    break;
                case Art.Drain:
                case Art.Curse:
                    Mark(cast.kind == Art.Curse, goal, chest, rightWing, age);
                    break;
                case Art.Siphon:
                case Art.Plunder:
                    Steal(cast.kind == Art.Plunder, age, goal, chest, mouth, axis);
                    break;
                case Art.Heal:
                    Heal(ally, age);
                    break;
                default:
                    if (cast.Strike)
                        Projectile(cast, i, age, mouth, goal, progress);
                    else
                        Stance(cast, age, mouth, chest, hips, axis);
                    break;
            }
            if (xyz.Count > 0)
            {
                mesh.Clear();
                mesh.SetVertices(xyz);
                mesh.SetColors(colors);
                mesh.SetUVs(0, uv);
                mesh.SetUVs(1, extra);
                mesh.SetTriangles(tris, 0);
                go.SetActive(true);
            }
            mist.CommitCloud();
        }
        void Heal(Vector3 ally, float age)
        {
            var center = ally + up * .61f;
            int count = 24;
            for (int j = 0; j < count; j++)
            {
                float a = Seed(j + 26), b = Seed(j + 13), c = Seed(j + 41);
                int sign = j % 2 == 0 ? -1 : 1;
                float t = (age + 6 - 13 * a) / (15 + 10 * b);
                if (t <= 0 || t >= 1)
                    continue;
                float gain = Wave(t);
                var basePos = center + x * sign * (.35f + .64f * b) + y * (c * .48f - .21f) + fwd * (.38f * SeedSign(j + 70));
                var drift = (up * (.8f + b * .77f) + x * sign * (.51f * a - .25f)) * t + x * .17f * Mathf.Sin(j + 4 * t);
                var p = basePos + drift;
                var q = p + y * (1.35f - 2.07f * t);
                Star(q, .08f + .17f * c, hot, gain * 1.39f);
                Dot(q, x * .25f, y * .25f, tone, gain * .52f);
                if (j % 3 == 0)
                    Fog(q, 1.26f, t, b, tone, .19f);
            }
        }
        void Stance(DragonCast cast, float age, Vector3 mouth, Vector3 chest, Vector3 hips, Vector3 axis)
        {
            bool roar = cast.kind == Art.Power, mirror = cast.kind == Art.Reflect;
            int v = cast.surface;
            float size = cast.size;
            var side = Vector3.Cross(axis, up).normalized;
            float impact = age + 1;
            int count = v == 0 ? 12 : 28;
            Vector3 source = roar ? mouth : (chest + hips) * .5f;
            for (int j = 0; j < count; j++)
            {
                int sign = (j & 1) == 0 ? 1 : -1;
                float a = Seed(95 + j), b = Seed(27 + j), c = Seed(73 + j);
                float t = (impact - a * (v == 0 ? 6 : 12)) / (v == 0 ? 15f : 25f);
                if (t < 0 || t >= 1)
                    continue;
                float flight = t;
                var p = roar ? source + axis * size * .06f : source + (side * sign * (.31f + .16f * a) + up * (.07f + .22f * c) + axis * SeedSign(j) * .34f) * size;
                var d = roar ? (axis + side * sign * .52f * b + up * (.17f + c * .51f)) : (side * sign * (.6f + b) + axis * (a - .46f) * 1.85f + up * (.18f + .72f * c));
                float power = mirror ? 1.23f : roar ? 1.42f : 1;
                var vel = d * (1.4f - flight * .69f) * power;
                var pos = p + size * (flight * vel + up * (v == 2 ? .38f * flight * flight : -.32f * flight * flight));
                var ray = (vel - up * .45f * flight).normalized;
                float w = Wave(t) * (.24f + .75f * b);
                if (v == 0)
                {
                    if (c > .61f)
                        Star(pos, .102f * size, hot, w * .93f);
                    else
                        Sliver(pos, ray, (.044f + .10f * a) * size, .024f * size, hot, w * 1.06f);
                }
                else
                {
                    var direction = (ray * .5f + up * (.35f + c * .85f)).normalized;
                    Sliver(pos, direction, (.036f + .086f * c) * size, .016f * size, tone, w * 1.27f);
                    Dot(pos, x * .12f * size, y * .09f * size, tone, w * .2f);
                }
            }
        }
        void Mark(bool curse, Vector3 goal, Vector3 chest, Vector3 rightWing, float age)
        {
            var origin = goal + y * .31f;
            float t = (age + 1) / 25;
            if (curse)
            {
                for (int j = 0; j < 3; j++)
                {
                    var center = origin + x * (.35f * (j - 1)) + y * (.1f + .24f * (j % 2));
                    float q = (age + 1 - j * 2.2f) / 11;
                    var dir = y + x * .42f;
                    float weight = S(-.05f, .41f, q) * S(2.53f, 1.04f, q);
                    Vector3 Cut(float s)
                    {
                        var curl = x * (Wave(s) * .15f);
                        return center + dir * (.9f - s * 1.87f) + curl;
                    }
                    Trace(Cut, 0, q, .091f, weight * 1.6f, tone);
                    Trace(Cut, 0, q, .19f, weight * .4f, tone);
                }
                Burst(origin, t, 1.07f, 23, 1.2f);
                for (int j = -1; j <= 1; j += 2)
                {
                    var at = origin + y * (1.47f - .27f * Ease(t));
                    Trace(s => at + (x * (.39f * j) + y * .3f) * s, 0, 1, .076f, Wave(t) * 1.45f, tone);
                }
            }
            else
            {
                var to = Vector3.Lerp(chest, rightWing, .38f);
                int pieces = 7;
                for (int j = 0; j < pieces; j++)
                {
                    float q = (age + 1.2f - 1.36f * j) / 22;
                    if (q < 0 || q > 1)
                        continue;
                    float h = .23f + .97f * Seed(j + 97);
                    float spin = Seed(j + 30) * 6.28f;
                    var start = origin + x * (SeedSign(j + 37) * .32f) + y * (SeedSign(j + 60) * .41f);
                    Vector3 Stream(float s)
                    {
                        float spiral = .15f * Mathf.Sin(7 * s + spin);
                        float travel = .82f * Ease(s);
                        return Vector3.Lerp(start, to, travel) + y * ((h + spiral) * Wave(s)) + x * (Mathf.Sin(4 * s + spin) * .42f * Wave(s));
                    }
                    var p = Stream(q);
                    float k = Wave(q);
                    Trace(Stream, q - .18f, q, .049f, k * 1.42f, tone, 17, .56f);
                    Trace(Stream, q - .18f, q, .119f, k * .38f, tone, 17, .56f);
                }
                Burst(origin, t, .7f, 13, .89f);
            }
        }
        void Steal(bool theft, float age, Vector3 goal, Vector3 chest, Vector3 mouth, Vector3 axis)
        {
            var side = Vector3.Cross(axis, up).normalized;
            var start = goal + y * .42f;
            int pieces = theft ? 9 : 12;
            for (int j = 0; j < pieces; j++)
            {
                float a = Seed(j + 67), b = Seed(j + 37);
                float t = (age - 10f * a) / (15f + 7 * b);
                if (t <= 0 || t >= 1)
                    continue;
                float weight = Wave(t);
                var origin = start + x * SeedSign(j + 22) * .28f + y * SeedSign(j + 50) * .2f;
                var end = Vector3.Lerp(chest, mouth, .42f) + side * SeedSign(j) * .34f;
                Vector3 Travel(float f)
                {
                    float q = Ease(f);
                    float height = theft ? .52f + b * .85f : .46f + .59f * b;
                    return Vector3.LerpUnclamped(origin, end, .93f * q) + (y * height + x * .39f * SeedSign(j + 51)) * Wave(f);
                }
                var p = Travel(t);
                if (theft)
                {
                    float u = t * 12f + a * 6.28f;
                    float flip = .033f + .077f * Mathf.Abs(Mathf.Cos(u));
                    var v1 = y * Mathf.Cos(u * .29f) + x * Mathf.Sin(u * .29f);
                    Flake(p, v1 * .133f, Vector3.Cross(fwd, v1) * flip, tone, weight * 2.15f, 9);
                    if (j % 3 == 1)
                        Star(p, .21f, hot, weight * .76f);
                }
                else
                {
                    Trace(Travel, t - .14f, t, .055f, 1.06f * weight, tone, 14, .46f);
                    Dot(p, x * .134f, y * .14f, hot, weight);
                }
            }
            Burst(start, age / 16, .57f, 11, .88f);
        }
        void Charged(float i, float age, float post, Vector3 mouth, Vector3 goal, float progress)
        {
            const float k = 1.28f;
            float t = Mathf.Clamp01(progress);
            var path = goal - mouth;
            var direction = path.normalized;
            var normal = Vector3.Cross(fwd, direction).normalized;
            float decay = S(1, 0, (post - 1) / 3.9f);
            float energy = S(0, 1, age + .36f) * decay;
            if (energy > 0)
            {
                int bands = 2;
                float peak = .16f;
                float trail = .36f;
                Vector3 Flow(float s)
                {
                    return mouth + path * s + up * (Wave(s) * (.42f));
                }
                for (int j = 0; j < bands; j++)
                {
                    float phi = j * 6.28318f / bands + i * .23f;
                    Vector3 Ridge(float s)
                    {
                        float angle = s * 6.28f + phi;
                        float rim = Wave(s) * (peak + (.12f)) * k;
                        float wave = Mathf.Sin(phi + s * 4.5f) * .64f;
                        return Flow(s) + normal * wave * rim + fwd * Mathf.Sin(angle) * rim * .47f;
                    }
                    Trace(Ridge, t - trail + Mathf.Max(0, post - 1) * .11f, t, .06f * k, energy * (1.33f), tone, 28, .45f);
                }
                if (t > .001f)
                {
                    var head = Flow(t);
                    Trace(Flow, t - .25f, t, .113f * k, energy * 1.67f, hot, 19, .63f);
                    Sliver(head, direction, .62f * k, .083f * k, hot, energy * 1.78f);
                    Sliver(head - direction * .15f, direction, .65f * k, .205f * k, tone, energy * .57f);
                }
            }
            if (post >= 0)
            {
                float strength = S(14, 4, post) * S(-1, 2, post);
                float w = (.83f + Ease(post / 9) * .5f) * k;
                Burst(goal, post / 19f, w, 39, 1.68f);
                for (int j = 0; j < 3; j++)
                {
                    float a = 2.094f * j + i * .056f;
                    Trace(s => goal + w * (x * Mathf.Cos(a + s * 1.44f) + y * Mathf.Sin(a + s * 1.44f)) * (.38f + s * .54f), 0, 1, .059f * k, strength, tone);
                }
            }
        }
        void Projectile(DragonCast cast, float i, float age, Vector3 mouth, Vector3 goal, float progress)
        {
            var key = cast.kind;
            float hit = cast.hitFrame, ev = cast.eventFrame;
            bool orb = key == Art.Bolt, gust = key == Art.Gale, fire = key == Art.Inferno;
            float h = i - hit;
            float phase = orb ? Mathf.Clamp01(progress) : Mathf.Clamp01(age / Mathf.Max(hit - ev, 1));
            var path = goal - mouth;
            var ray = path.normalized;
            var across = Vector3.Cross(fwd, ray).normalized;
            float unit = fire ? 1.23f : key == Art.Dive ? 1.35f : 1;
            var light = Color.Lerp(tone, Color.white, .52f);
            float sustain = orb ? 2 : fire ? 12 : gust ? 7 : 9;
            float power = S(-.08f, 1.4f, age) * S(sustain + 4, sustain * .38f, h);
            if (power > .01f)
            {
                int pieces = 23;
                for (int j = 0; j < pieces; j++)
                {
                    float a = Seed(j + 73), b = Seed(37 + j), c = Seed(j + 93);
                    float t = orb ? phase - a * .45f : Mathf.Repeat(a + age * .069f, 1f) * phase;
                    if (t < .008f || t > 1)
                        continue;
                    float rad = orb ? .23f * a : .52f * t;
                    float phi = c * 6.283185f + age * .047f;
                    var offset = unit * rad * (across * Mathf.Cos(phi) + fwd * Mathf.Sin(phi)) * (.65f + b * .71f);
                    Vector3 Flow(float s) => mouth + path * s + up * (orb ? .21f * Wave(s) : 0) + offset * Wave(s);
                    var pos = Flow(t);
                    float energy = power * Wave(t) * (.54f + .58f * b);
                    Fog(pos, (orb ? .48f : .36f + t * .78f) * unit, t, phi, light, power * (orb ? .145f : .115f), 1.35f);
                    Sliver(pos, ray, unit * (.07f + .18f * c), .028f, tone, energy * .91f);
                }
                if (orb && phase > .001f)
                {
                    var d = mouth + phase * path + up * .21f * Wave(phase);
                    Sliver(d, ray, .74f, .13f, light, power * 2.05f);
                    Dot(d, x * .76f, y * .69f, tone, power * .52f);
                    for (int l = 0; l < 8; l++)
                    {
                        float q = l * .054f;
                        var p = d - ray * q * 2.6f + across * .04f * Mathf.Sin(age * .74f + l * .58f);
                        Sliver(p, ray, .31f, .045f, light, power * (1 - q * 2) * .89f);
                    }
                }
            }
            if (h >= 0)
            {
                float t = h / (fire ? 24f : 19f);

                var origin = goal - ray * .08f;

                for (int j = 0; j < 8; j++)
                {
                    float q = (t - Seed(j + 12) * .16f) * 1.18f;
                    var p = origin + unit * (x * SeedSign(22 + j) * .75f + y * (.17f + .83f * Seed(51 + j))) * Ease(q * 1.8f);
                    Fog(p, unit * (.98f + .82f * q), q, Seed(91 + j) * 4 + q, light, .34f);
                }
                Burst(origin, t, 1.4f * unit, 21, 1.19f);
            }
        }
        public void Show(int k, Vector3 o, Vector3 front, Vector3 target, float aperture, float scale, float glow, float power, float age, float launch, bool boss, float floor)
        {
            Clear();
            if (launch < -.54f || age > .98f)
                return;
            xyz.Clear();
            colors.Clear();
            tris.Clear();
            uv.Clear();
            extra.Clear();
            bool wind = k == 0;
            bool flame = k == 1;
            var view = Camera.main.transform;
            var x = view.right;
            var y = view.up;
            var tint = wind ? new Color(.34f, .78f, .96f) : flame ? new Color(1, .17f, .014f) : new Color(.13f, .31f, 1);
            var core = wind ? new Color(.73f, .97f, 1) : flame ? new Color(1, .48f, .09f) : new Color(.26f, .72f, 1);
            var path = target - o;
            float len = path.magnitude;
            var side = Vector3.Cross(front, Vector3.up).normalized;
            var up = Vector3.Cross(side, front).normalized;
            float r = Mathf.Max(.019f, aperture);
            var ember = o - front * r * .65f;
            Dot(ember, x * scale * .68f, y * scale * .68f, tint, glow * (wind ? .29f : .53f));
            Dot(ember, front * r * 6f, y * r * 3.1f, core, glow * .83f);
            Dot(o, x * r * 3.6f, y * r * 3.6f, core, glow * .58f);
            if (launch < .085f)
            {
                for (int n = 0; n < 14; n++)
                {
                    float p = Mathf.Repeat(Seed(n) + launch * 2.8f, 1), a = Seed(28 + n) * 6.283f + p * 1.2f;
                    var axis = (.6f * front + up * Mathf.Sin(a) + side * Mathf.Cos(a)).normalized;
                    float q = scale * (.067f + .64f * (1 - p) * (1 - p));
                    Dot(o + axis * q, axis * scale * .101f, y * scale * .035f, core, Mathf.Sin(p * 3.14159f) * glow * S(.085f, -.08f, launch) * .95f);
                }
            }
            if (launch > 0 && power > 0)
            {
                var delta = (front - path.normalized);
                float len0 = Mathf.Min(scale * .99f, len * .28f) * S(-.008f, .114f, launch);
                for (int j = 0; j < profile.Length; j++)
                {
                    float p = (float)j / (profile.Length - 1);
                    float depth = p * len0;
                    var center = o + path.normalized * depth + delta * depth * Mathf.Pow(1 - depth / len, 2);
                    float rad = profile[j] * r * (wind ? 1.03f : 1.19f);
                    float pulse = power * (1 - S(.15f, 1f, p)) * (.75f + .25f * Mathf.Sin(launch * 39f - p * 11f));
                    Dot(center, x * rad * 4.0f, y * rad * 4.0f, tint, pulse * .057f);
                    Dot(center, x * rad * 1.72f, y * rad * 1.72f, core, pulse * .10f);
                    for (int l = 0; l < 3; l++)
                    {
                        float a = l * 2.0944f + p * 4.15f - launch * 14f;
                        var pos = center + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * rad * .76f;
                        Dot(pos, front * rad * 1.65f, y * rad * .54f, core, pulse * (wind ? .14f : .07f));
                    }
                }
            }
            if (flame && launch > 0 && power > 0)
            {
                float fillHot = age >= 0 ? 1 : Mathf.Clamp01(launch / (launch - age));
                float tip = Mathf.Min(.41f, fillHot);
                for (int l = 0; l < 21; l++)
                {
                    float t = l / 20f;
                    float z = t * tip;
                    float t0 = launch * 21.0f - t * 9f;
                    float width = r * (1 + t * 3.45f);
                    var center = o + path * z + up * (width * Mathf.Sin(t0) * .13f) + side * (width * .11f * Mathf.Sin(t0 * .62f));
                    float a = power * S(0, .12f, launch) * (1 - S(.09f, 1f, t)) * (.88f + .12f * Mathf.Cos(t0));
                    Dot(center, x * width * 3.65f, y * width * 3.65f, new Color(1, .123f, .008f), a * .13f);
                    Dot(center, x * width * 1.66f, y * width * 1.66f, new Color(1, .64f, .066f), a * .078f);
                }
            }
            if (launch > 0 && power > 0)
            {
                float fill = age >= 0 ? 1 : Mathf.Clamp01(launch / (launch - age));
                for (int n = 0; n < (wind ? 58 : 38); n++)
                {
                    float t = Mathf.Repeat(Seed(391 + n) + launch * (.84f + .74f * Seed(n + 131)), 1);
                    float run = t * fill;
                    float radius2 = Mathf.Lerp(r * .79f, scale * (wind ? .64f : 1.12f), S(.0f, 1f, run)) * (.72f + .39f * Seed(n + 74));
                    float phi = Seed(n + 605) * 6.283f + run * 6.7f + (wind ? 2.1f : 1.54f) * launch;
                    var radial = side * Mathf.Cos(phi) + up * Mathf.Sin(phi);
                    var center = o + path * run + (front - path.normalized) * len * run * (1 - run) * (1 - run) + radial * radius2;
                    var vdir = (path.normalized + (.12f + .22f * run) * (up * Mathf.Cos(phi) - side * Mathf.Sin(phi))).normalized;
                    var perp = Vector3.Cross(view.forward, vdir).normalized;
                    float alpha = power * S(0, .22f, t) * S(1, .69f, t) * S(.015f, .105f, launch);
                    Dot(center, vdir * scale * (.095f + .29f * Seed(n + 51)), perp * scale * .026f, n % 4 == 0 ? core : tint, alpha * (wind ? .74f : 1.16f));
                    Dot(center, x * scale * .145f, y * scale * .145f, tint, alpha * .081f);
                }
            }
            if (age >= 0)
            {
                float size = boss ? 1.34f : 1, flash = S(.19f, .01f, age);
                float tail = S(.86f, .09f, age);
                var end = target - path.normalized * .13f;

                Dot(end, x * 1.67f * size, y * 1.67f * size, tint, .51f * flash + .14f * tail);
                Dot(end, x * .58f * size, y * .58f * size, core, flash * 1.1f);

                for (int j = 0; j < 57; j++)
                {
                    float a = Seed(71 + j) * 6.283f, duration = .31f + .53f * Seed(222 + j);
                    float t = (age - .12f * Seed(87 + j)) / duration;
                    if (t < 0 || t > 1)
                        continue;
                    var velocity = (Vector3.right * Mathf.Cos(a) + Vector3.forward * Mathf.Sin(a)) * (.55f + Seed(j) * 1.2f) * size;
                    var p = end + velocity * t + Vector3.up * ((1.04f + Seed(32 + j) * 2.7f) * t - 4.5f * t * t);
                    p.y = Mathf.Max(p.y, floor + .025f);
                    var axis = velocity + Vector3.up * (1.04f + Seed(32 + j) * 2.7f - 9f * t);
                    float alpha = S(0, .09f, t) * S(.95f, .28f, t);
                    Dot(p, axis.normalized * (.055f + .18f * (1 - t)) * size, Vector3.Cross(view.forward, axis).normalized * .041f * size, j % 3 == 0 ? tint : core, alpha * (wind ? .6f : 1.8f));
                    Dot(p, x * .19f * size, y * .19f * size, tint, alpha * .17f);
                }
            }
            if (xyz.Count == 0)
                return;
            mesh.Clear();
            mesh.SetVertices(xyz);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, extra);
            mesh.SetTriangles(tris, 0);
            go.SetActive(true);
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    // 한 전투에 메시 두 개를 재사용한다. 암편과 뿌리는 불투명, 흙먼지와 파편은 투명 패스다.
    internal sealed partial class TreantGround
    {
        sealed class Surface
        {
            readonly Mesh mesh;
            readonly GameObject root;
            internal readonly Material material;
            readonly List<Vector3> pos = new(), uv = new();
            readonly List<int> tri = new();
            readonly List<Color> col = new();
            internal Surface(Transform parent, Shader shader)
            {
                root = new GameObject(shader.name);
                root.transform.SetParent(parent, true);
                material = new Material(shader);
                root.AddComponent<MeshRenderer>().sharedMaterial = material;
                mesh = new Mesh
                {
                    name = shader.name,
                    indexFormat = UnityEngine.Rendering.IndexFormat.UInt32
                };
                mesh.MarkDynamic();
                root.AddComponent<MeshFilter>().sharedMesh = mesh;
            }

            internal void Dispose()
            {
                Object.Destroy(root);
                Object.Destroy(mesh);
                Object.Destroy(material);
            }

            internal void Reset()
            {
                pos.Clear();
                uv.Clear();
                tri.Clear();
                col.Clear();
            }

            internal void Clear()
            {
                mesh.Clear();
            }

            internal void Commit()
            {
                var inv = root.transform.worldToLocalMatrix;
                if (!inv.isIdentity)
                    for (int i = 0; i < pos.Count; i++)
                        pos[i] = inv.MultiplyPoint3x4(pos[i]);
                mesh.Clear();
                mesh.SetVertices(pos);
                mesh.SetColors(col);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(tri, 0, true);
            }

            public void Face(Vector3 a, Vector3 b, Vector3 c, Color tint)
            {
                int i = pos.Count;
                var n = Vector3.Cross(b - a, c - a).normalized;
                float light = 1.025f + .324f * Vector3.Dot(n, new Vector3(-.61f, .77f, .18f));
                tint *= light;
                void V(Vector3 v)
                {
                    pos.Add(v);
                    uv.Add(new Vector3(v.x * .73f, v.z * .67f + v.y * .37f));
                    col.Add(tint);
                }

                V(a);
                V(b);
                V(c);
                tri.Add(i);
                tri.Add(i + 1);
                tri.Add(i + 2);
            }

            public void Card(Vector3 p, Vector3 u, Vector3 v, Color c, float a, int type, int cell = 0)
            {
                if (a < .002f)
                    return;
                int i = pos.Count;
                float d = (type == 1 || type == 3) ? .5f : 1f;
                c.a = Clamp01(a);
                void V(float x, float y)
                {
                    pos.Add(p + u * x + v * y);
                    uv.Add(new Vector3((cell % 2 + .5f + .481f * x) * d, (cell / 2 + .5f + .481f * y) * d, type));
                    col.Add(c);
                }

                V(-1, -1);
                V(-1, 1);
                V(1, 1);
                V(1, -1);
                tri.Add(i);
                tri.Add(i + 1);
                tri.Add(i + 2);
                tri.Add(i);
                tri.Add(i + 2);
                tri.Add(i + 3);
            }
        }

        readonly TreantVfx art;
        readonly Surface crust, dust;
        readonly Vector3[] scratch;
        readonly Vector3[][] sections =
        {
            new Vector3[8],
            new Vector3[8],
            new Vector3[7],
            new Vector3[7],
            new Vector3[7],
            new Vector3[7]
        };
        static readonly Vector3 up = Vector3.up;
        Camera cam;
        float floor;
        public TreantGround(Transform parent, TreantVfx art)
        {
            this.art = art;
            crust = new Surface(parent, art.rockShader);
            dust = new Surface(parent, art.dustShader);
            crust.material.SetTexture("_Noise", art.noise);
            dust.material.SetTexture("_Debris", art.debris);
            dust.material.SetTexture("_Leaf", art.leaf);
            dust.material.SetTexture("_Dirt", art.dirt);
            dust.material.SetTexture("_Dust", art.dust);
            dust.material.SetTexture("_Trail", art.trail);
            int longest = 0;
            foreach (var fragment in art.fragments)
                longest = Max(longest, fragment.vertices.Length);
            scratch = new Vector3[longest];
        }

        internal void Clear()
        {
            crust.Clear();
            dust.Clear();
        }

        internal void Dispose()
        {
            crust.Dispose();
            dust.Dispose();
        }

        static float Random01(int s)
        {
            unchecked
            {
                uint x = (uint)s + 21379u;
                x = (x ^ (x >> 16)) * 0x7feb352du;
                x = (x ^ (x >> 15)) * 0x846ca68bu;
                return ((x ^ (x >> 16)) & 0xffff) / 65535f;
            }
        }

        static float Ease(float a, float b, float v) => SmoothStep(0, 1, InverseLerp(a, b, v));
        static readonly Color earth = new Color(.398f, .338f, .277f), loam = new Color(.29f, .265f, .248f), top = new Color(.419f, .411f, .389f), dark = new Color(.119f, .115f, .084f);
        Vector3 forward, sideways, right, above;
        float power;
        bool back;
        Vector3 Orient(float a) => forward * Cos(a) + sideways * Sin(a);
        void Shadow(Vector3 q, float x, float y, float a, float dir)
        {
            q.y = floor + .022f;
            var d = Orient(dir);
            dust.Card(q, d * x, Vector3.Cross(up, d) * y, dark, a * .56f, 0);
        }

        void DrawRock(int i, Vector3 p, Vector3 axis, float twist, Vector3 scale, Color ink)
        {
            if (scale.x < .007f)
                return;
            var rot = Quaternion.AngleAxis(twist, axis) * Quaternion.AngleAxis(Random01(i) * 360, up);
            var piece = art.fragments[i % art.fragments.Length];
            for (int j = 0; j < piece.vertices.Length; j++)
                scratch[j] = p + rot * Vector3.Scale(scale, piece.vertices[j]);
            var t = piece.indices;
            for (int j = 0; j < t.Length; j += 3)
            {
                var a = scratch[t[j]];
                var b = scratch[t[j + 1]];
                var c = scratch[t[j + 2]];
                if (Max(a.y, Max(b.y, c.y)) > floor)
                    crust.Face(a, b, c, ink);
            }
        }

        void Spray(int id, Vector3 p, float t, float peak, float size, bool leaf)
        {
            if (t <= 0 || t >= 1)
                return;
            float a = Random01(id) * 6.283f;
            var d = Orient(a);
            var g = p + d * (.52f + Random01(id + 1) * .51f + (.52f + Random01(id + 3) * 1.66f) * t) * size;
            var h = peak * 4 * t * (1 - t);
            float fade = Ease(0, .13f, t) * Ease(1, .73f, t);
            float spin = a * 4 + t * (6 + Random01(id + 4) * 7);
            float scale = (leaf ? .085f : .052f) * size * (.61f + Random01(id + 6) * 1.48f);
            var tint = leaf ? Color.Lerp(new Color(.25f, .195f, .056f), new Color(.67f, .55f, .20f), Random01(id + 2)) : Color.Lerp(loam, new Color(.69f, .566f, .41f), Random01(id + 2));
            if (leaf)
            {
                g += sideways * Sin(t * 6 + a) * t * .61f;
                h += .52f * Sin(t * PI);
            }

            var u = right * Cos(spin) + above * Sin(spin);
            dust.Card(g + up * (h + .04f), u * scale * (leaf ? .74f : 1), Vector3.Cross(u, cam.transform.forward) * scale * (leaf ? 1.58f : .72f), tint, fade, leaf ? 2 : 1, id % 4);
        }

        void DustBurst(Vector3 p, float t, int key, float amplitude)
        {
            if (t < 0 || t > 1)
                return;
            for (int i = 0; i < 17; i++)
            {
                int id = key + 373 * i;
                float age = (t - .065f * Random01(id)) / (.78f + Random01(id + 1) * .22f);
                if (age < 0 || age >= 1)
                    continue;
                var d = Orient(6.283f * Random01(id + 8));
                float w = (1 - Pow(1 - age, 3));
                float r = (.46f + Random01(id + 9) * .71f) * (.43f + .87f * w) * amplitude;
                float h = (.16f + Random01(id + 2) * .37f) * Sin(age * PI) * amplitude;
                var g = p + d * (.51f + Random01(id + 3) * .54f + (.28f + Random01(id + 4) * 1.22f) * w) * amplitude + up * (h + .085f);
                var tint = Color.Lerp(new Color(.374f, .327f, .259f), new Color(.658f, .597f, .489f), Random01(id + 5));
                float a = Ease(0, .18f, age) * Ease(1, .32f, age);
                dust.Card(g, right * r, above * r * .68f, tint, .37f * a, 3, id % 4);
                if (i % 4 == 1)
                    dust.Card(g, d * r * 1.76f, up * r * .73f, tint, a * .26f, 4);
            }
        }

        void BreakSurface(Vector3 p, float w, int id, bool emerge)
        {
            // The inside edge rises first, then swings outward on a jagged, off-centre seam.
            float lift = Ease(.0f, .38f, w) * Ease(1, .46f, w);
            if (w <= 0 || w >= 1)
                return;
            const int count = 24;
            float radius = power * (back ? .94f : 1);
            Shadow(p, 2.03f * radius, 1.94f * radius, lift * .90f, .51f);
            Shadow(p, 1.73f * radius, 2.0f * radius, lift * .84f, 3.6f);
            for (int i = 0; i < count; i++)
            {
                int n = id + 271 * i;
                var a = 6.283f * (i + Random01(n) * .53f) / count;
                var dir = Orient(a);
                float t = (w - .09f * Random01(n + 6));
                float push = Ease(0, .29f, t);
                float burst = Ease(.24f, .49f, t);
                float close = Ease(.52f, .94f, t);
                if (t <= 0 || t >= .94f)
                    continue;
                const float cut = 1.35f;
                float heave = (push * .23f + burst * .51f) * cut;
                if (!emerge)
                    heave *= .53f;
                float reach = (.69f + Random01(n + 1) * .53f + burst * .59f + close * .16f) * radius;
                var pos = p + dir * reach;
                float size = (.194f + Random01(n + 5) * .27f) * 1.19f;
                float height = size * (.87f + Random01(n + 4) * .36f);
                float elev = (heave * (1 - close) * (.39f + Random01(n + 7) * .32f) - .84f * (1 - lift) - .04f) * radius;
                float twist = (push * 20 + burst * 37) * cut * (1 - close);
                var axis = Vector3.Cross(up, dir);
                DrawRock(n, pos + up * elev, axis, twist, new Vector3(size * 1.25f, height, size * .97f) * radius, Color.Lerp(earth, top, Random01(n + 3)));
                if (t > .22f && t < .83f)
                {
                    float z = InverseLerp(.22f, .83f, t);
                    float bounce = Sin(z * PI);
                    float sz = .055f + .097f * Random01(n + 33);
                    DrawRock(n + 277, pos + dir * .36f + up * (bounce * (.198f + Random01(n + 99) * .21f) - .20f), axis, 152 * z, new Vector3(sz, sz * .81f, sz * .68f), earth);
                }

                Shadow(pos, .82f * radius, .94f * radius, .59f * lift, a);
                if (emerge && i % 2 == 0)
                {
                    float z = InverseLerp(.28f, .84f + Random01(n + 2) * .09f, t);
                    if (z > 0 && z < 1)
                    {
                        float h = (.53f + Random01(n + 5) * 1.13f) * 4 * z * (1 - z) * power * 1.38f;
                        float r = (.072f + .134f * Random01(n + 10)) * 1.43f;
                        Vector3 arc = p + dir * (.63f + z * (1.1f + Random01(n + 4) * 1.24f)) * radius;
                        DrawRock(n + 19, arc + up * (h - .37f), axis, 303 * z + 63, new Vector3(r, r * 1.12f, r * .84f), Color.Lerp(top, earth, Random01(n + 5)));
                        Shadow(arc, r * 2.5f, r * 1.77f, .64f * Sin(PI * z), a);
                    }
                }
            }
        }

        void Track(Vector3 p, Vector3 q, float w, int seed)
        {
            if (w < .18f || w > .93f)
                return;
            for (int i = 0; i < 20; i++)
            {
                int n = seed + 311 * i;
                float v = (i + .5f) / 20;
                float t = (w - (.225f + v * .312f)) / .182f;
                if (t <= 0 || t >= 1)
                    continue;
                var center = Vector3.Lerp(p, q, v) + sideways * (Sin(v * 6.28f) * .28f + Random01(n) * .17f);
                float d = Sin(t * PI);
                float amp = 1.02f;
                Shadow(center, .91f * amp, .84f * amp, .31f * d, 1.74f);
                for (int z = 0; z < 2; z++)
                {
                    int r = n + z * 126;
                    var dir = z == 0 ? sideways : -sideways;
                    var g = center + dir * (.1f + (.3f + .49f * Random01(r + 3)) * t * amp);
                    var sc = new Vector3(.25f + Random01(r) * .21f, .40f, .27f + Random01(r + 5) * .18f) * amp;
                    DrawRock(r, g + up * ((.34f + Random01(r + 1) * .41f) * d * amp - .326f), Vector3.Cross(up, dir), d * 48, sc, Color.Lerp(top, earth, Random01(r + 12)));
                    dust.Card(g + up * (.08f + .29f * d), right * .72f * amp, above * .47f * amp, new Color(.51f, .45f, .37f), .25f * d, 3, r % 4);
                    if (i % 2 == 0)
                        Spray(r + 16, center, t, .47f * amp, .62f, false);
                }
            }
        }

        void Branch(Vector3 start, Vector3 tip, Vector3 bow, float width, float growth, int id, int count, bool spurs = false)
        {
            if (growth <= .006f || width < .004f)
                return;
            const int facets = 7;
            float phase = Random01(id) * 2 * PI;
            int pair = spurs ? 4 : 2;
            var prev = sections[pair];
            var ring = sections[pair + 1];
            var first = start;
            var distance = tip - start;
            Vector3 dir = distance.normalized;
            Vector3 lateral = Vector3.Cross(dir, Abs(dir.y) > .92f ? forward : up).normalized;
            for (int j = 0; j <= count; j++)
            {
                float u = (float)j / count;
                float v = u * growth;
                float lift = 4 * v * (1 - v);
                var p = start + distance * v + bow * lift + lateral * (lift * width * (.54f * Sin(v * 9 + phase) + .35f * Sin(v * 17 + phase)));
                var tangent = (j == 0 ? distance + bow * 4 : p - first).normalized;
                var y = Vector3.Cross(lateral, tangent).normalized;
                var x = Vector3.Cross(tangent, y).normalized;
                float rad = width * Pow(1.001f - u, .54f) * (1 + .093f * Sin(u * 23 + phase));
                for (int k = 0; k < facets; k++)
                {
                    float a = k * 2 * PI / facets + u * 1.54f + phase;
                    ring[k] = p + rad * (x * Cos(a) + y * Sin(a)) * (.87f + Random01(id + 83 * k) * .22f);
                }

                if (j > 0)
                    for (int k = 0; k < facets; k++)
                    {
                        int z = (k + 1) % facets;
                        var ink = Color.Lerp(new Color(.17f, .15f, .133f), new Color(.46f, .38f, .29f), .72f * Random01(id + 43 * k) + .22f * u);
                        crust.Face(prev[k], ring[k], ring[z], ink);
                        crust.Face(prev[k], ring[z], prev[z], ink);
                    }

                if (spurs && j > 2 && j % 4 == 1 && u < .90f)
                {
                    Vector3 prong = (j % 8 > 4 ? 1 : -1) * lateral * .65f + up * .88f + tangent * .72f;
                    Branch(p, p + prong * (rad * 3.33f), tangent * -.075f, rad * .39f, growth, 121 + id + j, 6);
                }

                first = p;
                (prev, ring) = (ring, prev);
            }
        }

        // Rolling crest lifted out of the same knot that the striking hand compresses.
        void WaveCrest(Vector3 a, Vector3 b, float front, int id, int branch)
        {
            const int rings = 52, sides = 8;
            var prev = sections[0];
            var next = sections[1];
            Vector3 first = a;
            for (int j = 0; j <= rings; j++)
            {
                float v = j / (float)rings;
                float wave = front - v;
                float rise = Ease(-.034f, .082f, wave) * Ease(1.38f, .24f, wave);
                float lead = Ease(-.008f, .095f, wave) * Ease(.34f, .079f, wave);
                float bend = .182f * Sin(v * 7.1f) + .074f * Sin(v * 17f + .61f) + .06f * Cos(v * 25.5f);
                float side = branch * (.136f + .27f * Sin(v * PI) + .13f * Cos(v * 11.3f + branch));
                float h = -.39f + rise * (.462f + .087f * Sin(v * 19.2f + branch) + .057f * Cos(v * 36.7f)) + .175f * lead;
                if (branch != 0)
                    h -= .075f + .17f * Sin(v * 12f + branch);
                var pt = Vector3.Lerp(a, b, v) + sideways * (bend + side) + up * h;
                var axis = j == 0 ? up : Vector3.Cross(sideways, (pt - first).normalized);
                float radius = (branch == 0 ? .256f : .091f) * (.85f + .19f * Sin(v * 23 + branch) + .075f * Cos(97 * v)) * Ease(1.06f, .89f, v);
                for (int k = 0; k < sides; k++)
                {
                    float theta = v * 5 + k * 2 * PI / sides + branch;
                    next[k] = pt + radius * (1f + .1f * Sin(k * 7.1f + v * 13)) * (sideways * Cos(theta) + axis * Sin(theta));
                }

                if (j > 0 && Max(pt.y, first.y) > floor - .29f)
                {
                    for (int k = 0; k < sides; k++)
                    {
                        int k1 = (k + 1) % sides;
                        float rib = Random01(k * 43 + id) * .6f + .18f * Random01(id + j / 4);
                        var bark = Color.Lerp(new Color(.138f, .11f, .091f), new Color(.49f, .427f, .352f), rib);
                        crust.Face(prev[k], next[k], next[k1], bark);
                        crust.Face(prev[k], next[k1], prev[k1], bark);
                    }

                    if (branch == 0 && j % 7 == 3 && j < 44)
                    {
                        float sign = j % 14 == 3 ? 1f : -1f;
                        var twig = pt + forward * .61f + sideways * (sign * (.28f + .47f * Random01(j * 207))) + up * (.43f + .37f * Random01(id + j));
                        Branch(pt - up * .12f, twig, -up * .12f + sideways * (.16f * sign), .124f, rise, 302 + j, 8);
                    }
                }

                first = pt;
                (prev, next) = (next, prev);
            }
        }

        // 적중을 0으로 맞춰 뿌리와 흙먼지의 시작 시점을 함께 이동한다.
        void Surge(float f, Vector3 a, Vector3 b)
        {
            if (f < -11 || f > 36)
                return;
            Vector3 to = b - forward * 1.02f;
            float front = (f + 10.5f) / 9.5f;
            for (int r = -1; r <= 1; r++)
                WaveCrest(a, to, front - .038f * Abs(r), 3178 + 6 * r, r);
            for (int j = 0; j < 29; j++)
            {
                int n = 431 + j * 337;
                float v = (j + Random01(n + 1) * .8f) / 29f;
                var g = Vector3.Lerp(a, to, v) + sideways * (.18f * Sin(v * 7.1f) + .096f * Sin(17 * v + .61f));
                float age = (front - v) * 9.5f;
                float w = age / (10 + Random01(n + 4) * 10);
                if (w > 0 && w < 1)
                {
                    float sign = Random01(n + 6) > .48f ? -1 : 1;
                    float power = Sin(PI * Pow(w, .74f));
                    var p = g + sideways * sign * (.177f + (.28f + .65f * Random01(n + 9)) * Ease(0, 1, w));
                    float sc = .14f + .135f * Random01(n + 33);
                    Shadow(g, .57f, .71f, .68f * power, 1.2f);
                    DrawRock(n, p + up * ((.17f + .24f * Random01(n + 4)) * power - .171f), forward, sign * power * (32 + 32 * Random01(n)), new Vector3(sc, sc * 1.5f, sc * 1.34f), Color.Lerp(top, loam, Random01(n + 44)));
                    Spray(n + 67, g, w, .36f + .48f * Random01(n + 6), .42f, false);
                    if (j % 2 == 1)
                    {
                        var sidePt = g - sideways * sign * (.17f + .39f * w) + up * (.48f * power - .19f);
                        DrawRock(n + 41, sidePt, forward, -sign * 76 * power, .63f * new Vector3(sc, .8f * sc, sc), Color.Lerp(top, loam, Random01(n + 2)));
                    }

                    dust.Card(p + up * (.055f + .26f * power), right * (.48f + .38f * w), above * .48f, new Color(.58f, .502f, .39f), .52f * power, 3, j % 4);
                }

                if (j % 3 == 0)
                    Spray(n + 173, g, age / 19f, .43f, .48f, true);
            }

            DustBurst(a, (f + 10.5f) / 17f, 1614, .59f);
            var pivot = b - forward * 1.16f - up * .27f;
            var tip = b + up * 1.4f + forward * .27f;
            float q = Ease(-3, 1.5f, f) * Ease(14, 4, f);
            float t = Ease(0, 4, f);
            Branch(pivot, tip + forward * t * .29f - up * .18f * t, -up * .24f + sideways * .14f, .32f, q, 193, 17, true);
            for (int side = -1; side <= 1; side += 2)
            {
                float height = side > 0 ? .91f : 1.16f;
                Branch(pivot + sideways * .18f * side, b + up * height + sideways * side * .59f, side * sideways * .28f + up * .22f, .184f, Ease(-2, 3, f) * Ease(15, 4, f), 491 + side, 12);
            }

            DustBurst(b, (f + 1) / 19f, 1978, .59f);
            for (int n = 0; n < 17; n++)
                Spray(n * 333 + 154, b, (f - Random01(n) * 2) / (13 + Random01(n + 9) * 13), .43f + Random01(n + 22) * .92f, .58f, n % 4 == 0);
        }

        void Fracture(Vector3 a, Vector3 b, float w, int seed)
        {
            if (w <= 0 || w >= 1)
                return;
            Track(a, b, w, seed);
            BreakSurface(a, (w - .078f) / .449f, seed + 71, false);
            BreakSurface(b, (w - .399f) / .603f, seed + 1331, true);
            DustBurst(a, (w - .145f) / .476f, seed + 12, power);
            DustBurst(b, (w - .41f) / .34f, seed + 2545, .91f * power);
            DustBurst(b, (w - .492f) / .517f, seed + 811, power * 1.22f);
            DustBurst(b, (w - .737f) / .262f, seed + 231, power * .92f);
            for (int j = 0; j < 104; j++)
            {
                int i = seed + j * 279;
                float h = .37f + Random01(i + 9) * 1.49f;
                float t = (w - .49f - .139f * Random01(i + 3)) / (.244f + .124f * Random01(i + 7));
                Spray(i, b, t, power * h * 1.35f, power, false);
                if (j % 2 == 1)
                    Spray(i + 15, a, (w - .163f - .12f * Random01(i + 1)) / .222f, h * .52f * power, power * .76f, false);
            }
        }

        internal void Show(Camera camera, MonsterPerformance motion, float frame, Vector3 home, Vector3 end, Vector3 hand, Vector3 target)
        {
            cam = camera;
            floor = home.y;
            right = cam.transform.right;
            above = cam.transform.up;
            crust.Reset();
            dust.Reset();
            if (art.leaping && motion.action == MonsterActionKey.HeavyAttack)
                Leap(motion, frame, home, end, target);
            else if (motion.action == MonsterActionKey.HeavyAttack)
            {
                back = frame > motion.returning;
                power = back ? .87f : 1.12f;
                var a = back ? end : home;
                var b = back ? home : end;
                a.y = b.y = floor + .008f;
                forward = (b - a).normalized;
                sideways = Vector3.Cross(up, forward);
                int i = (int)frame;
                float w = Mathf.Lerp(art.fracture[i], art.fracture[Min(motion.Last, i + 1)], frame - i);
                Fracture(a, b, w, back ? 37121 : 7427);
            }
            else
            {
                forward = Vector3.ProjectOnPlane(target - home, up).normalized;
                sideways = Vector3.Cross(up, forward);
                hand.y = target.y = floor + .022f;
                Surge(frame - motion.contact, hand, target);
            }

            crust.Commit();
            dust.Commit();
        }
    }
}

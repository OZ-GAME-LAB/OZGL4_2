using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OZGL4.Monsters
{
    // 시안의 물보라, 소환진, 착지 먼지. 한 개체당 면과 빛을 각각 하나의 메시로 모은다.
    internal sealed class MonsterEntranceEffects : System.IDisposable
    {
        static readonly float[] RippleTimes = { 2, 11, 17, 40, 45, 50 };
        static readonly Vector3 up = Vector3.up;
        readonly GameObject root;
        readonly ChaSpellGlow glow;
        readonly Material material;
        readonly Mesh mesh = new() { name = "Entrance particles" };
        readonly List<Vector3> points = new();
        readonly List<Vector2> uv = new();
        readonly List<int> tri = new();
        readonly List<Color32> paint = new();
        readonly Vector3 origin, fw, side;
        readonly float scale, galeDust;
        readonly Camera camera;
        Vector3 lens;

        internal MonsterEntranceEffects(Shader shader, Vector3 home, Vector3 forward, float size, float galeDust)
        {
            origin = home;
            scale = size;
            this.galeDust = galeDust;
            fw = forward;
            side = Vector3.Cross(up, fw);
            camera = Camera.main;
            root = new GameObject("Monster entrance");
            root.transform.position = origin;
            root.transform.localScale = Vector3.one * scale;
            glow = new ChaSpellGlow(root.transform);
            mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = root.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            material = new Material(shader) { mainTexture = Texture2D.whiteTexture, renderQueue = 2998 };
            r.sharedMaterial = material;
        }

        internal void Draw(MonsterEntrance.Style style, float frame, float power, float reveal, Vector3 soul, float weight)
        {
            lens = camera ? camera.transform.forward : Vector3.forward;
            points.Clear();
            uv.Clear();
            tri.Clear();
            paint.Clear();
            glow.Begin();
            switch (style)
            {
                case MonsterEntrance.Style.Tide:
                    Water(frame, power);
                    break;
                case MonsterEntrance.Style.Seal:
                    Seal(frame, power, reveal, (soul - origin) / scale, weight);
                    break;
                case MonsterEntrance.Style.Gale:
                    Gale(frame);
                    break;
            }
            mesh.Clear();
            if (points.Count > 0)
            {
                mesh.SetVertices(points);
                mesh.SetUVs(0, uv);
                mesh.SetColors(paint);
                mesh.SetTriangles(tri, 0);
            }
            glow.EndFrame();
        }

        public void Dispose()
        {
            if (root)
                root.SetActive(false);
            glow.Dispose();
            Object.Destroy(root);
            Object.Destroy(mesh);
            Object.Destroy(material);
        }

        void Dot(Vector3 at, float width, Color color, float alpha) =>
            glow.Dot(origin + at * scale, width * scale, color, alpha);

        static float Scatter(int i) => Mathf.Repeat(Mathf.Sin(2.9162f * i + 5.025f) * 5647f, 1);
        static float Ease(float a, float b, float f) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, f));
        static float Pulse(float a, float b, float c, float d, float t) => Ease(a, b, t) * (1 - Ease(c, d, t));
        static Vector3 Radial(float a) => new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
        static readonly Color ice = new Color(.33f, .83f, 1), sea = new Color(.06f, .74f, .74f), foam = new Color(.74f, 1, 1), violet = new Color(.68f, .56f, 1), dust = new Color(.74f, .53f, .32f);
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col, float opacity, float fade = 1)
        {
            if (opacity <= .002f)
                return;
            int i = points.Count;
            points.Add(a);
            points.Add(b);
            points.Add(c);
            points.Add(d);
            for (int j = 0; j < 4; j++)
            {
                uv.Add(Vector2.one * .5f);
                col.a = opacity * (j < 2 ? 1 : fade);
                paint.Add(col);
            }
            tri.Add(i);
            tri.Add(i + 1);
            tri.Add(i + 2);
            tri.Add(i);
            tri.Add(i + 2);
            tri.Add(i + 3);
        }
        void Line(Vector3 a, Vector3 b, float w, Color c, float opacity)
        {
            var axis = Vector3.Cross(b - a, lens).normalized * w;
            Quad(a + axis, a - axis, b - axis * .25f, b + axis * .25f, c, opacity, .25f);
        }
        void Arc(Vector3 at, float a, float span, float radius, float width, Color col, float alpha, float wave = 0, int count = 64)
        {
            for (int i = 0; i < count; i++)
            {
                float w = a + i * span / count, e = w + span / count;
                float r = radius + wave * Mathf.Sin(w * 8.0f + a), r2 = radius + wave * Mathf.Sin(e * 8.0f + a);
                Quad(at + Radial(w) * r, at + Radial(e) * r2, at + Radial(e) * (r2 + width), at + Radial(w) * (r + width), col, alpha, .42f);
            }
        }
        void Wash(Vector3 center, float age, float size, float phase)
        {
            if (age <= 0 || age >= 1)
                return;
            float tau = 2 * Mathf.PI, r = (.11f + .56f * age) * size, h = .28f * size * Mathf.Sin(Mathf.PI * age);
            var color = new Color(.12f, .68f, .73f);
            for (int j = 0; j < 70; j++)
            {
                Vector3 Point(float q, bool crest)
                {
                    float a = tau * q / 70;
                    var radial = Radial(a);
                    float br = .64f + .15f * Mathf.Sin(a * 5 + phase) + .17f * Mathf.Sin(a * 9.0f + phase) + .10f * Mathf.Sin(a * 17);
                    return center + radial * (r + (crest ? (.024f + br * .13f * age) * size : 0)) + up * (crest ? h * br : 0);
                }
                var top = Point(j, true);
                var end = Point(j + 1, true);
                float alpha = .55f * Pulse(0, .19f, .46f, 1, age) * (.82f + .18f * Mathf.Sin(1.875f * j + phase));
                Quad(top, end, Point(j + 1, false), Point(j, false), color, alpha, .13f);
                Line(top, end, .008f * size, foam, alpha * 1.15f);
                if (j % 4 == 0)
                    Dot(top, .051f * size, foam, alpha * .73f);
            }
        }
        void Water(float f, float power)
        {
            Vector3 at = up * .019f;
            var source = at - fw * (1 - Ease(17, 41, f)) * 1.14f;
            Wash(at - fw * 1.29f, (f - 12) / 22, 1.04f, 2);
            Wash(at + side * .13f + fw * .17f, (f - 40) / 14, .64f, 1);
            Wash(at - side * .14f, (f - 42) / 15, .55f, 3);
            float ripple = Ease(0, 27, f);
            float pool = .07f + .84f * ripple + .13f * Ease(41, 49, f);
            if (power > .001f)
            {
                for (int ring = 0; ring < 6; ring++)
                    Arc(source, ring * .2f + f * .018f, Mathf.PI * 2, .01f, pool * (1 - ring * .13f), new Color(.03f, .34f, .4f), power * .22f, .018f);
                Dot(source + up * .14f, 1.58f, sea, .48f * power);
            }
            foreach (float seed in RippleTimes)
            {
                float t = Mathf.InverseLerp(seed, seed + 34, f);
                if (t <= 0 || t >= 1)
                    continue;
                var pos = at - fw * (seed < 20 ? 1.14f : 0);
                float radius = .17f + 1.13f * (1 - (1 - t) * (1 - t));
                for (int j = 0; j < 5; j++)
                    Arc(pos, seed + j * 1.257f + t * .46f, 1.10f, radius, .005f + .015f * (1 - t), j % 2 == 0 ? foam : sea, .77f * Pulse(0, .12f, .33f, 1, t), .02f, 19);
            }
            for (int j = 0; j < 92; j++)
            {
                bool burst = j < 54;
                float a = j * 2.4f, h = Scatter(j + 10), s = Scatter(4 * j + 37);
                float start = (burst ? 13 : 40) + 5 * Scatter(j + 105), age = (f - start) / (15 + 18 * h);
                if (age <= 0 || age >= 1)
                    continue;
                var org = at - (burst ? fw * 1.15f : Vector3.zero);
                var vec = Radial(a);
                float top = (burst ? .82f : .33f) * (.28f + h * .77f);
                Vector3 Path(float u) => org + vec * (.10f + .25f * s + (.33f + .78f * s) * u) + up * (top * 4 * u * (1 - u));
                var end = Path(age);
                var from = Path(Mathf.Max(0, age - .066f));
                float fade = Pulse(0, .09f, .56f, 1, age);
                Line(end, from, .004f + .008f * s, Color.Lerp(sea, foam, h), .76f * fade);
                Dot(end, .024f + .059f * s, foam, .85f * fade);
                if (j % 3 == 0)
                    Dot(from, .21f, sea, .27f * fade);
            }
        }
        void Seal(float f, float power, float form, Vector3 soul, float weight)
        {
            var at = up * .022f;
            float rev = Ease(0, 20, f);
            float clash = Pulse(45, 52, 54, 72, f);
            if (clash > 0)
            {
                float t = Ease(44, 72, f);
                for (int j = 0; j < 7; j++)
                    Arc(at, j * .8976f - .21f + t * .22f, .60f, .19f + .90f * t, .014f * (1 - t), ice, .55f * clash, 0, 14);
                Dot(soul - up * .047f, .43f, ice, .28f * clash);
            }
            if (power > .001f)
            {
                float rad = .45f + .44f * rev - .04f * clash;
                for (int j = 0; j < 16; j++)
                {
                    float angle = 2 * Mathf.PI * j / 16 - f * .009f;
                    float core = rad * .63f;
                    float env = power * (.44f + .22f * Mathf.Cos(j * 1.71f + f * .16f));
                    Arc(at, angle, .27f, core, .0065f, ice, env, 0, 10);
                    var pt = at + Radial(angle) * rad * .80f;
                    var h = Radial(angle + 1.57f) * .024f;
                    var d = Radial(angle) * .039f;
                    Quad(pt - d, pt + h, pt + d, pt - h, foam, env, .58f);
                }
                Arc(at, 0, Mathf.PI * 2, .001f, rad, new Color(.16f, .08f, .37f), power * .45f);
                for (int j = 0; j < 8; j++)
                {
                    float a = j * Mathf.PI * .25f + f * .011f;
                    Arc(at, a, .69f, rad, .015f, ice, power, 0, 12);
                    Arc(at, a + .02f, .72f, rad - .062f, .008f, violet, power, 0, 12);
                    float phi = a - .013f;
                    var mark = Radial(phi) * rad + at;
                    Line(mark, at + Radial(phi + .18f) * (rad - .25f), .016f, ice, power);
                    Line(mark, at + Radial(phi - .18f) * (rad - .25f), .016f, ice, power);
                    Dot(mark, .14f, ice, power * .73f);
                }
                Dot(at, 1.97f, violet, .32f * power);
                for (int j = 0; j < 44; j++)
                {
                    float t = Mathf.Repeat(f * .011f * (.64f + Scatter(j)) + Scatter(72 + j), 1);
                    var axis = Radial(j * 2.4f - f * .016f);
                    var spot = at + axis * (.73f - .43f * t + .17f * Scatter(j * 2 + 7)) + up * (t * (.84f + Scatter(j + 60)));
                    float o = power * Pulse(0, .18f, .58f, 1, t);
                    Line(spot, spot - up * (.035f + Scatter(j + 20) * .16f), .006f, ice, .7f * o);
                    Dot(spot, .059f, foam, o * .72f);
                    if (j % 3 == 0)
                        Dot(spot, .52f, violet, .16f * o);
                }
                for (int j = 0; j < 13; j++)
                {
                    float a = j * 2.4f + f * .02f;
                    Dot(at + Radial(a) * (.34f + .4f * Scatter(j)) + up * (.12f + Scatter(j + 20) * .33f), .92f, new Color(.24f, .16f, .46f), power * .27f);
                }
            }
            float k = Ease(.71f, .96f, form) * weight;
            if (k > 0)
            {
                Dot(soul, .50f, ice, k * .46f);
                for (int j = 0; j < 9; j++)
                {
                    float t = j / 8f;
                    var pos = soul + up * (t * (.176f + .047f * clash)) + side * .026f * Mathf.Sin(f * .143f + 2 * t) - fw * .035f * t;
                    Dot(pos, .166f * (1 - .72f * t), ice, .66f * k * (1 - t));
                    Dot(pos, .067f * (1 - .62f * t), foam, .8f * k * (1 - t));
                }
            }
        }
        void Gale(float f)
        {
            if (f < 29 || f > 116)
                return;
            float spread = Mathf.SmoothStep(1, 1.33f, Mathf.InverseLerp(57, 85, f));
            root.transform.localScale = new Vector3(spread, 1.04f, spread) * scale;
            var at = up * .019f;
            for (int j = 0; j < 112; j++)
            {
                bool big = j < 42;
                float a = j * 2.4f;
                var dir = Radial(a);
                float h = Scatter(j + 23), stretch = Scatter(2 * j + 41);
                float t = (f - (big ? 61 : 58) - Scatter(92 + j) * (big ? 9 : 14)) / (21 + h * 19);
                if (t < 0 || t > 1)
                    continue;
                float curve = 1 - (1 - t) * (1 - t);
                var pos = at + dir * (.17f + curve * (.62f + stretch * 1.02f)) + up * (.068f + Mathf.Sin(t * Mathf.PI) * (.09f + .35f * h));
                float w = Pulse(0, .16f, .45f, 1, t) * galeDust;
                if (big)
                {
                    Dot(pos, .52f + .76f * t, dust, .275f * w);
                    Dot(pos + up * .16f, .31f + .67f * t, new Color(.89f, .74f, .49f), w * .15f);
                }
                else
                {
                    float b = t * 17 + j;
                    var r = (up * Mathf.Cos(b) + side * Mathf.Sin(b)) * (.008f + .023f * h);
                    var x = dir * (.018f + .053f * stretch);
                    Quad(pos - x, pos + r, pos + x, pos - r, Color.Lerp(new Color(.16f, .09f, .04f), dust, h), w, .92f);
                }
            }
            for (int j = 0; j < 9; j++)
            {
                float t = (f - 61 - j * .94f) / 23;
                if (t <= 0 || t > 1)
                    continue;
                Arc(at, j * 2.4f + t * .4f, .53f, .46f + t * 1.34f, .031f, dust, .38f * galeDust * Pulse(0, .24f, .4f, 1, t), .01f, 12);
            }
        }
    }
}

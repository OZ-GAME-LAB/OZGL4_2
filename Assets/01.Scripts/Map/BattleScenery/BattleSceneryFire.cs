using System.Collections.Generic;
using UnityEngine;

namespace GameLab.Scenery
{
    // 전투마다 메시 하나를 만들고 같은 버퍼에서 숯, 불꽃과 연기를 갱신한다.
    internal sealed class BattleSceneryFire
    {
        readonly BattleSceneryAtmosphere data;
        readonly Transform view;
        static readonly Vector3 up = Vector3.up;
        readonly Vector3 back;
        readonly List<Vector3> vertices = new(3500);
        readonly List<Vector4> st = new(3500);
        readonly List<Color> paint = new(3500);
        readonly List<int> triangles = new(5100);
        readonly List<int> ashFaces = new(360);
        internal Mesh Mesh { get; } = new Mesh
        {
            name = "Embers"
        };

        internal BattleSceneryFire(BattleSceneryAtmosphere data, Transform view)
        {
            this.data = data;
            this.view = view;
            back = Vector3.ProjectOnPlane(view.forward, up).normalized;
            Mesh.MarkDynamic();
        }

        // 분포와 흔들림은 맵에 저장된 시드로 계산한다. 전투 난수는 쓰지 않는다.
        static float Noise(float s) => Mathf.Repeat(Mathf.Sin(53.89f * s + 17.312f) * 417.316f, 1f);
        static float Ramp(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));
        // mode는 Crucible 셰이더의 도형 번호, frame은 불꽃 또는 연기 아틀라스의 재생 위치다.
        void Vertex(Vector3 at, float x, float y, Color c, int mode, float frame)
        {
            vertices.Add(at);
            paint.Add(c);
            st.Add(new Vector4(x, y, mode, frame));
        }

        void Quad(Vector3 p, Vector3 x, Vector3 y, Color c, int mode, float frame = 0)
        {
            Vertex(p - x - y, -1, -1, c, mode, frame);
            Vertex(p + x - y, 1, -1, c, mode, frame);
            Vertex(p - x + y, -1, 1, c, mode, frame);
            Vertex(p + x + y, 1, 1, c, mode, frame);
            Face();
        }

        void Face()
        {
            int k = vertices.Count - 4;
            triangles.Add(k);
            triangles.Add(k + 1);
            triangles.Add(k + 2);
            triangles.Add(k + 1);
            triangles.Add(k + 3);
            triangles.Add(k + 2);
        }

        void Scorch(float t, bool quiet)
        {
            foreach (var b in data.marks)
            {
                Quad(b.position, b.x, b.y, new Color(.75f * b.hot, 0, 0, b.crust * .55f), 19, b.seed);
                Quad(b.position + up * .005f, b.x * 1.38f, b.y * 1.23f, new Color(.0024f, .0018f, .0015f, b.crust * .19f), 3, b.seed + .036f);
            }

            foreach (var e in data.cracks)
            {
                float wave = quiet ? .73f : .91f + .079f * Mathf.Sin(t * 2.2f + e.seed + 4.9f * e.u) + .06f * Mathf.Sin(t * 4.4f - e.seed - e.u * 2);
                var a = e.color;
                var b = e.nextColor;
                a.r *= wave;
                b.r *= wave;
                Vertex(e.left, e.u, -1, a, 12, e.seed);
                Vertex(e.right, e.u, 1, a, 12, e.seed);
                Vertex(e.nextLeft, e.nextU, -1, b, 12, e.seed);
                Vertex(e.nextRight, e.nextU, 1, b, 12, e.seed);
                Face();
            }
        }

        void Charcoal(float t)
        {
            void Piece(Vector3 a, Vector3 b, Vector3 c, Color color)
            {
                int i = vertices.Count;
                Vertex(a, 0, 0, color, 1, 0);
                Vertex(b, 0, 0, color, 1, 0);
                Vertex(c, 0, 0, color, 1, 0);
                triangles.Add(i);
                triangles.Add(i + 1);
                triangles.Add(i + 2);
            }

            foreach (var s in data.shards)
            {
                float v = s.heat * (.77f + .23f * Mathf.Sin(t * 1.8f + s.seed)) * (.3f + .7f * Noise(s.seed + 6));
                float g = .041f + Noise(s.seed + 7) * .062f;
                Piece(s.a, s.b, s.high, new Color(.017f, .013f, .012f, .82f));
                Piece(s.b, s.c, s.high, new Color(.048f + v * .25f, .036f + v * .026f, .03f, .78f));
                Piece(s.c, s.d, s.high, new Color(.063f + v * .72f, .048f + v * .091f, .039f, .844f));
                Piece(s.d, s.a, s.high, new Color(g + .26f * v, g * .91f, g * .77f, .86f));
                if (s.heat > .089f && Noise(s.seed + 116) > .34f)
                {
                    var along = (s.c - s.a) * .29f;
                    var width = (s.b - s.d) * .219f;
                    var p = s.high + up * .0027f;
                    Quad(p, along, width, new Color(1.95f, .148f, .027f, v * .65f), 9, s.seed);
                    Quad(p, along * 2.52f, width * 3.1f, new Color(.89f, .078f, .013f, v * .268f), 2);
                }
            }
        }

        void HeatAir(float t, float breeze)
        {
            var side = view.right;
            var forward = view.forward;
            var rise = Vector3.Lerp(up, view.up, .42f).normalized;
            foreach (var s in data.plumes)
            {
                if (s.shimmer <= 0)
                    continue;
                float k = s.seed + 6;
                float h = Mathf.Min(s.rise * .98f, 2.83f);
                var foot = s.position + up * .105f - forward * (s.depth * .63f);
                var peak = foot + rise * h + side * (s.lean * .24f * breeze) - forward * (s.depth * .38f);
                var width = side * (s.width * 1.04f);
                var tint = new Color(.23f, 0, 0, s.shimmer * (.90f + .07f * Mathf.Sin(t * 1.34f + k) + .03f * Mathf.Sin(4 * t - k)));
                Vertex(foot - width, 0, -1, tint, 32, k);
                Vertex(foot + width, 0, 1, tint, 32, k);
                Vertex(peak - width * .79f, 1, -1, tint, 32, k);
                Vertex(peak + width * .79f, 1, 1, tint, 32, k);
                Face();
            }
        }

        void Smoke(float t, float breeze)
        {
            var side = view.right;
            var sky = view.up;
            var forward = view.forward;
            var rise = Vector3.Lerp(up, sky, .29f).normalized;
            void Wisp(Vector3 p, Vector3 u, Vector3 v, Color col, float frame)
            {
                int i = vertices.Count;
                Vertex(p - u - v, 0, 0, col, 4, frame);
                Vertex(p + u - v, 1, 0, col, 4, frame);
                Vertex(p - u + v, 0, 1, col, 4, frame);
                Vertex(p + u + v, 1, 1, col, 4, frame);
                ashFaces.Add(i);
                ashFaces.Add(i + 1);
                ashFaces.Add(i + 2);
                ashFaces.Add(i + 1);
                ashFaces.Add(i + 3);
                ashFaces.Add(i + 2);
            }

            foreach (var s in data.plumes)
            {
                var k = s.seed;
                int layers = s.rise < 1.4f ? 4 : 6;
                for (int j = 0; j < layers; j++)
                {
                    float z = k * 2.21f + j * 15.29f;
                    float u = Mathf.Repeat((j + Noise(13 * k) * .7f) / layers + t * (.227f + Noise(k + 1) * .072f), 1);
                    float life = Ramp(.025f, .27f, u) * (1 - Ramp(.41f, .957f, u));
                    float curl = Mathf.Sin(k + u * 7.91f - 1.61f * t);
                    float loft = u * (1.14f - .14f * u);
                    float drift = (.53f + u * .88f) * s.lean * loft * (.61f + breeze * .49f);
                    float wobble = s.width * loft * (.406f * curl + .19f * Mathf.Sin(u * 14 - 2 * t + z));
                    float r = s.width * (.375f + .69f * u) * (.91f + .22f * Noise(z + 2));
                    float power = s.density * life * (.85f + .25f * Noise(z + 19));
                    var p = s.position + rise * (.096f + loft * s.rise) + side * (drift + wobble) - forward * ((.21f + .91f * loft) * s.depth);
                    // 동굴 입구에서는 바위 턱을 타고 앞으로 퍼진다.
                    if (s.depth > 3)
                    {
                        p += side * (.35f * loft * Mathf.Sin(t * 1.7f + k - loft * 6.9f)) - forward * (1.44f * Ramp(.12f, .61f, u));
                    }

                    float twist = .32f * curl + .16f * Mathf.Sin(k + 3 * u + t) + .25f * (Noise(z + 9) - .5f) - s.lean * .17f;
                    var x = side + sky * twist;
                    var y = sky - side * twist;
                    var edge = p + side * (.27f * r * curl) + sky * .09f * r;
                    Quad(edge, x * (1.09f * r), y * (1.21f * r), new Color(.14f * (1 - u) + .055f, .061f, .058f, .173f * power), 14, z + 3.78f);
                    var red = (1 - Ramp(.095f, .35f, u));
                    float light = (s.depth > 1.17f ? .0097f : .014f) + .0085f * Noise(z + 13) + .028f * Ramp(.48f, 1f, u);
                    float frame = Mathf.Repeat(.076f * Noise(z + .56f) + u * (.747f + .162f * Noise(z + 151)), 1);
                    var dark = new Color(light + .137f * red, light * .88f + .029f * red, light * .86f + .0019f * red, (s.depth > 1.17f ? .733f : .619f) * power);
                    // 불에 가까운 가장자리가 검은 연기의 안쪽보다 먼저 그려진다.
                    float eddy = (.78f + .32f * Mathf.Sin(z + 5 * u - t * 1.17f)) * r;
                    if (j % 2 == 1)
                    {
                        var rim = p + x * (r * (.54f + .11f * curl) * (Mathf.Sin(z) > 0 ? 1 : -1)) + y * (r * (.04f - .268f * red));
                        Wisp(rim, -x * eddy * .916f, y * eddy * .689f, new Color(.082f + .24f * red, .069f + .043f * red, .068f, .291f * power), .14f + frame * .74f);
                    }

                    Wisp(p, x * (r * (j % 2 == 0 ? 1 : -1)), y * (1.29f * r), dark, frame);
                    // 아래쪽에만 옅은 불빛을 남긴다.
                    var puff = p - side * r * (.51f + .23f * curl) * (j % 2 == 0 ? 1 : -1) + sky * r * .27f;
                    Quad(puff, x * (r * .52f), y * (r * .87f), new Color(.076f + .34f * red, .058f + .051f * red, .048f, (.28f + .14f * Ramp(.39f, .59f, u)) * power), 14, z + 7.28f);
                    var wisp = p + side * (r * (.45f + .36f * Noise(z + 8)) * (j % 2 == 0 ? 1 : -1)) + sky * (r * (.09f + .19f * curl));
                    Wisp(wisp, x * (.78f * r), y * (.92f * r), new Color(.042f + .126f * red, .036f + .026f * red, .033f, .304f * power), 1f - frame);
                }
            }
        }

        void Wick(Vector3 origin, Vector3 axis, Vector3 side, Color tint, float frame, float seed)
        {
            // 불꽃 아랫부분이 땔감에 스며들게 한다.
            var low = tint;
            low.a = 0;
            var mid = tint;
            mid.a *= .72f;
            float h0 = .128f + .043f * Noise(seed + 16);
            float h1 = .198f - .027f * Noise(seed - 9);
            var y0 = origin - axis * .083f;
            var a = origin - side + axis * (h0 - .116f);
            var b = origin + side + axis * (h1 - .13f);
            Vertex(y0 - side, -1, -1, low, 13, frame);
            Vertex(y0 + side, 1, -1, low, 13, frame);
            Vertex(a, -1, h0 * 2 - 1, mid, 13, frame);
            Vertex(b, 1, h1 * 2 - 1, mid, 13, frame);
            Face();
            Vertex(a, -1, h0 * 2 - 1, mid, 13, frame);
            Vertex(b, 1, h1 * 2 - 1, mid, 13, frame);
            Vertex(origin - side + axis * .924f, -1, 1, tint, 13, frame);
            Vertex(origin + side + axis * .924f, 1, 1, tint, 13, frame);
            Face();
        }

        internal void Draw(float t, bool quiet)
        {
            var right = view.right;
            var sky = view.up;
            var away = view.forward;
            var vert = Vector3.Lerp(up, sky, .29f).normalized;
            float breeze = .77f + .176f * Mathf.Sin(t * .937f) + .13f * Mathf.Sin(t * 2.135f + 1.32f);
            float weight = quiet ? .64f : 1;
            vertices.Clear();
            paint.Clear();
            triangles.Clear();
            ashFaces.Clear();
            st.Clear();
            Scorch(t, quiet);
            Charcoal(t);
            if (!quiet)
                HeatAir(t, breeze);
            foreach (var s in data.fires)
            {
                float k = s.seed;
                var p = s.position;
                float heat = s.heat * weight;
                var along = s.along;
                float h = (.86f + .11f * Mathf.Sin(4.72f * t + k) + .098f * Mathf.Sin(8.19f * t + 2 * k) + .135f * Mathf.Sin(2.13f * t - k * 1.7f));
                // 불이 난 자리와 주변의 작은 숯 조각.
                if (s.rise > .05f)
                {
                    Quad(p + up * .023f, along * s.span * .58f, back * s.span * .26f, new Color(.47f * h, 0, 0, .22f), 19, k);
                    Quad(p + up * .06f, along * s.span * 1.2f, back * (s.span * .64f), new Color(.9f, .071f, .009f, .19f * h * heat), 2);
                }

                var baseGlow = p + up * (.18f * s.rise + .016f) - away * .03f;
                Quad(baseGlow, right * (.43f + s.span * .72f), sky * (.28f + s.rise * .64f), new Color(.78f, .056f, .008f, .21f * heat * h), 2);
                for (int j = 0; j < 9; j++)
                {
                    float z = k + 7.716f * j;
                    var ember = p + along * ((Noise(z) - .5f) * s.span * .93f) + back * (.15f * s.span * (Noise(z + 11) - .5f)) + up * (.034f + .046f * Noise(z + 31));
                    float size = (.016f + .075f * Noise(z + 62)) * Mathf.Min(1, s.span);
                    float hot = Mathf.Clamp01(.47f + .51f * Mathf.Sin(2.61f * t + z) + .18f * Mathf.Sin(4.7f * t + 3 * z));
                    var coalDir = along + sky * (.76f * (Noise(z + 8) - .5f));
                    ember += back * (s.span * .27f * (Noise(z + 27) - .5f));
                    Quad(ember, coalDir * (size * .71f), sky * (.009f + .022f * Noise(z + 6)), new Color(1.62f, .039f + hot * .11f, .009f, heat * (.23f + .39f * hot)), 9);
                    Quad(ember, along * size * 2.3f, sky * .088f, new Color(.84f, .034f, .008f, .19f * heat * h), 2);
                }
            }

            foreach (var c in data.cinders)
            {
                var dir = c.b - c.a;
                var side = Vector3.Cross(dir, away).normalized;
                var at = (c.a + c.b) * .5f;
                float h = weight * (.62f + .16f * Mathf.Sin(2.35f * t + c.phase) + .17f * Mathf.Sin(5.25f * t - c.phase));
                Quad(at, dir * .73f, side * c.width * 7.2f, new Color(.98f, .052f, .006f, h * .42f), 2);
                Quad(at, dir * .51f, side * c.width, new Color(1.85f, .125f, .021f, h), 9);
            }

            foreach (var s in data.fires)
            {
                if (s.rise < .05f)
                    continue;
                float k = s.seed;
                float hot = s.heat * weight;
                int tongues = s.span > 1.05f ? 5 : (s.span > .47f ? 3 : 2);
                for (int j = 0; j < tongues; j++)
                {
                    float z = k + j * 13.17f;
                    float factor = j == 0 ? 1f : j == 1 ? .84f : (.23f + .41f * Noise(z + 1));
                    float u = j == 0 ? 0 : j == 1 ? -.084f : (j % 2 == 0 ? 1 : -1) * (.22f + .21f * Noise(z + 38));
                    float w = s.span * (j == 1 ? .56f : .78f) * factor;
                    bool tall = j == 1 || j == 4;
                    float h = s.rise * factor * (j == 1 ? 2.16f : 1.18f) * (.9f + .17f * Noise(z - 1));
                    var p = s.position + s.along * (u * s.span) + back * ((Noise(z + 5) - .5f) * w * .38f);
                    var axis = vert + right * (s.drift * (.09f + .065f * breeze + .031f * Mathf.Sin(t * 3 + z)));
                    float frame = Mathf.Repeat(t * (18.38f + Noise(z + 2.73f) * 9.5f) + Noise(z + 5.8f) * 64, 64);
                    var tint = new Color(.83f + .115f * Noise(z), .56f + .18f * Noise(z + 11f), tall ? 1 : 0, hot * (j == 0 ? .78f : j == 1 ? .74f : .68f));
                    Wick(p, axis * h, (right + sky * (.24f * (Noise(z + 7) - .5f))) * (Noise(z + 13) < .5f ? -w : w), tint, frame, z);
                }
            }

            if (!quiet)
                foreach (var s in data.fires)
                {
                    float k = s.seed;
                    var drift = right * s.drift;
                    for (int j = 0; j < 6 && s.smoke > 0; j++)
                    {
                        float z = k + j * 18.103f;
                        float age = Mathf.Repeat((j + Noise(k + 14.1f) * .6f) / 6 + t * (.208f + Noise(k + 4) * .065f), 1f);
                        float opacity = Ramp(.04f, .38f, age) * (1 - Ramp(.51f, 1, age));
                        float spin = Mathf.Sin(k + t * 1.37f + age * 5.23f);
                        float y = s.rise * .2f + (.027f + age) * s.trail;
                        var p = s.position + up * y + drift * (y * (.17f + age * breeze * .37f)) + right * (.165f * spin * s.span) - away * (.28f * s.rise + .55f * age);
                        float width = (.19f + .084f * s.span + .136f * s.trail) * (.56f + age * 1.14f) * (.86f + .34f * Noise(z + 14));
                        float ash = .54f * s.smoke * opacity * (.73f + .27f * Noise(z + 11));
                        var c = new Color(.15f + .26f * (1 - age), .094f + .033f * age, .075f + .046f * age, ash);
                        Quad(p, right * width * (1 + .23f * age), sky * (width * 1.29f) + drift * (width * .13f), c, 14, z);
                    }

                    int n = s.rise >= 1 ? 8 : s.span >= .6f ? 6 : 3;
                    for (int j = 0; j < n; j++)
                    {
                        float z = k + 21.427f * j;
                        float age = Mathf.Repeat((.5f + .67f * Noise(z + 7)) * t + Noise(z - 11), 1);
                        float opacity = Ramp(.09f, .24f, age) * (1 - Ramp(.39f, .89f, age));
                        float hot = opacity * s.heat * (.6f + .4f * Noise(z + 15));
                        var velocity = (.76f + .42f * Noise(z + 18)) * (.28f + s.trail * .64f);
                        float h = velocity * age * (1.44f - .51f * age);
                        var spot = s.position + up * h + s.along * (s.span * (Noise(z + 3.1f) - .5f) * .81f) + drift * (breeze * h * .31f) + right * (Mathf.Sin(z + 4 * age) * .07f);
                        var axis = (up + drift * (breeze * .27f) + right * (.32f * Mathf.Sin(z + 3 * age))).normalized;
                        float radius = .0065f + .012f * Noise(z + 5);
                        Quad(spot, axis * radius * (1.25f + 1.13f * Noise(z + 8)), Vector3.Cross(away, axis).normalized * radius, new Color(3.43f, .18f + .68f * (1 - age), .025f, hot), 9);
                        Quad(spot, right * radius * 3.7f, sky * radius * 3.7f, new Color(1.02f, .106f, .011f, hot * .36f), 2);
                    }
                }

            if (!quiet)
                Smoke(t, breeze);
            // 동작 줄이기를 전환할 때만 삼각형 수가 달라진다.
            bool rebuild = Mesh.vertexCount != vertices.Count;
            if (rebuild)
                Mesh.Clear();
            Mesh.SetVertices(vertices);
            Mesh.SetUVs(0, st);
            Mesh.SetColors(paint);
            if (!rebuild)
                return;
            Mesh.subMeshCount = 2;
            Mesh.SetTriangles(triangles, 0, false);
            Mesh.SetTriangles(ashFaces, 1, true);
        }
    }
}

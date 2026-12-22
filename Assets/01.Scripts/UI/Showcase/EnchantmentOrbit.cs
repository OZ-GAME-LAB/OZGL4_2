using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 수정과 장비 홈 사이의 궤적. 좌표 원점은 장비 홈 중심
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class EnchantmentOrbit : MaskableGraphic
    {
        enum Phase { Hidden, Arrival, Ambient, Infusion }
        Phase phase;
        static readonly Color ivory = new Color(1, .966f, .857f);
        Color hue;
        VertexHelper vh;
        float age, push, seconds, impact, stamp, waveRadius;
        int rank;

        internal void Arrive(float elapsed, float pan, float radius)
        {
            phase = Phase.Arrival;
            age = elapsed;
            push = pan;
            waveRadius = radius;
            SetVerticesDirty();
        }

        internal void Show(Vector4 clock)
        {
            phase = Phase.Infusion;
            age = clock.x; rank = (int)clock.y; impact = clock.z; stamp = clock.w;
            hue = rank switch { 1 => new Color(.32f, .57f, 1), 2 => new Color(.13f, .8f, 1), _ => new Color(.53f, .33f, 1) };
            SetVerticesDirty();
        }

        internal void Rest(bool still)
        {
            phase = still ? Phase.Hidden : Phase.Ambient;
            SetVerticesDirty();
        }

        void Update()
        {
            seconds += Time.unscaledDeltaTime;
            if (phase == Phase.Ambient) SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper source)
        {
            vh = source;
            vh.Clear();
            switch (phase)
            {
                case Phase.Arrival: Opening(age, push); break;
                case Phase.Ambient: Sky(); break;
                case Phase.Infusion: Draw(age); break;
            }
            vh = null;
        }

        static float Sat(float t) => Mathf.Clamp01(t);
        static float Ease(float a, float b, float t) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));
        static float Hash(int i) => Mathf.Repeat(Mathf.Sin(i * 93.5481f + 137.9f) * 3812.201f, 1);
        static float Burn(float x) => Mathf.Exp(-x * x);
        static Vector2 Ray(float angle) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        static Vector2 Across(Vector2 u) => new Vector2(-u.y, u.x);
        void Quad(Vector2 p, Vector2 u, Vector2 v, Color c, float energy)
        {
            if (energy < .002f) return;
            int k = vh.currentVertCount;
            c.a = Sat(energy);
            vh.AddVert(p - u - v, c, new Vector2(-1, -1));
            vh.AddVert(p - u + v, c, new Vector2(-1, 1));
            vh.AddVert(p + u + v, c, new Vector2(1, 1));
            vh.AddVert(p + u - v, c, new Vector2(1, -1));
            vh.AddTriangle(k, k + 1, k + 2); vh.AddTriangle(k, k + 2, k + 3);
        }
        void Spot(Vector2 p, float r, Color c, float a) => Quad(p, Vector2.right * r, Vector2.up * r, c, a);
        void Streak(Vector2 p, Vector2 trail, float r, Color c, float a)
        {
            if (a < .002f) return;
            Vector2 u = trail.normalized;
            Quad(p - trail * .35f, trail + u * r * 2, Across(u) * r, c, a);
        }
        void Shine(Vector2 pos, float r, Color c, float e)
        {
            if (e < .002f) return;
            Spot(pos, r * .88f, c, .085f * e);
            Spot(pos, r * .32f, c, .34f * e);
            Spot(pos, r * .117f, ivory, e);
            Quad(pos, Vector2.right * r, Vector2.up * 2.4f, ivory, .73f * e);
            Quad(pos, Vector2.up * (r * .38f), Vector2.right * 1.55f, c, .64f * e);
        }

        static readonly Color ice = new Color(.41f, .8f, 1);
        static readonly Color cream = new Color(1, .69f, .25f);
        static readonly Vector2 moon = new Vector2(-391.8f, 50.6f);
        void Star(Vector2 p, float size1, Color c, float strength, float phase)
        {
            if (strength < .003f) return;
            var axis = Ray(phase);
            Spot(p, size1 * 1.6f, c, .115f * strength);
            Spot(p, size1 * .47f, c, .43f * strength);
            Spot(p, size1 * .17f + 1, ivory, strength);
            float half = 1.22f + .04f * size1;
            Quad(p, axis * size1, Across(axis) * half, c, strength);
            Quad(p, Across(axis) * (size1 * 1.32f), axis * (half * .88f), ivory, strength);
        }
        Vector2 PathBetween(Vector2 left, Vector2 right, float w, int arm, bool incoming)
        {
            float arc = Mathf.Sin(w * Mathf.PI);
            var s = (arm % 2 == 1 ? -1 : 1);
            float k = (arm + 1) / 2;
            float height = incoming ? 50f - 65 * k : -19f + 19 * k;
            float lift = arc * (height + Mathf.Sin(w * 5.6f + k * 2.3f) * s * (7 + 10 * k) * (incoming ? 1 : .47f));
            return Vector2.Lerp(left, right, w) + new Vector2(0, lift);
        }
        void Stream(Vector2 start, Vector2 end, float elapsed, float span, Color c, bool incoming)
        {
            int count = incoming ? 3 : 2;
            for (int arm = 0; arm < count; arm++)
            {
                float v = (elapsed - arm * .057f) / (span - .048f * arm);
                if (v < 0 || v > 1.31f) continue;
                float w = Sat(v);
                float a = (.52f + .48f * (arm == 0 ? 1 : 0)) * Ease(0, .12f, v) * (1 - Ease(.83f, 1.3f, v));
                float at = w * (1.06f - .06f * w);
                var loc = PathBetween(start, end, at, arm, incoming);
                float len = arm == 0 ? .49f : .37f;
                for (int n = 0; n < 82; n++)
                {
                    float tail = n / 82f;
                    float point = at - len * tail;
                    if (point < .001f) break;
                    var p = PathBetween(start, end, point, arm, incoming);
                    var old = PathBetween(start, end, point - .014f, arm, incoming);
                    float t = 1 - tail;
                    float k = t * t * a;
                    Streak(p, (p - old) * 1.5f, 2.08f * t + .33f, c, .35f * k);
                    if (arm == 0 || n < 20) Streak(p, (p - old) * 2, 9 * t + .8f, c, .053f * k);
                    if (n % 4 == 3)
                    {
                        float seed = Hash(n + arm * 221); var m = p + new Vector2(11 * seed, (17 + 24 * tail) * Mathf.Sin(47 * seed + 6 * v));
                        Spot(m, 1.9f + seed * 1.9f, c, k * .8f);
                    }
                }
                Star(loc, arm == 0 ? 23 : 10, c, a, .18f + v * .5f);
                if (arm == 0) Spot(loc, 46, c, .14f * a);
            }
        }
        void Draw(float t)
        {

            float dt = t - impact, late = t - stamp;
            float prep = Ease(.1f, .79f, t) * (1 - Ease(-.11f, .33f, dt));
            float flash = Burn((dt - .055f) * 8.5f);
            var goldTint = rank == 2 ? ice : cream;
            Vector2 center = Vector2.up * 6f;
            var endMark = new Vector2(410.2f + 42 * (rank - 2), -45.6f);
            float source = Ease(0, .18f, t) * (1 - Ease(.31f, .83f, t));
            Spot(moon, 139, hue, .18f * source);
            Quad(moon, Vector2.up * 120, Vector2.right * 18, ice, .64f * source);
            Shine(moon, 88, ice, source);
            Star(moon, 45, ice, source, .8f * t);
            for (int j = 0; j < 19; j++)
            {
                float x = Hash(j), f = Hash(j * 11 + 6);
                float v = Mathf.Repeat(x + t * (.4f + f * .48f), 1);
                var p = moon + new Vector2((f - .5f) * 133 + 7 * Mathf.Cos(8 * v + x * 6), v * 200 - 116);
                Spot(p, 1.8f + f * 3.4f, ice, .79f * source * Mathf.Sin(v * Mathf.PI));
            }
            Stream(moon, center, .01f + t - .118f, impact - .28f, rank == 3 ? new Color(.58f, .52f, 1) : ice, true);
            for (int k = 0; k < 2; k++)
            {
                float f = Ease(.32f, impact + .03f, t);
                float power = Ease(.29f, .41f, t) * (1 - Ease(-.09f, .16f, dt));
                float side = k == 0 ? 1 : -1;
                float a = Mathf.PI + side * Mathf.PI * f;
                Vector2 head = Ray(a) * 125;
                Star(head, 16, ice, power, a + .57f);
                for (int i = 0; i < 51; i++)
                {
                    float trail = i * .018f, ang = a - side * trail;
                    if (f * Mathf.PI < trail) break;
                    float alpha = (1 - trail) * (1 - trail) * power;
                    Streak(Ray(ang) * 125, Across(Ray(ang)) * side * 5f, 1.9f, ice, .37f * alpha);
                }
            }
            float wheel = Ease(.27f, .79f, t) * (1 - Ease(.055f, .46f, dt));
            for (int j = 0; j < rank + 1; j++)
            {
                float delta = 6.283185f / (rank + 1) * j;
                float angle = delta + .83f + t * 1.44f + 2.9f * Ease(.55f, impact + .16f, t);
                float radius = 100 - 98 * Ease(.56f, impact + .06f, t);
                for (int k = 0; k < 66; k++)
                {
                    float l = k / 66f;
                    float a = angle - l * 2.04f;
                    float r = radius + (104 - radius) * l;
                    var p = center + Ray(a) * r;
                    Vector2 dir = Across(Ray(a)) * Mathf.Max(5, r * .072f) - Ray(a) * 3;
                    float w = wheel * (1 - l) * (1 - l);
                    var tone = j % 2 == 0 ? hue : goldTint;
                    Streak(p, dir, 2.1f, tone, .22f * w);
                    if (k % 3 == 1) Streak(p, dir * 1.5f, 9, tone, .083f * w);
                    if (k == 0) Star(p, 10, tone, w, -a);
                }
            }
            for (int j = 0; j < 42 + rank * 8; j++)
            {
                float a = 6.283185f * Hash(j * 3 + 2);
                float r = 100f * Hash(j * 5 + 1);
                float m = Mathf.Repeat(t * .64f + Hash(66 + j), 1);
                float w = prep * 4 * m * (1 - m);
                var p = center + Ray(a + m * m * 2.56f) * (18 + r + 42 * (1 - m)) * (1 - .86f * Ease(.61f, impact, t));
                if (j % 9 == 0) Star(p, 6 + 8 * Hash(j), ice, w * .99f, a - t);
                else Spot(p, 1.82f + 3 * Hash(j), j % 3 == 0 ? cream : ice, w * .96f);
            }
            Spot(center, 170, hue, .039f * prep);
            float bloom = flash * (.75f + .08f * rank);
            Shine(center, 185, ivory, .68f * bloom);
            Star(center, 68 + rank * 11, goldTint, bloom, .59f + .23f * dt);
            Quad(center, Vector2.up * 171, Vector2.right * 18, ice, .43f * bloom);
            for (int j = 0; j < 20 + rank * 6; j++)
            {
                float f = Hash(j * 17 + 41), z = Hash(j * 2 + 133);
                float v = Sat((dt + .028f - z * .094f) / (.56f + .42f * f));
                if (v <= 0 || v >= 1) continue;
                float a = 6.283185f * (j + f * .5f) / (20 + rank * 6);
                float d = 1 - Mathf.Pow(1 - v, 3.15f);
                float w = Ease(0, .17f, v) * (1 - Ease(.16f, .99f, v));
                float distance = 26 + f * 132 + 11 * rank;
                Vector2 ray = Ray(a + .26f * d);
                var p = center + ray * (19 + d * distance);
                var c = f > .57f ? goldTint : hue;
                var q = Ray(a + .1f);
                if (j % 3 == 0) Quad(center + q * (30 + 51 * d), q * (37 + 60 * d), Across(q) * 2.6f, c, w * (1 - d) * .48f);
                if (j % 4 == 0) Star(p, 6 + 11 * z, c, w * (.48f + .49f * z), v + a);
                else Spot(p, 2 + 3.8f * z, c, w * (.33f + .59f * f));
            }
            if (rank == 3)
            {
                float f = Ease(-.05f, .62f, dt);
                for (int j = 0; j < 12; j++)
                {
                    var a = Mathf.PI * (j + .5f) / 6 + .45f * f;
                    float w = Ease(-.076f, .139f, dt) * (1 - Ease(.16f, .56f, dt));
                    var p = Ray(a) * (98 + 62 * f);
                    Star(p, j % 2 == 0 ? 20 : 10, cream, w * (j % 2 == 0 ? .92f : .64f), a + .55f);
                }
            }
            Stream(center, endMark, dt - .195f, stamp - impact - .195f, goldTint, false);
            float seal = Burn((late - .061f) * 7.15f);
            Star(endMark, 36, goldTint, seal, .7f + late * .3f);
            Shine(endMark, 63, cream, .87f * seal);
            for (int n = 0; n < 13; n++)
            {
                float v = Sat((late + .05f) / (.41f + Hash(n) * .34f));
                var p = endMark + Ray(n * 2.4f) * (16 + (1 - Mathf.Pow(1 - v, 3)) * (11 + Hash(n + 31) * 43));
                float w = Ease(0, .24f, v) * (1 - Ease(.23f, 1, v));
                if (n % 4 == 0) Star(p, 7, cream, w * .68f, n - v);
                else Spot(p, 2.8f, ivory, .78f * w);
            }
            Sky();
        }
        void Sky()
        {

            float x = seconds;
            float pulse = .6f + .31f * Mathf.Sin(x * 2.42f + 1) + .1f * Mathf.Sin(x * 4);
            Spot(moon, 90, ice, .103f * pulse);
            for (int i = 0; i < 20; i++)
            {
                float v = Mathf.Repeat(Hash(i * 7 + 4) + x * (.081f + Hash(i) * .14f), 1);
                var pos = moon + new Vector2(54 * Mathf.Cos(i + x * .62f), 248 * v - 126);
                float e = .42f * Burn(3 * (v - .5f)) * (.6f + .4f * Mathf.Sin(i + 3 * x));
                Spot(pos, 2.18f + Hash(i + 2) * 3.1f, ice, e);
            }
            float lane = Mathf.Repeat(.293f * x + .43f, 1);
            Star(moon + new Vector2(-14 + lane * 32, 99 - lane * 198), 11, ice, .46f * Burn((lane - .5f) * 4), .72f);
        }

        // 1080 × 720 원화에서 금속 테두리 안쪽까지의 거리
        const float Left = -309.6f, Right = 736.4f, Top = 187, Bottom = -499;

        void TraceEdge(Vector2 normal, float inset, Vector2 along, float span)
        {
            float d = waveRadius * waveRadius - inset * inset;
            if (d <= 0) return;
            float x = Mathf.Sqrt(d);
            if (x > span + 105) return;
            float tip = Ease(0, 85, x) * (1 - Ease(span - 26, span + 21, x));
            Vector2 p = normal * inset + along * x;
            var tone = Color.Lerp(ice, cream, Ease(0, span, x));
            Star(p, 16, ivory, tip * .82f, age * .38f);
            Spot(p, 43, tone, tip * .22f);
            for (int i = 0; i < 10; i++)
            {
                float offset = 10 * i;
                if (x < offset) break;
                float position = x - offset;
                if (position > span) continue;
                float light = (1 - i * .1f) * Ease(0, 32, position) * (1 - Ease(span - 31, span, position));
                var q = p - along * offset;
                Streak(q, along * 12.5f, 2.4f, cream, .54f * light);
                Streak(q, along * 13.5f, 11f, tone, .079f * light);
            }
        }

        void WakeCorner(float x, float y)
        {
            var p = new Vector2(x, y);
            float distance = waveRadius - p.magnitude;
            if (distance < -63 || distance > 217) return;
            float shine = Ease(-60, 15, distance) * (1 - Ease(15, 211, distance)) * (1 - Ease(1.81f, 2.015f, age));
            Star(p, 17 + shine * 9, cream, shine, -.34f + .57f * shine);
            Spot(p, 46, cream, shine * .171f);
        }

        void Unseal()
        {
            if (waveRadius <= 128 || age >= 2.015f) return;
            TraceEdge(Vector2.up, Top, Vector2.left, -Left);
            TraceEdge(Vector2.up, Top, Vector2.right, Right);
            TraceEdge(Vector2.down, -Bottom, Vector2.left, -Left);
            TraceEdge(Vector2.down, -Bottom, Vector2.right, Right);
            TraceEdge(Vector2.left, -Left, Vector2.up, Top);
            TraceEdge(Vector2.left, -Left, Vector2.down, -Bottom);
            TraceEdge(Vector2.right, Right, Vector2.up, Top);
            TraceEdge(Vector2.right, Right, Vector2.down, -Bottom);
            WakeCorner(Left + 11, Top - 11);
            WakeCorner(Right - 11, Top - 11);
            WakeCorner(Left + 11, Bottom + 11);
            WakeCorner(Right - 11, Bottom + 11);

            // 빛이 지나갈 때만 잔광 표시
            float tail = 1 - Ease(1.78f, 2.015f, age);
            for (int i = 0; i < 143; ++i)
            {
                float seed = Hash(39 * i + 73);
                float x = Mathf.Lerp(Left, Right, seed);
                float y = Mathf.Lerp(Bottom, Top, Hash(113 * i + 92));
                var p = new Vector2(x, y);
                float offset = waveRadius - p.magnitude;
                if (offset < -29 || offset > 186 || p.sqrMagnitude < 25281) continue;
                float life = Sat((offset + 29) / 215);
                float shine = tail * Ease(0, .19f, life) * (1 - Ease(.19f, 1, life));
                float variance = Hash(i * 11 + 89);
                var tone = i % 3 == 0 ? cream : ice;
                var drift = p.normalized * (6 + 19 * variance) + Vector2.up * 9;
                p += drift * life;
                if (i % 9 == 3) Star(p, 7 + 5 * variance, tone, shine * .69f, seed + life * .8f);
                else Streak(p, drift * .119f, 1.1f + variance * 1.6f, tone, shine * .62f);
            }
        }

        void Opening(float t, float pan)
        {

            float fly = Ease(.37f, .936f, t), form = Ease(.282f, .496f, t);
            float fade = 1 - Ease(.898f, 1.309f, t);

            var light = moon + new Vector2(280.2f, -81.4f) * pan;
            var socket = Vector2.Lerp(light, Vector2.zero, fly) + Vector2.up * (71 * Mathf.Sin(fly * Mathf.PI));
            float flare = Burn((t - .384f) * 9.0f);
            float settle = Burn((t - .936f) * 8.6f);
            float birth = Ease(.12f, .305f, t) * (1 - Ease(.42f, .98f, t));
            Spot(light, 216, ice, .176f * birth);
            Shine(light, 149, ice, .82f * flare);
            Star(light, 54, ice, flare, .125f + t * .25f);
            Quad(light, Vector2.up * (176 + 82 * pan), Vector2.right * 25, ice, .38f * birth);
            for (int i = 0; i < 58; i++)
            {
                float seed = Hash(i * 3 + 1), s = Hash(i * 17 + 8);
                float age = Mathf.Repeat(seed + t * (.33f + .14f * s), 1);
                float e = 4 * age * (1 - age) * birth;
                float x = 138 * Mathf.Cos(5 * seed + age * 4 + i) * (1 - age * .59f);
                var p = light + new Vector2(x, age * 326 - 160) * (1 + .53f * pan);
                if (i % 7 == 1) Star(p, 8 + 5 * s, ice, e * .84f, t * .38f + i);
                else Spot(p, 1.65f + 3.7f * s, i % 4 == 0 ? cream : ice, e * .82f);
            }
            float strength = form * fade;
            if (strength > .001f)
            {
                Spot(socket, 190, ice, .046f * strength);
                Spot(socket, 79, ice, .104f * strength);
                if (fly < 1)
                {
                    for (int n = 0; n < 32; n++)
                    {
                        float s = Hash(n * 9 + 2);
                        float f = Sat(fly - s * .63f);
                        float h = Mathf.Sin(f * Mathf.PI);
                        var p = Vector2.Lerp(light, Vector2.zero, f) + new Vector2(26 * Mathf.Sin(61 * s), 71 * h + (Hash(71 + n) - .5f) * (32 + 89 * s));
                        float intensity = h * (1 - s) * strength * (1 - Ease(.784f, .936f, t));
                        Spot(p, 2 + 3 * Hash(n), ice, intensity);
                    }
                }
                for (int k = 0; k < 2; k++)
                {
                    float dir = k == 0 ? 1 : -1;
                    Color c = k == 0 ? new Color(.36f, .81f, 1) : new Color(1, .705f, .32f);
                    float af = Ease(.38f + k * .035f, .943f + k * .034f, t);
                    float roll = (k == 0 ? .19f : -.69f) * (1 - af) + dir * Mathf.Sin(af * Mathf.PI) * .6f;
                    Vector2 axis = Ray(roll);
                    float size1 = (k == 0 ? 125 : 139) * (1 + (k == 0 ? .44f : .23f) * (1 - af) - .085f * Mathf.Sin(af * 6.28f));
                    float tilt = Mathf.Lerp(k == 0 ? .25f : .53f, 1, af);
                    Vector2 Orbit(float a) => socket + size1 * (axis * Mathf.Cos(a) + Across(axis) * (tilt * Mathf.Sin(a)));
                    float progress = Ease(.26f + k * .06f, .861f, t);
                    for (int j = 0; j < 184; j++)
                    {
                        float phase = j / 184f;
                        if (phase > progress) break;
                        float a = 6.283185f * phase * dir + 3.14159f + dir * 1.29f * af;
                        Vector2 p = Orbit(a), d = p - Orbit(a - .042f * dir);
                        float w = strength * (.64f - .32f * Mathf.Sin(a) + .54f * Burn((phase - progress) * 16));
                        Streak(p, d * 1.48f, 1.86f, c, .688f * w);
                        Streak(p, d * 1.75f, 8.1f, c, .091f * w);
                    }
                    for (int j = 0; j < 4; j++)
                    {
                        float a = j * 1.57079633f + (1 - af) * (k == 0 ? 3.53f : -3.33f) + k * .7854f;
                        Vector2 pos = Orbit(a);
                        for (int n = 0; n < 22; n++)
                        {
                            float b = a - n * .022f * dir;
                            Vector2 p = Orbit(b);
                            var d = p - Orbit(b - .03f * dir);
                            float u = 1 - n / 22f;
                            Streak(p, d * 1.55f, 2.07f, c, strength * .485f * u * u * (1 - af));
                        }
                        Star(pos, k == 0 ? 18 + 13 * settle : 12, c, strength * (.64f + .42f * af), a + .14f);
                    }
                }
            }
            if (t > .79f)
            {
                Shine(Vector2.zero, 104, ice, settle * .64f);
                Spot(Vector2.zero, 125, ice, .07f * settle);
                float r = Ease(.867f, 1.331f, t);
                var p = new Vector2(0, -81 + 176 * r);
                Shine(p, 63, ivory, .88f * Mathf.Sin(r * Mathf.PI));
                Star(p, 24, ice, Mathf.Sin(r * Mathf.PI), -.2f);
                for (int i = 0; i < 46; i++)
                {
                    float u = Hash(91 + i);
                    float v = Sat((t - .78f - u * .293f) / (.526f + Hash(i + 74) * .316f));
                    var a = Ray(i * 2.39f + .413f * v);
                    var pos = a * (118 + 13 * u + (64 + u * 48) * (1 - Mathf.Pow(1 - v, 3)));
                    float e = Ease(0, .13f, v) * (1 - Ease(.22f, .913f, v));
                    if (i % 6 == 0) Star(pos, 6 + u * 8, cream, e * .77f, v + i);
                    else Spot(pos, 2.2f + u * 1.9f, ice, e * .78f);
                }
                Unseal();
                float u1 = Ease(1.23f, 1.747f, t);
                for (int i = -1; i < 2; i += 2)
                    Star(new Vector2(213.4f + 451 * i * u1, -175.4f), 13, cream, .88f * Mathf.Sin(u1 * 3.1415926f), .07f);
            }

        }

    }
}

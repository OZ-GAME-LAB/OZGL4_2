using TMPro;
using UnityEngine;

namespace GameLab.UI
{
    // 시작과 승리는 같은 황동 나침반을 쓴다. 진행과 입력은 턴 배너와 보상 화면이 맡는다.
    public sealed partial class BattleCompass : BattleOrnament
    {
        [SerializeField]
        CanvasGroup visibility;
        [SerializeField]
        RectTransform plate;
        [SerializeField]
        CanvasRenderer dial, needle, glints;
        [SerializeField]
        Texture2D brass;
        [SerializeField]
        TextMeshProUGUI caption;
        [SerializeField]
        AudioClip wheel, latch, crystal, sweep, pearl, star;
        TMP_MeshInfo[] rest;
        UiRoot owner;
        bool victory;
        int cue;
        float ruleStart;
        float previous = -1;
        bool wasReduced;
        float halfScreen, screenHeight;
        public const float OpeningTime = 1.053f;
        internal bool Visible => visibility.alpha > 0f;

        // 프리팹은 부모 화면과 수명을 같이 한다. 전투나 보상이 반복돼도 복제본을 다시 만들지 않는다.
        internal static BattleCompass Attach(Transform container)
        {
            var asset = Resources.Load<BattleCompass>("GameLab/Story/BattleCompass");
            if (!asset)
                return null;
            return Instantiate(asset, container, false);
        }

        void Awake()
        {
            Prepare(14800, dial, needle, glints);
            visibility.alpha = 0;
            foreach (var clip in new[]
            {
                wheel,
                latch,
                crystal,
                sweep,
                pearl,
                star
            }

            )
                LoadCue(clip);
        }

        internal void Begin(UiRoot ui, bool won, string heading, float awardWidth = 0)
        {
            owner = ui;
            cue = 0;
            victory = won;
            previous = -1;
            ruleStart = awardWidth;
            visibility.alpha = 0;
            caption.text = heading;
            caption.fontSize = won ? 104 : 69.5f;
            caption.characterSpacing = won ? 10.6f : 9.8f;
            rest = Center(caption, won ? 505 : 402, won ? 496 : 348);
            if (won)
                transform.SetAsFirstSibling();
            else
                transform.SetAsLastSibling();
        }

        internal void Hide()
        {
            visibility.alpha = 0;
            owner = null;
            previous = -1;
        }

        // 각 효과음은 한 번만 재생한다. 첫 입력으로 배너를 거두면 아직 나지 않은 소리도 건너뛴다.
        void Sound(float t, bool dismissing)
        {
            if (!owner || dismissing)
                return;
            if (cue == 0 && t >= (victory ? .027f : 0f))
            {
                owner.PlayAccent(victory ? sweep : wheel, victory ? .196f : .37f);
                cue++;
            }

            if (cue == 1 && t >= (victory ? .195f : .125f))
            {
                owner.PlayAccent(victory ? pearl : latch, victory ? .24f : .29f);
                cue++;
            }

            if (cue == 2 && t >= (victory ? .59f : .267f))
            {
                owner.PlayAccent(victory ? star : crystal, victory ? .185f : .193f);
                cue++;
            }
        }

        internal void Sample(float elapsed, bool reduced, float dismiss = 1)
        {
            if (rest == null)
                return;
            Sound(elapsed, dismiss < 1);
            float t = reduced ? (victory ? 1.24f : .57f) : elapsed;
            float alpha = victory ? 1 - Smooth(1.895f, 2.19f, elapsed) : 1 - Smooth(.703f, OpeningTime, elapsed);
            visibility.alpha = dismiss * (reduced ? alpha : 1);
            var size = ((RectTransform)transform).rect.size;
            float fit = Mathf.Min(size.x / 1920, size.y / 1080);
            if (fit <= 0)
                return;
            float half = size.x * .5f / fit, height = size.y / fit;
            if (previous == t && reduced == wasReduced && half == halfScreen && height == screenHeight)
                return;
            previous = t;
            wasReduced = reduced;
            halfScreen = half;
            screenHeight = height;
            float scale = victory ? fit : .906f * fit;
            plate.localScale = Vector3.one * scale;
            plate.anchoredPosition = victory ? Vector2.zero : new Vector2(0, size.y * .5f - 209 * fit - 138 * scale);
            float a = (reduced ? 1 : alpha) * Smooth(0, victory ? .081f : .069f, t);
            Shade(victory, t, a);
            DrawDial(t, victory, a);
            Dust(t, victory, a);
            if (victory && ruleStart > 0)
                Awards(t, a, ruleStart);
            FrameTitle(t, a);
            Submit(2);
            Letters(caption, rest, t, a, victory);
        }

        void FrameTitle(float t, float a)
        {
            float yTitle = victory ? 505 : 402;
            float start = victory ? 285 : 202;
            float d = Ease(.059f, victory ? .74f : .52f, t);
            for (int side = -1; side <= 1; side += 2)
            {
                float from = side * start, to = side * (start + (victory ? 285 : 135) * d);
                float f = a * d;
                Stroke(new Vector2(from, yTitle), new Vector2(to, yTitle), 1.58f, Ink(0xe7bd75, .85f * f), Ink(0xe7bd75, 0));
                Gem(from - side * 9, yTitle, 6.8f, 3.35f, Ink(0xffefae, f), Ink(0xb25a1f, f));
                Gem(from + side * 6, yTitle, 2.15f, 2.15f, Ink(0xffd484, f), Ink(0xc18943, f));
                Glint(to, yTitle, .74f, a * d * (1 - d) * 3.4f, 0xffba63);
            }

            if (victory)
            {
                Filigree(601, 32, 286, t - .15f, .71f * a, 0xf1cc93, 0, .95f, false);
                float op = a * Smooth(.25f, .65f, t);
                Gem(0, 601, 10.4f, 6.2f, Ink(0xffe9b3, op), Ink(0x9a5c2b, op));
                Gem(0, 601, 6.1f, 3.5f, Ink(0x132536, op), Ink(0x2e414a, op));
                Glint(0, 601, .53f, op, 0x9ae4ff);
            }
        }

        void Needle(float mx, float my, float w, float h, float theta, float alpha, float u0 = 0, float v0 = 0, float u1 = 1, float v1 = 1, float clip = 1)
        {
            if (alpha < .002f)
                return;
            float c = Mathf.Cos(theta), s = Mathf.Sin(theta), e = .5f * clip;
            int k = vertices.Count;
            for (int j = 0; j < 4; j++)
            {
                float u = (j % 2 == 0 ? -e : e), v = (j / 2 == 0 ? -.5f : .5f);
                Vertex(new Vector2(mx + c * u * w - s * v * h, my + s * u * w + c * v * h), Ink(0xffffff, alpha), Mathf.Lerp(u0, u1, .5f + u), Mathf.Lerp(v0, v1, .5f - v));
            }

            Quad(k);
        }

        void Shade(bool won, float t, float a)
        {
            int tone = 0x09101c;
            int ember = 0x72a5b2;
            float settle = won ? Smooth(1.93f, 2.24f, t) : 0;
            float y = won ? 483 : 400;
            float reveal = Smooth(0, won ? .31f : .16f, t) * a;
            if (won)
            {
                int k = vertices.Count;
                for (int j = 0; j <= 10; j++)
                {
                    float u = j / 10f;
                    float strength = .76f;
                    var c = Color.Lerp(Ink(tone, (strength + .18f * Mathf.Abs(2 * u - 1)) * reveal), Ink(0x090509), settle);
                    Vertex(new Vector2(-(halfScreen + 1), 540 + (u - .5f) * (screenHeight + 10)), c);
                    Vertex(new Vector2((halfScreen + 1), 540 + (u - .5f) * (screenHeight + 10)), c);
                    if (j > 0)
                        Quad(k + 2 * j - 2);
                }

                Bloom(0, y, 882, 500, Ink(0x07050b, .68f * reveal), 56);
                Bloom(0, y, 560, 338, Ink(ember, (.14f) * reveal), 42);
                Ribbon(688, 554, 77, Ink(0x0d0707, .63f * reveal), Ink(0x080409, 0));
            }
            else
            {
                Ribbon(y - 33, 503, 196, Ink(0x0d0809, .64f * reveal), Ink(0x100907, 0));
                Bloom(0, y - 72, 330, 206, Ink(0x100608, .64f * reveal), 44);
            }

            float hy = won ? 490 : 398;
            Ribbon(hy, won ? 780 : 459, won ? 122 : 82, Ink(tone, .78f * reveal), Ink(tone, 0));
            Bloom(0, y - 22, won ? 605 : 420, won ? 139 : 74, Ink(ember, .14f * reveal), 34);
        }

        void Sparks(float x, float y, float w, float h, int salt, float t, float a, int n)
        {
            int tint = 0x8fd6ff;
            for (int i = 0; i < n; i++)
            {
                int z = i * 39 + salt;
                float age = t - RandomUnit(z + 1) * .28f;
                float v = age / (.31f + .64f * RandomUnit(z + 7));
                if (v < 0 || v > 1)
                    continue;
                float ang = 6.2831853f * RandomUnit(z + 2);
                float weight = .45f + RandomUnit(z + 8) * .57f;
                float d = 1 - (1 - v) * (1 - v) * (1 - v);
                float xx = x + w * Mathf.Cos(ang) * d * weight;
                float yy = y + h * Mathf.Sin(ang) * d * weight + h * v * v * .26f - 8 * v;
                float f = a * Ease(0, .11f, v) * (1 - Smooth(.22f, 1, v));
                float sz = .49f + RandomUnit(z + 15) * .76f;
                Bloom(xx, yy, 6.5f * sz, 6 * sz, Ink(tint, f * .49f), 9);
                if (i % 7 == 1)
                    Glint(xx, yy, .22f + sz * .23f, f, tint);
                else
                {
                    float k = (1 - d) * 6;
                    Stroke(new Vector2(xx, yy), new Vector2(xx + Mathf.Cos(ang) * (sz + k), yy + Mathf.Sin(ang) * (sz + k)), sz * 1.48f, Ink(0xfffbe6, f), Ink(tint, .62f * f));
                }
            }
        }

        void Dust(float t, bool big, float a)
        {
            float mag = big ? 1f : .73f;
            int firstHue = 0xa5d6e9;
            int secondHue = 0xf9d58b;
            int n = big ? 78 : 32;
            for (int i = 0; i < n; i++)
            {
                int key = 31 * i + 161;
                float age = (t - .05f - RandomUnit(key) * .68f) / (big ? 1.03f + RandomUnit(key + 2) * .64f : .74f);
                if (age <= 0 || age >= 1)
                    continue;
                float alpha = a * Smooth(0, .17f, age) * (1 - Smooth(.42f, 1, age));
                float strength = .46f + .54f * Mathf.Sin(1 + RandomUnit(key + 7) * 13 + t * (7 + RandomUnit(key + 4) * 5));
                float drift = Mathf.Sin(9 * RandomUnit(key + 2) + age * 2.3f) * 13;
                float x = (i % 2 == 0 ? 1 : -1) * ((157 + RandomUnit(key + 3) * (big ? 496 : 254) + age * 50) * mag + drift);
                float y = (big ? 566 : 448) - (65 + RandomUnit(key + 4) * 169) * mag - age * mag * (45 + 57 * RandomUnit(key + 5));
                float size = (.72f + RandomUnit(key + 6) * .99f) * (.63f + strength * .37f) * mag;
                if (big && Mathf.Abs(x) < 235 && Mathf.Abs(y - 490) < 78)
                    alpha *= .20f;
                int tint = i % 3 == 2 ? secondHue : firstHue;
                Bloom(x, y, size * 6.4f, size * 6.4f, Ink(tint, alpha * .28f), 9);
                Gem(x, y, size * .83f, size * 1.2f, Ink(0xffffec, alpha * .99f), Ink(tint, alpha * .86f));
                if (i % 12 == 3)
                    Glint(x, y, .43f * mag, alpha * strength, tint);
            }
        }

        void Rays(float x, float y, float t, float a, int n, float len)
        {
            int tint = 0x8bc9e6;
            for (int i = 0; i < n; i++)
            {
                float r = RandomUnit(i + 710), f = 6.2831853f * i / n + .081f * r;
                float time = t - r * .13f;
                float opacity = a * Smooth(0, .185f, time) * (1 - Smooth(.32f, .94f, time));
                if (opacity <= .001f)
                    continue;
                float dst = (.4f + .6f * r) * len * Ease(0, .75f, time);
                var center = Polar(x, y, f, 26);
                var tip = Polar(x, y, f, dst);
                var vec = (tip - center).normalized;
                var perp = new Vector2(-vec.y, vec.x);
                float wid = (.018f + .039f * RandomUnit(i + 95)) * dst;
                int k = vertices.Count;
                Vertex(center, Ink(tint, .13f * opacity));
                Vertex(tip, Ink(tint, 0));
                Vertex(tip + perp * wid, Ink(tint, 0));
                Vertex(tip - perp * wid, Ink(tint, 0));
                Triangle(k, k + 1, k + 2);
                Triangle(k, k + 3, k + 1);
            }
        }

        void Filigree(float y, float from, float until, float t, float a, int tint = 0xffc265, float lift = 0, float radius = 1, bool holes = true)
        {
            float travel = Ease(.055f, .56f, t);
            float close = (until - from) * travel;
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * (from + close);
                var col = Ink(tint, a);
                var dark = Ink(0x8a4b22, a);
                Stroke(new Vector2(s * from, y), new Vector2(x, y - lift), 1.35f * radius, col, Fade(dark, .12f));
                for (int j = 0; j < 76; j++)
                {
                    float len = 7.45f * j;
                    if (len > close - 3)
                        break;
                    float point = s * (from + len);
                    float op = (1 - Smooth(.35f, 1, len / (until - from))) * Smooth(0, 14, close - len);
                    float sy = y + 3.35f * radius - lift * len / (until - from);
                    if (holes)
                        Rule(point, sy, point + s * 3.6f, sy, .96f * radius, Fade(col, op * .72f));
                }

                Gem(s * (from - 6), y, 4.5f * radius, 2.35f * radius, Ink(0xffebbc, a * travel), dark);
                Glint(x, y - lift, .58f * radius, a * 4 * travel * (1 - travel), tint);
            }
        }

        // 실제 보상 묶음 너비에 맞춰 좌우 선을 비운다.
        void Awards(float t, float a, float ext)
        {
            float stretch = Ease(.38f, .93f, t);
            if (stretch < .001f)
                return;
            float yy = 689;
            int tint = 0xf2ca84;
            float start = Mathf.Clamp(ext + 7, 98, 632);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                float end = Mathf.Lerp(start, Mathf.Max(423, start + 99), stretch);
                float light = (1 - Smooth(.63f, 1, t)) * stretch;
                Stroke(new Vector2(sign * (start + 10), yy), new Vector2(sign * end, yy), 1.37f, Ink(tint, .79f * a * stretch), Ink(tint, 0));
                Gem(sign * start, yy, 3.8f, 4.75f, Ink(0xffde99, a * stretch), Ink(0xab5d34, a * stretch));
                Gem(sign * (start + 15), yy, 7.7f, 1.48f, Ink(0xffb65c, .78f * a * stretch), Ink(0xb15a2a, .38f * a * stretch));
                Glint(sign * start, yy, .58f, light * a, tint);
            }
        }

        // 바늘이 먼저 북쪽으로 돌아오고 바깥 눈금이 뒤따라 차오른다.
        void DrawDial(float t, bool won, float a)
        {
            float m = won ? 1 : .609f;
            float y = won ? 308 : 283;
            const float pi = 3.14159265f;
            float s = Ease(.018f, .422f, t);
            float p = Smooth(.018f, .489f, t);
            float op = Smooth(.01f, .30f, t);
            float slow = Ease(.12f, won ? 2.29f : 1.18f, t);
            float travel = -2.28f * (1 - s) + .086f * Mathf.Sin(8 * p) * Mathf.Sin(pi * p);
            float v = a * op;
            float dist = m * (1.0f + .13f * (1 - s));
            float radius = 105 * dist;
            Bloom(0, y, 430 * m, 254 * m, Ink(0x0b1e34, .62f * v), 38);
            Bloom(0, y, 257 * m, 226 * m, Ink(0x225975, .32f * v), 34);
            Bloom(0, y, 202 * m, 176 * m, Ink(0xff8126, .23f * v), 26);
            Rays(0, y, t, a, 59, 316 * m);
            Arc(0, y, radius * .71f, travel, 2 * pi * p, 2.4f * m, Ink(0xbd7936, v), 94);
            Arc(0, y, radius * .76f, pi + travel, pi * 2 * s, 1.20f, Ink(0xffdd90, .78f * v), 97);
            Arc(0, y, radius, -pi * .5f, 2 * pi * s, 1.24f * m, Ink(0xfad28c, v * .72f), 132, 0);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                float f = -pi * .5f + sign * (.02f + .10f * (1 - s));
                Arc(0, y, radius * 1.06f, f, sign * 2.62f * s, 1.12f, Ink(0xe2a950, v * .91f), 64);
                Arc(0, y, radius * 1.415f, f + .224f * sign, sign * 1.308f * s, 1.32f, Ink(0x71bfde, v * .41f), 57);
                if (won)
                {
                    Arc(0, y + 113, 297 + 12 * Ease(0, .67f, t), -1.571f + sign * .051f, sign * (1.148f * Ease(.10f, .84f, t)), 1.4f, Ink(0x9dc6d7, .57f * v), 76, .14f);
                    Arc(0, y + 113, 309 + 12 * Ease(0, .67f, t), -1.571f + sign * .604f, sign * (.62f * Ease(.1f, .80f, t)), .92f, Ink(0xffdea0, .66f * v), 47, .14f);
                    float ang = -1.57f + (sign > 0 ? .13f + .89f * slow : -.86f + .75f * slow);
                    var star = Polar(0, y + 113, ang, 297 + 12 * Ease(0, .67f, t));
                    Glint(star.x, star.y, .69f, v, 0xffeca1);
                }
            }

            for (int j = 0; j < 80; j++)
            {
                float alpha = v * Ease(.7f * j / 80f, .16f + .7f * j / 80f, t * 1.37f);
                float ang = -pi * .5f + j * pi / 40 - .30f * (1 - s) + .121f * slow;
                float len = j % 10 == 0 ? 15 : j % 5 == 0 ? 9 : 4.9f;
                Vector2 from = Polar(0, y, ang, .964f * radius), to = Polar(0, y, ang, .964f * radius - len * m);
                Stroke(from, to, j % 5 == 0 ? 1.67f : 1.1f, Ink(0xffe5a9, alpha * .91f), Ink(0xd88943, alpha * .52f));
            }

            for (int j = 0; j < 8; j++)
            {
                float ang = pi / 4 * j;
                var pt = Polar(0, y, ang, radius * 1.067f);
                float mag = (j % 2 == 0 ? 1 : .64f) * m;
                Gem(pt.x, pt.y, 5.4f * mag, 7.9f * mag, Ink(0xffeca8, v), Ink(0xc48747, v));
                Gem(pt.x, pt.y, 2.8f * mag, 4.2f * mag, Ink(0x0d2a46, v), Ink(0x4a7688, v));
                Glint(pt.x, pt.y, .55f * mag, v * (.4f + .5f * Mathf.Cos(ang * 4 - t * 4)), 0x9fdaff);
            }

            for (int sign = -1; sign <= 1; sign += 2)
            {
                float u = Ease(.145f, .62f, t);
                for (int k = 0; k < 3; k++)
                {
                    float w = 138 + 15 * k;
                    float extent = (won ? 380 : 278) - 72 * k;
                    Vector2 prev = new Vector2(sign * w * m, y - k * m * 7);
                    int n = 54;
                    for (int j = 1; j <= n; j++)
                    {
                        float q = (float)j / n;
                        var next = new Vector2(sign * m * (w + q * extent * u), y + (-k * 8 + Mathf.Sin(q * 3.14159f) * (8 + 10 * k) - 26 * q * q) * m * u);
                        var light = Ink(k == 0 ? 0xffdf90 : 0x8bc7d4, v * (1 - q) * u * (k == 0 ? .97f : .67f));
                        Stroke(prev, next, (k == 0 ? 1.7f : 1.09f) * m, light, light);
                        if (j % 14 == 0 && k == 0)
                            Gem(next.x, next.y, 6 * m, 3 * m, light, Fade(light, .48f));
                        prev = next;
                    }
                }

                float angle = -pi * .5f + sign * 1.5f * slow;
                var dart = Polar(0, y, angle, 1.414f * radius);
                Glint(dart.x, dart.y, .68f * m, v, 0x79dffe);
                Arc(0, y, radius * 1.414f, angle - .56f * sign, .56f * sign, 1.42f * m, Ink(0xb6eaff, v * .73f), 28);
            }

            Submit(0);
            Needle(0, y, 149 * dist, 151 * dist, travel, v);
            Submit(1, brass);
            if (won)
            {
                float lastTick = Ease(.55f, 1.68f, t);
                float th = 2 * pi * lastTick - pi * .5f;
                var point = Polar(0, y, th, radius * .982f);
                float power = Mathf.Sin(pi * lastTick) * a;
                Arc(0, y, radius * .982f, th - .59f, .59f, 1.9f, Ink(0xffd589, power * .76f), 23, .21f);
                Glint(point.x, point.y, .73f, power, 0xffdc8e);
            }

            Glint(0, y, 1.46f * m, v * (1 - Smooth(.38f, .81f, t)), 0xffc453);
            var tip = Polar(0, y, travel - pi * .5f, 70 * dist);
            Glint(tip.x, tip.y, 1.24f * m, v * Smooth(.19f, .39f, t) * (1 - Smooth(.42f, 1.09f, t)), 0xffefbe);
            Sparks(0, y, 229 * m, 133 * m, 153, t - .233f, a, 32);
        }
    }
}

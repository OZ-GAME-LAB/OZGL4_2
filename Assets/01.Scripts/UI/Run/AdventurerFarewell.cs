using TMPro;
using UnityEngine;
using UnityEngine.Serialization;

namespace GameLab.UI
{
    // 착지 후 두 검이 갈라진다. 사망 카메라와 입력 차단은 RunSession.FallShot에서 제어한다.
    public sealed class AdventurerFarewell : BattleOrnament
    {
        [SerializeField]
        RectTransform plate;
        [SerializeField]
        CanvasGroup visibility;
        [SerializeField]
        CanvasRenderer backdrop, dust;
        [FormerlySerializedAs("pupil"), SerializeField]
        CanvasRenderer embroidery;
        [FormerlySerializedAs("lids"), SerializeField]
        CanvasRenderer blades;
        [SerializeField]
        TextMeshProUGUI title, quote;
        [SerializeField]
        AudioClip leather, depth, clasp, chime;
        TMP_MeshInfo[] heading, line;
        float halfScreen, screenHeight;
        int cue;
        void Awake()
        {
            visibility.alpha = 0;
            Prepare(4096, backdrop, embroidery, blades, dust);
            LoadCue(leather);
            LoadCue(depth);
            LoadCue(clasp);
            LoadCue(chime);
        }

        void Cues(UiRoot ui, float time)
        {
            if (cue == 0 && time >= .043f)
            {
                ui.PlayAccent(leather, .13f);
                cue++;
            }

            if (cue == 1 && time >= .173f)
            {
                ui.PlayAccent(depth, .35f);
                cue++;
            }

            if (cue == 2 && time >= .80f)
            {
                ui.PlayAccent(clasp, .121f);
                cue++;
            }

            if (cue == 3 && time >= 1.11f)
            {
                ui.PlayAccent(chime, .045f);
                cue++;
            }
        }

        internal float Draw(UiRoot ui, float time)
        {
            var size = ((RectTransform)transform).rect.size;
            float scale = Mathf.Min(size.x / 1920, size.y / 1080);
            if (scale > 0)
            {
                halfScreen = size.x * .5f / scale;
                screenHeight = size.y / scale;
                plate.localScale = Vector3.one * scale;
            }

            if (heading == null)
            {
                heading = Center(title, 296f);
                line = Center(quote, 405f);
                visibility.alpha = 1;
            }

            Cues(ui, time);
            float alpha = 1 - Smooth(1.945f, 2.248f, time);
            DrawFarewell(time, alpha);
            Letters(title, heading, time, alpha, false, true);
            Letters(quote, line, time, alpha, false, true, true);
            return Mathf.Clamp01((time - 1.96f) / .323f);
        }

        void DrawFarewell(float t, float a)
        {
            const int tint = 0xc38177;
            const int floor = 0x190707;
            float into = Smooth(0, .295f, t), slow = Smooth(.566f, 1.28f, t);
            float end = Smooth(1.961f, 2.277f, t);
            float y = 162;
            float v = a * Smooth(.012f, .272f, t);
            int head = vertices.Count;
            for (int j = 0; j <= 23; j++)
            {
                float z = j / 23f;
                float dark = 1 - Smooth(.32f, .52f, z);
                float bottom = Smooth(.58f, .96f, z);
                var navy = Ink(floor, (.178f + .62f * dark + .37f * bottom) * into);
                var c = Color.Lerp(navy, Ink(0x040305), end);
                Vertex(new Vector2(-(halfScreen + 1), 540 + (z - .5f) * (screenHeight + 20)), c);
                Vertex(new Vector2((halfScreen + 1), 540 + (z - .5f) * (screenHeight + 20)), c);
                if (j > 0)
                    Quad(head + j * 2 - 2);
            }

            Bloom(0, 266, 671, 248, Ink(0x030407, v * .75f), 51);
            Bloom(0, 228, 491, 184, Ink(tint, v * (.162f - .071f * slow)), 40);
            Ribbon(299, 610, 104, Ink(floor, .84f * v), Ink(0x080607, 0));
            Bloom(0, 402, 483, 50, Ink(0x060407, v * .764f), 39);
            for (int s = -1; s <= 1; s += 2)
            {
                float k = Ease(.055f, .658f, t), fade = (1 - .89f * Smooth(1.318f, 1.986f, t));
                float xt = s * (258 + 181 * k), yf = 296;
                Stroke(new Vector2(257 * s, yf), new Vector2(xt, yf + 4 * slow), 1.57f, Ink(tint, .77f * v * fade), Ink(tint, 0));
                Gem(247 * s, yf, 6.6f, 3.04f, Ink(0xffe2ab, v * fade), Ink(tint, v * fade));
                for (int i = 0; i < 21; i++)
                {
                    float u = RandomUnit(i + 36 + 5 * s), l = (t - RandomUnit(i + 139) * .5f) / 1.53f;
                    if (l <= 0 || l > 1)
                        continue;
                    float p = v * (.3f + .53f * Mathf.Sin(u * 24.1f + 3 * t)) * Mathf.Sin(l * 3.14159f);
                    float x = s * (241 + 184 * u + 26 * l);
                    float py = 244 + 89 * RandomUnit(i + 79) + 76 * l * l;
                    float size = .82f + RandomUnit(i + 51) * .873f;
                    Gem(x, py, size, size * 1.24f, Ink(0xffe1a6, p), Ink(tint, p * .58f));
                    Bloom(x, py, 6.03f * size, 5.7f * size, Ink(tint, p * .24f), 11);
                }
            }

            Submit(0);
            float loose = Ease(.485f, 1.538f, t);
            for (int s = -1; s <= 1; s += 2)
            {
                float j = Ease(0, .514f, t);
                for (int thread = 0; thread < 3; thread++)
                {
                    int c = thread == 1 ? 0xffce81 : 0xbc5950;
                    float drop = (15 + 28 * thread) * loose;
                    Cord(new Vector2(s * (59 + 21 * loose), y + drop), new Vector2(s * 165, y - 33 + 4 * thread), new Vector2(s * 223, y + 58 - 13 * thread), new Vector2(s * (377 + 27 * thread), y - 10), thread == 1 ? 1.49f : 1.03f, Ink(c, v * .861f), j, thread == 2, 78);
                }

                Arc(0, y, 55, -1.57f + s * (.026f + loose * .44f), s * (2.97f - 1.06f * loose), 1.57f, Ink(0xe6965c, v), 52);
                Arc(0, y, 60, -1.57f + s * .16f, s * (2.64f - 1.04f * loose), 1.09f, Ink(0xffb28b, v * .67f), 63);
            }

            Bloom(0, y, 119, 99, Ink(0xb52b25, v * (.54f - .31f * loose)), 24);
            Submit(1);
            Sword(-15 * loose, y + 6 * loose, .76f - .183f * loose, 1.39f, v, 0x783e37);
            Sword(15 * loose, y + 10 * loose, -.76f + .22f * loose, 1.39f, v, 0x783e37, true, loose);
            Submit(2);
            Glint(0, y, .964f, v * (1 - slow), 0xffae65);
            Embers(new Vector2(0, y + 14), t - .652f, v, 129, 0xfc9067, 61, 19);
            Submit(3);
        }

        Color Tint(int c, int d, float s, float a = 1) => Color.Lerp(Ink(c, a), Ink(d, a), Mathf.Clamp01(s));
        void Band(Vector2 p, Vector2 q, Vector2 r, Vector2 s, Color a, Color b, Color c, Color d)
        {
            var k = Vertex(p, a);
            Vertex(q, b);
            Vertex(r, c);
            Vertex(s, d);
            Quad(k);
        }

        void Cord(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float w, Color col, float advance = 1, bool dashed = false, int n = 40)
        {
            if (col.a < .008f || advance < .001f)
                return;
            var prev = a;
            for (int i = 1; i <= n; i++)
            {
                float u = i * advance / n, v = 1 - u;
                var next = v * v * v * a + 3 * u * v * v * b + 3 * u * u * v * c + u * u * u * d;
                var op = Fade(col, (1 - Smooth(.67f, 1, u)) * .86f + .14f);
                if (!dashed || i % 2 == 1)
                    Stroke(prev, next, w, op, op);
                prev = next;
            }
        }

        void Leaf(Vector2 start, Vector2 tip, float room, int tint, float a, float bend = 0)
        {
            Vector2 along = (tip - start).normalized;
            if (a < .003f || along.sqrMagnitude < .2f)
                return;
            Vector2 p = new Vector2(-along.y, along.x);
            var center = start;
            for (int i = 1; i <= 9; i++)
            {
                float h = i / 9f, val = Mathf.Sin(h * 3.14159f);
                Vector2 next = Vector2.Lerp(start, tip, h) + p * val * bend;
                float wid = val * room, prior = Mathf.Sin((i - 1) * 3.14159f / 9f) * room;
                var c = Tint(0xffdd98, 0xfff6c8, .4f + h * .6f, a);
                var dark = Tint(0x602916, tint, h * .66f, a);
                var light = Tint(tint, 0xffeba9, h * .73f, a);
                Band(center - p * prior, center, next - p * wid, next, dark, c, dark, c);
                Band(center, center + p * prior, next, next + p * wid, dark, light, dark, light);
                center = next;
            }
        }

        void Embers(Vector2 center, float t, float a, float radius, int tint, int salt, int n)
        {
            if (a < .005f)
                return;
            for (int i = 0; i < n; i++)
            {
                int u = i * 41 + salt;
                float q = (t - RandomUnit(u) * .35f) / (.63f + RandomUnit(u + 2) * .78f);
                if (q <= 0 || q >= 1)
                    continue;
                float power = a * Smooth(0, .26f, q) * (1 - Smooth(.48f, 1, q));
                float angle = (RandomUnit(u + 7) - .5f) * 2.54f;
                float speed = radius * (.50f + .77f * RandomUnit(u + 9)), p = 1 - (1 - q) * (1 - q);
                float x = center.x + Mathf.Sin(angle) * p * speed + Mathf.Sin(q * 9 + u) * 2f;
                float y = center.y + (speed * Mathf.Cos(angle) * .47f * (q * q) + 24 * q);
                float m = .46f + RandomUnit(u + 1) * 1.035f;
                Bloom(x, y, m * 6.71f, m * 5.78f, Ink(tint, .48f * power), 10);
                Gem(x, y, m * .85f, m * 1.27f, Tint(tint, 0xffffff, .78f, power), Ink(tint, power));
                if (i % 10 == 9)
                    Glint(x, y, m * .39f, power, tint);
            }
        }

        void Sword(float x, float y, float angle, float scale, float a, int tint, bool cracked = false, float snap = 0)
        {
            if (a <= .002f)
                return;
            float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            Vector2 P(float u, float v) => new Vector2(x + (c * u - s * v) * scale, y + (s * u + c * v) * scale);
            void Strip(float b, float e, float r, float top, int l, int mid, int right)
            {
                Band(P(-r, b), P(0, b), P(-top, e), P(0, e), Ink(l, a), Ink(mid, a), Ink(l, a), Ink(mid, a));
                Band(P(0, b), P(r, b), P(0, e), P(top, e), Ink(right, a), Ink(0xffecb4, a), Ink(right, a), Ink(0xffecb4, a));
            }

            var border = Ink(0x522913, a);
            var gold = Ink(0xffcd72, a);
            Stroke(P(0, 23), P(0, cracked ? -11 : -21), 9.12f * scale, border, border);
            Strip(11, -11, 4.37f, 3.65f, 0xc9a066, 0xfff8d1, tint);
            if (!cracked)
            {
                Strip(-11, -21, 3.65f, 3.19f, 0xc9a066, 0xfff8d1, tint);
                Strip(-21, -30, 3.19f, .01f, 0xc9a066, 0xfff8d1, tint);
            }
            else
            {
                var drift = new Vector2(snap * 7, snap * 16);
                int idx = Vertex(P(-3.65f, -13) + drift, Ink(0xecceaa, a * (1 - snap)));
                Vertex(P(3.6f, -15) + drift, Ink(tint, a * (1 - snap)));
                Vertex(P(0, -30) + drift, Ink(0xffdfc0, a * (1 - snap)));
                Triangle(idx, idx + 1, idx + 2);
            }

            Strip(23, 11, 2.4f, 2.9f, 0x955224, 0xe3a260, 0x652b17);
            for (int j = 0; j < 3; j++)
                Stroke(P(-2.69f, 14 + j * 3), P(2.73f, 13 + j * 3), scale * 1.08f, gold, border);
            for (int side = -1; side <= 1; side += 2)
            {
                Leaf(P(0, 10), P(12 * side, 6), scale * 2.28f, 0xffb741, a, side * 1.51f * scale);
                var b = P(11 * side, 6);
                Gem(b.x, b.y, 2.26f * scale, 2.66f * scale, Ink(0xffecad, a), Ink(0xb25816, a));
            }

            var gem = P(0, 10);
            Gem(gem.x, gem.y, 5 * scale, 4.6f * scale, gold, border);
            Gem(gem.x, gem.y, 2.4f * scale, 2.7f * scale, Ink(0xffffff, a), Ink(tint, a));
            var orb = P(0, 25);
            Gem(orb.x, orb.y, 3.7f * scale, 4.2f * scale, gold, border);
        }
    }
}

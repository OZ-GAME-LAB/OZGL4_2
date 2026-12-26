using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // 모험가가 쓰러지고 난 뒤 가방이 마지막으로 눈을 감는 장면.
    // 전투의 대기 시간, 카메라와 입력은 RunSession.FallShot에서 관리한다.
    public sealed class AdventurerFarewell : MonoBehaviour
    {
        [SerializeField] RectTransform plate;
        [SerializeField] CanvasGroup visibility;
        [SerializeField] CanvasRenderer backdrop, pupil, lids, dust;
        [SerializeField] Texture2D iris;
        [SerializeField] TextMeshProUGUI title, quote;
        [SerializeField] AudioClip leather, depth, clasp, chime;

        readonly List<Vector3> points = new(4096);
        readonly List<Vector2> uv = new(4096);
        readonly List<Color32> colors = new(4096);
        readonly List<int> triangles = new(12288);
        readonly Mesh[] layers = new Mesh[4];
        TMP_MeshInfo[] heading, line;
        Vector2 extent;
        int cue;

        void Awake()
        {
            visibility.alpha = 0f;
            for (int i = 0; i < layers.Length; i++)
            {
                layers[i] = new Mesh { name = "Farewell" };
                layers[i].MarkDynamic();
            }
            foreach (var clip in new[] { leather, depth, clasp, chime })
                if (clip && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
        }

        void OnDestroy()
        {
            foreach (var mesh in layers) if (mesh) Destroy(mesh);
        }

        static TMP_MeshInfo[] Center(TextMeshProUGUI label, float y)
        {
            label.ForceMeshUpdate();
            var center = label.textBounds.center;
            label.rectTransform.anchoredPosition = new Vector2(-center.x, 540f - y - center.y);
            return label.textInfo.CopyMeshInfoVertexData();
        }

        // UI 효과음의 음소거와 볼륨을 따른다. 프레임이 건너뛰어도 각 소리는 한 번만 난다.
        void Cues(UiRoot ui, float time)
        {
            if (cue == 0 && time >= .043f) { ui.PlayAccent(leather, .13f); cue++; }
            if (cue == 1 && time >= .173f) { ui.PlayAccent(depth, .35f); cue++; }
            if (cue == 2 && time >= .80f) { ui.PlayAccent(clasp, .121f); cue++; }
            if (cue == 3 && time >= 1.11f) { ui.PlayAccent(chime, .045f); cue++; }
        }

        internal float Draw(UiRoot ui, float time)
        {
            var size = ((RectTransform)transform).rect.size;
            if (extent != size)
            {
                extent = size;
                plate.localScale = Vector3.one * Min(size.x / 1920f, size.y / 1080f);
            }
            if (heading == null)
            {
                heading = Center(title, 296f);
                line = Center(quote, 405f);
                visibility.alpha = 1f;
            }
            Cues(ui, time);
            const float hold = 1.96f;
            float close = Clamp01((time - hold) / .323f);
            float alpha = 1f - Smooth(hold + .04f, hold + .31f, time);
            float reveal = alpha * Smooth(0, .21f, time);
            Veil(time, alpha);
            Eye(time, reveal);
            Dust(time, reveal);
            Letters(title, heading, false, time, alpha);
            Letters(quote, line, true, time, alpha);
            return close;
        }

        static void Letters(TextMeshProUGUI label, TMP_MeshInfo[] rest, bool small, float time, float alpha)
        {
            var info = label.textInfo;
            float word = small ? time - .316f : time;
            Color top = Ink(small ? 0xffebc8 : 0xfff4d4);
            Color mid = Ink(small ? 0xfae5c7 : 0xffedc6);
            Color low = Ink(small ? 0xe6c7a7 : 0xd39c69);
            float lens = 1f + (1f - Ease(.065f, .52f, word)) * (small ? .015f : .074f)
                            + .007f * Smooth(.62f, 1.72f, word);
            for (int j = 0; j < info.characterCount; j++)
            {
                var ch = info.characterInfo[j];
                if (!ch.isVisible) continue;
                int m = ch.materialReferenceIndex;
                float part = j / (float)Max(1, info.characterCount - 1);
                float delay = (small ? .20f : .063f) * part;
                float a = Smooth(.074f + delay, .333f + delay, word) * alpha;
                float light = 1f - Smooth(.01f, .23f, Abs(part - (word - .13f) * 1.37f));
                float shift = (small ? 6f : 10f) * (1f - Ease(delay, .44f + delay, word));
                for (int k = 0; k < 4; k++)
                {
                    int index = ch.vertexIndex + k;
                    var v = rest[m].vertices[index];
                    v.x *= lens;
                    v.y = v.y * lens - shift;
                    info.meshInfo[m].vertices[index] = v;
                    var color = k == 1 || k == 2 ? Color.Lerp(top, mid, .08f) : low;
                    color = Color.Lerp(color, Ink(0xfff1c1), light * (small ? .09f : .28f));
                    color.a = a;
                    info.meshInfo[m].colors32[index] = color;
                }
            }
            label.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
        }

        void Veil(float time, float alpha)
        {
            float open = Ease(0, .38f, time) * alpha;
            const int cols = 46, rows = 36;
            // 넓은 화면에서는 양옆으로, 좁은 화면에서는 위아래로 암부를 연장한다.
            var scale = Max(plate.localScale.x, .001f);
            var cover = extent / scale;
            for (int y = 0; y <= rows; y++)
            {
                float py = 540f + cover.y * (y / (float)rows - .5f);
                for (int x = 0; x <= cols; x++)
                {
                    float px = cover.x * (x / (float)cols - .5f);
                    float dx = px / 612f, dy = (py - 320f) / 212f;
                    float shade = Exp(-dx * dx - dy * dy);
                    float fade = (1f - Smooth(390, 574, py)) * (1f - Smooth(620, 1051, Abs(px)));
                    int k = Vertex(new Vector2(px, py), Ink(0x080909, (.63f * shade + .31f * fade + .086f) * open));
                    if (y == 0 || x == 0) continue;
                    Triangle(k - cols - 2, k - cols - 1, k);
                    Triangle(k - cols - 2, k, k - 1);
                }
            }
            Bloom(0, 338, 632, 145, Ink(0x805734, .12f * open), 44);
            Bloom(0, 332, 505, 82, Ink(0x080305, .66f * open), 40);
        }

        void Dust(float t, float amount)
        {
            for (int n = 0; n < 87; n++)
            {
                int side = (n & 1) == 0 ? 1 : -1;
                float life = .618f + Seed(n * 15 + 38) * 1.24f;
                float age = (t - .079f - .67f * Seed(29 + n * 31)) / life;
                if (age <= 0 || age >= 1) continue;
                float grain = Seed(n + 8);
                float drift = 1 - (1 - age) * (1 - age);
                float x = side * (32 + Seed(n * 7 + 1) * 405 + (63 + Seed(n + 20) * 181) * drift) * .79f;
                float y = 355 + (-40 + Seed(n * 19 + 2) * 112 - (62 + 137 * Seed(n * 11 + 9)) * age) * .64f;
                float w = .42f + .77f * grain;
                float a = amount * (.32f + .68f * grain) * Smooth(0, .072f, age) * (1 - Smooth(.27f, .99f, age)) * .58f;
                if (Abs(x) < 217 && y > 266 && y < 410) a *= .3f;
                if (a < .006f) continue;
                Bloom(x, y, 6 * w, 5 * w, Ink(0xffc97c, a * .38f), 8);
                Gem(x, y, w, w * (1.28f + grain), Ink(0xffdfad, a), Ink(0xffc97c, a));
                if (n % 19 == 2) Glint(x, y, .41f * grain, a, 0xffc97c);
            }
            Paint(3, dust);
        }

        static float Curve(float z) => Pow(Max(0f, 1f - z * z), 1.38f);
        static float Lid(float z) => 188f - 2.48f * z + z * Curve(z) * 2.4f;

        void Eye(float time, float alpha)
        {
            const float y = 188f, width = 45.6f, radius = 18f;
            float open = 1 - Smooth(.73f, 1.1f, time);
            float height = 17.84f * open;
            float ey = y + (2.9f + 3.6f * Smooth(.18f, .73f, time)) * .8f;
            float ex = -4.8f * (1 - Smooth(.21f, .86f, time));
            Bloom(0, y, 92, 52, Ink(0x9d3914, alpha * (.11f + open * .27f)));
            Stitch(-1, y, time, alpha * .96f);
            Stitch(1, y, time, alpha * .96f);
            int start = points.Count;
            for (int j = 0; j <= 52; j++)
            {
                float z = j / 26f - 1, x = width * z, h = height * Curve(z);
                Vertex(new Vector2(x, Lid(z) - h), Ink(0x190e09, alpha));
                Vertex(new Vector2(x, Lid(z) + h * .9f), Ink(0x6f3920, alpha));
                if (j > 0) Quad(start + j * 2 - 2);
            }
            Paint(0, backdrop);
            // 눈꺼풀이 닫힐 때 홍채의 위아래만 잘라낸다. 동공의 크기는 바뀌지 않는다.
            if (open > 0f)
            {
                for (int j = 0; j <= 48; j++)
                {
                    float u = j / 48f, x = ex + radius * (u * 2f - 1f), z = x / width;
                    float h = height * Curve(z);
                    float y0 = Max(ey - radius, Lid(z) - h);
                    float y1 = Max(y0, Min(ey + radius, Lid(z) + h * .9f));
                    Vertex(new Vector2(x, y0), Ink(0xffecd2, alpha), u, .5f - (y0 - ey) / (2 * radius));
                    Vertex(new Vector2(x, y1), Ink(0xffd7aa, alpha), u, .5f - (y1 - ey) / (2 * radius));
                    if (j > 0) Quad(j * 2 - 2);
                }
            }
            Paint(1, pupil, iris);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector2 p = new(-width, Lid(-1));
                for (int j = 1; j <= 48; j++)
                {
                    float z = j / 24f - 1, amount = Max(.01f, 1f - z * z);
                    var q = new Vector2(width * z, Lid(z) + (sign < 0 ? -1 : .9f) * height * Curve(z));
                    var color = Color.Lerp(Ink(0x8f4525, alpha), Ink(sign < 0 ? 0xffdd98 : 0xd6924c, alpha), .27f + amount * .64f);
                    Stroke(p, q, 1.68f, color, color);
                    var offset = new Vector2(0, sign * (2.9f + amount * 2.6f) * .8f);
                    var edge = Fade(color, .58f * amount);
                    Stroke(p + offset, q + offset, .872f, edge, edge);
                    p = q;
                }
                Gem(sign * width, Lid(sign), 5.6f, 1.68f, Ink(0xf3bc79, alpha), Ink(0xa35222, alpha));
                Gem(0, y + sign * (height + 9.6f), 1.84f, 3.28f, Ink(0xffdb8b, alpha), Ink(0x9c4d25, alpha));
            }
            Glint(ex + 5.6f, ey - 6.4f, .464f, alpha * open * (1 - Smooth(.34f, .7f, time)), 0xff942b);
            Paint(2, lids);
        }

        void Stitch(float sign, float y, float time, float alpha)
        {
            const float seam = 64f;
            const int gold = 0xd39857;
            float end = seam + 202f * Ease(.015f, .42f, time);
            float tip = Lerp(seam, end, Ease(.044f, .55f, time));
            Vector2 first = new(sign * seam, y), last = new(sign * end, y);
            Stroke(first, last, 1.3f, Ink(gold, alpha * .95f), Ink(gold, 0));
            Stroke(first + new Vector2(sign * 12, 3.8f), last + new Vector2(0, 3.8f), .87f, Ink(gold, alpha * .42f), Ink(gold, 0));
            for (float x = seam + 23; x < end - 7; x += 12.55f)
            {
                var c = Ink(gold, alpha * .41f * (1 - Smooth(seam + 10, end, x)));
                Stroke(new Vector2(sign * x, y + 7.8f), new Vector2(sign * (x + 5.3f), y + 7.8f), 1.01f, c, c);
            }
            Gem(first.x, y, 4.3f, 2.8f, Ink(0xffebb9, alpha), Ink(0x995124, alpha));
            Gem(sign * (seam + 11), y, 2.5f, 1.86f, Ink(0xf6d78f, alpha), Ink(0xa76435, alpha));
            Glint(sign * tip, y, .65f, alpha * (1 - Smooth(.19f, .55f, time)), gold);
        }

        static float Smooth(float a, float b, float v) => SmoothStep(0, 1, InverseLerp(a, b, v));
        static float Ease(float a, float b, float v)
        {
            float x = 1 - InverseLerp(a, b, v);
            return 1 - x * x * x;
        }

        static float Seed(int n) => Repeat(Sin(n * 13.787f + 15.8f) * 1735.37f, 1);
        static Color Ink(int h, float opacity = 1) =>
            new(((h >> 16) & 255) / 255f, ((h >> 8) & 255) / 255f, (h & 255) / 255f, Clamp01(opacity));

        static Color Fade(Color c, float v)
        {
            c.a *= Clamp01(v);
            return c;
        }

        int Vertex(Vector2 p, Color c, float u = .5f, float v = .5f)
        {
            int i = points.Count;
            points.Add(new Vector3(p.x, 540f - p.y, 0));
            colors.Add(c);
            uv.Add(new Vector2(u, v));
            return i;
        }

        void Triangle(int i, int j, int k)
        {
            triangles.Add(i);
            triangles.Add(j);
            triangles.Add(k);
        }

        void Quad(int i)
        {
            Triangle(i, i + 1, i + 2);
            Triangle(i + 1, i + 3, i + 2);
        }

        void Paint(int index, CanvasRenderer renderer, Texture texture = null)
        {
            var mesh = layers[index];
            mesh.Clear();
            if (points.Count == 0)
            {
                renderer.Clear();
                return;
            }
            mesh.SetVertices(points);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            renderer.materialCount = 1;
            renderer.SetMaterial(Graphic.defaultGraphicMaterial, 0);
            renderer.SetTexture(texture ? texture : Texture2D.whiteTexture);
            renderer.SetMesh(mesh);
            points.Clear();
            uv.Clear();
            colors.Clear();
            triangles.Clear();
        }

        void Stroke(Vector2 a, Vector2 b, float width, Color c, Color d)
        {
            if (width <= 0 || c.a + d.a < .002f) return;
            Vector2 dir = (b - a).normalized, across = new(dir.y, -dir.x);
            float half = Max(.28f, width * .5f - .47f), rim = half + .91f;
            float alpha = Clamp01(width / 1.47f);
            int i = points.Count;
            Vertex(a - across * rim, Fade(c, 0));
            Vertex(b - across * rim, Fade(d, 0));
            Vertex(a - across * half, Fade(c, alpha));
            Vertex(b - across * half, Fade(d, alpha));
            Quad(i);
            Vertex(a + across * half, Fade(c, alpha));
            Vertex(b + across * half, Fade(d, alpha));
            Quad(i + 2);
            Vertex(a + across * rim, Fade(c, 0));
            Vertex(b + across * rim, Fade(d, 0));
            Quad(i + 4);
        }

        void Bloom(float x, float y, float rx, float ry, Color c, int segments = 20)
        {
            if (c.a < .001f) return;
            Vector2 center = new(x, y);
            int i = Vertex(center, c);
            for (int j = 0; j <= segments; j++)
            {
                float f = j * 2 * PI / segments;
                Vector2 d = new(Cos(f) * rx, Sin(f) * ry);
                int k = Vertex(center + d * .39f, Fade(c, .42f));
                Vertex(center + d, Fade(c, 0));
                if (j > 0)
                {
                    Triangle(i, k - 2, k);
                    Quad(k - 2);
                }
            }
        }

        void Gem(float x, float y, float w, float h, Color a, Color b)
        {
            int k = Vertex(new Vector2(x - w, y), a);
            Vertex(new Vector2(x, y - h), a);
            Vertex(new Vector2(x, y + h), b);
            Vertex(new Vector2(x + w, y), b);
            Quad(k);
        }

        void Glint(float x, float y, float f, float a, int h)
        {
            if (a < .008f || f < .02f) return;
            Bloom(x, y, 34 * f, 29 * f, Ink(h, a * .42f));
            Bloom(x, y, 70 * f, 3.4f * f, Ink(h, a * .31f));
            Bloom(x, y, 7 * f, 8 * f, Ink(0xffe6b2, a * .89f));
            Gem(x, y, 1.27f * f, 14 * f, Ink(0xffdb9e, a * .91f), Ink(0xfff8e9, a * .96f));
            Gem(x, y, 10 * f, 1.33f * f, Ink(0xffe2a5, a), Ink(0xffffff, a));
        }
    }
}

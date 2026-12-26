using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 좌표는 1920×1080 화면의 위쪽 중앙이 원점이다. 그림 순서와 텍스처가 달라질 때만 레이어를 나눈다.
    public abstract class BattleOrnament : MonoBehaviour
    {
        // 고정 프레임 녹화에서는 연출도 녹화 시계를 쓴다. 평소에는 일시 정지와 무관하게 진행한다.
        internal static float FrameStep
        {
            get
            {
                float step = Time.captureDeltaTime;
                return step > 0f ? step : Time.unscaledDeltaTime;
            }
        }

        protected const float Tau = Mathf.PI * 2;
        protected readonly List<Vector3> vertices = new();
        readonly List<Vector2> uv = new();
        readonly List<Color32> colors = new();
        readonly List<int> triangles = new();
        CanvasRenderer[] renderers;
        Mesh[] meshes;
        protected void Prepare(int capacity, params CanvasRenderer[] targets)
        {
            renderers = targets;
            meshes = new Mesh[targets.Length];
            for (int i = 0; i < targets.Length; i++)
            {
                var mesh = new Mesh
                {
                    name = targets[i].name
                };
                mesh.MarkDynamic();
                meshes[i] = mesh;
            }

            vertices.Capacity = colors.Capacity = uv.Capacity = capacity;
            triangles.Capacity = 3 * capacity;
        }

        protected virtual void OnDestroy()
        {
            if (meshes == null)
                return;
            foreach (var mesh in meshes)
                if (mesh)
                    Destroy(mesh);
        }

        protected static void LoadCue(AudioClip sound)
        {
            if (sound && sound.loadState == AudioDataLoadState.Unloaded)
                sound.LoadAudioData();
        }

        // 제목이 긴 보스전과 투기장에서도 글자가 양옆 금속 장식을 덮지 않게 한다.
        protected static TMP_MeshInfo[] Center(TMP_Text label, float y, float maxWidth = 0)
        {
            label.ForceMeshUpdate(true, true);
            var bounds = label.textBounds;
            float scale = maxWidth > 0 && bounds.size.x > maxWidth ? maxWidth / bounds.size.x : 1;
            var center = bounds.center * scale;
            label.rectTransform.localScale = Vector3.one * scale;
            label.rectTransform.anchoredPosition = new Vector2(-center.x, 540 - y - center.y);
            return label.textInfo.CopyMeshInfoVertexData();
        }

        // 클립의 매 프레임마다 원본 글리프에서 시작한다. 공백에는 정점이 없다.
        protected static void Letters(TMP_Text label, TMP_MeshInfo[] rest, float time, float alpha, bool victory, bool loss = false, bool quote = false)
        {
            var text = label.textInfo;
            Color top = Ink(quote ? 0xffebd9 : loss ? 0xffefe0 : 0xfff8dc);
            Color bottom = Ink(quote ? 0xf5dcc1 : loss ? 0xdfbda1 : 0xe1b672);
            float lead = quote ? .329f : loss ? .052f : victory ? .064f : .025f;
            float duration = quote ? .34f : loss ? .39f : victory ? .347f : .233f;
            float finish = victory ? .67f : .51f;
            float word = time - lead;
            for (int i = 0; i < text.characterCount; i++)
            {
                var ch = text.characterInfo[i];
                if (!ch.isVisible)
                    continue;
                float lane = i / (float)Mathf.Max(1, text.characterCount - 1);
                float relative = lane * 2 - 1;
                float delay = quote ? lane * .194f : loss ? lane * .079f : Mathf.Abs(relative) * .05f;
                float remaining = 1 - Ease(delay, delay + duration, word);
                float zoom = 1 + remaining * (quote ? 0 : loss ? .063f : .084f);
                float spread = remaining * relative * (quote ? 3.5f : loss ? 13 : 23);
                float lift = remaining * (loss ? -8 : 8);
                float sweep = loss ? (word - .119f) / .53f : Mathf.InverseLerp(.14f, finish + .16f, word) * 1.34f - .17f;
                float highlight = 1 - Smooth(0, loss ? .295f : .34f, Mathf.Abs(lane - sweep));
                if (!loss)
                    highlight *= 1 - Smooth(finish, finish + .16f, word);
                float opacity = alpha * Smooth(delay, delay + duration * .91f, word);
                var mesh = text.meshInfo[ch.materialReferenceIndex];
                for (int corner = 0; corner < 4; corner++)
                {
                    int index = ch.vertexIndex + corner;
                    var point = rest[ch.materialReferenceIndex].vertices[index];
                    point.x = point.x * zoom + spread;
                    point.y = point.y * zoom - lift;
                    mesh.vertices[index] = point;
                    bool upper = corner == 1 || corner == 2;
                    var color = Color.Lerp(upper ? top : bottom, Ink(0xfffff4), highlight * (quote ? .14f : loss ? .19f : upper ? .71f : .50f));
                    color.a = opacity;
                    mesh.colors32[index] = color;
                }
            }

            label.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
        }

        protected void Submit(int layer, Texture texture = null)
        {
            Mesh mesh = meshes[layer];
            var target = renderers[layer];
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            target.materialCount = 1;
            target.SetMaterial(Graphic.defaultGraphicMaterial, 0);
            target.SetTexture(texture ? texture : Texture2D.whiteTexture);
            target.SetMesh(mesh);
            vertices.Clear();
            uv.Clear();
            colors.Clear();
            triangles.Clear();
        }

        protected static float Smooth(float a, float b, float v) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, v));
        protected static float Ease(float a, float b, float v)
        {
            float x = 1 - Mathf.InverseLerp(a, b, v);
            return 1 - x * x * x;
        }

        protected static float Hash(int n) => Mathf.Repeat(Mathf.Sin(n * 13.787f + 15.8f) * 1735.37f, 1);
        protected static Color Ink(int h, float opacity = 1) => new Color(((h >> 16) & 255) / 255f, ((h >> 8) & 255) / 255f, (h & 255) / 255f, Mathf.Clamp01(opacity));
        protected static Color Fade(Color c, float v)
        {
            c.a *= Mathf.Clamp01(v);
            return c;
        }

        protected int Vertex(Vector2 p, Color c, float u = .5f, float v = .5f)
        {
            int i = vertices.Count;
            vertices.Add(new Vector3(p.x, 540 - p.y, 0));
            colors.Add(c);
            uv.Add(new Vector2(u, v));
            return i;
        }

        protected void Triangle(int i, int j, int k)
        {
            triangles.Add(i);
            triangles.Add(j);
            triangles.Add(k);
        }

        protected void Quad(int i)
        {
            Triangle(i, i + 1, i + 2);
            Triangle(i + 1, i + 3, i + 2);
        }

        protected void Stroke(Vector2 a, Vector2 b, float width, Color c, Color d)
        {
            if (width <= 0 || c.a + d.a < .002f)
                return;
            Vector2 dir = (b - a).normalized;
            var cross = new Vector2(dir.y, -dir.x);
            float half = Mathf.Max(.28f, width * .5f - .47f), rim = half + .91f;
            float alpha = Mathf.Clamp01(width / 1.47f);
            int i = vertices.Count;
            Vertex(a - cross * rim, Fade(c, 0));
            Vertex(b - cross * rim, Fade(d, 0));
            Vertex(a - cross * half, Fade(c, alpha));
            Vertex(b - cross * half, Fade(d, alpha));
            Quad(i);
            Vertex(a + cross * half, Fade(c, alpha));
            Vertex(b + cross * half, Fade(d, alpha));
            Quad(i + 2);
            Vertex(a + cross * rim, Fade(c, 0));
            Vertex(b + cross * rim, Fade(d, 0));
            Quad(i + 4);
        }

        protected void Rule(float x1, float y1, float x2, float y2, float w, Color c) => Stroke(new Vector2(x1, y1), new Vector2(x2, y2), w, c, c);
        protected void Bloom(float x, float y, float rx, float ry, Color c, int segments = 20)
        {
            if (c.a < .001f || rx <= 0 || ry <= 0)
                return;
            int i = Vertex(new Vector2(x, y), c);
            for (int j = 0; j <= segments; j++)
            {
                float f = j * 2 * Mathf.PI / segments;
                Vector2 d = new Vector2(Mathf.Cos(f) * rx, Mathf.Sin(f) * ry);
                int k = Vertex(new Vector2(x, y) + d * .39f, Fade(c, .42f));
                Vertex(new Vector2(x, y) + d, Fade(c, 0));
                if (j > 0)
                {
                    Triangle(i, k - 2, k);
                    Quad(k - 2);
                }
            }
        }

        protected void Gem(float x, float y, float w, float h, Color a, Color b)
        {
            int k = Vertex(new Vector2(x - w, y), a);
            Vertex(new Vector2(x, y - h), a);
            Vertex(new Vector2(x, y + h), b);
            Vertex(new Vector2(x + w, y), b);
            Quad(k);
        }

        protected void Glint(float x, float y, float f, float a, int h)
        {
            if (a < .008f || f < .02f)
                return;
            Bloom(x, y, 34 * f, 29 * f, Ink(h, a * .42f));
            Bloom(x, y, 70 * f, 3.4f * f, Ink(h, a * .31f));
            Bloom(x, y, 7 * f, 8 * f, Ink(0xffe6b2, a * .89f));
            Gem(x, y, 1.27f * f, 14 * f, Ink(0xffdb9e, a * .91f), Ink(0xfff8e9, a * .96f));
            Gem(x, y, 10 * f, 1.33f * f, Ink(0xffe2a5, a), Ink(0xffffff, a));
        }

        protected static float RandomUnit(int j) => Hash(13 * j + 124);
        protected static Vector2 Polar(float x, float y, float f, float rad) => new Vector2(x + Mathf.Cos(f) * rad, y + Mathf.Sin(f) * rad);
        protected void Arc(float mx, float my, float r, float start, float span, float width, Color color, int count = 74, float fade = .06f)
        {
            if (color.a < .005f || Mathf.Abs(span) < .001f)
                return;
            float Edge(float k) => fade > 0 ? Mathf.Min(Mathf.Min(k / fade, (1 - k) / fade), 1) : 1;
            var q = Polar(mx, my, start, r);
            for (int i = 1; i <= count; i++)
            {
                float s = i / (float)count;
                var p = Polar(mx, my, start + span * s, r);
                Stroke(q, p, width, Fade(color, Edge(s - 1f / count)), Fade(color, Edge(s)));
                q = p;
            }
        }

        protected void Ribbon(float y, float ext, float h, Color core, Color edge)
        {
            if (core.a + edge.a < .002f)
                return;
            int start = vertices.Count;
            for (int i = 0; i <= 40; i++)
            {
                float f = i / 20f - 1;
                float z = 1 - Smooth(.37f, 1, Mathf.Abs(f));
                float x = ext * f;
                for (int j = 0; j <= 6; j++)
                {
                    float t = j / 3f - 1;
                    float mix = Smooth(0, 1, Mathf.Abs(t));
                    Vertex(new Vector2(x, y + t * h), Fade(Color.Lerp(core, edge, mix), z));
                    if (i * j > 0)
                    {
                        int k = start + i * 7 + j;
                        Triangle(k - 8, k - 7, k - 1);
                        Triangle(k - 1, k - 7, k);
                    }
                }
            }
        }
    }
}

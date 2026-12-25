using Dungeon;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 금박과 길잡이 빛만 갱신. 멈춘 지도는 메시 유지
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RunMapAccent : MaskableGraphic
    {
        public RunMapVista vista;
        internal Image destination;
        internal float BadgeY => -destination.rectTransform.anchoredPosition.y;
        float time, fade, arrival;
        bool still;
        static readonly Color Gilt = new Color32(246, 191, 99, 255);

        public void Sample(float age, float visibility, float turn, bool reduce)
        {
            if (destination && destination.isActiveAndEnabled)
            {
                float show = turn * Mathf.Clamp01(1 - vista.Phase * 2);
                destination.canvasRenderer.SetAlpha(show);
                float scale = reduce ? 1 : Mathf.Lerp(.85f, 1, show);
                destination.rectTransform.localScale = new Vector3(scale, scale, 1);
            }
            if (still && reduce && visibility == fade && arrival == turn) return;
            still = reduce;
            time = reduce ? 0 : age;
            fade = visibility;
            arrival = turn;
            SetVerticesDirty();
        }

        static Vector2 Direction(float a) => new(Mathf.Cos(a), Mathf.Sin(a));

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!vista || !vista.enabled) return;
            float travel = vista.Phase;
            if (travel < .5f)
            {
                float a = arrival * Mathf.Clamp01(1 - travel * 2);
                bool badge = destination && destination.isActiveAndEnabled;
                float depth = badge ? BadgeY : RunMapLayout.Divider;
                var center = rectTransform.rect.min + new Vector2(RunMapLayout.Axis, rectTransform.rect.height - depth);
                Rule(mesh, center, a, badge);
                if (!still) Sparks(mesh, a);
            }
            if (fade <= 0) return;
            Vector2 p = vista.Focus;
            float rate = still ? 0 : Mathf.Sin(time * 2);
            var tint = vista.Kind switch
            {
                NodeType.FinalBoss => new Color(1f, .59f, .36f),
                NodeType.Random => new Color(.65f, .92f, 1f),
                NodeType.Rest => new Color(.70f, 1f, .82f),
                _ => Gilt
            };
            float edge = fade * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.44f, .88f, travel)));
            if (edge <= 0) return;
            float radius = 62 + .8f * rate;
            if (travel > 0)
            {
                Horizon(mesh, p, tint, edge, travel);
                return;
            }
            float angle = -.42f * time + 1.1f;
            for (int i = 0; i < 2; i++)
            {
                Vector2 glint = p + Direction(angle + i * Mathf.PI) * radius;
                float power = edge * (i == 0 ? .94f : .6f);
                tint.a = power * .65f;
                RunMapInk.Disc(mesh, glint, 17, tint, 0, 16);
                tint.a = power * .32f;
                RunMapInk.Disc(mesh, glint, 29, tint, 0, 20);
                Star(mesh, glint, 6, power);
            }
        }

        // 원 바깥의 종이만 어둡게. 실제 전투 화면의 색은 유지
        void Horizon(VertexHelper mesh, Vector2 center, Color tint, float opacity, float phase)
        {
            float wind = Mathf.SmoothStep(0, 1, phase / .18f);
            float press = Mathf.Sin(Mathf.Clamp01(phase / .18f) * Mathf.PI);
            float r = Mathf.Max(62 - 6 * press, vista.WindowRadius);
            float burst = Mathf.Sin(Mathf.InverseLerp(.12f, .54f, phase) * Mathf.PI);
            float a = opacity * wind;
            float wide = Mathf.Lerp(22, 57, burst);
            float spin = Mathf.SmoothStep(0, 1, phase / .62f);
            float angle = Mathf.PI * .5f - .67f * spin;
            Color brass = Color.Lerp(Gilt, tint, .65f);
            Color dark = new(.065f, .027f, .049f);
            const int count = 208;
            const int bands = 10;
            for (int i = 0; i <= count; i++)
            {
                float theta = 2 * Mathf.PI * i / count;
                var ray = Direction(theta);
                float crest = Mathf.Pow(Mathf.Abs(Mathf.Cos(theta - angle + 4 * spin)), 26);
                float glow = a * (.63f + .37f * crest);
                int j = mesh.currentVertCount;
                void Stop(float distance, Color color, float alpha)
                {
                    color.a = Mathf.Clamp01(alpha);
                    mesh.AddVert(center + ray * distance, color, Vector2.zero);
                }
                Stop(r - 9, brass, 0);
                Stop(r - 1.6f, brass, .3f * glow);
                Stop(r, new Color(1, .95f, .79f), glow + a * .27f);
                Stop(r + 1.9f, brass, a);
                Stop(r + 3.5f, new Color(.19f, .08f, .039f), .86f * a);
                Stop(r + 6, brass, .81f * glow);
                Stop(r + 7.6f, brass, .16f * glow);
                Stop(r + wide * .6f, dark, .26f * a);
                Stop(r + wide * 2, dark, .4f * a);
                Stop(r + 3000, dark, .46f * a);
                if (i == 0) continue;
                for (int k = j; k < j + bands - 1; k++)
                {
                    mesh.AddTriangle(k-bands, k, k+1);
                    mesh.AddTriangle(k+1, k+1-bands, k-bands);
                }
            }
            // 금박 눈금과 네 방향의 나침반 촉
            for (int i = 0; i < 64; i++)
            {
                var ray = Direction(angle + i * Mathf.PI / 32);
                float len = i % 4 == 0 ? 10 : 4;
                Vector2 p = center + ray * (r + 10);
                brass.a = a * (i % 4 == 0 ? .95f : .55f);
                if (i % 16 == 0)
                {
                    var origin = p + ray * (7 + 10 * burst);
                    dark.a = .95f * a;
                    RunMapInk.Lozenge(mesh, origin, ray, 15 + 9 * burst, 6, dark);
                    RunMapInk.Lozenge(mesh, origin, ray, 13 + 8 * burst, 4.5f, brass);
                    RunMapInk.Lozenge(mesh, origin, ray, 6, 2, dark);
                }
                else RunMapInk.Line(mesh, p, p + ray * len, i % 4 == 0 ? 1.7f : 1.15f, brass);
            }
            for (int i = 0; i < 2; i++)
            {
                var point = center + Direction(angle - 4 * spin + i * Mathf.PI) * r;
                brass.a = a * .53f;
                RunMapInk.Disc(mesh, point, 34 + 32 * burst, brass, 0, 28);
                RunMapInk.Disc(mesh, point, 15 + 11 * burst, brass, 0, 18);
                Star(mesh, point, 8 + 9 * burst, a);
            }
        }

        static void Star(VertexHelper mesh, Vector2 p, float size, float alpha)
        {
            Color light = new(1, .96f, .8f, alpha);
            RunMapInk.Lozenge(mesh, p, Vector2.up, size, 1.4f, light);
            RunMapInk.Lozenge(mesh, p, Vector2.right, size * .82f, 1.3f, light);
        }

        void Rule(VertexHelper mesh, Vector2 center, float alpha, bool badge)
        {
            Color c = Gilt;
            c.a = alpha;
            if (badge)
            {
                RunMapInk.Disc(mesh, center, 62, new Color(.09f, .029f, .013f, alpha), 0, 44);
                for (int side = -1; side <= 1; side += 2)
                    RunMapInk.Lozenge(mesh, center + Vector2.right * (side * 51), Vector2.right, 6, 3, c);
            }
            else
            {
                RunMapInk.Lozenge(mesh, center, Vector2.up, 6, 5, c);
                RunMapInk.Lozenge(mesh, center, Vector2.up, 3.5f, 2.5f, new Color(.24f, .11f, .07f, alpha));
            }
            for (int i = 0; i < 34; i++)
            {
                c.a = alpha * (.8f - i * .023f);
                var delta = Vector2.right * ((badge ? 57 : 10) + i * 6);
                RunMapInk.Line(mesh, center + delta, center + delta + Vector2.right * 6, 1.2f, c);
                RunMapInk.Line(mesh, center - delta, center - delta - Vector2.right * 6, 1.2f, c);
            }
        }

        void Sparks(VertexHelper mesh, float alpha)
        {
            for (int i = 0; i < 15; i++)
            {
                float t = Mathf.Repeat(time * (.13f + .013f * (i % 5)) + i * .61f, 1);
                var p = rectTransform.rect.min + new Vector2(RunMapLayout.Axis - 205 + i * 29 + 14 * Mathf.Sin(i * 3 + 4 * t),
                    rectTransform.rect.height - RunMapLayout.ArtCenter - 100 + 165 * t);
                Color c = Gilt;
                c.a = alpha * Mathf.Sin(t * Mathf.PI) * .68f;
                RunMapInk.Disc(mesh, p, 3 + i % 3, c, 0, 8);
                RunMapInk.Disc(mesh, p, 1.2f, c, .5f, 6);
            }
        }
    }
}

using Dungeon;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    public sealed partial class RunMap
    {
        static readonly Color32 Ink = new(71, 38, 21, 239);
        static readonly Color32 RouteInk = new(51, 27, 16, 255);
        static readonly Color32 Gold = new(255, 209, 100, 255);
        static readonly Color32 Rim = new(255, 231, 158, 255);
        static readonly Color32 Jade = new(53, 117, 107, 255);

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!map || map.Data == null) return;
            float half = rectTransform.rect.height * .5f;
            var start = new Vector2(0, Row(0));
            if (start.y > -half - Step)
                foreach (var dst in map.Data.Floors[0]) Path(mesh, start, null, dst);
            foreach (var floor in map.Data.Floors)
            foreach (var src in floor)
            {
                var from = Point(src);
                if (from.y < -half - Step || from.y > half) continue;
                foreach (var dst in src.Next) Path(mesh, from, src, dst);
            }
            if (start.y >= -half && start.y <= half) {
                if(travellerCompass && map.Current == null) Traveller(mesh,start,88);
                else Stamp(mesh, start, 35, true, map.Current == null, false);
            }
            foreach (var pin in pins)
            {
                if (pin.node == null) continue;
                var p = Point(pin.node);
                if (Mathf.Abs(p.y) > half + 64) continue;
                bool focus = pin.node == selected;
                float scale = pin.rect.localScale.x;
                if (travellerCompass && pin.here) { Traveller(mesh,p,66); continue; }
                Stamp(mesh, p, scale * pin.badge.rectTransform.rect.width * .49f, pin.available, pin.here, focus);
                if (focus)
                {
                    float alpha = pin.group.alpha * pin.label.alpha;
                    var center = p + pin.caption.anchoredPosition * scale;
                    var span = Vector2.right * (pin.caption.rect.width * .5f * scale);
                    float height = pin.caption.rect.height * scale;
                    RunMapInk.Line(mesh, center - span, center + span, height, Fade(Ink, alpha));
                    var inset = span - Vector2.right * 2 * scale;
                    RunMapInk.Line(mesh, center - inset, center + inset, height - 4 * scale, Fade(Rim, alpha));
                    RunMapInk.Lozenge(mesh, center - span, Vector2.right, 6 * scale, 9 * scale, Fade(Ink, alpha));
                    RunMapInk.Lozenge(mesh, center - span, Vector2.right, 4 * scale, 6 * scale, Fade(Gold, alpha));
                }
            }
        }

        void Stamp(VertexHelper mesh, Vector2 p, float r, bool active, bool here, bool focus)
        {
            float alpha = Edge(p.y) * ShowRow(p);
            if (alpha <= .001f) return;
            RunMapInk.Disc(mesh, p + Vector2.down * 5, r + 13, new Color( .16f, .048f, .01f, alpha * .56f), .68f);
            if (!active && !here) return;
            RunMapInk.Disc(mesh, p, r + (focus || here ? 9 : 4), Fade(Ink, alpha));
            RunMapInk.Disc(mesh, p, r + (focus || here ? 7 : 2), Fade(here ? Jade : Rim, alpha));
            RunMapInk.Disc(mesh, p, r + 1, Fade(Ink, alpha));
            if (!focus && !here) return;
            float angle = reduce ? 0 : Mathf.SmoothStep(-.48f, 0, InkAge / .43f);
            for (int i = 0; i < 4; i++)
            {
                var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                angle += Mathf.PI * .5f;
                if (dir.y < -.6f) continue;
                var mark = p + dir * (r + 8);
                RunMapInk.Lozenge(mesh, mark, dir, 11, 7, Fade(Ink, alpha));
                RunMapInk.Lozenge(mesh, mark, dir, 8, 5, Fade(here ? new Color32(160, 252, 223, 255) : Rim, alpha));
                RunMapInk.Lozenge(mesh, mark, dir, 4, 2, Fade(Ink, alpha));
            }
        }

        static Color Fade(Color color, float alpha)
        {
            color.a *= alpha;
            return color;
        }

        // 곡률만 조절하고 분기와 목적지는 팀 지도 기준
        void Path(VertexHelper mesh, Vector2 a, MapNode src, MapNode dst)
        {
            Vector2 b = Point(dst);
            bool next = src == map.Current && map.CanSelect(dst);
            bool chosen = next && dst == selected;
            bool seen = (src == null || src.Visited) && dst.Visited;
            var ray = b - a;
            float length = ray.magnitude;
            int count = Mathf.CeilToInt(length / (seen || chosen ? 10 : 15));
            float reach = reduce ? 1 : Mathf.SmoothStep(0, 1, InkAge / .40f);
            float bend = Mathf.Clamp(ray.x * -.117f, -31, 31) + 11 * Mathf.Sin(dst.Floor + dst.Lane * 5f);
            Vector2 At(float t) => a + ray * t + Vector2.right * (Mathf.Sin(2 * Mathf.PI * t) * bend * .53f);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                var p = At(t);
                var end = At((i + (seen || chosen ? 1 : .54f)) / count);
                float opacity = Edge(p.y) * ShowRow(p, 6);
                if (opacity <= 0) continue;
                if (chosen)
                {
                    RunMapInk.Line(mesh, p, end, 11, Fade(RouteInk, opacity));
                    if (t < reach) RunMapInk.Line(mesh, p, end, 5.5f, Fade(Gold, opacity));
                }
                else if (seen) RunMapInk.Line(mesh, p, end, 6.5f, Fade(Ink, opacity));
                else RunMapInk.Line(mesh, p, end, next ? 7 : 5, Fade(RouteInk, opacity * (next ? 1f : .72f)));
            }
            if (chosen && reach < 1 && reach > 0)
            {
                var head = At(reach);
                RunMapInk.Disc(mesh, head, 16, Fade(Gold, ShowRow(head, 6)), 0, 20);
                RunMapInk.Disc(mesh, head, 4, Fade(Color.white, ShowRow(head, 6)), .7f, 12);
            }
        }
    }

    internal static class RunMapInk
    {
        public static void Line(VertexHelper mesh, Vector2 a, Vector2 b, float width, Color color)
        {
            var d = (b - a).normalized;
            var n = Vector2.Perpendicular(d) * (width * .5f);
            a -= d * .38f;
            b += d * .38f;
            Quad(mesh, a + n, b + n, b - n, a - n, color);
        }

        public static void Lozenge(VertexHelper mesh, Vector2 p, Vector2 d, float length, float width, Color color)
        {
            var n = Vector2.Perpendicular(d) * width;
            Quad(mesh, p + n, p + d * length, p - n, p - d * length, color);
        }

        static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
        {
            int i = mesh.currentVertCount;
            mesh.AddVert(a, color, Vector2.zero);
            mesh.AddVert(b, color, Vector2.zero);
            mesh.AddVert(c, color, Vector2.zero);
            mesh.AddVert(d, color, Vector2.zero);
            mesh.AddTriangle(i, i+1, i+2);
            mesh.AddTriangle(i, i+2, i+3);
        }

        public static void Disc(VertexHelper mesh, Vector2 p, float r, Color color, float core = .97f, int count = 48)
        {
            int center = mesh.currentVertCount;
            mesh.AddVert(p, color, Vector2.zero);
            Color clear = color;
            clear.a = 0;
            for (int n = 0; n <= count; n++)
            {
                float t = 2 * Mathf.PI * n / count;
                var dir = new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * r;
                int i = mesh.currentVertCount;
                mesh.AddVert(p + dir * core, color, Vector2.zero);
                mesh.AddVert(p + dir, clear, Vector2.zero);
                if (n == 0) continue;
                mesh.AddTriangle(center, i, i-2);
                mesh.AddTriangle(i-2, i, i+1);
                mesh.AddTriangle(i+1, i-1, i-2);
            }
        }
    }
}

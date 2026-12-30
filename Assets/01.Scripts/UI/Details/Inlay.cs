using System;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI.Details
{
    // One decorative mesh per anchor. Its local origin is the centre of the anchor, with y up.
    [DisallowMultipleComponent, RequireComponent(typeof(CanvasRenderer))]
    public sealed class Inlay : MaskableGraphic
    {
        internal static readonly Color Amber = new Color32(226, 173, 93, 255);
        internal static readonly Color Pearl = new Color32(255, 239, 200, 255);
        internal static readonly Color Bronze = new Color32(135, 85, 45, 255);
        internal static readonly Color Shade = new Color32(32, 15, 17, 255);
        internal static readonly Color Cool = new Color32(148, 206, 221, 255);
        internal static readonly Color Mint = new Color32(139, 213, 184, 255);
        internal static Color Fade(Color c, float k)
        {
            c.a *= Mathf.Clamp01(k);
            return c;
        }

        internal static float Rise(float t) => Mathf.Sin(Mathf.PI * Mathf.Clamp01(t));
        internal static float Part(float t, float a, float b) => Mathf.InverseLerp(a, b, t);
        internal static float Ease(float t) => Mathf.SmoothStep(0, 1, t);
        internal static Vector2 At(float x, float y) => new Vector2(x, y);
        VertexHelper mesh;
        UiRoot owner;
        float phase = 1, span = 1;
        Action<Inlay, float> paint;
        internal void Bind(UiRoot root, Action<Inlay, float> draw)
        {
            owner = root;
            paint = draw;
            raycastTarget = false;
            SetVerticesDirty();
        }

        internal void Play(float seconds)
        {
            span = seconds;
            phase = seconds <= 0 || owner && owner.reduceMotion ? 1 : 0;
            SetVerticesDirty();
        }

        internal void Finish()
        {
            if (phase < 1)
            {
                phase = 1;
                SetVerticesDirty();
            }
        }

        internal void Show(bool show)
        {
            if (gameObject.activeSelf != show)
                gameObject.SetActive(show);
        }

        void LateUpdate()
        {
            if (phase >= 1)
                return;
            phase = owner && owner.reduceMotion ? 1 : Mathf.Clamp01(phase + Time.unscaledDeltaTime / span);
            SetVerticesDirty();
        }

        protected override void OnDisable()
        {
            phase = 1;
            base.OnDisable();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (paint == null)
                return;
            mesh = vh;
            paint(this, phase);
            mesh = null;
        }

        void V(Vector2 p, Color c) => mesh.AddVert(p + rectTransform.rect.center, c, Vector2.zero);
        internal void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd)
        {
            int i = mesh.currentVertCount;
            V(a, ca);
            V(b, cb);
            V(c, cc);
            V(d, cd);
            mesh.AddTriangle(i, i + 1, i + 2);
            mesh.AddTriangle(i + 2, i + 3, i);
        }

        internal void Line(Vector2 a, Vector2 b, float width, Color left, Color right)
        {
            var v = b - a;
            if (v.sqrMagnitude < .0001f || width <= 0)
                return;
            var n = At(-v.y, v.x).normalized * (width * .5f);
            Quad(a - n, a + n, b + n, b - n, left, left, right, right);
        }

        internal void Line(float x, float y, float xx, float yy, float w, Color ink) => Line(At(x, y), At(xx, yy), w, ink, ink);
        internal void Rule(float x, float y, float width, Color ink, float power = 1, float h = 1)
        {
            var faint = Fade(ink, 0);
            var hot = Fade(ink, power);
            Line(At(x - width * .5f, y), At(x, y), h, faint, hot);
            Line(At(x, y), At(x + width * .5f, y), h, hot, faint);
        }

        internal void Divide(float x, float y, float height, Color ink, float power = .7f)
        {
            var faint = Fade(ink, 0);
            var hot = Fade(ink, power);
            Line(At(x, y - height * .5f), At(x, y), 1, faint, hot);
            Line(At(x, y), At(x, y + height * .5f), 1, hot, faint);
        }

        internal void Glow(float x, float y, float w, float h, Color ink, float amount = 1)
        {
            if (amount <= .001f || w <= 0 || h <= 0)
                return;
            var core = Fade(ink, amount);
            var clear = Fade(ink, 0);
            const int stops = 28;
            int j = mesh.currentVertCount;
            V(At(x, y), core);
            for (int i = 0; i <= stops; i++)
            {
                float a = i * (2 * Mathf.PI / stops);
                V(At(x + Mathf.Cos(a) * w, y + Mathf.Sin(a) * h), clear);
                if (i > 0)
                    mesh.AddTriangle(j, j + i + 1, j + i);
            }
        }

        internal void Spark(float x, float y, float r, float a = 1)
        {
            if (a < .001f || r <= 0)
                return;
            Glow(x, y, r * 2.2f, r * 2.2f, Amber, .22f * a);
            var edge = Fade(Amber, .52f * a);
            var tip = Fade(Pearl, a);
            for (int i = -1; i <= 1; i += 2)
                for (int j = -1; j <= 1; j += 2)
                    Quad(At(x, y), At(x + r * i * .81f, y), At(x + .172f * r * i, y + .193f * r * j), At(x, y + j * r), tip, edge, tip, edge);
        }

        internal void Bead(float x, float y, float r, Color metal, float a = 1)
        {
            Quad(At(x - r, y), At(x, y + r), At(x + r, y), At(x, y - r), Fade(metal, a), Fade(Pearl, a), Fade(metal, a), Fade(Bronze, a));
            Line(At(x - r * .59f, y + .15f), At(x + r * .49f, y + .15f), .84f, Fade(Pearl, .84f * a), Fade(Pearl, 0));
        }

        internal void Glint(float x, float y, float length, float alpha, Color tone)
        {
            if (alpha <= .001f)
                return;
            Glow(x, y, length * .54f, 5, tone, .42f * alpha);
            Rule(x, y, length, tone, .9f * alpha, 1.6f);
            Rule(x, y, length * .54f, Pearl, alpha, 1);
            Spark(x, y, 5.1f, alpha);
        }

        internal void Ring(float x, float y, float rx, float ry, float w, Color tint, float a = 1, float start = 0, float length = 1)
        {
            if (a < .001f)
                return;
            int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(rx, ry) * .9f * length), 12, 144);
            var from = At(x + rx * Mathf.Cos(start * 6.283185f), y + ry * Mathf.Sin(start * 6.283185f));
            var first = Fade(tint, a);
            for (int i = 1; i <= n; i++)
            {
                float t = (float)i / n, theta = (start + length * t) * 6.283185f;
                var to = At(x + rx * Mathf.Cos(theta), y + ry * Mathf.Sin(theta));
                var next = Fade(tint, a * (length == 1 ? 1 : Mathf.Clamp01(4 * Rise(t))));
                Line(from, to, w, first, next);
                from = to;
                first = next;
            }
        }

        internal static Vector2 Along(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float u)
        {
            float k = 1 - u;
            return a * (k * k * k) + b * (3 * k * k * u) + c * (3 * k * u * u) + d * (u * u * u);
        }

        internal void Silk(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color metal, float amount, float gauge = 1.24f, float progress = 1, int steps = 32)
        {
            if (amount <= 0 || progress <= 0)
                return;
            Vector2 last = a;
            var before = Fade(metal, amount * .73f);
            for (int i = 1; i <= steps; i++)
            {
                float u = (float)i * progress / steps;
                var at = Along(a, b, c, d, u);
                var next = Fade(Color.Lerp(metal, Pearl, .41f * Rise(u)), amount * (.73f + .27f * Rise(2.4f * u)));
                Line(last, at, gauge, before, next);
                last = at;
                before = next;
            }
        }

        // Small enamel settings, in the same clipped profile as the original wager board.
        internal void Enamel(float x, float y, float w, float h, float r, Color fill, float a, Color rim)
        {
            var l = x - w * .5f;
            var u = x + w * .5f;
            var b = y - h * .5f;
            var t = y + h * .5f;
            var edge = Fade(fill, a);
            var peak = Fade(Color.Lerp(fill, rim, .079f), a);
            Quad(At(l + r, b), At(l + r, t), At(u - r, t), At(u - r, b), edge, peak, peak, edge);
            Quad(At(l, b + r), At(l, t - r), At(l + r, t), At(l + r, b), edge, peak, peak, edge);
            Quad(At(u - r, b), At(u - r, t), At(u, t - r), At(u, b + r), edge, peak, peak, edge);
            Edge(x, y, w, h, r, rim, a * .82f);
            Edge(x, y, w - 9, h - 9, r * .87f, rim, a * .36f);
            Rule(x, t + .75f, w * .67f, rim, a * .63f);
            Rule(x, b + 4.5f, w * .63f, rim, a * .29f);
        }

        internal void Edge(float x, float y, float w, float h, float corner, Color ink, float alpha)
        {
            if (alpha < .001f)
                return;
            var mid = Fade(ink, alpha);
            var dark = Fade(ink, .44f * alpha);
            var bright = Fade(Pearl, alpha);
            float l = x - w * .5f, r = x + w * .5f, bot = y - h * .5f, top = y + h * .5f;
            Line(At(l + corner, top), At(r - corner, top), 1.35f, mid, bright);
            Line(At(l + corner, bot), At(r - corner, bot), 1.12f, dark, mid);
            foreach (int k in signs)
            {
                float u = k < 0 ? l : r;
                Line(At(u, bot + corner), At(u, top - corner), 1.1f, dark, mid);
                Line(At(u, top - corner), At(u - corner * k, top), 1.42f, mid, bright);
                Line(At(u, bot + corner), At(u - corner * k, bot), 1.42f, mid, dark);
            }
        }

        static readonly int[] signs =
        {
            -1,
            1
        };
    }
}

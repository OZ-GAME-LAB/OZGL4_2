using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RunMapPaper : MaskableGraphic
    {
        public Texture2D parchment;
        public override Texture mainTexture => parchment ? parchment : Texture2D.whiteTexture;

        // 탁자가 종이 끝을 덮을 때는 원화와 그림자를 한 번만 합성한다.
        internal bool HasDesk { get; set; }
        float RightFade(float u) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(HasDesk ? .92f : .765f, .994f, u));

        const float Width = 1460;
        const int Columns = 72;
        const int Steps = 32;
        float progress, opening = 1;
        bool wide, tall;
        readonly Section[] sections = new Section[Columns + 1];

        protected override void OnEnable()
        {
            base.OnEnable();
            Canvas.preWillRenderCanvases += CheckMargins;
        }

        protected override void OnDisable()
        {
            Canvas.preWillRenderCanvases -= CheckMargins;
            base.OnDisable();
        }

        void CheckMargins()
        {
            if (!canvas || canvas.rootCanvas.renderMode == RenderMode.WorldSpace) return;
            Vector2 extra = ((RectTransform)canvas.rootCanvas.transform).rect.size - rectTransform.rect.size;
            if (wide == (extra.x > .5f) && tall == (extra.y > .5f)) return;
            wide = extra.x > .5f;
            tall = extra.y > .5f;
            SetVerticesDirty();
        }

        float Margin(float u, float v)
        {
            float alpha = wide ? Mathf.SmoothStep(0, 1, u / .076f) : 1;
            return tall ? alpha * Mathf.SmoothStep(0, 1, Mathf.Min(v, 1 - v) / .105f) : alpha;
        }

        // 단면과 경로 모두 같은 종이 경계 사용
        struct Section
        {
            public float x, alpha;
            public Coil top, bottom;
        }

        readonly struct Coil
        {
            public readonly float axis, radius;
            public Coil(float middle, float end, float t, float r)
            {
                axis = Mathf.Lerp(middle, end, t);
                radius = r * Mathf.Sqrt(1 - t);
            }
        }

        public void Follow(float position, float open)
        {
            position = Mathf.Clamp01(position);
            if (Mathf.Approximately(progress, position) && open == opening) return;
            opening = open;
            progress = position;
            if (opening < 1) LayOutRolls();
            SetVerticesDirty();
        }

        void LayOutRolls()
        {
            float h = rectTransform.rect.height;
            float lift = Mathf.Sin(Mathf.PI * Mathf.Clamp01(opening * 1.9f));
            float compact = 1 - Mathf.SmoothStep(0, 1, opening / .62f);
            float left = 99 * compact - 36 * (1 - compact) * Mathf.Clamp01((1 - opening) * 4);
            float right = Width - 213 * compact;
            float r = 64 + 5 * lift;
            for (int x = 0; x <= Columns; x++)
            {
                float u = x / (float)Columns;
                float t = opening + (u - .5f) * .095f * Mathf.Sin(Mathf.PI * opening);
                float bend = Mathf.Sin(u * 4.4f + .35f) * 12 * lift;
                float mid = h * .392f + ((u - .5f) * 75 - 21) * compact + bend;
                float size = r * (1.06f - .13f * u) + Mathf.Sin(u * 19 + opening * 8) * .8f;
                float a = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.095f, .985f, t));
                float b = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.072f, .83f, t));
                sections[x] = new Section {
                    x = Mathf.Lerp(left, right, u),
                    alpha = 1 - (1 - compact) * RightFade(u),
                    top = new Coil(mid + size + 9, h + 48, a, size),
                    bottom = new Coil(mid - size - 9, -48, b, size)
                };
            }
        }

        public float Exposed(Vector2 point, float pad)
        {
            if (opening >= 1) return 1;
            Vector2 p = point - rectTransform.rect.min;
            float index = Mathf.InverseLerp(sections[0].x, sections[Columns].x, p.x) * Columns;
            int i = Mathf.Min(Columns - 1, (int)index);
            float Clearance(Section s) => Mathf.Min(s.top.axis - s.top.radius - p.y,
                p.y - s.bottom.axis - s.bottom.radius);
            float gap = Mathf.Lerp(Clearance(sections[i]), Clearance(sections[i + 1]), index - i);
            return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(pad, pad + 95, gap + 110 * Mathf.InverseLerp(.78f, .98f, opening)));
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!parchment) return;
            Rect area = rectTransform.rect;
            bool rolled = opening < 1;
            int cols = rolled ? Columns : 38;
            const int rows = 28;
            float span = area.height * parchment.width / (Width * parchment.height);
            float start = (1 - span) * progress;
            if (rolled && opening < .7f) Backdrop(mesh, area);
            for (int y = 0; y <= rows; y++)
            for (int x = 0; x <= cols; x++)
            {
                float u = x / (float)cols;
                float v = y / (float)rows;
                float px = Width * u;
                float shade = 0;
                if (rolled)
                {
                    var s = sections[x];
                    px = s.x;
                    float py = Mathf.Lerp(Mathf.Max(0, s.bottom.axis), Mathf.Min(area.height, s.top.axis), v);
                    u = Mathf.Clamp01(px / Width);
                    v = py / area.height;
                    shade = Mathf.Max(Shadow(s.top.axis - py, s.top.radius), Shadow(py - s.bottom.axis, s.bottom.radius));
                }
                float right = RightFade(u);
                float sky = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.72f, .99f, v));
                float foot = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.16f, 0, v));
                float edge = Mathf.Max(right, Mathf.Max(.92f * sky, .85f * foot));
                Color tint = Color.Lerp(Color.white, new Color(.27f, .16f, .19f, .43f), edge);
                tint *= Color.Lerp(Color.white, new Color(.19f, .10f, .076f), shade);
                tint.a *= rolled ? sections[x].alpha : 1 - right;
                tint.a *= Margin(u, v);
                mesh.AddVert(area.min + new Vector2(px, area.height * v), tint, new Vector2(u, start + v * span));
                JoinGrid(mesh, x, y, cols);
            }
            if (!rolled) return;
            DrawRoll(mesh, area, 1);
            DrawRoll(mesh, area, -1);
        }

        // 말린 종이 아래의 반사광과 그림자
        void Backdrop(VertexHelper mesh, Rect area)
        {
            const int rows = 20, cols = 32;
            float visibility = 1 - Mathf.SmoothStep(0, 1, opening / .7f);
            for (int y = 0; y <= rows; y++)
            for (int x = 0; x <= cols; x++)
            {
                float u = x / (float)cols, v = y / (float)rows;
                var s = sections[x * Columns / cols];
                float high = s.top.axis + s.top.radius;
                float low = s.bottom.axis - s.bottom.radius;
                float gap = Mathf.Max(v * area.height - high, low - v * area.height);
                float light = Mathf.SmoothStep(0, 1, (gap + 41) / 156) * (1 - v * .4f);
                Color color = new Color(.28f * light, .19f * light, .18f * light, visibility * (1 - u * u) * .7f);
                color.a *= Margin(u, v);
                mesh.AddVert(area.min + new Vector2(Width * u, area.height * v), color, new Vector2(u, .47f + v * .5f));
                JoinGrid(mesh, x, y, cols);
            }
        }

        static float Shadow(float distance, float radius)
        {
            float d = Mathf.Max(0, distance - radius * .84f);
            return Mathf.Exp(-d / (radius * .61f + 7)) * Mathf.Clamp01(radius / 20);
        }

        // 반원 단면을 따라 종이 뒷면과 반사광 회전
        void DrawRoll(VertexHelper mesh, Rect area, int side)
        {
            float h = area.height;
            float compact = 1 - Mathf.SmoothStep(0, 1, opening / .62f);
            for (int y = 0; y <= Steps; y++)
            {
                float angle = (y / (float)Steps - .5f) * Mathf.PI;
                float ny = Mathf.Sin(angle), nz = Mathf.Cos(angle);
                float light = Mathf.Max(0, .81f * nz + .57f * ny);
                float sheen = Mathf.Pow(light, 11);
                for (int x = 0; x <= Columns; x++)
                {
                    var s = sections[x];
                    var c = side > 0 ? s.top : s.bottom;
                    float u = x / (float)Columns;
                    float r = c.radius;
                    float spin = (c.axis - .392f * h) / 58;
                    float a = angle + spin + .052f * Mathf.Sin(12 * u + spin);
                    float fray = Mathf.Sin(46 * u + a) * .58f + Mathf.Sin(8 * u - a) * .83f;
                    float line = Mathf.Abs(Mathf.Sin(.5f * a + .51f * side));
                    float ridge = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .067f, line));
                    float px = s.x + .105f * r * nz + (1 - 2 * u) * (2.3f * Mathf.Sin(a * 2.16f) + 1.4f * Mathf.Sin(a * 5));
                    float py = c.axis + ny * (r + fray) + .04f * r * Mathf.Sin(7 * u + spin);
                    float value = (.19f + .75f * light + .13f * sheen) * (1 - .45f * ridge);
                    float rim = Mathf.InverseLerp(0, .046f, Mathf.Min(u, 1 - u));
                    value *= Mathf.Lerp(.48f, 1, rim);
                    Color tint = new Color(value, value * (.66f + .31f * light), value * (.49f + .47f * light));
                    tint.a = s.alpha * Mathf.Clamp01(r / 20);
                    if (wide) tint.a *= Mathf.Lerp(1, Margin(u, .5f), 1 - compact);
                    if (tall) tint.a *= Mathf.SmoothStep(0, 1, Mathf.Min(py, h - py) / 66f);
                    if (y == 0 || y == Steps)
                    {
                        py += ny * .92f;
                        tint.a = 0;
                    }
                    float tx = .34f + Mathf.PingPong(u * .83f + .21f * side, .294f);
                    float ty = .367f + Mathf.PingPong(a * .019f + 1.11f, .102f);
                    mesh.AddVert(area.min + new Vector2(px, py), tint, new Vector2(tx, ty));
                    JoinGrid(mesh, x, y, Columns);
                }
            }
            if (compact > .01f)
            {
                Border(mesh, area, side, false, compact);
                Border(mesh, area, side, true, compact);
            }
            var end = side > 0 ? sections[0].top : sections[0].bottom;
            if (sections[0].x + end.radius * .28f > 0 && end.radius > 1 && opening < .72f)
                Spiral(mesh, area.min + new Vector2(sections[0].x, end.axis), end, side, wide ? compact : 1);
        }

        // 양피지 양끝의 눌린 먹선과 금박
        void Border(VertexHelper mesh, Rect area, int side, bool right, float fade)
        {
            var s = sections[right ? Columns : 0];
            var c = side > 0 ? s.top : s.bottom;
            float dir = right ? -1 : 1;
            float r = c.radius;
            for (int y = 0; y <= Steps; y++)
            {
                float a = (y / (float)Steps - .5f) * Mathf.PI;
                float ny = Mathf.Sin(a), nz = Mathf.Cos(a);
                float light = Mathf.Max(0, nz * .81f + ny * .57f);
                float t = a + (c.axis - .392f * area.height) / 58;
                float offset = 2.3f * Mathf.Sin(t * 2.16f) + 1.4f * Mathf.Sin(t * 5);
                var p = area.min + new Vector2(s.x + dir * offset + .105f * r * nz, c.axis + ny * (r - 2));
                float alpha = s.alpha * fade * Mathf.Clamp01(nz * 4);
                var umber = new Color(.22f, .11f, .05f, .86f * alpha);
                var gold = new Color(1, .9f, .64f, .82f * light * alpha);
                void Stripe(float x, Color tint, int i)
                {
                    mesh.AddVert(p + Vector2.right * (x * dir), tint, new Vector2(.49f, .38f));
                    JoinGrid(mesh, i, y, 7);
                }
                Stripe(15, umber, 0);
                Stripe(17, umber, 1);
                Stripe(18, gold, 2);
                Stripe(19, Color.clear, 3);
                Stripe(24, Color.clear, 4);
                Stripe(25, umber, 5);
                Stripe(28, umber, 6);
                Stripe(30, gold, 7);
            }
        }

        // 단면의 겹과 틈
        static void Spiral(VertexHelper mesh, Vector2 center, Coil c, int side, float alpha)
        {
            const int arcs = 64;
            const int layers = 6;
            float r = c.radius;
            float tilt = c.axis / 58;
            var dark = new Color(.17f, .082f, .052f);
            for (int i = 0; i <= layers * 3; i++)
            {
                float radius = i == 0 ? 0 : (i / 3f + 1.5f) / (layers + 1.5f);
                for (int j = 0; j <= arcs; j++)
                {
                    float a = j * (2 * Mathf.PI / arcs);
                    float nx = Mathf.Cos(a), ny = Mathf.Sin(a);
                    float roll = Mathf.Sin(a + tilt * side + radius * 4);
                    float distance = r * radius + (1.6f * roll + .81f * Mathf.Sin(6 * a + tilt)) * radius;
                    var pos = new Vector2(.218f * nx, ny) * distance;
                    float amount = i < 2 ? 0 : i % 3 == 0 ? .09f : i % 3 == 1 ? .80f : .49f;
                    amount *= (.72f + .28f * ny) * (.8f + .2f * roll);
                    Color tint = Color.Lerp(dark, Color.white, amount);
                    tint.a = alpha;
                    mesh.AddVert(center + pos, tint, new Vector2(.49f + .01f * nx, .31f + .016f * ny));
                    JoinGrid(mesh, j, i, arcs);
                }
            }
        }

        internal static void JoinGrid(VertexHelper mesh, int x, int y, int columns)
        {
            if (x == 0 || y == 0) return;
            int i = mesh.currentVertCount - 1;
            mesh.AddTriangle(i - columns - 2, i - 1, i);
            mesh.AddTriangle(i, i - columns - 1, i - columns - 2);
        }
    }
}

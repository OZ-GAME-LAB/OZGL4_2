using System;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 12/19 전찬우 · 타격 후 영혼 흡수, 판금 결합, 보석 점등
    internal sealed partial class GauntletEffect : IDisposable
    {
        readonly UiRoot root;
        readonly BagGrid grid;
        readonly CanvasRenderer fxRenderer, metalLayer;
        readonly RectTransform fxRect;
        readonly Mesh fxMesh = new()
        {
            name = "Oath sparks"
        }, metalMesh = new()
        {
            name = "Oath plates"
        };
        readonly VertexHelper geo = new(), metalGeo = new();
        readonly Vector2[] pts = new Vector2[15];
        Sprite oldArt, nextArt;
        Image icon;
        BagItem target;
        Vector2 origin;
        float flight;
        double launch;
        int mode, clicks, soundStep;
        bool revealed, chimed, landed;
        internal bool Changing => target!=null && mode>0 && !revealed;
        internal bool Finishing => target!=null && mode>0 &&
            (!landed || Time.unscaledTimeAsDouble-launch < flight+(mode==2 ? 1.49f : 1.02f));
        public GauntletEffect(UiRoot root, BagGrid grid, RectTransform parent)
        {
            this.root = root;
            this.grid = grid;
            metalLayer = Layer(parent, "권갑 판금");
            fxRenderer = Layer(parent, "권갑 잔광");
            fxRect = (RectTransform)fxRenderer.transform;
            fxMesh.MarkDynamic();
            metalMesh.MarkDynamic();
        }

        static CanvasRenderer Layer(RectTransform parent, string title)
        {
            var obj = new GameObject(title, typeof(RectTransform), typeof(CanvasRenderer));
            var rect = (RectTransform)obj.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var layer = obj.GetComponent<CanvasRenderer>();
            layer.SetMaterial(Graphic.defaultGraphicMaterial, Texture2D.whiteTexture);
            return layer;
        }

        public void Dispose()
        {
            EndStrike();
            if(palmLayer)UnityEngine.Object.Destroy(palmLayer.gameObject);
            if(auraMaterial)UnityEngine.Object.Destroy(auraMaterial);
            Release();
            foreach(var mote in motes)if(mote)UnityEngine.Object.Destroy(mote.gameObject);
            geo.Dispose();
            metalGeo.Dispose();
            UnityEngine.Object.Destroy(fxMesh);
            UnityEngine.Object.Destroy(metalMesh);
            if (fxRenderer)
                UnityEngine.Object.Destroy(fxRenderer.gameObject);
            if (metalLayer)
                UnityEngine.Object.Destroy(metalLayer.gameObject);
        }

        void Release()
        {
            if (icon && icon.overrideSprite == oldArt)
                icon.overrideSprite = null;
            icon = null;
        }

        public void Clear()
        {
            if (target == null)
                return;
            Release();
            foreach(var mote in motes)if(mote)mote.enabled=false;
            awakening=false;
            target = null;
            metalLayer.Clear();
            fxRenderer.Clear();
        }

        public void Arm(BagItem item, InventoryLibrary library, Vector3? point,BagItem[] shards)
        {
            Clear();
            target = item;
            mode = item.Kills == Gauntlet.MaxKills ? 2 : item.Kills == Gauntlet.IronKills ? 1 : 0;
            PrimeShards(shards,library);
            oldArt = library.Find(item.Data, awakening ? item.Kills : item.Kills - 1)?.sprite;
            nextArt = library.Find(item)?.sprite;
            if (!nextArt || !oldArt)
            {
                Clear();
                return;
            }

            if (point.HasValue)
                origin = Place(point.Value);
            else
                origin = Place(grid.CellCenter(item.Position)) + Vector2.up * grid.Pitch;
            fxRenderer.SetMaterial(Graphic.defaultGraphicMaterial, Texture2D.whiteTexture);
            metalLayer.SetMaterial(Graphic.defaultGraphicMaterial, nextArt.texture);
            revealed = chimed = landed = false;
            soundStep = clicks = 0;
            launch = Time.unscaledTimeAsDouble;
            Bind();
        }

        bool Bind()
        {
            for(int i=0;i<grid.Items.Count;i++)
            {
                var view=grid.Items[i];
                if (!view || !view.isActiveAndEnabled || view.entry?.source != target || !view.icon)
                    continue;
                if (icon != view.icon)
                {
                    Release();
                    icon = view.icon;
                }

                if (!revealed && mode != 0)
                    icon.overrideSprite = oldArt;
                return true;
            }

            return false;
        }

        public void Land(BagItem item, Vector3? contact)
        {
            if (item != target || landed)
                return;
            landed = true;
            if (contact.HasValue)
                origin = Place(contact.Value);
            flight = awakening ? 1.11f : mode == 2 ? .69f : mode == 1 ? .51f : .468f;
            launch = Time.unscaledTimeAsDouble;
            var items = root.style.sounds.items;
            if (!awakening && items != null)
                CueSound(items.gleam, .46f);
        }

        Vector2 Place(Vector3 world) => fxRect.InverseTransformPoint(world);
        void CueSound(AudioClip clip, float gain) => root.PlayAccent(clip, gain);
        void EmptyMetal()
        {
            metalMesh.Clear();
            metalLayer.SetMesh(metalMesh);
        }

        public void Tick(bool inactive)
        {
            if (target == null)
                return;
            if (inactive || !grid.isActiveAndEnabled || !Bind())
            {
                Clear();
                return;
            }

            float age = (float)(Time.unscaledTimeAsDouble - launch);
            if (!landed)
            {
                if (age > 4f)
                    Clear();
                return;
            }

            var items = root.style.sounds.items;
            float t = age;
            float dt = t - flight;
            float end = mode == 2 ? 1.66f : mode == 1 ? 1.29f : .71f;
            if (dt > end + .43f)
            {
                Clear();
                return;
            }

            float reveal = mode == 2 ? .618f : mode == 1 ? .362f : .075f;
            if (dt >= reveal && !revealed)
            {
                revealed = true;
                icon.overrideSprite = null;
                if (mode == 2 && !awakening)
                {
                    CueSound(items?.bass, .53f);
                    CueSound(items?.aura, .29f);
                }
                else if (mode == 1)
                    CueSound(items?.chainHit, .39f);
            }

            if(awakening)SoundAwakening(t);
            else if (t >= .101f && soundStep == 0)
            {
                soundStep = 1;
                CueSound(mode > 0 ? items?.air : items?.gust, mode > 0 ? .29f : .11f);
            }

            if (!awakening && dt >= -.05f && soundStep == 1)
            {
                soundStep = 2;
                CueSound(mode > 0 ? items?.latch : items?.brass, mode > 0 ? .27f : .14f);
            }

            if (!awakening && mode > 0 && dt > (mode == 2 ? 1.0f : .792f) && !chimed)
            {
                chimed = true;
                CueSound(mode == 2 ? items?.glint : items?.brass, .215f);
            }

            var trIcon = icon.rectTransform;
            Vector2 ctr = Place(trIcon.position);
            var up = Place(trIcon.TransformPoint(Vector2.up)) - ctr;
            var right = Place(trIcon.TransformPoint(Vector2.right)) - ctr;
            var box = trIcon.rect.size;
            var tex = nextArt.rect.size;
            float height = tex.y * Mathf.Min(box.x / tex.x, box.y / tex.y);
            var Y = up * height;
            var X = right * height;
            float sz = Y.magnitude * .52f;
            Vector2 at = ctr + Y * .181f - X * .087f;
            geo.Clear();
            metalGeo.Clear();
            if(awakening)Converge(ctr,X,Y,t,dt-reveal);
            else ReturnArc(origin, at, t, flight, mode == 2 ? 1.14f : mode == 1 ? .76f : .59f);
            if (mode > 0 && dt > -.34f && dt <= reveal + .18f)
            {
                for (int i = 0; i < 4; i++)
                    Plate(nextArt, ctr, X, Y, i, dt, mode, reveal);
                if (!awakening && clicks < 4 && dt >= reveal - (3 - clicks) * (mode == 2 ? .124f : .094f) - .021f)
                {
                    if (clicks == 0)
                        CueSound(items?.lockBolt, .24f);
                    if (clicks == 2)
                        CueSound(items?.steel, .25f);
                    if (clicks == 3)
                        CueSound(mode == 2 ? items?.axeHit : items?.heavyHit, .42f);
                    clicks++;
                }
            }

            if (metalGeo.currentVertCount > 0 && !revealed)
            {
                metalGeo.FillMesh(metalMesh);
                metalLayer.SetMesh(metalMesh);
            }
            else
                EmptyMetal();
            float hit = dt - reveal;
            float shock = Arc(hit, -.095f, .022f, .37f);
            float power = mode == 2 ? 1 : mode == 1 ? .61f : .37f;
            float heat = Arc(hit, -.06f, .105f, .74f);
            float r = sz * (.12f + 1.18f * Seg(hit, -.08f, .4f)) * power;
            GlowAt(at, sz * power, red, shock * .75f);
            if (shock > .01f)
            {
                Smear(at, X * .62f * power, Y * .055f * power, cream, shock * .85f);
                StarAt(at, sz * .65f * power, 12 + hit * 26, gold, shock);
                for (int j = 0; j < 54; j++)
                {
                    var unit = D(j * (360f / 53f));
                    var a = unit;
                    a.y *= .58f;
                    var rim = at + a * r;
                    Slice(rim, unit, shock * 6.5f, cream, shock * (.4f + .42f * Cs(j * .36f)), 0, j);
                }
            }

            if (heat > .001f)
                for (int j = 0; j < (mode == 2 ? 59 : mode == 1 ? 31 : 14); j++)
                {
                    float seed = Seed(j + 21);
                    float z = U((hit - .021f * Seed(j + 110) + .044f) / (.33f + .63f * seed));
                    var unit = D(4 + j * 137.5f);
                    var pt = at + unit * sz * power * (.16f + (1 - (1 - z) * (1 - z)) * (.5f + 1.14f * Seed(j * 7 + 61))) + Vector2.down * sz * 1.1f * z * z;
                    float f = Arc(z, 0, .105f, .96f);
                    var dy = (unit - Vector2.up * z * .86f).normalized;
                    Smear(pt, dy * (4 + seed * 10) * f, Vector2.Perpendicular(dy) * (1.7f + seed), j % 3 == 2 ? cream : j % 2 == 1 ? gold : amber, heat * f, 9);
                    if (j % 6 == 0)
                        StarAt(pt, 5 * heat * f, 34f + j * 7, gold, heat * f);
                }

            if (mode != 0)
            {
                float shine = Arc(hit, .077f, .35f, .98f) * (mode == 1 ? .57f : .9f);
                float surge = Seg(hit, .072f, .86f);
                for (int jj = 0; jj < 3; jj++)
                {
                    var gleamAt = ctr + Y * (-.443f + surge * .90f - .045f * jj);
                    Smear(gleamAt, X * .22f + Y * .028f, Y * (jj == 0 ? .036f : .063f), jj == 0 ? cream : gold, shine * (jj == 0 ? .92f : .25f));
                    if (jj == 0)
                        StarAt(gleamAt + X * (.095f * Cs(21 * surge)), sz * .14f, 24, cream, shine);
                }

                if (mode == 2)
                {
                    var gem = ctr - X * (awakening ? .071f : .094f) + Y * .201f;
                    var sun = H(0x72baff);
                    var sky = H(0x326cff);
                    var frost = H(0xe0ffff);
                    float e = Arc(hit, .103f, .426f, 1.30f);
                    float flare = Arc(hit, .25f, .47f, .98f);
                    GlowAt(gem, sz * .95f, sky, .76f * e);
                    Smear(gem, X * .65f, Y * .022f, sun, flare * .85f);
                    Smear(gem, X * .062f, Y * .15f, sky, .8f * e);
                    StarAt(gem, sz * .39f * flare, 75 + hit * 8, frost, flare);
                    for (int j = 0; j < 5; j++)
                    {
                        float pulse = Arc(hit - .046f * j, .1f, .35f, .95f);
                        float u = Seg(hit - .046f * j, .12f, .86f);
                        var a0 = gem - X * (.056f + .046f * j) * u;
                        var a1 = gem + X * (.056f + .046f * j) * u;
                        var line = Y * (.11f + .068f * j) * u;
                        var c = j % 2 == 1 ? gold : sun;
                        float p = pulse * .88f;
                        ThreadAt(gem + line, a0, -Y * .009f, 0, 1, 1.65f, c, p);
                        ThreadAt(gem + line, a1, -Y * .009f, 0, 1, 1.65f, c, p);
                        ThreadAt(gem - line, a0, Y * .009f, 0, 1, 1.65f, c, p);
                        ThreadAt(gem - line, a1, Y * .009f, 0, 1, 1.65f, c, p);
                    }

                    for (int j = 0; j < 33; j++)
                    {
                        float z = U((hit - .27f - .33f * Seed(j + 45)) / .73f);
                        float b = Arc(z, 0, .14f, .99f);
                        if (b < .01f)
                            continue;
                        var dir = D(137.6f * j + 27 * z);
                        var pt = gem + dir * sz * (.22f + (1 - (1 - z) * (1 - z)) * (.45f + Seed(j * 13) * .67f)) + Vector2.up * sz * z * z * .39f;
                        StarAt(pt, (3f + 6f * Seed(2 * j)) * b, j * 34 + 36 * z, j % 4 == 1 ? gold : frost, b);
                    }

                    var refraction = Arc(hit, .68f, .88f, 1.4f);
                    StarAt(gem + X * .021f + Y * .021f, sz * .118f * refraction, 19, frost, refraction);
                }
            }

            if (geo.currentVertCount > 0)
            {
                geo.FillMesh(fxMesh);
                fxRenderer.SetMesh(fxMesh);
            }
            else
            {
                fxMesh.Clear();
                fxRenderer.SetMesh(fxMesh);
            }
        }

        // 에너지 궤적
        Vector2 PulsePath(Vector2 a, Vector2 b, Vector2 rise, float u, int id, float factor)
        {
            var z = Vector2.LerpUnclamped(a, b, u) + 4f * u * (1 - u) * rise;
            if (id == 0)
                return z;
            float r = Sn(3.1415926f * u);
            float theta = (id - 1) * 2.094395f + u * 9.1f + .31f;
            return z + new Vector2(Cs(theta) * 27f, Sn(theta) * 46f) * r * factor;
        }

        void ReturnArc(Vector2 a, Vector2 b, float t, float fly, float power)
        {
            if (t < 0 || t > fly + .3f)
                return;
            var rise = Vector2.up * (95f * power) + Vector2.left * 44f;
            var aim = (b - a).normalized;
            var perp = Vector2.Perpendicular(aim);
            float phase = t / fly;
            float shock = Arc(t, 0, .067f, .34f);
            StarAt(a, 42 * power * shock, 23f + t * 50f, honey, shock);
            for (int j = 0; j < 10; j++)
            {
                float v = U(t / (.28f + Seed(j) * .15f));
                var dir = D(j * 137 + 11);
                var point = a + dir * power * (44 + Seed(j * 4) * 67) * v * (2 - v) + Vector2.down * 35 * v * v;
                Smear(point, dir * 10 * shock, Vector2.Perpendicular(dir) * 1.85f, j % 3 == 2 ? gold : honey, shock * .95f, 7);
            }

            for (int j = 3; j >= 0; j--)
            {
                float h = phase - .073f * j;
                float x = U(h);
                x = Mathf.Lerp(x, Sm(x), .40f);
                float tail = U(h - (j == 0 ? .46f : .35f));
                float pulse = Seg(h, 0, .12f) * (1 - Seg(h, .96f, 1.29f));
                if (pulse < .01f)
                    continue;
                var head = PulsePath(a, b, rise, x, j, power);
                for (int step = 0; step < (j == 0 ? 3 : 2); step++)
                {
                    float width = power * (j == 0 ? (step == 0 ? 29f : step == 1 ? 9f : 2.2f) : (step == 0 ? 5f : 1.45f));
                    var tone = j == 0 ? (step == 0 ? red : step == 1 ? amber : cream) : j == 1 ? gold : honey;
                    for (int i = 0; i <= 26; i++)
                    {
                        float f = i / 26f;
                        float u = Mathf.Lerp(tail, x, f);
                        var q = PulsePath(a, b, rise, u, j, power);
                        var axis = Vector2.Perpendicular(PulsePath(a, b, rise, u + .001f, j, power) - q).normalized;
                        float w = width * (.06f + .94f * f);
                        Slice(q, axis, w, tone, pulse * f * f * (step == 0 ? .42f : 1f), 0, i);
                    }
                }

                if (j == 0)
                {
                    GlowAt(head, 44 * power, amber, pulse * .74f);
                    StarAt(head, 28 * power, phase * 115, cream, pulse);
                    Smear(head, aim * 21, perp * 7, cream, pulse);
                }
                else
                    StarAt(head, 8 * power, phase * 200, gold, pulse);
            }

            for (int j = 0; j < 31; j++)
            {
                float u = .06f + .86f * Seed(j + 71);
                float dt = (phase - u);
                float w = Arc(dt, 0, .08f, .53f);
                if (w < .01f)
                    continue;
                var pos = PulsePath(a, b, rise, u, j % 4, power) + perp * ((Seed(41 + j) - .5f) * 127 * dt) + aim * dt * 92;
                if (j % 6 == 0)
                    StarAt(pos, 7f * w, 37f, gold, w);
                else
                    Smear(pos, aim * (2 + 5 * w), perp * 1.56f, j % 2 == 0 ? gold : honey, w, 7);
            }
        }

        // 원화의 실제 UV를 따라 네 조각을 하나씩 결합
        void Plate(Sprite im, Vector2 ctr, Vector2 x, Vector2 y, int step, float dt, int rank, float reveal)
        {
            var rr = im.rect;
            metalLayer.SetTexture(im.texture);
            float when = reveal - (3 - step) * (rank == 2 ? .124f : .094f);
            float phase = U((dt - when + .37f) / .37f);
            if (phase <= 0)
                return;
            float size = rr.width / rr.height;
            float opacity = Seg(phase, .03f, .47f);
            float f = 1 - Mathf.Pow(1 - phase, 2.5f);
            float side = step % 2 == 0 ? 1 : -1;
            float yDrop = step == 3 ? .46f : step == 0 ? -.205f : .03f;
            float shift = step == 3 ? .01f : side * .57f;
            var move = (x * shift + y * yDrop) * (1 - f) * (rank == 2 ? 1f : .70f);
            float angle = side * .57f * (1 - f);
            var axisX = x * Cs(angle) + y * Sn(angle);
            var axisY = -x * Sn(angle) + y * Cs(angle);
            float expand = 1 + .59f * (1 - f);
            float Top(float ratio, int k)
            {
                if (k <= 0)
                    return 0;
                if (k >= 4)
                    return 1;
                float shoulder = Mathf.Abs(ratio - .54f) * .1f;
                return (k == 1 ? .186f : k == 2 ? .34f : rank == 1 ? .56f : .478f) + shoulder;
            }

            var tint = Mix(rank == 2 ? H(0x99ccff) : H(0xffbe7f), white, Seg(phase, .32f, 1));
            tint.a = (byte)(opacity * 255);
            float ym = (Top(.5f, step) + Top(.5f, step + 1)) * .5f;
            for (int i = 0; i <= 14; i++)
            {
                float u = i / 14f;
                for (int h = 0; h < 2; h++)
                {
                    float v = Top(u, step + h);
                    float roll = (1 - f) * .28f * (u - .5f) * (u - .5f);
                    var p = ctr + move + y * (ym - .5f) + expand * (axisY * (v - ym + roll) + axisX * ((u - .5f) * size * (.29f + .71f * f)));
                    int k = metalGeo.currentVertCount;
                    metalGeo.AddVert(p, tint, new Vector2((rr.x + u * rr.width) / im.texture.width, (rr.y + v * rr.height) / im.texture.height));
                    if (h == 1 && i > 0)
                    {
                        metalGeo.AddTriangle(k - 3, k - 2, k);
                        metalGeo.AddTriangle(k - 3, k, k - 1);
                    }

                    if (h == 0)
                        pts[i] = p;
                }
            }

            float ignite = Arc(dt, when - .22f, when - .035f, when + .13f);
            for (int i = 0; i < 15; i++)
            {
                var axis = Vector2.Perpendicular(pts[Math.Min(i + 1, 14)] - pts[Math.Max(0, i - 1)]).normalized;
                Slice(pts[i], axis, 4, step % 2 == 0 ? cream : gold, Sn(i * .2244f) * ignite, 0, i);
            }

            var c = pts[7];
            float crash = Arc(dt, when - .05f, when + .024f, when + .17f);
            if (crash > .004f)
            {
                Smear(c, x * .36f, y * .05f, gold, crash * .86f);
                GlowAt(c, 22, cream, .62f * crash);
                for (int z = 0; z < 9; z++)
                {
                    float u = Seg(dt, when - .06f, when + .22f);
                    var r = D(z * 166f + 9f * step);
                    var pos = c + r * (.5f + .5f * Seed(z + step)) * y.magnitude * .46f * u + Vector2.down * 16 * u * u;
                    Smear(pos, r * 9 * crash, Vector2.Perpendicular(r) * 1.55f, z % 2 == 0 ? gold : cream, crash);
                }
            }
        }

        static float U(float t) => Mathf.Clamp01(t);
        static float Sm(float t)
        {
            t = U(t);
            return t * t * (3 - 2 * t);
        }

        static float Seg(float t, float a, float b) => Sm((t - a) / (b - a));
        static float Arc(float t, float a, float b, float c) => Seg(t, a, b) * (1 - Seg(t, b, c));
        static float Sn(float t) => Mathf.Sin(t);
        static float Cs(float t) => Mathf.Cos(t);
        static Vector2 D(float degree) => new Vector2(Cs(degree * .0174533f), Sn(degree * .0174533f));
        static float Seed(int j) => ((uint)(j * 747796405 + 2891336453L) % 997) / 997f;
        static Color32 H(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        static Color32 Mix(Color32 x, Color32 y, float u) => Color32.Lerp(x, y, U(u));
        static readonly Color32 red = H(0xcd560e);
        static readonly Color32 amber = H(0xff8b26);
        static readonly Color32 honey = H(0xffdd76);
        static readonly Color32 gold = H(0xfbb151);
        static readonly Color32 cream = H(0xffe9aa);
        static readonly Color32 white = H(0xfff8e6);
        int Pt(Vector2 v, Color32 c, float alpha)
        {
            int n = geo.currentVertCount;
            c.a = (byte)(255f * U(alpha));
            geo.AddVert(v, c, Vector2.zero);
            return n;
        }

        void Join(int a, int b, int c, int e)
        {
            geo.AddTriangle(a, b, c);
            geo.AddTriangle(c, b, e);
        }

        void Smear(Vector2 p, Vector2 ax, Vector2 ay, Color32 ink, float opacity, int steps = 14)
        {
            if (opacity < .009f)
                return;
            int m = Pt(p, ink, opacity);
            for (int r = 0; r < 2; r++)
                for (int i = 0; i < steps; i++)
                {
                    float z = i * 6.283185f / steps;
                    int j = Pt(p + (ax * Cs(z) + ay * Sn(z)) * (r == 0 ? .33f : 1f), ink, r == 0 ? opacity * .45f : 0);
                    int h = i == 0 ? j + steps - 1 : j - 1;
                    if (r == 0)
                        geo.AddTriangle(m, h, j);
                    else
                        Join(h - steps, h, j - steps, j);
                }
        }

        void GlowAt(Vector2 p, float radius, Color32 ink, float opacity) => Smear(p, Vector2.right * radius, Vector2.up * radius, ink, opacity);
        void StarAt(Vector2 p, float radius, float angle, Color32 ink, float power)
        {
            if (radius < .4f || power < .01f)
                return;
            var f = D(angle);
            var l = Vector2.Perpendicular(f);
            GlowAt(p, radius * 1.3f, ink, .45f * power);
            for (int i = 0; i < 4; i++)
            {
                var along = i == 0 ? f : i == 1 ? -f : i == 2 ? l : -l;
                var cross = Vector2.Perpendicular(along);
                var q = Pt(p, white, power);
                Pt(p + cross * radius * .16f, ink, 0);
                Pt(p + along * radius * (i < 2 ? 1 : .66f), ink, 0);
                Pt(p - cross * radius * .16f, ink, 0);
                geo.AddTriangle(q, q + 1, q + 2);
                geo.AddTriangle(q, q + 2, q + 3);
            }

            GlowAt(p, Mathf.Max(1.2f, radius * .24f), cream, power);
        }

        void Slice(Vector2 p, Vector2 axis, float width, Color32 ink, float alpha, float low, int k)
        {
            int j = Pt(p + axis * width, ink, 0);
            Pt(p, ink, alpha);
            Pt(p - axis * width, ink, low);
            if (k > 0)
            {
                Join(j - 3, j - 2, j, j + 1);
                Join(j - 2, j - 1, j + 1, j + 2);
            }
        }

        void ThreadAt(Vector2 a, Vector2 b, Vector2 bend, float from, float to, float w, Color32 ink, float alpha, int n = 18)
        {
            if (alpha < .01f || to <= from)
                return;
            for (int j = 0; j <= n; j++)
            {
                float f = j / (float)n, u = Mathf.Lerp(from, to, f);
                var p = Vector2.Lerp(a, b, u) + 4 * u * (1 - u) * bend;
                var axis = Vector2.Perpendicular(b - a + 4 * (1 - 2 * u) * bend).normalized;
                float k = Sn(f * 3.141593f);
                Slice(p, axis, w * (.2f + .8f * k), ink, alpha * U(3 * k), 0, j);
            }
        }
    }
}

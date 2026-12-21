using System;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    internal sealed partial class GauntletEffect
    {
        internal const string Folder = "GameLab/Gauntlet/";
        static readonly Color32[] baseColors =
        {
            H(0xff3621),
            H(0x2fabff),
            H(0x32ff97),
            H(0xffefd6)
        };
        static readonly Color32[] jewels =
        {
            H(0xff2c42),
            H(0x3798ff),
            H(0x22ee91),
            H(0xffecc4)
        };
        static readonly Vector2[] sockets =
        {
            new(92, 101),
            new(47, 144),
            new(141, 144),
            new(90, 191)
        };
        readonly Vector2[] stonePix = new Vector2[4];
        RawImage palmLayer;
        Material auraMaterial;
        float[] keyframes;
        CanvasRenderer original;
        float iconAlpha;
        Vector2 iconPlace, across, rise, snapSpot;
        float unit;
        bool striking;
        internal void BeginStrike(Image source, bool snap)
        {
            striking = true;
            icon = source;
            snapSpot = Vector2.zero;
            fxRenderer.SetMaterial(Graphic.defaultGraphicMaterial, Texture2D.whiteTexture);
            if (!snap)
                return;
            if (!palmLayer)
            {
                var sheet = Resources.Load<Texture2D>(Folder + "Snap");
                var shader = Resources.Load<Shader>(Folder + "SnapLight");
                var markers = Resources.Load<TextAsset>(Folder + "Sockets");
                if (!sheet || !shader || !shader.isSupported || !markers)
                    return;
                // 60프레임. 보석 네 개와 두 손끝의 정규화 좌표
                keyframes = new float[60 * 12];
                Buffer.BlockCopy(markers.bytes, 0, keyframes, 0, keyframes.Length * sizeof(float));
                var layer = new GameObject("건틀렛 손동작", typeof(RectTransform), typeof(CanvasRenderer));
                var tr = (RectTransform)layer.transform;
                tr.SetParent(fxRect.parent, false);
                tr.SetSiblingIndex(fxRect.GetSiblingIndex());
                palmLayer = layer.AddComponent<RawImage>();
                palmLayer.raycastTarget = false;
                palmLayer.enabled = false;
                palmLayer.texture = sheet;
                palmLayer.material = auraMaterial = new Material(shader);
            }

            original = source.canvasRenderer;
            iconAlpha = original.GetAlpha();
        }

        internal void EndStrike()
        {
            if (!striking)
                return;
            striking = false;
            if (original)
                original.SetAlpha(iconAlpha);
            original = null;
            icon = null;
            if (palmLayer)
                palmLayer.enabled = false;
            fxMesh.Clear();
            fxRenderer.SetMesh(fxMesh);
        }

        Vector2 K(float x, float y) => iconPlace + unit * ((x - 127) * across + (239 - y) * rise);
        internal void DrawStrike(float tm, float h, bool snap)
        {
            if (!striking || !icon)
                return;
            var obj = icon.rectTransform;
            iconPlace = Place(obj.TransformPoint(obj.rect.center));
            var right = Place(obj.TransformPoint(obj.rect.center + Vector2.right)) - iconPlace;
            across = right.normalized;
            rise = Vector2.Perpendicular(across);
            unit = Mathf.Min(obj.rect.width * 1010f / 538f, obj.rect.height) * right.magnitude / 478f;
            if (unit < .0001f)
                return;
            geo.Clear();
            if (snap && palmLayer)
                AnimateSigil(tm, h);
            else
                AnimateFist(tm, h);
            geo.FillMesh(fxMesh);
            fxRenderer.SetMesh(fxMesh);
        }

        void AnimateSigil(float tm, float h)
        {
            var middle = K(93, 144);
            var honey = H(0xffa636);
            var soft = H(0xffd775);
            float trueHeight = 478 * unit;
            float form = Seg(tm, .016f, .209f);
            float hold = Seg(tm, .011f, .126f) * (1 - Seg(h, .265f, .482f));
            float back = Seg(h, .121f, .439f);
            float press = Seg(tm, .117f, .361f);
            float flick = Seg(h, -.031f, .033f);
            float follow = Seg(h, .018f, .341f);
            float u = trueHeight / 165f;
            original.SetAlpha(iconAlpha * (1 - Seg(tm, .018f, .126f) * (1 - Seg(h, .261f, .465f))));
            float loosen = Arc(h, .015f, .143f, .38f);
            var twist = -9.1f * form + 5.7f * press - 11 * flick + 10.8f * follow + 1.62f * loosen;
            var spin = Quaternion.AngleAxis(twist, Vector3.forward) * Quaternion.Euler(-4f - 6 * press + 13 * flick, 13 + 16 * press - 12 * flick + 8 * form, 0);
            float radius = u * (68f + 21f * form + 2f * press - 23f * back);
            var boot = iconPlace - rise * trueHeight * .45f;
            var pivot = boot + rise * radius;
            int frame = Mathf.Clamp(Mathf.RoundToInt(60 * (.5f + h)), 1, 60) - 1;
            var localSize = new Vector2(2.84f, 3.55f) * radius;
            var handCenter = boot + 1.285f * rise * radius;
            Vector2 OnGlove(int i, int index)
            {
                int p = 12 * index + 2 * i;
                return handCenter + across * ((keyframes[p] - .5f) * localSize.x) + rise * ((keyframes[p + 1] - .5f) * localSize.y);
            }

            for (int g = 0; g < 4; g++)
                stonePix[g] = OnGlove(g, frame);
            if (h < .016f || snapSpot == Vector2.zero)
                snapSpot = OnGlove(4, Math.Min(frame, 27));
            var fingerPoint = OnGlove(5, frame);
            var extent = new Vector2(420f, 455f);
            var rect = palmLayer.rectTransform;
            rect.sizeDelta = extent * u;
            var plate = handCenter + (29 * across + 46 * rise) * u;
            rect.position = fxRect.TransformPoint(plate);
            rect.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(across.y, across.x) * Mathf.Rad2Deg);
            palmLayer.color = new Color(1, 1, 1, Seg(tm, 0, .085f) * (1 - Seg(h, .422f, .542f)));
            palmLayer.enabled = h < .542f;
            Vector4 Co(Vector2 a, Vector2 b)
            {
                a -= handCenter;
                b -= handCenter;
                return new Vector4(Vector2.Dot(a, across), Vector2.Dot(a, rise), Vector2.Dot(b, across), Vector2.Dot(b, rise)) / u;
            }

            var bounds = fxRect.rect;
            auraMaterial.SetVector("_Axes", new Vector4(across.x, rise.x, across.y, rise.y));
            auraMaterial.SetVector("_Clip", new Vector4(bounds.xMin - plate.x, bounds.yMin - plate.y, bounds.xMax - plate.x, bounds.yMax - plate.y));
            auraMaterial.SetVector("_Tile", new Vector4(frame % 8, 7 - frame / 8, 0, 0));
            auraMaterial.SetVector("_Env", new Vector4(tm, h, hold, u));
            auraMaterial.SetVector("_Origin", Co(snapSpot, fingerPoint));
            auraMaterial.SetVector("_Size", new Vector4(localSize.x / u, localSize.y / u, extent.x, extent.y));
            auraMaterial.SetVector("_Ruby", Co(stonePix[0], stonePix[1]));
            auraMaterial.SetVector("_Sea", Co(stonePix[2], stonePix[3]));
            float hash(int i)
            {
                float s = Sn(i * 8.371f + 7.9653f) * 4582.335f;
                return s - Mathf.Floor(s);
            }

            if (hold > .006f)
            {
                var along = (Vector2)(spin * Vector3.up);
                var side = new Vector2(along.y, -along.x);
                Smear(pivot + along * radius * .28f, side * radius * .92f, along * radius * 1.56f, H(0xffbb4b), hold * .021f);
                for (int i = 0; i < 19; i++)
                {
                    float j = hash(i + 33);
                    float w = hash(3 * i + 8);
                    float tj = U((tm - j * .295f) * 1.58f);
                    var dir = D(i * 137.4f + tj * 63);
                    var at = boot + new Vector2(dir.x * 52, dir.y * 12) * u;
                    var to = at + new Vector2(dir.x * 18, 78 + 121 * w) * u;
                    var bend = new Vector2(dir.x, 0) * 15 * u;
                    var mote = Vector2.Lerp(at, to, tj) + bend * 4 * tj * (1 - tj);
                    float fade = hold * Sn(tj * 3.14159f);
                    ThreadAt(at, to, bend, U(tj - .121f), tj, 1.17f * u, soft, fade * .68f, 9);
                    StarAt(mote, (2 + 5 * w) * u, tm * 91 + 37 * i, cream, fade * .91f);
                }

                // 네 보석에서 손끝으로 수렴
                for (int k = 0; k < 4; k++)
                {
                    float start = .074f + .028f * k;
                    float advance = Seg(tm, start, .433f + .014f * k);
                    float tail = Seg(tm, start + .109f, .481f + .014f * k);
                    var src = stonePix[k];
                    var hue = baseColors[k];
                    float draw = Seg(tm, start, .281f) * (1 - Seg(h, -.033f, .046f));
                    GlowAt(src, 13 * u, hue, hold * .34f);
                    StarAt(src, 11 * u, 11 + tm * 148 + k * 90, hue, hold * Arc(tm, start, start + .13f, .49f));
                    if (advance <= tail || draw < .012f)
                        continue;
                    Vector2 spiral(float tt)
                    {
                        float psi = tt * 5.914f + tm * 7.3f + k * 1.5708f;
                        var axis = (snapSpot - src).normalized;
                        var normal = Vector2.Perpendicular(axis);
                        return Vector2.Lerp(src, snapSpot, tt) + u * Sn(3.14159f * tt) * (normal * Cs(psi) * (23f + 8 * tt) + axis * Sn(psi) * 7f);
                    }

                    for (int j = 0; j < 3; j++)
                    {
                        for (int l = 0; l <= 34; l++)
                        {
                            float f = l / 34f, v = Mathf.Lerp(tail, advance, f);
                            var tangent = Vector2.Perpendicular(spiral(v + .002f) - spiral(v - .002f)).normalized;
                            float taper = U(3.1f * Sn(f * 3.14159f));
                            float width = (j == 0 ? 8.5f : j == 1 ? 2.7f : 1.21f) * u;
                            Slice(spiral(v), tangent, width * (.37f + .63f * f), j == 2 ? white : hue, taper * draw * (j == 0 ? .33f : j == 1 ? .92f : .8f), 0, l);
                        }
                    }

                    var peak = spiral(advance);
                    GlowAt(peak, 13 * u, hue, draw * .68f);
                    StarAt(peak, u * 6.5f, tm * 360 + k * 35, white, draw);
                }

                for (int k = 0; k < 14; k++)
                {
                    float t = U((tm - .2f - .115f * hash(k + 122)) / .2f);
                    if (t >= 1 || t <= 0)
                        continue;
                    var dir = D(k * 137.5f + 88 * t * t);
                    float length = (1 - t * t) * (26 + 42 * hash(k + 9)) * u;
                    var pos = snapSpot + dir * length;
                    float a = Sn(t * 3.14159f);
                    ThreadAt(pos + dir * 8, pos, Vector2.Perpendicular(dir) * 1.1f, 0, 1, 1.52f, cream, a * .74f, 8);
                    StarAt(pos, u * (3 + 3 * hash(k + 7)), tm * 141, soft, a);
                }

                if (flick > .016f)
                {
                    var arc = across * (13 * u);
                    float glint = Arc(h, -.022f, .013f, .127f);
                    ThreadAt(snapSpot, fingerPoint, arc, 0, 1, 10 * u, honey, .51f * glint);
                    ThreadAt(snapSpot, fingerPoint, arc, 0, 1, 2.12f * u, white, .93f * glint);
                }
            }

            // 손끝 파편
            for (int j = 0; j < 41; j++)
            {
                float a = hash(j + 77), d = hash(3 * j + 177);
                float t = U((h - .036f * d) / (.242f + .344f * hash(121 + j)));
                if (t <= 0 || t >= 1)
                    continue;
                var dir = D(j * 137.5f + 7 * hash(j + 89));
                var side = Vector2.Perpendicular(dir);
                var vel = dir * u * (42 + a * 77);
                float bend = (d - .5f) * u * 41;
                var pos = snapSpot + vel * (1 - (1 - t) * (1 - t)) - rise * (u * 55 * t * t) + side * bend * t * t;
                float intensity = Arc(t, 0, .133f, 1);
                var hue = j % 5 == 1 ? jewels[(j / 5) % 4] : soft;
                var tip = pos - vel * (.13f + .22f * d) * (1 - t) * (1 - t);
                ThreadAt(tip, pos, side * bend * .043f, 0, 1, 3.22f * u, honey, .41f * intensity, 7);
                ThreadAt(tip, pos, side * bend * .043f, .12f, 1, 1.12f * u, cream, intensity, 7);
                GlowAt(pos, u * 5, hue, intensity * .51f);
                StarAt(pos, u * (2 + 6 * hash(j + 236)), 23 + j * 17 + 88 * t, hue, intensity * .95f);
            }

            // 손등 문양 잔광
            float home = Seg(h, .223f, .431f);
            var ox = Vector2.Lerp((stonePix[2] - stonePix[1]) * .874f, across * 82 * unit, home);
            var oy = Vector2.Lerp((stonePix[0] - stonePix[3]) * .34f, rise * 29 * unit, home);
            var center = Vector2.Lerp((stonePix[1] + stonePix[2]) * .5f, middle, home);
            float resolve = Arc(h, .033f, .26f, .757f);
            var goldInk = H(0xffb039);
            if (resolve > .004f)
            {
                float crest = Arc(h, .117f, .327f, .648f);
                float echoLift = Arc(h, .219f, .366f, .673f);
                for (int layer = 0; layer < 4; layer++)
                {
                    float w = layer == 3 ? 1 + echoLift * .95f : 1;
                    for (int i = 0; i <= 96; i++)
                    {
                        float z = 6.2831853f * i / 96f;
                        var pt = center + w * (ox * Sn(z) - oy * Sn(2 * z));
                        var n = Vector2.Perpendicular(ox * Cs(z) - oy * 2 * Cs(2 * z)).normalized;
                        float hot = .39f + .61f * U(Cs(2 * z - 28 * h));
                        var glow = layer == 0 ? goldInk : layer == 1 ? soft : cream;
                        var thickness = layer == 0 ? 12f : layer == 1 ? 4.6f : layer == 2 ? 1.68f : 1.79f;
                        Slice(pt, n, u * thickness, glow, resolve * (layer == 0 ? .35f : layer == 1 ? .9f : layer == 2 ? 1 : echoLift * .74f) * hot, 0, i);
                    }
                }

                for (int j = 0; j < 2; j++)
                {
                    float z = 3.14159f * (j + Seg(h, .035f, .614f) * 2.5f);
                    var pt = center + ox * Sn(z) - oy * Sn(2 * z);
                    GlowAt(pt, 16 * u, soft, .58f * resolve);
                    StarAt(pt, 13 * u, 21 + h * 114, cream, resolve);
                }

                for (int k = 0; k < 4; k++)
                {
                    float t = Seg(h, .057f + .015f * k, .28f + .022f * k);
                    var end = Vector2.Lerp(stonePix[k], K(sockets[k].x, sockets[k].y), home);
                    var bend = u * new Vector2((k - 1.5f) * 26f, -6f * (k - 1));
                    var pt = Vector2.Lerp(snapSpot, end, t) + bend * 4 * t * (1 - t);
                    var color = baseColors[k];
                    float hot = Sn(3.14159f * t);
                    ThreadAt(snapSpot, end, bend, U(t - .41f), t, 4.1f * u, color, .61f * hot);
                    ThreadAt(snapSpot, end, bend, U(t - .35f), t, 1.5f * u, cream, .97f * hot);
                    GlowAt(pt, 12 * u, color, .75f * hot);
                    StarAt(pt, 6 * u, 48 + t * 108, white, hot);
                    GlowAt(end, 14 * u, color, crest * .73f);
                    StarAt(end, (6 + 5 * hash(k + 53)) * u, 15 + 109 * h, cream, crest);
                }
            }
        }

        void AnimateFist(float tm, float h)
        {
            float release = Seg(h, -.041f, .028f);
            float bright = Arc(h, -.026f, .009f, .121f);
            float magic = Seg(h, -.02f, .066f) * (1 - Seg(h, .236f, .644f));
            Vector2 middle = K(93, 144);
            Vector2 spark = K(133, 29);
            var honey = H(0xffa636);
            var soft = H(0xffd775);
            float energy = Seg(tm, .01f, .245f) * (1 - Seg(h, .032f, .43f));
            float R(int j)
            {
                float n = Sn(12.348f * j + 34.1423f) * 7291.113f;
                return n - Mathf.Floor(n);
            }

            // 판금 테두리 점등
            Smear(middle, rise * unit * 139, across * unit * 127, honey, .23f * energy);
            for (int j = 0; j < 4; j++)
            {
                float v = Arc(tm, .006f + .04f * j, .113f + .04f * j, .246f + .04f * j);
                float t = Arc(h, .035f + .053f * (3 - j), .138f + .053f * (3 - j), .34f + .053f * (3 - j));
                float power = v * .8f + t * .88f;
                for (int side = 0; side < 2; side++)
                {
                    var mid = K(j == 0 ? 88 : j == 1 ? 91 : 90, j == 0 ? 454 : j == 1 ? 299 : j == 2 ? 250 : 221);
                    var to = side == 0 ? (j == 0 ? K(9, 398) : j == 1 ? K(31, 214) : j == 2 ? K(19, 189) : K(0, 157)) : (j == 0 ? K(207, 402) : j == 1 ? K(155, 215) : j == 2 ? K(175, 180) : K(178, 139));
                    var bend = rise * unit * (j == 0 ? 17 : 6);
                    ThreadAt(mid, to, bend, 0, 1, unit * 14, honey, power * .78f);
                    ThreadAt(mid, to, bend, 0, 1, unit * 4.7f, cream, power);
                    float q = h < 0 ? Seg(tm, .012f + .041f * j, .214f + .04f * j) : 1 - Seg(h, .046f + .055f * (3 - j), .289f + .049f * (3 - j));
                    var tip = Vector2.Lerp(mid, to, q) + bend * (4 * q * (1 - q));
                    StarAt(tip, unit * (j == 0 ? 20 : 14), 22 + side * 47, white, power * .9f);
                }
            }

            // 손목에서 손등으로 이동
            for (int j = 0; j < 2; j++)
            {
                float side = j == 0 ? 1 : -1;
                Vector2 Spiral(float t)
                {
                    float angle = 3.14f * t * 2.95f;
                    return K(89 + side * (42 + 87 * Sn(3.142f * t)) * Cs(angle), 453 - t * 315 + 18 * Sn(angle));
                }

                float head = Seg(tm, .001f, .352f), tail = Seg(tm, .074f, .481f);
                if (head > tail)
                {
                    for (int layer = 0; layer < 2; layer++)
                    {
                        for (int i = 0; i <= 56; i++)
                        {
                            float f = i / 56f, tt = Mathf.Lerp(tail, head, f);
                            var dir = Vector2.Perpendicular(Spiral(tt + .002f) - Spiral(tt)).normalized;
                            float amp = U(4 * Sn(f * 3.14159f)) * U(1.14f * Sn(tt * 3.14f));
                            float near = U(.53f + .47f * side * Sn(tt * 9.27f));
                            Slice(Spiral(tt), dir, unit * (layer == 0 ? 10 : 2.76f), layer == 0 ? gold : cream, amp * (layer == 0 ? .28f : .88f) * (.23f + .77f * near), 0, i);
                        }
                    }

                    StarAt(Spiral(head), unit * 17, tm * 180, white, Sn(3.14159f * head));
                }
            }

            for (int j = 0; j < 4; j++)
            {
                int seq = j == 3 ? 0 : j == 1 ? 1 : j == 2 ? 2 : 3;
                var origin = K(sockets[j].x, sockets[j].y);
                var hue = jewels[j];
                float pre = .061f + .055f * seq;
                float pulse = Arc(tm, pre, pre + .111f, pre + .282f);
                float ember = Arc(h, .008f * seq, .091f + .008f * seq, .34f + .032f * seq);
                float light = U(pulse + ember + .33f * energy);
                GlowAt(origin, unit * 57, hue, light * .77f);
                GlowAt(origin, unit * 24, hue, light * .96f);
                GlowAt(origin + rise * unit * 3, unit * 12, white, light * .85f);
                StarAt(origin + rise * unit * 4, unit * (34 * pulse + 19 * ember), j * 41 + tm * 67, white, light * .94f);
                float run = Seg(tm, .194f + .031f * seq, .47f);
                if (run > .004f && run < .999f)
                {
                    var bend = unit * (rise * (j == 0 ? 47f : j == 1 ? 95f : j == 2 ? -56f : -77f) + across * (j < 2 ? -9 : 18));
                    var p = Vector2.Lerp(origin, spark, run) + bend * (4 * run * (1 - run));
                    ThreadAt(origin, spark, bend, U(run - .51f), run, unit * 11, hue, .64f);
                    ThreadAt(origin, spark, bend, U(run - .44f), run, unit * 3.67f, white, .94f);
                    GlowAt(p, unit * 21, hue, .82f);
                    StarAt(p, unit * 14, j * 33 + tm * 200, white, .87f);
                }
            }

            float tension = Seg(tm, .273f, .469f) * (1 - release);
            for (int j = 0; j < 2; j++)
            {
                var tip = j == 0 ? K(59, 95) : K(180, 94);
                var bend = unit * (j == 0 ? new Vector2(10, 0) : new Vector2(5, 9));
                ThreadAt(tip, spark, bend, 0, tension, unit * 16, soft, tension * .76f);
                ThreadAt(tip, spark, bend, 0, tension, unit * 4.3f, white, tension);
            }

            float whiff = Arc(h, -.106f, -.011f, .063f);
            if (whiff > .003f)
            {
                for (int a = 0; a < 4; a++)
                {
                    Vector2 knuckle = K(36 + 48 * a, 57 + 38 * Mathf.Abs(a - 2));
                    var tinge = jewels[a];
                    var tail = knuckle - unit * (rise * (172 + 17f * (a % 2)) + across * 39);
                    ThreadAt(tail, knuckle, -across * unit * 6, .0f, 1, unit * 10, tinge, whiff * .56f, 10);
                    ThreadAt(tail, knuckle, -across * unit * 6, .2f, 1, unit * 3.8f, cream, whiff * .83f, 10);
                    StarAt(knuckle, unit * 21, h * 27 + 11, white, whiff);
                }
            }

            float knock = Arc(h, -.02f, .03f, .204f);
            if (knock > .01f)
            {
                for (int k = -1; k <= 1; k += 2)
                {
                    for (int i = 0; i <= 32; i++)
                    {
                        float q = i / 32f;
                        float a = q * 2.37f - .51f;
                        var dir = across * (k * Cs(a)) + rise * Sn(a);
                        var pos = spark + unit * (rise * (Sn(a) * 49 - 12) + across * (k * Cs(a) * 137)) * (.32f + .95f * Seg(h, -.025f, .204f));
                        Slice(pos, dir, unit * 9, soft, Sn(3.14159f * q) * knock * .92f, 0, i);
                    }
                }
            }

            float pop = Arc(h, -.088f, .007f, .162f);
            GlowAt(spark, unit * 93, soft, pop * .79f);
            Smear(spark, across * unit * 121, rise * unit * 4, white, pop * .93f);
            StarAt(spark, unit * (27f * tension + 94f * pop), 24 + h * 173, cream, U(pop + tension));
            StarAt(spark, unit * 55 * bright, 79, white, bright);
            for (int j = 0; j < 21; j++)
            {
                float t = U((h - R(j) * .033f) / (.222f + .318f * R(j + 23)));
                if (t <= 0 || t >= 1)
                    continue;
                var v = D(44 + 232 * R(47 + j)) * unit * (38 + 152 * R(j + 71));
                var p = spark + v * (1 - (1 - t) * (1 - t)) - rise * (unit * 142 * t * t);
                float intensity = Arc(t, 0, .159f, 1);
                var hue = j % 5 == 0 ? jewels[j % 4] : soft;
                ThreadAt(p - v * (1 - t) * .173f, p, Vector2.zero, 0, 1, unit * 3.94f, hue, intensity);
                GlowAt(p, unit * 10, hue, intensity * .75f);
                StarAt(p, unit * (6 + 9 * R(j + 236)), 22 + j * 27, cream, intensity);
            }

            // 문양 위 잔광
            Vector2 Inlay(float ang, float scale) => K(93 + 82 * scale * Sn(ang), 144 - scale * 29 * Sn(2 * ang) * (1 + .11f * Sn(ang) * Sn(ang)));
            for (int k = 0; k < 2; k++)
            {
                for (int pass = 0; pass < 4; pass++)
                {
                    bool floating = pass >= 2;
                    float ease = Seg(h, .013f, .259f) * (1 - Seg(h, .309f, .61f));
                    float pos = Seg(h, -.033f, .172f), tail = Seg(h, .31f, .637f);
                    float w = floating ? 1 + .627f * ease : 1;
                    if (pos <= tail)
                        continue;
                    for (int i = 0; i <= 56; i++)
                    {
                        float u = i / 56f;
                        float z = 3.141593f * (Mathf.Lerp(tail, pos, u) + k);
                        float pinch = U(Sn(u * 3.14159f) * 3 + .39f * Sn(3.14f * pos));
                        var axis = Vector2.Perpendicular(Inlay(z + .01f, w) - Inlay(z, w)).normalized;
                        Slice(Inlay(z, w), axis, unit * (pass == 0 ? 23 : pass == 1 ? 6.4f : pass == 2 ? 10 : 2.89f), pass % 2 == 0 ? honey : white, magic * (pass % 2 == 0 ? .65f : 1) * pinch * (floating ? .77f * ease : 1), 0, i);
                    }
                }

                float theta = 3.14159f * (k + Seg(h, -.013f, .353f) * 1.93f);
                var keySpot = Inlay(theta, 1);
                GlowAt(keySpot, unit * 25, soft, magic * .78f);
                StarAt(keySpot, unit * 25, theta * 32, white, magic);
            }

            StarAt(middle, unit * 42 * magic, 9 + h * 66, cream, magic);
        }
    }
}

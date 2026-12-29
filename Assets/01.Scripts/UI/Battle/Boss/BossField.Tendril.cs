using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossField
    {
        // Bag layer. Project the last piece of the living tendril into the real bag canvas.
        // Only the visual copy moves. The grid continues to own the selected entry.
        RectTransform canopy = null;
        Canvas canopyCanvas = null;
        Camera canopyCamera = null;
        Mesh vineMesh = null;
        CanvasRenderer vineRenderer = null;
        UnityEngine.UI.Image carriedIcon = null;
        UnityEngine.UI.Image carriedShade;
        readonly List<Vector3> vinePoints = new();
        readonly List<Color32> vineColors = new();
        readonly List<int> vineTris = new();
        Vector2 homePoint;
        float iconSize;
        float iconWidth = 0, iconHeight = 0, iconAngle = 0;
        Vector2 CanvasPoint(Vector2 pixel)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canopy, pixel, canopyCamera, out var p);
            return p;
        }

        Vector2 FromView(Vector3 p) => CanvasPoint(lens.WorldToScreenPoint(p));
        Vector2 FromBag(Vector3 point) => CanvasPoint(RectTransformUtility.WorldToScreenPoint(canopyCamera, point));
        void DisposeVine()
        {
            if (canopy)
            {
                canopy.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(canopy.gameObject);
            }

            if (vineMesh)
                UnityEngine.Object.Destroy(vineMesh);
        }

        void OpenVine()
        {
            if (!tile || !tile.icon)
                return;
            var icon = tile.icon;
            var box = icon.rectTransform;
            var baseCanvas = tile.GetComponentInParent<Canvas>().rootCanvas;
            canopyCamera = baseCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : baseCanvas.worldCamera;
            if (!canopy)
            {
                var template = Resources.Load<BossVineOverlay>("GameLab/Boss/BoundItem");
                if (!template)
                    return;
                var overlay = UnityEngine.Object.Instantiate(template, baseCanvas.transform, false);
                canopy = (RectTransform)overlay.transform;
                canopyCanvas = overlay.layer;
                canopyCanvas.overrideSorting = true;
                canopyCanvas.sortingLayerID = baseCanvas.sortingLayerID;
                canopyCanvas.sortingOrder = baseCanvas.sortingOrder + 41;
                carriedShade = overlay.shade;
                carriedIcon = overlay.icon;
                vineRenderer = overlay.tendril;
                vineRenderer.materialCount = 1;
                vineRenderer.SetMaterial(UnityEngine.UI.Graphic.defaultGraphicMaterial, 0);
                vineRenderer.SetTexture(Texture2D.whiteTexture);
                vineMesh = new Mesh()
                {
                    name = "Canopy",
                    hideFlags = HideFlags.HideAndDontSave
                };
                vineMesh.MarkDynamic();
            }

            canopy.gameObject.SetActive(true);
            canopy.SetAsLastSibling();
            canopy.ForceUpdateRectTransforms();
            homePoint = FromBag(box.TransformPoint(box.rect.center));
            iconWidth = Vector2.Distance(homePoint, FromBag(box.TransformPoint(box.rect.center + Vector2.right * (box.rect.width * .5f)))) * 2;
            iconHeight = Vector2.Distance(homePoint, FromBag(box.TransformPoint(box.rect.center + Vector2.up * (box.rect.height * .5f)))) * 2;
            var space = box.TransformVector(Vector3.right);
            iconAngle = Atan2(space.y, space.x) * Rad2Deg;
            iconSize = Max(16, Min(iconWidth, iconHeight) * .48f);
            carriedIcon.sprite = carriedShade.sprite = icon.overrideSprite ? icon.overrideSprite : heldArt?.sprite;
            carriedIcon.rectTransform.sizeDelta = carriedShade.rectTransform.sizeDelta = new Vector2(iconWidth, iconHeight);
            carriedShade.color = carriedIcon.color = Color.clear;
        }

        void LeafQuad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col, Color col2, float alpha)
        {
            if (alpha <= .002f)
                return;
            int n = vinePoints.Count;
            col.a *= alpha;
            col2.a *= alpha;
            vinePoints.Add(a);
            vinePoints.Add(b);
            vinePoints.Add(c);
            vinePoints.Add(d);
            vineColors.Add(col);
            vineColors.Add(col);
            vineColors.Add(col2);
            vineColors.Add(col2);
            vineTris.Add(n);
            vineTris.Add(n + 2);
            vineTris.Add(n + 1);
            vineTris.Add(n);
            vineTris.Add(n + 3);
            vineTris.Add(n + 2);
        }

        void Leaf(Vector2 at, Vector2 tip, float w, Color col, float opacity)
        {
            var d = tip - at;
            var axis = new Vector2(d.y, -d.x).normalized * w;
            var mid = at + d * .45f;
            LeafQuad(at, mid + axis, tip, mid, col * .47f, col, opacity);
            LeafQuad(at, mid, tip, mid - axis, col * .84f, col * 1.11f, opacity);
        }

        void Firefly(Vector2 spot, float r, Color col, float power)
        {
            for (int i = 0; i < 22; i++)
            {
                float a = i * 6.2831853f / 22, b = (i + 1) * 6.2831853f / 22;
                var x = new Vector2(Cos(a), Sin(a)) * r;
                var y = new Vector2(Cos(b), Sin(b)) * r;
                LeafQuad(spot, spot, spot + y, spot + x, col, new Color(col.r, col.g, col.b, 0), power);
            }
        }

        void FlushVine()
        {
            vineMesh.Clear();
            vineMesh.SetVertices(vinePoints);
            vineMesh.SetColors(vineColors);
            vineMesh.SetTriangles(vineTris, 0);
            vineRenderer.SetMesh(vineMesh);
            vinePoints.Clear();
            vineColors.Clear();
            vineTris.Clear();
        }

        void Reed(Vector2 a, Vector2 b, float width, float tone, float opacity)
        {
            var d = b - a;
            var n = new Vector2(-d.y, d.x).normalized * width;
            var dark = new Color(.12f, .12f, .024f);
            var mid = new Color(.335f, .47f, .088f);
            var gold = Color.Lerp(new Color(.58f, .725f, .26f), new Color(.97f, .87f, .31f), tone);
            LeafQuad(a - n, b - n, b, a, dark, mid, opacity);
            LeafQuad(a, b, b + .61f * n, a + .61f * n, mid, gold, opacity);
            LeafQuad(a + .61f * n, b + .61f * n, b + n, a + n, gold, dark, opacity);
        }

        void DrawVine(Vector3 start, Vector3 end, float h, float reach, float pull, float t, bool back)
        {
            if (!canopy || !tile || !tile.icon)
                return;
            float scale = iconSize;
            float tap = back ? 0 : Ease(.228f, .54f, t) * (1 - Ease(.71f, .948f, t));
            float pin = back ? 1 - Ease(.945f, 1f, 1 - pull) : Ease(.64f, .874f, t);
            var pos = FromView(end);
            float k = 1 - Ease(.309f, .437f, pull);
            float f = back ? 1 : Ease(.65f, .728f, t);
            float opacity = k * f;
            float grab = Ease(.584f, .723f, t) * (1 - Ease(.79f, 1.19f, t));
            float span = 1 + .123f * pin + .08f * grab;
            float shrink = Lerp(span, .45f, Ease(.036f, .51f, pull));
            float twist = Sin(pull * PI);
            if (back)
            {
                var box = tile.icon.rectTransform;
                var dockNow = FromBag(box.TransformPoint(box.rect.center));
                pos = Vector2.Lerp(dockNow, pos, Ease(.004f, .079f, pull));
                shrink = Lerp(1, .45f, Ease(0, .51f, pull)) + .057f * Sin(pull * 9);
                twist = -twist;
            }

            var euler = Quaternion.Euler(8 * twist, 24 * twist, iconAngle + twist * 25 + (back ? 0 : grab * -8));
            var ghost = carriedIcon.rectTransform;
            ghost.anchoredPosition = pos;
            ghost.localScale = Vector3.one * shrink;
            ghost.localRotation = euler;
            carriedIcon.color = new Color(1, 1, 1, opacity);
            carriedShade.rectTransform.anchoredPosition = pos + new Vector2(-2, -3);
            carriedShade.rectTransform.localScale = Vector3.one * shrink * 1.054f;
            carriedShade.rectTransform.localRotation = euler;
            carriedShade.color = new Color(.046f, .026f, .01f, opacity * .79f);
            var cp = tile.icon.canvasRenderer;
            float shadow = back ? Lerp(.026f, .133f, Ease(.1f, .416f, pull)) : Lerp(1, .113f, f) * (1 - Ease(.9f, 1, pull)) + .32f * Ease(.9f, 1, pull);
            cp.SetAlpha(shadow);
            var glow = new Color(.93f, .845f, .28f);
            var tip = new Color(1, .984f, .674f);
            var jade = new Color(.53f, .78f, .166f);
            float envelope = 1 - Ease(.395f, .595f, pull);
            if (tap > .002f)
            {
                for (int i = 0; i < 56; ++i)
                {
                    float r = i * .11219974f;
                    Vector2 Ring(float a) => homePoint + new Vector2(Cos(a), Sin(a)) * scale * (1.051f + .142f * (1 - tap));
                    float ink = .52f + .48f * Sin(r * 4 - t * 8);
                    var a = Ring(r);
                    var b = Ring(r + .113f);
                    Reed(a, b, .029f * scale, .65f, tap * ink);
                    if (i % 7 == 0)
                        Firefly(a, scale * .153f, glow, tap * ink * .82f);
                }
            }

            if (!back && reach > .12f && envelope > .001f)
            {
                var up = lens.transform.up;
                Vector2 Spot(float u) => FromView(Vector3.Lerp(start, end, u) + up * (Sin(PI * u) * h));
                var nose = Spot(reach);
                for (int i = 0; i < 50; i++)
                {
                    float u0 = i / 50f * reach, u1 = (i + 1) / 50f * reach;
                    var p = Spot(u0);
                    var q = Spot(u1);
                    var factor = (1 - Ease(2.76f * scale, 5.96f * scale, p.x - homePoint.x)) * envelope;
                    if (factor < .002f)
                        continue;
                    var mid = (p + q) * .5f;
                    float stripe = .5f + .5f * Sin(u0 * 19 - t * 11);
                    Reed(p, q, (.049f + .018f * stripe) * scale, stripe, factor);
                    if (i % 3 == 1)
                    {
                        float s = (i % 2 == 1 ? 1 : -1);
                        Leaf(mid, mid + new Vector2(-.237f, s * (.14f + .21f * stripe)) * scale, scale * .092f, jade, factor);
                    }
                }

                if (reach < .993f)
                    Firefly(nose, scale * .238f, tip, .69f * envelope);
                float wrap = Ease(.585f, .779f, t);
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector2 Curl(float u)
                    {
                        float a = s * u * (3.066f + .17f * s) * wrap + .009f;
                        float radius = shrink * (.94f - .11f * u) + .03f * Sin(a * 6 + t * 7);
                        return pos + new Vector2(Cos(a), Sin(a)) * radius * scale;
                    }

                    for (int i = 0; i < 25 && wrap > .001f; i++)
                    {
                        var a = Curl(i / 25f);
                        var b = Curl((i + 1) / 25f);
                        float w = scale * (.073f - .043f * i / 25f) * shrink;
                        Reed(a, b, w, .53f, wrap * envelope);
                        if (i % 5 == 2)
                        {
                            var ax = (a - pos).normalized;
                            Leaf(a, a + (ax * .24f + new Vector2(-ax.y, ax.x) * .155f * s) * scale * shrink, scale * .076f * shrink, jade, wrap * envelope);
                        }
                    }

                    var dot = Curl(1);
                    Firefly(dot, scale * .28f, glow, .62f * wrap * envelope);
                    Firefly(dot, scale * .092f, tip, wrap * envelope);
                }
            }

            if (back || grab > 0)
            {
                float pulse = back ? (1 - Ease(.08f, .32f, pull)) : grab;
                for (int i = 0; i < 9; ++i)
                {
                    float a = i * 2.322f + clock * 1.69f;
                    var p = pos + new Vector2(Cos(a), Sin(a)) * scale * shrink * (1.08f + Scatter(i + 1) * .42f);
                    Firefly(p, scale * .088f, tip, pulse);
                }
            }

            FlushVine();
        }

        void EndVine()
        {
            if (tile && tile.icon)
                tile.icon.canvasRenderer.SetAlpha(1);
            if (canopy)
            {
                carriedIcon.color = carriedShade.color = Color.clear;
                FlushVine();
                canopy.gameObject.SetActive(false);
            }
        }
    }
}

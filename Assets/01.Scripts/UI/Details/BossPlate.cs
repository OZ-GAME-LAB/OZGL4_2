using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI.Details
{
    // Reuse a single plate prefab and its damage/preview shader. A targetable
    // fireball needs just the health strip from that same sprite, plus its value.
    internal sealed class BossPlateRows : BaseMeshEffect
    {
        LayoutPose plate, art, value;
        readonly bool[] labels = new bool[4];

        internal void Compact(UiWidget item)
        {
            plate = new LayoutPose(item.anchor);
            art = new LayoutPose(item.graphic);
            value = new LayoutPose(item.texts[4]);
            for (int i = 0; i < labels.Length; i++)
            {
                labels[i] = item.texts[i].enabled;
                item.texts[i].enabled = false;
            }
            const float width = 96;
            item.anchor.sizeDelta = new Vector2(width, 38);
            UiWidget.Place(item.graphic.rectTransform, new Rect(0, 23, width, 15));
            item.graphic.rectTransform.localScale = Vector3.one;
            HudLayout.Line(item.texts[4], 0, 11, width, 21, TextAlignmentOptions.Midline, 16);
            item.texts[4].rectTransform.localScale = Vector3.one;
            enabled = true;
            graphic.SetVerticesDirty();
        }

        internal void Restore(UiWidget item)
        {
            enabled = false;
            plate.Restore(false);
            art.Restore();
            value.Restore();
            for (int i = 0; i < labels.Length; i++) item.texts[i].enabled = labels[i];
            graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper h)
        {
            if (!IsActive()) return;
            var rect = graphic.rectTransform.rect;
            var color = (Color32)graphic.color;
            h.Clear();
            // Smoke behind the value keeps it legible on the lava floor.
            Vector2 uv = new Vector2(.5f, 1 - 58f/102);
            void Shade(float x, byte opacity)
            {
                int i = h.currentVertCount;
                var ink = new Color32(84, 67, 58, opacity);
                h.AddVert(new Vector2(x, rect.yMax - 2), ink, uv);
                ink.a = (byte)(opacity * .43f);
                h.AddVert(new Vector2(x, rect.yMax + 25), ink, uv);
                if (i == 0) return;
                h.AddTriangle(i - 2, i - 1, i + 1);
                h.AddTriangle(i + 1, i, i - 2);
            }
            Shade(rect.center.x - 36, 0);
            Shade(rect.center.x - 13, 206);
            Shade(rect.center.x + 13, 206);
            Shade(rect.center.x + 36, 0);
            int start = h.currentVertCount;
            // Preserve both end caps, and map the full shader fill range.
            void Edge(float x, float pixel)
            {
                int i = h.currentVertCount;
                float u = pixel / 200;
                h.AddVert(new Vector2(x, rect.yMin), color, new Vector2(u, 1 - 85f/102));
                h.AddVert(new Vector2(x, rect.yMax), color, new Vector2(u, 1 - 72f/102));
                if (i == start) return;
                h.AddTriangle(i - 2, i - 1, i + 1);
                h.AddTriangle(i + 1, i, i - 2);
            }
            Edge(rect.xMin, 19);
            Edge(rect.xMin + 10, 30);
            Edge(rect.xMax - 10, 170);
            Edge(rect.xMax, 181);
        }

        readonly struct LayoutPose
        {
            readonly RectTransform rect;
            readonly Vector2 min, max, pivot, size, position;
            readonly Vector3 scale;
            readonly TMP_Text caption;
            readonly float nominal, lower, upper;
            readonly bool fit;
            readonly TextAlignmentOptions align;
            readonly TextWrappingModes wrap;
            internal LayoutPose(Component source)
            {
                rect = (RectTransform)source.transform;
                min = rect.anchorMin;
                max = rect.anchorMax;
                pivot = rect.pivot;
                size = rect.sizeDelta;
                position = rect.anchoredPosition;
                scale = rect.localScale;
                caption = source as TMP_Text;
                nominal = caption ? caption.fontSize : 0;
                fit = caption && caption.enableAutoSizing;
                lower = caption ? caption.fontSizeMin : 0;
                upper = caption ? caption.fontSizeMax : 0;
                align = caption ? caption.alignment : default;
                wrap = caption ? caption.textWrappingMode : default;
            }

            internal void Restore(bool move = true)
            {
                if (!rect)
                    return;
                rect.anchorMin = min;
                rect.anchorMax = max;
                rect.pivot = pivot;
                rect.sizeDelta = size;
                rect.localScale = scale;
                if (move)
                    rect.anchoredPosition = position;
                if (!caption)
                    return;
                caption.alignment = align;
                caption.enableAutoSizing = fit;
                caption.fontSizeMin = lower;
                caption.fontSizeMax = upper;
                caption.fontSize = nominal;
                caption.textWrappingMode = wrap;
            }
        }
    }
}

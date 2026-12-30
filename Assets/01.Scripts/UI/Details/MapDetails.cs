using System;
using System.Collections.Generic;
using Dungeon;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        void Chart(RunMap map)
        {
            var pixels = (Texture2D)compass;
            var emblem = Sprite.Create(pixels, new Rect(0, 0, pixels.width, pixels.height), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
            emblem.name = "Traveller compass";
            temporaryArt.Add(emblem);
            Action<bool> read = null;
            Listen(map, opened =>
            {
                if (!map.MapPage || !Run.map || Run.map.Data == null)
                    return;
                if (read == null)
                {
                    map.SetCompass(emblem);
                    read = Destination(map);
                    opened = true;
                }

                read(opened);
            });
        }

        Action<bool> Destination(RunMap map)
        {
            var plate = map.MapPage.Find("panel_vellum_0");
            var floor = plate.texts[0];
            var title = plate.texts[1];
            var copy = plate.texts[2];
            var band = plate.anchor;
            var shade = Field<BagTrim>(band, "Reading shade");
            var ink = shade.gameObject.AddComponent<ReadingInk>();
            var rule = Accent(band, "Destination rule", 442, 68, (g, t) =>
            {
                const float len = 318;
                var metal = new Color32(240, 189, 109, 255);
                for (int s = -1; s <= 1; s += 2)
                {
                    g.Line(At(s * 9, 0), At(s * len * .5f, 0), 1, Fade(metal, .92f), Fade(metal, 0));
                    g.Glint((10 + Ease(t) * len * .39f) * s, 0, 49, Rise(t), Pearl);
                }

                g.Bead(0, 0, 5, metal);
                g.Bead(0, 0, 3, Shade);
                g.Bead(0, 0, 1.5f, Pearl);
            });
            var travel = map.MapPage.Find("control_j-btn_3");
            var ends = Accent(travel.anchor, "Entry flourishes", 264, 42, (g, t) =>
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    g.Line(At(side * 64, 0), At(side * 124, 0), 1.6f, Honey, Fade(Amber, 0));
                    g.Line(At(side * 56, 0), At(side * 66, 7), 1.8f, Pearl, Amber);
                    g.Line(At(side * 56, 0), At(side * 66, -7), 1.8f, Pearl, Amber);
                    g.Bead(side * 77, 0, 5.2f, Honey);
                    g.Bead(side * 77, 0, 3.1f, Bronze);
                    g.Bead(side * 77, 0, 1.7f, Pearl);
                    g.Glint(side * (113 - Ease(t) * 50), 0, 29, Rise(t) * .8f, Pearl);
                }
            });
            ends.raycastTarget = false;
            MapNode last = null;
            string reading = null;
            return opened =>
            {
                var node = map.Selected;
                if (!opened && last == node && reading == copy.text && title.rectTransform.anchorMin.x == .5f)
                    return;
                bool moved = last != node;
                last = node;
                reading = copy.text;
                bool detail = !string.IsNullOrWhiteSpace(reading);
                rule.Show(detail);
                ends.Show(node != null && node.Type != NodeType.Arena && travel.control.button.interactable);
                if (ends.isActiveAndEnabled) ends.Play(opened || !moved || map.Entering || Calm ? 0 : .4f);
                Center(floor, 0, 112, 476, 32);
                Fit(floor, 21);
                Center(title, 0, detail ? 57 : 14, 480, 68);
                Fit(title, 47, 36);
                floor.alignment = title.alignment = TextAlignmentOptions.Midline;
                Fit(copy, 23.5f, 20);
                copy.color = new Color32(247, 230, 204, 255);
                copy.lineSpacing = 16;
                copy.alignment = TextAlignmentOptions.Midline;
                float w = Mathf.Min(476, Mathf.Ceil(copy.GetPreferredValues(reading, 950, 200).x) + 3);
                Center(copy, 0, -37, 478, 84);
                ink.Width = w;
                ink.SetVisible(detail);
                Center(rule, 0, 11, 484, 70);
                rule.Play(opened || !moved || map.Entering ? 0 : .42f);
            };
        }
    }

    // Reprofile the native reading shade in place. The horizon and brass compass
    // outside the text are untouched, including during pan and travel.
    internal sealed class ReadingInk : BaseMeshEffect
    {
        internal float Width;
        bool detail;
        internal void SetVisible(bool on)
        {
            detail = on;
            graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || !detail)
                return;
            Rect bounds = graphic.rectTransform.rect;
            float cover = Mathf.Max(158, Width * .5f + 12);
            mesh.Clear();
            const int columns = 24, rows = 12;
            for (int j = 0; j <= rows; j++)
            {
                float y = Mathf.Lerp(-161, 171, (float)j / rows);
                float shelf = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(25, 124, Mathf.Abs(y)));
                float shade = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(10, 123, Mathf.Abs(y - 40)));
                for (int i = 0; i <= columns; i++)
                {
                    float u = (float)i / columns * 2 - 1;
                    float x = u * (cover + 125);
                    float fade = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(cover - 4, cover + 125, Mathf.Abs(x)));
                    float k = Mathf.Clamp01((shelf * .72f + shade * .19f) * fade);
                    int v = mesh.currentVertCount;
                    mesh.AddVert(bounds.center + new Vector2(x, y), new Color(.047f, .021f, .032f, k), Vector2.zero);
                    if (j == 0 || i == 0)
                        continue;
                    mesh.AddTriangle(v - columns - 2, v - 1, v);
                    mesh.AddTriangle(v, v - columns - 1, v - columns - 2);
                }
            }
        }
    }
}

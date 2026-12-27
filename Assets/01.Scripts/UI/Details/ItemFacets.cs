using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        // Keep a live rotation surface. Its alpha channel clips the sweep even when an item turns edge-on.
        sealed class Glaze
        {
            readonly RawImage model, spot;
            readonly Material material;
            static readonly int Phase = Shader.PropertyToID("_Phase");
            internal Glaze(UiDetails kit, RawImage model)
            {
                this.model = model;
                spot = kit.Badge(model.transform, "Reflected edge", model.texture, 1, 1);
                StretchToParent(spot);
                spot.enabled = false;
                material = new Material(kit.sheen);
                kit.materials.Add(material);
                spot.material = material;
            }

            internal void Draw(float t, Color tint)
            {
                spot.enabled = model && model.isActiveAndEnabled && model.texture && t > 0 && t < 1;
                if (!spot.enabled)
                    return;
                spot.texture = model.texture;
                spot.uvRect = model.uvRect;
                spot.color = tint;
                material.SetFloat(Phase, t);
            }
        }

        void SetFacets(ItemBrowser book)
        {
            var page = book.panel.Find("panel_vellum_1");
            var lamp = Field<Image>(page.anchor, "Lamp");
            var baseLight = lamp.color;
            int count = book.icons.Length;
            var setting = new Inlay[count];
            var tiers = new int[count];
            var items = new ItemAppearance[count];
            var selected = new bool[count];
            var labels = new TMP_Text[count];
            var homes = new Vector2[count];
            var limits = new float[count];
            var original = new Vector3[count];
            for (int j = 0; j < count; j++)
            {
                int i = j;
                var card = book.panel.Find("control_j-card_" + j);
                var rank = card.texts[1];
                labels[j] = rank;
                var face = book.icons[j].rectTransform;
                homes[j] = face.anchoredPosition;
                var stitch = Accent(card.anchor, "Facet", 182, 22, (g, t) =>
                {
                    int tier = tiers[i];
                    if (tier == 0)
                        return;
                    Color ink = labels[i].color;
                    bool lit = selected[i];
                    for (int k = 0; k < tier; k++)
                    {
                        float x = (k - .5f * (tier - 1)) * 15;
                        float heat = lit ? Rise(Part(t, k * .1f, k * .1f + .68f)) : 0;
                        float w = 5.1f + .8f * heat, h = w * 1.21f;
                        var top = At(x, h);
                        var bottom = At(x, -h);
                        var l = At(x - w, 0);
                        var r = At(x + w, 0);
                        var core = At(x - .13f * w, .11f * h);
                        var deep = Color.Lerp(Shade, ink, .47f);
                        var face = Color.Lerp(ink, Pearl, .45f + .55f * heat);
                        g.Quad(l, top, r, core, ink, face, deep, face);
                        g.Quad(l, core, r, bottom, deep, ink, face, deep);
                        if (heat > 0)
                            g.Glow(x, 1, 15, 14, ink, heat * .43f);
                    }

                    if (lit)
                    {
                        float dist = 13 + tier * 7.5f;
                        for (int s = -1; s <= 1; s += 2)
                            g.Line(At(s * dist, 0), At(s * 74, 0), 1, Fade(ink, .7f), Fade(ink, 0));
                        g.Glint((Ease(t) - .5f) * 119, 0, 51, Rise(t) * .73f, ink);
                    }
                });
                Place(stitch, card.anchor.rect.width * .5f, card.anchor.rect.height - 91, 179, 18);
                stitch.Show(false);
                setting[j] = stitch;
            }

            int last = -1;
            float from = 0;
            var glaze = new Glaze(this, book.inspection.renderer3D.GetComponent<RawImage>());
            // Centre the contact shadow under the model, not under its texture bounds.
            var seat = Accent(book.inspection.transform, "Gem shadow", 314, 34, (g, t) =>
            {
                g.Glow(0, 0, 102, 10, Shade, .66f);
                g.Glow(0, 2, 57, 4, Shade, .69f);
            }, 0, -135);
            seat.transform.SetAsFirstSibling();
            seat.Show(false);
            // Reserve a well above the name row. Standard cuts retain their source
            // proportions. Larger pendants and stones fit the same visual ceiling.
            // Render sets the catalogue scale on each refresh, even if the page did
            // not change, so constrain only a new assignment and never compound it.
            void Seat(int i)
            {
                RectTransform face = book.icons[i].rectTransform;
                var page = (RectTransform)setting[i].transform.parent;
                var at = page.InverseTransformPoint(face.TransformPoint(face.rect.center));
                float shelf = setting[i].rectTransform.anchoredPosition.y;
                float height = -shelf - 16 - 22;
                var middle = page.rect.yMax - 22 - height * .5f;
                var delta = face.parent.InverseTransformVector(page.TransformVector(Vector3.up * (middle - at.y)));
                face.anchoredPosition += (Vector2)delta;
                float actual = page.InverseTransformVector(face.parent.TransformVector(Vector3.up * face.rect.height)).magnitude;
                limits[i] = height / Mathf.Max(.01f, actual);
                original[i] = face.localScale;
            }

            void Constrain(int i)
            {
                var face = book.icons[i].rectTransform;
                if (face.localScale.y > limits[i] + .0001f)
                {
                    original[i] = face.localScale;
                    face.localScale *= limits[i] / face.localScale.y;
                }
            }

            void Reset(int i)
            {
                if (tiers[i] > 0)
                {
                    var face = book.icons[i].rectTransform;
                    face.anchoredPosition = homes[i];
                    if (book.icons[i].sprite == items[i]?.sprite && Mathf.Abs(face.localScale.y - limits[i]) < .0001f)
                        face.localScale = original[i];
                }

                setting[i].Show(false);
                items[i] = null;
                tiers[i] = 0;
                selected[i] = false;
            }

            Listen(book, first =>
            {
                var id = book.CurrentId;
                bool open = id > 0;
                int current = open ? id : 0;
                if (first || last != current)
                {
                    last = current;
                    from = Time.unscaledTime;
                    var selectedItem = open ? book.CardAt(Array.IndexOf(book.icons, book.SelectedIcon)) : null;
                    bool displayGem = selectedItem?.item && selectedItem.item.Data.category == ItemCategory.Gem;
                    seat.Show(displayGem);
                    if (displayGem)
                    {
                        var gem = selectedItem.item.Data;
                        lamp.color = gem.effectKey switch
                        {
                            "RowBlockBonus" => new Color32(117, 161, 225, 47),
                            "ColumnAttackBonus" => new Color32(130, 198, 162, 40),
                            "AdjacentAttackBonus" => new Color32(236, 107, 78, 44),
                            _ => new Color32(236, 193, 148, 33)};
                    }
                    else
                        lamp.color = baseLight;
                }

                for (int i = 0; i < count; i++)
                {
                    var icon = book.icons[i];
                    var item = open && icon.gameObject.activeInHierarchy ? book.CardAt(i) : null;
                    bool chosen = item != null && icon == book.SelectedIcon;
                    if (!first && items[i] == item && selected[i] == chosen)
                    {
                        if (tiers[i] > 0)
                            Constrain(i);
                        continue;
                    }

                    Reset(i);
                    items[i] = item;
                    selected[i] = chosen;
                    if (item == null || !item.item)
                        continue;
                    var data = item.item.Data;
                    if (!ItemText.ShowTier(data))
                        continue;
                    tiers[i] = 1 + (int)data.tier;
                    Seat(i);
                    Constrain(i);
                    setting[i].Show(true);
                    setting[i].Play(chosen ? .56f : 0);
                }

                glaze.Draw(!seat.gameObject.activeSelf || Calm || Root.Dragging ? 0 : Part(Time.unscaledTime - from, .02f, .58f), new Color32(255, 245, 229, 140));
            }, () =>
            {
                for (int i = 0; i < count; i++)
                    Reset(i);
                lamp.color = baseLight;
                seat.Show(false);
                glaze.Draw(0, Color.white);
            });
        }
    }
}

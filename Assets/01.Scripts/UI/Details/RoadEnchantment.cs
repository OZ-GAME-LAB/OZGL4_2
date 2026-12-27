using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI
{
    public sealed partial class RoadView
    {
        internal int StampSelection => preview;

        internal Sprite GearSprite(int slot)
        {
            var item = e.equipment[slot];
            return Art.Find(item)?.sprite ?? item.Data.Icon;
        }
    }
}

namespace GameLab.UI.Details
{
    // The bezel and horizontal rule are printed on Meridian itself. The two-column
    // setting needs uninterrupted leather. Retain all four stitched edges and the
    // original grain by unfolding the two clean right-hand quadrants in local UVs.
    internal sealed class PlainMeridian : BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || !(graphic is Image board) || !board.sprite)
                return;
            var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(board.sprite);
            var r = board.rectTransform.rect;
            mesh.Clear();
            float[] row =
            {
                0,
                .41f,
                .5f,
                .59f,
                1
            };
            float[] v =
            {
                0,
                .412f,
                .433f,
                .534f,
                .579f,
                1
            };
            for (int j = 0; j < 4; j++)
            {
                int off = j >= 2 ? 1 : 0;
                for (int k = 0; k < 2; k++)
                {
                    int origin = mesh.currentVertCount;
                    void Vertex(int x, int y)
                    {
                        var p = At(Mathf.Lerp(r.xMin, r.xMax, (x + k) * .5f), Mathf.Lerp(r.yMin, r.yMax, row[y + j]));
                        var st = At(Mathf.Lerp(uv.x, uv.z, x + k == 1 ? .5f : 1f), Mathf.Lerp(uv.y, uv.w, v[j + y + off]));
                        mesh.AddVert(p, board.color, st);
                    }

                    Vertex(0, 0);
                    Vertex(0, 1);
                    Vertex(1, 1);
                    Vertex(1, 0);
                    mesh.AddTriangle(origin, origin + 1, origin + 2);
                    mesh.AddTriangle(origin + 2, origin + 3, origin);
                }
            }
        }
    }

    public sealed partial class UiDetails
    {
        static void PointRight(Inlay g, float x, float y, float width, Color tint, float phase = 1, float size = 1)
        {
            float e = x + width * .5f;
            g.Line(At(x - width * .5f, y), At(e - 5, y), 1.7f * size, Fade(tint, .55f), tint);
            g.Quad(At(e - 11 * size, y + 6 * size), At(e + size, y), At(e - 11 * size, y - 6 * size), At(e - 8 * size, y), tint, Pearl, tint, Bronze);
            g.Glint(e - (1 - phase) * width, y, width * .59f, Rise(phase), tint);
        }

        // A keeps the original jewelled seat. B separates the two choices,
        // with the native button, label, timing and hit area beneath each.
        void EtchGear(RoadView road)
        {
            var page = Page(road, RoadKind.Enchant);
            var aura = Field<RoadShade>(page, "Aura");
            var board = Field<Image>(page, "Meridian");
            var plain = board.gameObject.AddComponent<PlainMeridian>();
            plain.enabled = false;
            var face = road.treasure;
            var reflect = new Polish(this, face);
            var incoming = road.gearChoice;
            var heading = road.gearName;
            var left = Watch(road.left);
            var right = Watch(road.right);
            var extra = new Image[4];
            var names = new TMP_Text[4];
            var possible = new TMP_Text[4];
            var ranks = new TMP_Text[2];
            var effects = new TMP_Text[2];
            int chosen = -1, focus = 0, total = 0;
            bool result = false, drawing = false;
            var trim = Accent(page, "Setting for chosen equipment", 1074, 686, (g, t) =>
            {
                float a = Part(t, .18f, .75f), b = Part(t, .42f, 1);
                if (result)
                {
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Quill(g, s * 157, 122, s, Honey, .86f, .17f, 1.14f);
                        g.Rule(s * 277, 122, 181, Amber, .64f);
                        g.Bead(s * 209, 122, 4.2f, Honey);
                    }

                    Terminal(g, 0, -99, 519, a, Amber);
                    g.Glint(-170 + 340 * Ease(b), -101, 122, Rise(b), Cool);
                }
                else
                {
                    const float x0 = -209, y0 = 151;
                    if (focus <= 0)
                        for (int i = 0; i < 4; i++)
                        {
                            float angle = Mathf.PI * .5f * i;
                            g.Spark(x0 + 132 * Mathf.Cos(angle), y0 + 132 * Mathf.Sin(angle), 12, Rise(Part(t, i * .048f, .41f + i * .048f)));
                        }

                    g.Glint(-227 + 454 * Ease(t), -19, 196, Rise(a), Honey);
                    if (focus == 1)
                        g.Glint(-151 + 302 * Ease(b), -174, 162, Rise(b), Honey);
                    if (!drawing)
                    {
                        PointRight(g, 204, 126, 70, Honey, a);
                        if (!result)
                        {
                            PointRight(g, 204, 59, 46, Honey, b, .81f);
                            g.Glint(312, 38, 157, Rise(b), Honey);
                        }
                    }
                }
            }, 285, -26);
            trim.transform.SetSiblingIndex(face.transform.GetSiblingIndex());
            for (int i = 0; i < 4; i++)
            {
                extra[i] = Icon(page, "Candidate illustration", null, 64, 64);
                names[i] = Text(page, "Eligible gear", road.options, 198, 37, 23, Linen);
                possible[i] = Text(page, "Possible rank", road.ranks, 162, 33, 22, Pearl);
            }

            for (int i = 0; i < 2; i++)
            {
                ranks[i] = Text(page, "Enchantment", road.ranks, 100, 52, i == 0 ? 34 : 38, i == 0 ? Quiet : Honey);
                effects[i] = Text(page, "Change", road.stat, 190, 58, 22.5f, i == 0 ? Linen : Honey);
            }

            float start = 0;
            void ShowCandidates(RoadEncounter e)
            {
                int count = e.equipment.Count;
                int limit = RoadEncounter.Limit;
                total = Mathf.Min(extra.Length, count);
                string tail = count > total ? "   외 " + (count - total) + "개" : "";
                road.count.text = "무작위 후보  " + total + "개" + tail;
                if (total == 0)
                    return;
                float step = Mathf.Min(240, 855f / total);
                for (int i = 0; i < total; i++)
                {
                    var item = e.equipment[i];
                    var art = extra[i];
                    var title = names[i];
                    var amount = possible[i];
                    art.sprite = road.GearSprite(i);
                    var now = item.Enhancement;
                    title.text = item.Record.displayName;
                    amount.text = "+" + now + "  <color=#C9AC80>→</color>  <color=#FFDC97>+" + Mathf.Min(now + 2, limit) + "</color>";
                    // Centre the combined image and the two measured lines within each slot.
                    float center = 1245 + (i - (total - 1) * .5f) * step;
                    float width = step - 98;
                    Fit(title, 23, 17);
                    Fit(amount, 21, 17);
                    float textWidth = Mathf.Min(width, Mathf.Max(113, title.GetPreferredValues(title.text).x));
                    float w = Mathf.Clamp(art.sprite ? 78 * art.sprite.rect.width / art.sprite.rect.height : 48, 24, 68);
                    float x = center + (w + 15) * .5f;
                    Place(art, center - (textWidth + 15) * .5f, 695, 68, 79);
                    Place(title, x, 677, width, 36);
                    Place(amount, x, 713, width, 34);
                }
            }

            void SetMode(bool finished)
            {
                plain.enabled = finished;
                aura.enabled = false;
                road.summary.enabled = !finished;
                road.ranks.enabled = false;
                road.stat.enabled = finished;
                road.count.enabled = !finished;
                road.options.enabled = road.odds.enabled = false;
                if (finished)
                {
                    Place(face, 1245, 444, 203, 207);
                    Place(incoming, 1245, 278, 539, 47);
                    Fit(incoming, 26, 20);
                    Place(heading, 1245, 621, 680, 56);
                    Fit(heading, 40, 30);
                    Place(road.stat, 1245, 709, 777, 72);
                    Fit(road.stat, 31, 18);
                    road.stat.color = Moon;
                }
                else
                {
                    Place(face, 1036, 415, 205, 205);
                    Place(heading, 1449, 367, 471, 66);
                    Fit(heading, 44, 31);
                    Place(incoming, 1449, 306, 441, 47);
                    Fit(incoming, 23);
                    Place(road.count, 1245, 623, 692, 42);
                    Fit(road.count, 27, 22);
                }
            }

            void Details(RoadEncounter e)
            {
                if (result)
                {
                    if (result)
                        Put(heading, e.Gear.Record.displayName + "   <color=#FFD68C>+" + e.Gear.Enhancement + "</color>");
                    var pivot = At(1245, 444);
                    road.lightShow.Present(RoadKind.Enchant, pivot, true, Calm);
                    if (!Calm)
                        road.lightShow.Burst(pivot, Honey, 1);
                }
                else
                {
                    int from = e.Gear.Enhancement;
                    ranks[0].text = "+" + from;
                    ranks[1].text = "+" + (from + 1);
                    for (int i = 0; i < 2; i++)
                        Place(ranks[i], 1449 + (i == 0 ? -99 : 99), 440, 116, 53);
                    var diff = ItemText.Forge(e.Gear, from, 0);
                    effects[0].text = diff.before;
                    effects[1].text = diff.after;
                    for (int i = 0; i < 2; i++)
                        Place(effects[i], 1449 + (i == 0 ? -127 : 127), 507, 194, 54);
                }

                if (!result)
                    ShowCandidates(e);
            }

            Listen(page, first =>
            {
                var e = road.ActiveEvent;
                if (e == null)
                    return;
                bool finished = road.collect.gameObject.activeSelf;
                // The game rolls on click. The list must keep the pre-click values
                // until the actual reveal, even if the winning item is already +2.
                bool spinning = !finished && e.done;
                if (first || result != finished || drawing != spinning || (!spinning && chosen != e.chosen))
                {
                    result = finished;
                    drawing = spinning;
                    start = Time.unscaledTime;
                    focus = 0;
                    if (!spinning)
                    {
                        chosen = e.chosen;
                        SetMode(finished);
                        Details(e);
                    }

                    foreach (var x in ranks)
                        Set(x, !result && !drawing);
                    foreach (var x in effects)
                        Set(x, !finished && !drawing);
                    for (int i = 0; i < extra.Length; i++)
                    {
                        bool show = !finished && i < total;
                        Set(extra[i], show);
                        Set(names[i], show);
                        Set(possible[i], show);
                    }

                    trim.Play(drawing ? 0 : .72f);
                }

                if (!result && !drawing && road.WaitingForChoice)
                {
                    int section = left.Hot ? -1 : right.Hot ? 1 : 0;
                    if (focus != section)
                    {
                        focus = section;
                        if (focus != 0)
                        {
                            trim.Play(.46f);
                            if (focus < 0)
                                start = Time.unscaledTime;
                        }
                        else
                            trim.SetVerticesDirty();
                    }
                }

                reflect.Update(Calm || drawing ? 0 : Part(Time.unscaledTime - start, .02f, .45f));
            }, () =>
            {
                road.summary.enabled = true;
                reflect.Update(0);
            });
        }
    }
}

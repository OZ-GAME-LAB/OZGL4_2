using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI.Details
{
    // The native wager board is delivered as a single unsliced image. Preserve the
    // cut corners at their authored size and sample an unscaled strip of the original
    // lining for each socket. No writable texture or generated art is needed.
    sealed class WagerLining : BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || !(graphic is Image source) || !source.sprite)
                return;
            var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(source.sprite);
            var r = source.rectTransform.rect;
            if (r.height < 1 || r.width < 1)
                return;
            float fraction = r.width / (r.height * source.sprite.rect.width / source.sprite.rect.height);
            if (fraction >= .99f)
                return;
            mesh.Clear();
            const float cut = .106f;
            float lip = Mathf.Min(cut * r.height, r.width * .32f);
            float sample = lip * fraction / r.width;
            float half = fraction * .5f - sample;
            // Left lip, continuous facing and right lip each span the entire height.
            void Band(float start, float end, float s, float t)
            {
                var i = mesh.currentVertCount;
                void Vertex(float x, float y, float u, float v) => mesh.AddVert(new Vector3(x, y), source.color, Inlay.At(Mathf.Lerp(uv.x, uv.z, u), v));
                Vertex(start, r.yMin, s, uv.y);
                Vertex(start, r.yMax, s, uv.w);
                Vertex(end, r.yMax, t, uv.w);
                Vertex(end, r.yMin, t, uv.y);
                mesh.AddTriangle(i, i + 1, i + 2);
                mesh.AddTriangle(i + 2, i + 3, i);
            }

            Band(r.xMin, r.xMin + lip, 0, sample);
            Band(r.xMin + lip, r.xMax - lip, .5f - half, .5f + half);
            Band(r.xMax - lip, r.xMax, 1 - sample, 1);
        }
    }

    public sealed partial class UiDetails
    {
        // Inlay is attached to the real setting. The bail follows the top
        // facet during the game's own lift, without moving the stone or its hit box.
        static void DropCut(Inlay g, float x, float y, float w, float h, float power)
        {
            var top = At(x, y + h);
            var left = At(x - w, y);
            var foot = At(x, y - h);
            var right = At(x + w, y);
            var core = At(x + .14f * w, y + .1f * h);
            g.Quad(left, top, right, core, Fade(Amber, power), Fade(Pearl, power), Fade(Honey, power), Fade(Bronze, power));
            g.Quad(left, core, right, foot, Fade(Bronze, power), Fade(Pearl, power), Fade(Amber, power), Fade(Bronze, power));
        }

        static Vector2 Festoon(Inlay g, Vector2 a, Vector2 b, float sag, int count, float strength, float travel)
        {
            var bend = At(0, -sag * 1.33333f);
            var c = Vector2.Lerp(a, b, .33f) + bend;
            var d = Vector2.Lerp(a, b, .67f) + bend;
            Nib(g, a, c, d, b, Fade(Amber, strength), Fade(Honey, .88f * strength), 1.3f, .96f, 1.1f, 1, 26);
            for (int j = 1; j < count; j++)
            {
                float u = (float)j / count;
                var p = Along(a, c, d, b, u);
                bool bead = j % 3 == 0;
                float light = Mathf.Max(0, 1 - Mathf.Abs(u - travel) * 5) * Rise(travel);
                DropCut(g, p.x, p.y, bead ? 2.2f : 1.23f, bead ? 2.3f : 1.16f, strength);
                if (light > .01f)
                    g.Glow(p.x, p.y, 8, 7, Honey, light * .45f);
            }

            return Along(a, c, d, b, (count - 2f) / count);
        }

        static void Pendant(Inlay g, float apex, float t)
        {
            var loop = apex + 5;
            var advance = Ease(Part(t, 0, .85f));
            DropCut(g, 0, loop + 8.7f, 3.4f, 4.1f, .98f);
            g.Ring(0, loop, 6.9f, 8.5f, 1.74f, Honey, .97f);
            g.Ring(0, loop, 4.8f, 6.7f, .9f, Bronze, .88f);
            for (int j = -1; j <= 1; j += 2)
            {
                var end = At(j * 111, 110);
                Festoon(g, At(j * 6, loop + 2), end, 19, 15, .99f, advance);
                var catchPoint = Festoon(g, At(j * 6, loop - 3), At(j * 93, 99), 25, 12, .76f, advance);
                DropCut(g, end.x, end.y, 3.7f, 4.7f, 1);
                g.Line(catchPoint, catchPoint + At(0, -23), 1.2f, Fade(Amber, .66f), Honey);
                DropCut(g, catchPoint.x, catchPoint.y - 26, 3.5f, 6, .99f);
                // Both branches taper toward the genuine WagerCheck. The leaves
                // grow from the same path instead of hanging off detached diagonals.
                var a = At(j * 107, -20);
                var b = At(j * 99, -55);
                var c = At(j * 56, -67);
                var d = At(j * 25, -95);
                Nib(g, a, b, c, d, Bronze, Honey, .9f, 1.88f, .9f);
                for (int n = 0; n < 4; n++)
                {
                    var p = Along(a, b, c, d, .24f + n * .171f);
                    var span = 15.2f - 1.1f * n;
                    Nib(g, p, p + At(j * 3, 3), p + At(j * (span - 5), .5f), p + At(j * span, 4.2f), Amber, Honey, .62f, 4.1f, .36f, 1, 8);
                    if (n < 3)
                        DropCut(g, p.x - j * 5.3f, p.y + 11, 1.8f, 2.65f, .9f);
                }

                g.Spark(j * (21 + 79 * advance), loop + 3 - 17 * Rise(advance), 9.5f, Rise(advance) * .95f);
            }
        }

        static void Casket(Inlay g, float t)
        {
            // Only the original lining is drawn under each winning gem.
            // Each pair of small corner prongs holds the bevel, not the gem art.
            for (int s = -1; s <= 1; s += 2)
                for (int k = -1; k <= 1; k += 2)
                {
                    var p = At(s * 107, 8 + k * 94);
                    Vector2 U(float x, float y) => p - At(s * x, k * y);
                    Nib(g, U(1, 24), U(3, 10), U(11, 3), U(26, 1), Amber, Pearl, .37f, 1.58f, .4f);
                    Nib(g, U(4, 4), U(9, 6), U(12, 11), U(14, 15), Bronze, Honey, 1.2f, 4, .35f, 1, 10);
                }

            for (int j = -1; j <= 1; j += 2)
            {
                g.Line(At(j * 12, 108.8f), At(j * 90, 108.8f), 1.12f, Amber, Fade(Amber, .08f));
                g.Line(At(j * 12, -92.8f), At(j * 90, -92.8f), 1.12f, Amber, Fade(Amber, .08f));
                float sweep = Part(t, .03f, .72f);
                g.Spark(j * 112, 94 - Ease(sweep) * 173, 10.25f, Rise(sweep));
            }

            DropCut(g, 0, 108.8f, 5, 5.7f, .99f);
            DropCut(g, 0, -92.8f, 4, 4.5f, .84f);
        }

        static Bounds VisibleGlyphs(TMP_Text label)
        {
            label.ForceMeshUpdate();
            var info = label.textInfo;
            Bounds box = default;
            bool visible = false;
            for (int n = 0; n < info.characterCount; n++)
            {
                var glyph = info.characterInfo[n];
                if (!glyph.isVisible)
                    continue;
                var mesh = info.meshInfo[glyph.materialReferenceIndex].vertices;
                int i = glyph.vertexIndex;
                if (!visible)
                {
                    box = new Bounds(mesh[i], Vector3.zero);
                    visible = true;
                }

                for (int k = 0; k < 4; k++)
                    box.Encapsulate(mesh[i + k]);
            }

            return visible ? box : label.textBounds;
        }

        // Lay out the reward itself against the actual column, allowing for
        // the extra weapon in the last offer and the glyph widths of each price.
        static void ArrangeWagerRewards(RoadView road)
        {
            var table = road.PayoutTable;
            for (int n = 0; n < road.StoneOffers.Length; n++)
            {
                var offer = road.StoneOffers[n];
                var cross = Field<TMP_Text>(table, "Plus " + n);
                var price = offer.name;
                var gem = offer.first.rectTransform;
                var gear = offer.second ? offer.second.rectTransform : null;
                var numeral = VisibleGlyphs(price);
                var plus = VisibleGlyphs(cross);
                float group = gem.rect.width + (gear ? gear.rect.width + 7 : 0);
                float gap = gear ? 16 : 20;
                float axis = table.InverseTransformPoint(offer.caption.transform.position).x - table.rect.center.x;
                float x = axis - (group + gap * 2 + numeral.size.x + plus.size.x) * .5f;
                void MoveTo(RectTransform target, float horizontal)
                {
                    float y = table.InverseTransformPoint(target.position).y - table.rect.center.y;
                    Center(target, horizontal, y, target.rect.width, target.rect.height);
                }

                MoveTo(gem, x + gem.rect.width * .5f);
                if (gear)
                    MoveTo(gear, x + group - gear.rect.width * .5f);
                x += group + gap;
                MoveTo(cross.rectTransform, x - plus.min.x);
                MoveTo(price.rectTransform, x + plus.size.x + gap - numeral.min.x);
            }
        }

        void SetStones(RoadView road)
        {
            var page = Page(road, RoadKind.Gems);
            var lights = new Inlay[3];
            var captions = new Inlay[3];
            var facets = new Polish[3];
            var hovered = new bool[3];
            var sockets = new Image[3];
            var apex = new float[3];
            int slot = -1, rank = -1;
            bool finished = false;
            var table = road.PayoutTable;
            var labelLight = Accent(table, "Jeweller's choice", 930, 183, (m, t) =>
            {
                if (rank < 0)
                    return;
                var x = (rank - 1) * 296f;
                float time = Part(t, .12f / .61f, 1);
                for (int i = -1; i <= 1; i += 2)
                {
                    m.Line(At(x + 63 * i, 52), At(x + i * 94, 59), 1.43f, Fade(Amber, .2f), Fade(Amber, .81f));
                    m.Bead(x + i * 98, 60, 2.49f, Amber);
                }

                m.Glint(x - 89 + 178 * Ease(time), 81, 83, Rise(time), Amber);
            });
            var receipt = Accent(page, "Prize light", 912, 56, (m, t) =>
            {
                m.Rule(0, 0, 560, Amber, .85f);
                m.Bead(-11, 0, 2.4f, Amber);
                m.Bead(11, 0, 2.4f, Amber);
                m.Bead(0, 0, 4.7f, Honey);
                var p = Part(t, .26f, .83f);
                for (int i = -1; i <= 1; i += 2)
                    m.Glint(i * 238 * (1 - Ease(p)), 0, 115, Rise(p), Amber);
            });
            Place(receipt, 1245, 565, 912, 56);
            for (int i = 0; i < 3; i++)
            {
                int n = i;
                var pick = road.gems[i];
                facets[i] = new Polish(this, pick.art);
                road.StoneSettings[i].color = new Color32(255, 231, 202, 162);
                var bed = Icon(pick.button.transform.parent, "Jeweller lining", table.GetComponent<Image>().sprite, 242, 212, 0, 8);
                bed.preserveAspect = false;
                bed.gameObject.AddComponent<WagerLining>();
                bed.transform.SetSiblingIndex(pick.art.transform.GetSiblingIndex());
                bed.gameObject.SetActive(false);
                sockets[i] = bed;
                var metal = Accent(pick.button.transform.parent, "Jewellery", 277, 266, (m, t) =>
                {
                    bool keep = pick.light.enabled;
                    if (!keep && !hovered[n])
                        return;
                    if (finished)
                    {
                        if (!keep)
                            return;
                        Casket(m, t);
                        return;
                    }

                    if (!keep)
                    {
                        m.Rule(0, -93, 148, Honey, .9f);
                        m.Glint(-61 + 122 * Ease(t), -93, 65, Rise(t), Pearl);
                        return;
                    }

                    Pendant(m, apex[n], t);
                }, 0, 0);
                metal.transform.SetSiblingIndex(pick.art.transform.GetSiblingIndex());
                lights[i] = metal;
                var tags = Accent(pick.label.transform.parent, "Held stone", 191, 46, (m, t) =>
                {
                    if (!pick.light.enabled)
                        return;
                    m.Enamel(0, 0, finished ? 138 : 166, 43, 10, new Color32(48, 22, 22, 255), .86f, Amber);
                });
                // Keep the actual text and check in front.
                tags.transform.SetSiblingIndex(pick.label.transform.GetSiblingIndex());
                Place(tags, 103.5f, 230.5f, 191, 46);
                captions[i] = tags;
            }

            var prize = new Polish(this, road.winnings[0]);
            var extra = new Polish(this, road.winnings[1]);
            float start = 0;
            Listen(page, open =>
            {
                var e = road.ActiveEvent;
                bool done = road.collect.gameObject.activeSelf;
                int current = done ? -1 : System.Array.FindIndex(road.KeptStones, x => x.enabled);
                if (open || done != finished || slot != current)
                {
                    start = Time.unscaledTime;
                    slot = current;
                    finished = done;
                    rank = done ? -1 : e.Matches - 1;
                    if (!done)
                        ArrangeWagerRewards(road);
                    labelLight.Show(true);
                    labelLight.Play(.61f);
                    receipt.Show(done);
                    if (done)
                        receipt.Play(.76f);
                    for (int i = 0; i < 3; i++)
                    {
                        var p = road.gems[i];
                        Tint(p.light, Color.clear);
                        if (sockets[i])
                            sockets[i].gameObject.SetActive(done && p.light.enabled);
                        lights[i].Play(done ? .76f : .61f);
                        captions[i].SetVerticesDirty();
                        if (done)
                            Size(p.art.rectTransform, 155, 155);
                        if (!done && i == slot)
                        {
                            p.label.margin = new Vector4(38, 0, 0, 0);
                            Place(road.KeptStones[i], 76.5f, 230.5f, 25, 25);
                        }
                    }
                }

                float t = Calm ? 1 : (Time.unscaledTime - start) / (done ? .76f : .61f);
                for (int i = 0; i < 3; i++)
                {
                    var pick = road.gems[i];
                    bool hot = !done && road.WaitingForChoice && Pointed(pick.art);
                    if (hovered[i] != hot)
                    {
                        hovered[i] = hot;
                        if (hot && !pick.light.enabled)
                            lights[i].Play(.27f);
                        else
                            lights[i].SetVerticesDirty();
                    }

                    if (!done && pick.light.enabled)
                    {
                        var art = pick.art.rectTransform;
                        float y = art.anchoredPosition.y + .467f * art.rect.height * art.localScale.y;
                        if (Mathf.Abs(apex[i] - y) > .18f)
                        {
                            apex[i] = y;
                            lights[i].SetVerticesDirty();
                        }
                    }

                    facets[i].Update(pick.light.enabled ? Part(t, 0, .57f) : 1);
                }

                if (done)
                {
                    prize.Update(Part(t, .54f, 1));
                    extra.Update(Part(t, .61f, 1));
                }
            });
        }
    }
}

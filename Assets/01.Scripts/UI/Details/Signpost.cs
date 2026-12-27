using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI
{
    public sealed partial class RunMap
    {
        // Use the actual bound route icon. The lane spacing varies with the seed.
        internal float StampHalfWidth => signPin == null ? 0 : signPin.rect.localScale.x * signPin.badge.rectTransform.rect.width * .49f;
    }
}

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        // A small, inset brass point on each side. Leave the map's own border,
        // the three diamond studs and, below them, the route caption unobscured.
        static void PairedPoints(Inlay g, float radius, float t, bool paper)
        {
            float run = Part(t, 0, .72f);
            float near = radius + (paper ? 22 : 6) + (1 - Ease(run)) * 7;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 P(float x, float y) => At((near + x) * side, y);
                var brown = new Color32(68, 35, 15, 255);
                var dim = Fade(brown, .04f);
                float brim = paper ? 8 : 11;
                float size = paper ? 10 : 14;
                var tip = P(-2, 0);
                var high = P(size, brim);
                var low = P(size, -brim);
                var inset = P(size - 3, 0);
                g.Quad(tip, high, P(size, 0), low, brown, brown, brown, brown);
                g.Line(P(size, .4f), P(size + 14, .4f), 3, brown, dim);
                g.Line(P(size, .4f), P(size + 14, .4f), 1.1f, Honey, Fade(Honey, 0));
                g.Quad(P(.6f, 0), P(size - 1.2f, brim - 2), inset, P(size - 1.2f, -brim + 2), Pearl, Honey, Bronze, Amber);
                g.Spark(side * near, 0, 10, Rise(run));
            }
        }

        static void FixedStamp(Inlay g, float r, float t)
        {
            // Set the check into the north stud, using the same cut as the pin.
            float y = r + 17;
            var ink = new Color32(59, 30, 16, 255);
            var gold = new Color32(242, 190, 91, 255);
            var face = new Color32(255, 231, 162, 255);
            void Jewel(float w, float h, Color a, Color b, Color c, Color d) => g.Quad(At(-w, y), At(0, y + h), At(w, y), At(0, y - h), a, b, c, d);
            Jewel(17.7f, 16.9f, ink, ink, ink, ink);
            Jewel(15.1f, 14.3f, Amber, Pearl, gold, Bronze);
            Jewel(12.9f, 12.2f, face, Honey, face, gold);
            g.Line(-6.4f, y, -1.2f, y - 4.6f, 2.95f, ink);
            g.Line(-2.8f, y - 4.8f, 6.4f, y + 5.1f, 3.1f, ink);
            g.Spark(0, y + 14, 7.2f, Rise(Part(t, .37f, .95f)));
        }

        void Bookmarks(RoadView road)
        {
            var page = Page(road, RoadKind.Sign);
            var atlas = road.atlas;
            var map = atlas.GetComponentInChildren<RunMap>(true);
            var halo = atlas.marker.GetComponent<RoadShade>();
            var summary = new LabelLayout(road.summary);
            int pick = -1;
            bool landed = false, final = false, flying = false;
            float radius = 0;
            for (int j = 0; j < 2; j++)
            {
                var seal = road.seals[j];
                int slot = j;
                var mount = seal.button.transform.parent;
                Place(mount, 1486 + j * 260, 489, 166, 160);
                Center(seal.label, 0, -115, 208, 43);
                Fit(seal.label, 29, 24);
                Size(seal.art, 144, 144);
                var hover = Watch(seal.button);
                bool hot = false, active = false;
                var relief = Accent(mount, "Seal setting", 227, 214, (g, t) =>
                {
                    g.Glow(0, -66, 91, 18, Shade, .82f);
                    if (!active && !hot)
                        return;
                    float level = active ? .69f : .36f;
                    g.Glow(0, 22, 104, 82, Amber, .34f * level);
                    g.Glint(0, -77, 171, level * Rise(t), Honey);
                });
                relief.transform.SetAsFirstSibling();
                var edge = Accent(mount, "Chosen seal", 227, 214, (g, t) =>
                {
                    if (active)
                    {
                        PairedPoints(g, 75, t, false);
                        float shine = Part(t, .06f, .84f);
                        g.Glint(-28 + 56 * Ease(shine), 69, 57, Rise(shine), Honey);
                    }
                    else if (hot)
                    {
                        for (int i = 0; i < 2; i++)
                            g.Ring(0, 0, 78, 78, 1.6f, Honey, .78f, .124f + i * .5f, .252f);
                        g.Spark(-23, 74, 8, Rise(t));
                    }
                });
                // Use the label fade of the real Imprint animation. The picked
                // coin is translucent already at lift-off, so its own alpha would
                // leave a pale mark or cut off the glint too soon.
                Listen(mount, first =>
                {
                    bool next = road.StampSelection == slot;
                    bool over = hover.Hot && road.WaitingForChoice;
                    float alpha = seal.label.alpha;
                    seal.light.enabled = false;
                    if (first || active != next || !next && hot != over)
                    {
                        active = next;
                        hot = over;
                        var ink = active ? Honey : hot ? Pearl : Linen;
                        ink.a = alpha;
                        seal.label.color = ink;
                        edge.Play(next ? .52f : over ? .31f : 0);
                        relief.Play(.48f);
                    }

                    bool visible = alpha > .002f;
                    relief.Show(visible);
                    edge.Show(visible && (active || hot));
                    if (!visible)
                        return;
                    relief.canvasRenderer.SetAlpha(alpha);
                    edge.canvasRenderer.SetAlpha(alpha);
                });
            }

            // The map briefly scales the native halo on contact. Anchor to the
            // same point without inheriting this scale or magnifying the flag.
            var target = Accent(atlas.marker.parent, "Seal destination", 197, 214, (g, t) =>
            {
                if (pick < 0)
                    return;
                float lead = Part(t, 0, .65f);
                PairedPoints(g, radius, t, true);
                if (landed)
                    FixedStamp(g, radius, t);
                float y = radius + (landed ? 30 : 10);
                g.Glint(0, y, 86, Rise(lead), Honey);
                g.Spark(-radius * .63f, radius * .87f, 12, Rise(Part(t, .3f, 1)));
            });
            target.transform.SetSiblingIndex(atlas.transform.GetSiblingIndex() + 1);
            target.Show(false);
            // The award is part of the original controls CanvasGroup, including
            // its alpha and settle. Children are local to this encounter only.
            var root = road.summary.transform;
            var badge = Icon(root, "Dry seal", null, 122, 122, -179, -30);
            var heading = Text(root, "Chosen destination", road.title, 240, 60, 39, Honey, 1.5f, -60);
            var silver = Accent(root, "Imprint rule", 491, 285, (g, t) =>
            {
                g.Divide(-95, -30, 119, Amber, .98f);
                g.Bead(-95, -30, 4.2f, Honey);
                g.Rule(-84, -118, 375, Amber, .74f);
                g.Glint(-166 + 164 * Ease(t), -118, 108, Rise(t), Honey);
            });
            void ClearAward()
            {
                Set(badge, false);
                Set(heading, false);
                silver.Show(false);
            }

            ClearAward();
            Listen(page, first =>
            {
                var e = road.ActiveEvent;
                if (e == null || e.kind != RoadKind.Sign)
                    return;
                int choice = road.StampSelection;
                bool complete = road.collect.gameObject.activeSelf;
                bool flight = atlas.pin.gameObject.activeSelf;
                if (!first && choice == pick && complete == final && flight == flying && landed == e.done)
                    return;
                bool arrival = (!landed && e.done) || first;
                bool change = first || choice != pick || flight != flying;
                pick = choice;
                landed = e.done;
                final = complete;
                flying = flight;
                halo.enabled = false;
                bool visible = pick >= 0 && (!flight || landed);
                target.Show(visible);
                if (visible)
                {
                    Place(target, atlas.Focus.x, atlas.Focus.y, 197, 214);
                    // Keep the uncompressed radius through the instant of impact.
                    if (!flight || radius <= 0)
                        radius = map.StampHalfWidth;
                    if (arrival || change && !landed)
                        target.Play(landed ? .7f : .51f);
                }

                if (!complete || pick < 0)
                {
                    ClearAward();
                    return;
                }

                Set(badge, true);
                Set(heading, true);
                silver.Show(true);
                badge.sprite = road.seals[pick].art.sprite;
                Put(heading, e.target.Type == Dungeon.NodeType.Rest ? "휴식처" : "상점");
                Put(road.summary, e.target.Floor + "층 왼쪽 길");
                Place(road.summary, 1700, 470, 261, 45);
                Fit(road.summary, 27, 23);
                silver.Play(.63f);
            }, () =>
            {
                ClearAward();
                target.Show(false);
                summary.Restore();
                pick = -1;
                landed = final = flying = false;
                radius = 0;
                halo.enabled = true;
            });
        }
    }
}

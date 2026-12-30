using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;
using System.Collections.Generic;

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        void FitRankRules(ItemBrowser book)
        {
            var page = book.panel.Find("panel_vellum_1");
            var label = page.texts[0];
            var left = Field<RectTransform>(page.anchor, "Rank left");
            var right = Field<RectTransform>(page.anchor, "Rank right");
            var leftEnd = left.offsetMax;
            var rightEnd = right.offsetMin;
            int lastId = -1;
            string previous = null;
            void Restore()
            {
                left.offsetMax = leftEnd;
                right.offsetMin = rightEnd;
            }

            Listen(book, open =>
            {
                var id = book.CurrentId;
                if (!open && lastId == id && previous == label.text)
                    return;
                lastId = id;
                previous = label.text;
                Restore();
                if (id <= 0)
                    return;
                var entry = Array.Find(book.library.entries, x => x?.item && x.item.Data.id == id);
                if (entry == null || entry.item.Data.category is not (ItemCategory.Weapon or ItemCategory.Armor))
                    return;
                // The three siblings share a centre anchor. Keep the outer tips fixed as the heading changes.
                float half = Mathf.Max(label.rectTransform.rect.width, label.preferredWidth) * .5f + 16f;
                float cx = label.rectTransform.anchoredPosition.x;
                if (label.isActiveAndEnabled)
                {
                    label.ForceMeshUpdate();
                    var actual = label.textBounds;
                    if (actual.size.x > 1)
                    {
                        half = actual.extents.x + 19;
                        cx += actual.center.x;
                    }
                }

                left.offsetMax = At(Mathf.Clamp(cx - half, left.offsetMin.x, leftEnd.x), leftEnd.y);
                right.offsetMin = At(Mathf.Clamp(cx + half, rightEnd.x, right.offsetMax.x), rightEnd.y);
            }, Restore);
        }

        void BalanceDue(ItemBrowser book)
        {
            var rack = book.unlocks;
            var section = rack.confirmation.transform;
            var spool = Field<RawImage>(section, "Spool");
            var fee = Field<TMP_Text>(section, "재봉실");
            var amount = rack.remainder;
            var cancel = R(rack.cancel);
            var paper = Field<RectTransform>(book, "panel_vellum_1");
            var rail = Field<RectTransform>(paper, "Inspection rule");
            var parent = (RectTransform)amount.transform.parent;
            string original = fee.text;
            long revision = -1;
            int family = -1;
            float entered = -1;
            Fit(fee, 20, 16);
            Fit(amount, 26, 16);
            void ShowCost()
            {
                var wallet = Run.Threads;
                var catalog = showcase.AccountUnlocks;
                family = book.UnlockId;
                revision = wallet.Revision;
                if (catalog != null && wallet.Available && catalog.TryGetPrice(family, out long price) && price >= 0)
                    fee.text = $"재봉실 <color=#FFE4AD>{price:N0}개</color> 사용";
                else
                    fee.text = original;
                var next = parent.InverseTransformPoint(cancel.TransformPoint(new Vector2(cancel.rect.xMin, cancel.rect.center.y)));
                float end = next.x - parent.rect.xMin;
                float y = parent.rect.yMax - next.y;
                float begin = parent.InverseTransformPoint(rail.TransformPoint(new Vector2(rail.rect.xMin, 0))).x - parent.rect.xMin;
                float width = end - begin;
                float symbol = 52, between = 15;
                // Both lines are centered on one axis. Fit the pair as a unit in the
                // interval between the left tip of the rule and the cancel button.
                float slot = width - symbol - between - 28;
                float span = Mathf.Clamp(Mathf.Max(amount.preferredWidth, fee.preferredWidth) + 5, 112, Mathf.Max(112, slot));
                float center = (begin + end + symbol + between) * .5f;
                Place(spool, center - (span + symbol) * .5f - between, y, symbol, symbol);
                Place(fee, center, y - 18, span, 30);
                Place(amount, center, y + 16, span, 38);
                entered = Time.unscaledTime;
            }

            Listen(section, first =>
            {
                if (first || family != book.UnlockId || revision != Run.Threads.Revision)
                    ShowCost();
                float heat = Calm ? 0 : Rise(Part(Time.unscaledTime - entered, 0, .42f));
                spool.rectTransform.localScale = Vector3.one * (1 + .069f * heat);
            }, () => spool.rectTransform.localScale = Vector3.one);
        }

        void SearchAgain(ItemBrowser book)
        {
            // CycleTier doubles as a reset when the query has no matches. Keep its
            // button, pointer events and focus navigation. The little chevron and
            // asymmetric label padding only make sense when cycling through tiers.
            var reset = book.panel.Find("control_tier_0");
            var chevrons = Array.FindAll(book.tierFrame.GetComponentsInChildren<Graphic>(true), part => part.name == "Mat" && part.enabled);
            var focus = Watch(reset.control.button);
            var edge = book.tierFrame.GetComponent<Image>();
            var inner = book.tierFrame.transform.Find("Inset").GetComponent<Image>();
            var border = edge.color;
            var baseTone = inner.color;
            var description = book.empty;
            var control = reset.texts[0];
            var paragraph = description.rectTransform;
            var resting = paragraph.anchoredPosition;
            string saved = description.text;
            float leading = description.lineSpacing;
            bool rich = description.richText;
            var bookplate = Icon(paragraph, "Open register", bookIcon, 108, 84, 0, 100);
            var accent = Accent(paragraph, "Page rule", 328, 18, (m, t) =>
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    var tip = At(64 * s, 0);
                    m.Line(tip, At(155 * s, 0), 1f, Fade(Amber, .61f), Fade(Amber, 0));
                    m.Bead(tip.x, tip.y, 2.9f, Honey, .76f);
                    m.Glint(s * (64 + 57 * Ease(t)), 0, 57, Rise(t) * .53f, Honey);
                }
            }, 0, 100);
            var guide = Accent(reset.anchor, "Reset key", 128, 10, (m, t) =>
            {
                if (Calm)
                    return;
                float w = m.rectTransform.rect.width;
                m.Glint((Ease(t) - .5f) * w * .64f, 0, 69, Rise(t) * .86f, Honey);
            });
            Set(bookplate, false);
            accent.Show(false);
            guide.Show(false);
            bool moved = false, oldLock = false;
            float began = 0, heat = 0;
            void Restore()
            {
                if (!moved)
                    return;
                moved = false;
                paragraph.anchoredPosition = resting;
                description.text = saved;
                description.lineSpacing = leading;
                description.richText = rich;
                Set(bookplate, false);
                accent.Show(false);
                guide.Show(false);
                foreach (var part in chevrons)
                    part.enabled = true;
                heat = 0;
                edge.color = border;
                inner.color = baseTone;
                book.LayoutSearch(book.unlocks.filter.gameObject.activeSelf);
            }

            Listen(book, enter =>
            {
                if (book.Total != 0 || !description.gameObject.activeSelf)
                {
                    Restore();
                    return;
                }

                bool onlyLocked = book.unlocks.LockedOnly;
                if (enter || !moved || onlyLocked != oldLock)
                {
                    if (moved)
                        Restore();
                    oldLock = onlyLocked;
                    moved = true;
                    began = Time.unscaledTime;
                    string hint = onlyLocked ? "‘잠긴 것만’을 해제하고 다시 찾아보세요." : "검색어나 티어를 바꿔 보세요.";
                    description.richText = true;
                    description.text = "<size=28><color=#FFE9BD>일치하는 아이템이 없어요.</color></size>\n<size=22>" + hint + "</size>";
                    description.lineSpacing = 13;
                    paragraph.anchoredPosition = resting + At(0, -35);
                    foreach (var part in chevrons)
                        part.enabled = false;
                    var row = reset.anchor;
                    float width = row.rect.width, height = row.rect.height;
                    UiWidget.Place(R(control), new Rect(6, 0, width - 12, height));
                    control.alignment = TextAlignmentOptions.Midline;
                    Center(guide, 0, -height * .5f + 1, width - 16, 10);
                    Set(bookplate, true);
                    accent.Show(true);
                    guide.Show(true);
                    guide.Play(.49f);
                    accent.Play(.61f);
                }

                float target = focus.Hot ? 1 : 0;
                heat = Calm ? target : Mathf.MoveTowards(heat, target, Time.unscaledDeltaTime * 8);
                edge.color = Color.Lerp(border, Amber, heat * .86f);
                inner.color = Color.Lerp(baseTone, focus.Held ? Shade : new Color32(65, 38, 28, 255), heat);
                var enterPhase = Calm ? 1 : Part(Time.unscaledTime - began, 0, .24f);
                bookplate.rectTransform.anchoredPosition = At(0, 100 - 5 * (1 - Ease(enterPhase)));
                bookplate.color = Fade(Color.white, .57f + .39f * Ease(enterPhase));
            }, Restore);
        }

        void Collected(ItemBrowser book)
        {
            // Use the purchase's own lifetime, balance and selection. If the player
            // changes page or backs out during the reveal, all accents retire with it.
            var rack = book.unlocks;
            var title = Field<TMP_Text>(rack.complete.transform, "해금 완료");
            var line = Array.Find(rack.complete.GetComponentsInChildren<TMP_Text>(true), label => label != title);
            var marks = Array.Find(book.GetComponentsInChildren<RectTransform>(true), t => t.name == "Unlocked");
            var group = new Dictionary<int, List<ItemAppearance>>();
            foreach (var card in book.library.entries)
            {
                if (card == null || !card.item || !card.sprite)
                    continue;
                var d = card.item.Data;
                if (d.HasWeaponTiers && !d.IsTierWeapon)
                    continue;
                if (!group.TryGetValue(d.FamilyId, out var family))
                    group[d.FamilyId] = family = new List<ItemAppearance>();
                family.Add(card);
            }

            foreach (var entries in group.Values)
                entries.Sort((a, b) => a.item.Data.WeaponTier.CompareTo(b.item.Data.WeaponTier));
            NewItems(book, group, title, line);
            BevelCheck(marks);
        }

        // Swap only the solid colour of the existing rotated tick. Its anchor,
        // two original strokes, click-through behaviour and lifetime are unchanged.
        void BevelCheck(RectTransform target)
        {
            if (!target || !target.TryGetComponent<Image>(out var solid))
                return;
            solid.enabled = false;
            float side = Mathf.Min(target.rect.width, target.rect.height) - 4.2f;
            var brass = Accent(target, "Cut brass", side, side, (g, t) =>
            {
                float r = side * .5f, l = r - 1.8f;
                Color high = new Color32(255, 244, 199, 255), centre = new Color32(246, 201, 119, 255);
                Color pale = new Color32(255, 225, 156, 255), bottom = new Color32(188, 119, 48, 255);
                Color brassEdge = new Color32(110, 58, 21, 255);
                g.Quad(At(-l, -l), At(-l, l), At(l, l), At(l, -l), centre, pale, high, centre);
                g.Quad(At(-r, -r), At(-l, -l), At(l, -l), At(r, -r), brassEdge, bottom, bottom, brassEdge);
                g.Quad(At(-r, -r), At(-r, r), At(-l, l), At(-l, -l), bottom, centre, high, centre);
                g.Quad(At(-r, r), At(r, r), At(l, l), At(-l, l), pale, high, centre, high);
                g.Quad(At(l, -l), At(l, l), At(r, r), At(r, -r), bottom, centre, pale, brassEdge);
                g.Line(-l, -l, l, -l, .82f, Fade(high, .9f));
                g.Line(-l, -l, -l, l, .82f, Fade(brassEdge, .64f));
                g.Line(-l, l, l, l, .82f, Fade(brassEdge, .7f));
                g.Line(l, l, l, -l, .82f, Fade(high, .84f));
            });
            brass.transform.SetAsFirstSibling();
        }

        void NewItems(ItemBrowser book, Dictionary<int, List<ItemAppearance>> groups, TMP_Text title, TMP_Text note)
        {
            var rack = book.unlocks;
            var plate = R(rack.complete.transform);
            var heading = new LabelLayout(title);
            var caption = new LabelLayout(note);
            var stars = Array.FindAll(plate.GetComponentsInChildren<RectTransform>(true), x => x.name == "Star" && x.gameObject.activeSelf);
            var pieces = new Image[3];
            // Share the full-resolution source. Bias only the receipt material, never the imported sprite.
            var print = new Material(sheen);
            print.EnableKeyword("DETAIL_PRINT");
            materials.Add(print);
            for (int i = 0; i < pieces.Length; i++)
            {
                pieces[i] = Icon(plate, "Unlocked piece " + i, null, 66, 66);
                Set(pieces[i], false);
            }

            var join = Accent(plate, "Owned divider", 14, 84, (m, t) =>
            {
                m.Divide(0, 0, 81, Amber, .87f);
                m.Bead(0, 0, 2.9f, Honey);
                if (!Calm)
                    m.Glint(0, 0, 24, .61f * Rise(t), Honey);
            });
            join.Show(false);
            int shown = 0, n = 0;
            float start = 0;
            void Close()
            {
                if (shown == 0)
                    return;
                heading.Restore();
                caption.Restore();
                foreach (var star in stars)
                    Set(star, true);
                foreach (var image in pieces)
                    Set(image, false);
                join.Show(false);
                shown = n = 0;
            }

            Listen(plate, open =>
            {
                if (!rack.Revealing)
                {
                    Close();
                    return;
                }

                if (open || book.CurrentId != shown)
                {
                    Close();
                    if (!groups.TryGetValue(book.UnlockId, out var family) || family.Count == 0)
                        return;
                    n = Math.Min(pieces.Length, family.Count);
                    start = Time.unscaledTime;
                    shown = book.CurrentId;
                    Vector2 Local(TMP_Text value) => (Vector2)plate.InverseTransformPoint(value.transform.TransformPoint(value.rectTransform.rect.center));
                    var a = Local(title);
                    var b = Local(note);
                    float x = a.x - plate.rect.xMin, y = plate.rect.yMax - (a.y + b.y) * .5f;
                    float labels = Mathf.Clamp(note.GetPreferredValues(note.text).x + 11, 166, 343);
                    const float step = 74, space = 23;
                    float split = x + (n * step - labels) * .5f;
                    float center = split + space + labels * .5f;
                    foreach (var star in stars)
                        Set(star, false);
                    heading.Set(center, y - 18, labels, 36, 25, title.color, TextAlignmentOptions.Center);
                    caption.Set(center, y + 18, labels, 32, 21, note.color, TextAlignmentOptions.Center);
                    Place(join, split, y, 14, 84);
                    join.Show(true);
                    join.Play(.56f);
                    for (int i = 0; i < n; i++)
                    {
                        var image = pieces[i];
                        image.sprite = family[i].sprite;
                        image.material = !image.sprite.packed && image.sprite.texture.mipmapCount > 1 ? print : null;
                        Place(image, split - space - (n - i - .5f) * step, y, 64, 74);
                        Set(image, true);
                    }
                }

                for (int i = 0; i < n; i++)
                {
                    var im = pieces[i];
                    float u = Calm ? 1 : Part(Time.unscaledTime - start, i * .072f, .29f + i * .072f);
                    im.color = Fade(Color.white, .36f + .64f * Ease(u));
                    im.rectTransform.localScale = Vector3.one * (.82f + .18f * Ease(u) + .09f * Rise(u));
                }
            }, Close);
        }
    }
}

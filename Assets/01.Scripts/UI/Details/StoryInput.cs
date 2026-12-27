using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        internal BagStoryView CurrentStoryPage => dialogue;
    }

    public sealed partial class BagStoryView
    {
        internal bool WaitingForFirstAnswer => floor == 1 && Choosing && beat.options.Length == 2 && !SignalChoice;
    }
}

namespace GameLab.UI.Details
{
    // Soften only the outer edges of the existing input image and its underline.
    // Keep the Selectable tint, hit testing, text clipping, selection and caret in TMP.
    internal sealed class RosterInk : BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount != 4)
                return;
            UIVertex a = default, b = default;
            vh.PopulateUIVertex(ref a, 0);
            vh.PopulateUIVertex(ref b, 2);
            bool rule = b.position.y - a.position.y < 5;
            vh.Clear();
            const int segments = 28;
            var source = (Color)a.color;
            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float edge = Ease(Part(Mathf.Min(u, 1 - u), 0, rule ? .163f : .114f));
                var baseInk = Fade(source, edge);
                for (int j = 0; j < 2; j++)
                {
                    var v = a;
                    v.position = At(Mathf.Lerp(a.position.x, b.position.x, u), j == 0 ? a.position.y : b.position.y);
                    v.uv0 = new Vector4(Mathf.Lerp(a.uv0.x, b.uv0.x, u), j == 0 ? a.uv0.y : b.uv0.y, 0, 0);
                    v.color = rule || j == 0 ? baseInk : new Color(source.r + .045f, source.g + .027f, source.b + .013f, baseInk.a * .96f);
                    vh.AddVert(v);
                }

                if (i == 0)
                    continue;
                int ix = 2 * i;
                vh.AddTriangle(ix - 2, ix - 1, ix + 1);
                vh.AddTriangle(ix - 2, ix + 1, ix);
            }
        }
    }

    public sealed partial class UiDetails
    {
        static void Quill(Inlay g, float x, float y, int s, Color metal, float alpha, float slope = .56f, float scale = 1)
        {
            Vector2 P(float u, float v) => At(x + s * (u - v * slope) * scale, y + (u * slope + v) * scale);
            var mid = Fade(metal, alpha);
            var dark = Fade(Bronze, .79f * alpha);
            var pale = Fade(Pearl, .94f * alpha);
            g.Silk(P(-17, -.3f), P(-8, 2), P(13, -2), P(22, 1), metal, alpha, 1.14f);
            g.Quad(P(-9, .7f), P(0, 6.6f), P(14, 4), P(18, .6f), dark, pale, mid, dark);
            g.Quad(P(-9, .4f), P(1, -4.4f), P(10, -4.6f), P(18, .3f), dark, dark, mid, pale);
            g.Line(P(-11, .3f), P(21, .1f), 1.26f, pale, mid);
            for (int i = -2; i < 3; i++)
            {
                float along = i * 3.2f + 5;
                g.Line(P(along, .6f), P(along + 2.7f, 4.05f), .76f, dark, mid);
                g.Line(P(along, -.55f), P(along + 3.6f, -3.65f), .56f, pale, dark);
            }
        }

        void Signature(BagStoryView page)
        {
            var input = page.nameEntry;
            var field = input.transform;
            var hint = (TMP_Text)input.placeholder;
            var value = input.textComponent;
            var rule = Field<Image>(field, "Baseline");
            var area = input.textViewport;
            var sheet = (Image)input.targetGraphic;
            const float width = 592, height = 144, writingY = 25, ruleY = -15;
            const float edge = -180, space = 330;
            const TextAlignmentOptions anchor = TextAlignmentOptions.MidlineLeft;
            Place(input, 1406, 612, width, height);
            sheet.color = new Color32(21, 14, 17, 240);
            sheet.gameObject.AddComponent<RosterInk>();
            Center(area, edge + space * .5f, writingY, space, 71);
            foreach (var part in new[]
            {
                value,
                hint
            }

            )
            {
                var box = R(part);
                // TMP draws a Geometry-aligned caret at local y=0. Both rects have to
                // originate at mid-height or the upper half is clipped by the viewport.
                box.anchorMin = box.anchorMax = box.pivot = new Vector2(0, .5f);
                box.sizeDelta = area.sizeDelta;
                box.anchoredPosition = Vector2.zero;
                part.alignment = anchor;
                part.margin = Vector4.zero;
            }

            hint.text = "이름 입력";
            hint.fontSize = 30;
            input.caretWidth = 1;
            value.color = Pearl;
            rule.gameObject.AddComponent<RosterInk>();
            Center(rule, 0, ruleY, 529, 1.6f);
            var info = Text(field, "Default name", hint, 398, 40, 23.5f, Quiet, edge + 199, -42);
            info.alignment = anchor;
            info.text = "비워 두면 ‘모험가’";
            var length = Text(field, "Name length", page.autoLabel, 78, 40, 21, Quiet, 198, writingY);
            length.alignment = TextAlignmentOptions.MidlineRight;
            hint.margin = Vector4.zero;
            bool focus = false;
            var light = Accent(field, "Signature stroke", width, height, (g, t) =>
            {
                float pulse = focus ? Rise(t) : 0;
                Quill(g, -232, writingY - 3, 1, focus ? Honey : Amber, .96f, .88f, .93f);
                g.Divide(-199, writingY, 48, Amber, .65f);
                if (!focus)
                    return;
                g.Glow(0, ruleY, 230, 11, Honey, .068f);
                g.Glint(Mathf.Lerp(-207, 207, Ease(t)), ruleY, 106, pulse * .92f, Honey);
            });
            int last = -1;
            Listen(input, initial =>
            {
                if (initial || focus != input.isFocused)
                {
                    focus = input.isFocused;
                    rule.color = Fade(focus ? Honey : Amber, focus ? .96f : .61f);
                    hint.margin = focus ? new Vector4(9, 0, 0, 0) : Vector4.zero;
                    hint.color = Fade(Linen, focus ? .62f : .92f);
                    if (focus)
                        light.Play(.41f);
                    else
                        light.Finish();
                    light.SetVerticesDirty();
                }

                if (length && (initial || last != input.text.Length))
                {
                    last = input.text.Length;
                    length.text = last + " / " + input.characterLimit;
                    length.color = last == input.characterLimit ? Honey : Quiet;
                }
            }, () =>
            {
                light.Finish();
                focus = false;
            });
        }

        // These are the two answers that teach the player their chosen signal. The other
        // story choices share these controls, so restore the original contents when hidden.
        void NumberAnswers(BagStoryView page)
        {
            for (int i = 0; i < 2; i++)
                Response(page, i);
        }

        void Response(BagStoryView page, int index)
        {
            var button = page.choices[index];
            var view = R(button);
            var icon = Field<Image>(view, "Compass");
            var label = Field<TMP_Text>(view, "Label");
            var arrow = Field<TMP_Text>(view, "Arrow");
            var initial = label.color;
            var arrowInk = arrow.color;
            var end = R(arrow).anchoredPosition;
            float replyY = 0;
            var events = Watch(button);
            bool lit = false, down = false, placed = false;
            var key = Run.battlePanel.bag.keycap;
            var cap = Icon(view, "Answer key", key.sprite, 40, 35, -354, 0);
            cap.type = key.type;
            cap.pixelsPerUnitMultiplier = key.pixelsPerUnitMultiplier;
            cap.preserveAspect = false;
            var number = Text(cap.transform, "Shortcut", page.autoLabel, 33, 29, 20, Honey);
            number.text = (index + 1).ToString();
            Set(cap, false);
            var hint = Accent(view, "Answer motion", 78, 61, (g, t) =>
            {
                float shine = lit && !down ? Rise(t) : 0;
                if (lit)
                    g.Glow(0, 0, 36, 24, Amber, .07f + shine * .21f);
            }, -354, 0);
            hint.transform.SetAsFirstSibling();
            Set(hint, false);
            void Restore()
            {
                if (!placed)
                    return;
                placed = lit = down = false;
                Set(icon, true);
                Set(hint, false);
                Set(cap, false);
                label.color = initial;
                arrow.color = arrowInk;
                R(arrow).anchoredPosition = end;
                if (Mathf.Abs(view.anchoredPosition.y - (replyY + (index == 0 ? 5 : -5))) < .01f)
                {
                    var at = view.anchoredPosition;
                    at.y = replyY;
                    view.anchoredPosition = at;
                }
            }

            Listen(button, first =>
            {
                if (!page.WaitingForFirstAnswer)
                {
                    Restore();
                    return;
                }

                if (!placed)
                {
                    // BagStoryView assigns the original rect on every new question. Its slide owns x.
                    var p = view.anchoredPosition;
                    replyY = p.y;
                    p.y = replyY + (index == 0 ? 5 : -5);
                    view.anchoredPosition = p;
                    Set(icon, false);
                    Set(hint, true);
                    Set(cap, true);
                    placed = true;
                    first = true;
                }

                bool over = button.IsInteractable() && events.Hot;
                if (!first && lit == over && down == events.Held)
                    return;
                lit = over;
                down = events.Held;
                label.color = down ? Linen : lit ? Pearl : initial;
                arrow.color = lit ? Honey : arrowInk;
                R(arrow).anchoredPosition = end + Vector2.right * (lit && !down ? 3 : 0);
                {
                    cap.color = Fade(Color.white, lit ? 1 : .84f);
                    number.color = lit ? Pearl : Honey;
                }

                if (lit && !down)
                    hint.Play(.32f);
                else
                    hint.Finish();
                hint.SetVerticesDirty();
            }, Restore);
        }
    }
}

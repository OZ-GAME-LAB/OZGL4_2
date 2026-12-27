using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        internal AdventureRetire RetirePrompt => retire;
    }
}

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        // AdventureRetire moves the prompt from its prefab into popupLayer. Resolve
        // the original message there. No replacement modal, button or event handler.
        void FitRetirement()
        {
            WhenCreated(() => Run.RetirePrompt, window =>
            {
                TMP_Text message = null;
                foreach (var line in Root.popupLayer.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (line.transform.parent.name != "Confirm" || !line.name.StartsWith("모은 재봉실은", StringComparison.Ordinal))
                        continue;
                    message = line;
                    break;
                }

                if (!message)
                    return;
                var saved = new LabelLayout(message);
                var anchor = message.transform;
                const string normal = "모은 재봉실은 남지만\n이 모험은 이어서 할 수 없어요.";
                TextMeshProUGUI[] labels;
                RawImage icon = null;
                Inlay metal;
                Action arrange;
                // The prompt is inactive when it is bound. Derive gaps from rendered TMP
                // glyph bounds only after the actual font and fallback faces are active.
                (float l, float r) Ink(TMP_Text text)
                {
                    text.ForceMeshUpdate();
                    var chars = text.textInfo.characterInfo;
                    float first = float.MaxValue, last = float.MinValue;
                    for (int i = 0; i < text.textInfo.characterCount; i++)
                        if (chars[i].isVisible)
                        {
                            first = Mathf.Min(first, chars[i].bottomLeft.x);
                            last = Mathf.Max(last, chars[i].topRight.x);
                        }

                    float x = text == message ? 0 : text.rectTransform.anchoredPosition.x;
                    return first <= last ? (first + x, last + x) : (x - 76, x + 76);
                }

                var extra = Text(anchor, "Thread kept", message, 398, 42, 23.4f, Honey);
                labels = new[]
                {
                    extra
                };
                extra.text = "모은 재봉실은 그대로 남아요.";
                Center(extra, 22, -49, 434, 42);
                var spool = Field<RawImage>(Screen<ItemBrowser>().unlocks.confirmation.transform, "Spool");
                icon = Badge(anchor, "Kept thread", spool.texture, 39, 39, 0, -49);
                icon.uvRect = spool.uvRect;
                arrange = () =>
                {
                    var edge = Ink(extra);
                    // The UV cell has more room on the right-hand side of the thread.
                    float x = edge.l - 30;
                    float shift = -(x - 16 + edge.r) * .5f;
                    Center(icon, x + shift, -49, 39, 39);
                    Center(extra, extra.rectTransform.anchoredPosition.x + shift, -49, 434, 42);
                };
                metal = Accent(icon.transform, "Spool reflection", 42, 42, (m, t) =>
                {
                    float v = Part(t, .18f, .94f);
                    if (v <= 0 || v >= 1)
                        return;
                    float y = 12 - 23 * Ease(v);
                    m.Glint(-7, y, 9, Rise(v) * .8f, Honey);
                    m.Spark(-10, y, 3.7f, Rise(v) * .84f);
                });
                void Display(bool visible)
                {
                    foreach (var label in labels)
                        Set(label, visible);
                    if (icon)
                        Set(icon, visible);
                    metal.Show(visible);
                }

                bool visible = false;
                void Release()
                {
                    if (!visible)
                        return;
                    saved.Restore();
                    if (message.text == "이 모험은 이어서 할 수 없어요.")
                        message.text = normal;
                    visible = false;
                    Display(false);
                }

                Display(false);
                void Render(bool first)
                {
                    // Practice has a different warning. Its original wording, line breaks and
                    // layout must still be used if this very same instance is opened for practice.
                    if (message.text != normal)
                    {
                        if (visible && message.text.StartsWith("연습", StringComparison.Ordinal))
                            Release();
                        return;
                    }

                    Fit(message, 25.5f, 23);
                    message.color = Pearl;
                    message.text = "이 모험은 이어서 할 수 없어요.";
                    Center(message, 0, 12, 548, 43);
                    Display(true);
                    arrange();
                    visible = true;
                    metal.Play(.69f);
                }

                Listen(message, Render, Release);
                if (message.isActiveAndEnabled)
                    Render(true);
            });
        }
    }
}

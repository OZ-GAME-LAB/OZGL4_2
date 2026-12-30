using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;
using System.Linq;

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        // Align the existing report children. Their parent CanvasGroups keep the
        // original reveal, mastery panel, practice mode and navigation.
        internal sealed class RecordLayout
        {
            readonly RawImage[] images;
            readonly TMP_Text[] titles, values;
            readonly TMP_Text held;
            readonly LabelLayout heldLayout;
            readonly LabelLayout[] defaults;
            readonly Vector2[] iconPositions;
            bool arranged;
            internal RecordLayout(CanvasGroup block, TMP_Text balance, params TMP_Text[] entries)
            {
                held = balance;
                heldLayout = new LabelLayout(held);
                values = entries;
                images = block.GetComponentsInChildren<RawImage>(true).Where(t => t.transform.parent == block.transform && t.name == "ThreadIcons").OrderBy(t => t.rectTransform.anchoredPosition.x).ToArray();
                titles = block.GetComponentsInChildren<TMP_Text>(true).Where(t => !entries.Contains(t)).OrderBy(t => t.rectTransform.anchoredPosition.x).ToArray();
                defaults = titles.Concat(values).Select(t => new LabelLayout(t)).ToArray();
                iconPositions = images.Select(t => t.rectTransform.anchoredPosition).ToArray();
            }

            internal void AlignColumns(bool practice)
            {
                if (titles.Length != 3 || images.Length != 3)
                    return;
                if (practice)
                {
                    if (arranged)
                    {
                        foreach (var layout in defaults)
                            layout.Restore();
                        for (int i = 0; i < images.Length; i++)
                            images[i].rectTransform.anchoredPosition = iconPositions[i];
                        arranged = false;
                    }

                    return;
                }

                arranged = true;
                for (int i = 0; i < 3; i++)
                {
                    float column = 960 + 296 * (i - 1);
                    var title = titles[i];
                    var value = values[i];
                    var symbol = images[i];
                    float size = 54, space = 15;
                    Fit(title, 22, 18);
                    Fit(value, 29, 20);
                    title.alignment = TextAlignmentOptions.Left;
                    value.alignment = TextAlignmentOptions.Left;
                    float limit = 258 - size - space;
                    float number = Mathf.Min(limit, Mathf.Ceil(value.GetPreferredValues(value.text).x) + 2);
                    float width = Mathf.Max(number, Mathf.Ceil(title.GetPreferredValues(title.text).x) + 2);
                    float left = column - (size + space + width) * .5f;
                    float words = left + size + space + width * .5f;
                    Place(symbol, left + size * .5f, 442, size, size);
                    Place(title, words, 420, width, 39);
                    Place(value, words, 461, width, 48);
                }
            }

            internal void AlignBalance(long? atEntry, long total, long earned, bool pending)
            {
                heldLayout.Restore();
                if (pending || earned <= 0 || atEntry is not long before || total < before || total - before != earned)
                    return;
                string line = $"보유  <color=#DFCBAE>{before:N0}개</color>   →   <b>{total:N0}개</b>";
                Fit(held, 23, 17);
                if (held.GetPreferredValues(line).x * (17f / 23f) > 376)
                {
                    heldLayout.Restore();
                    return;
                }

                held.text = line;
                held.alignment = TextAlignmentOptions.Right;
                Place(held, 1152, 572, 376, 44);
            }
        }
    }
}

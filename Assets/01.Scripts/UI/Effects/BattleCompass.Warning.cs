using TMPro;
using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BattleCompass
    {
        BossWarning warning;
        bool detailing;
        float changedAt;

        const float ActionY = 148, ActionEdge = 163, ActionTail = 63;
        internal const float ActionReach = ActionEdge + ActionTail;
        int actionHits;

        // 같은 기술의 연타 수만 고치면 리본의 등장 동작과 글꼴 설정이 유지된다.
        internal void CountAction(string tag, string name, int count, int total)
        {
            if (!announcing || detailing || count == actionHits || !AvailableForForecast) return;
            actionHits = count;
            LabelAction(tag, $"{name}  {count} / {total}");
        }

        void LabelAction(string tag, string name)
        {
            caption.text = $"<size=20><color=#{flare:X6}><b>{tag}</b></color></size>" +
                $"<color=#B58557>  ·  </color><color=#FFF0CE>{name}</color>";
            caption.ForceMeshUpdate(true, true);
            // Fallback glyphs and different font sizes have different bearings.
            // Align the ink of the whole line, not the font's layout rectangle.
            var info = caption.textInfo;
            Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
            for (int i = 0; i < info.characterCount; i++)
            {
                ref var c = ref info.characterInfo[i];
                if (!c.isVisible) continue;
                low = Vector2.Min(low, c.bottomLeft);
                high = Vector2.Max(high, c.topRight);
            }
            float k = Min(1, (ActionEdge * 2 - 54) / Max(1, high.x - low.x));
            var mid = high.x > low.x ? (low + high) * .5f : Vector2.zero;
            caption.rectTransform.localScale = Vector3.one * k;
            caption.rectTransform.anchoredPosition = new Vector2(-mid.x * k, 540 - ActionY - mid.y * k);
        }

        // A single line below the turn banner names the action being played.
        // No forecast, progress gems, or instructions while input is locked.
        internal void ShowAction(string tag, string name, float age, float strength, bool quiet,
            TMP_Text spent, int limit, float snap)
        {
            if (!AvailableForForecast) return;
            var size = ((RectTransform)transform).rect.size;
            float fit = Min(size.x / 1920, size.y / 1080);
            if (fit <= 0) return;
            plate.anchoredPosition = new Vector2(0, size.y * .5f - 540 * fit);
            plate.localScale = Vector3.one * fit;
            const float y = ActionY, edge = ActionEdge;
            if (!announcing)
            {
                wasCounter = false;
                announcing = true;
                originalRich = caption.richText;
                (accent, flare) = tag switch
                {
                    "저지" or "반격" or "약화" => (0x247955, 0x94f5c1),
                    "소환" or "부화" => (0x894db3, 0xe8b9ff),
                    "보호" or "회복" => (0x267397, 0x9fe1ff),
                    _ => (0xb52e19, 0xff9365)
                };
                caption.richText = true;
                caption.fontSize = 27;
                caption.characterSpacing = .32f;
                actionHits = 0;
                LabelAction(tag, name);
            }
            visibility.alpha = quiet ? 1 : Smooth(0, .095f, age) * strength;
            float open = quiet ? 1 : Ease(0, .214f, age);
            float flash = quiet ? 0 : 1 - Smooth(.086f, .314f, age);
            float tip = edge - 18 * (1 - open);
            var brass = Ink(0xbb834c, .96f);
            var ivory = Ink(0xffe3ab, .96f);
            var hot = Ink(flare, .95f);
            Ribbon(y, tip + 52, 38, Ink(0x090409, .92f), Ink(0x08040e, 0));
            WarningBacking(tip, y, 25);
            Bloom(-71, y, 95, 22, Ink(accent, .34f + flash * .21f));
            for (int s = -1; s <= 1; s += 2)
            {
                for (int v = -1; v <= 1; v += 2)
                {
                    float z = y + 25 * v;
                    Stroke(new Vector2(0, z), new Vector2((tip - 23) * s, z), 1.65f, brass, ivory);
                    Stroke(new Vector2((tip - 23) * s, z), new Vector2(tip * s, y + 7 * v), 1.44f, ivory, brass);
                    Stroke(new Vector2((tip - 26) * s, z - 4 * v), new Vector2(0, z - 4 * v),
                        1, Ink(flare, .49f), Ink(accent, 0));
                }
                Stroke(new Vector2(tip * s, y), new Vector2((tip + ActionTail) * s, y), 1.39f, brass, Ink(accent, 0));
                Gem(s * tip, y, 6, 10, ivory, brass);
                Gem(s * tip, y, 4, 7, Ink(accent), hot);
                if (flash > .01f) Glint(s * tip, y, .63f * flash, flash, flare);
            }
            if (spent) Gauge(spent, limit, 0, snap, snap, quiet, true);
            Submit(0);
            Submit(1);
            Submit(2);
        }

        internal void ShowWarning(BossWarning value, float elapsed)
        {
            if (!announcing) return;
            if (!detailing) caption.OnPreRenderText += AlignWarning;
            detailing = true;
            warning = value;
            changedAt = elapsed;
            accent = value.Dark;
            flare = value.Light;
            caption.characterSpacing = 0;
            caption.fontSize = 27;
            string forecast = value.Risk < 0 ? "행동 미공개" :
                value.Risk > 0 ? $"{value.RiskLabel} <color=#FFAA82>{value.Risk}</color>" : value.Status;
            caption.text = $"<size=18.5><color=#{flare:X6}><b>{value.Tag}</b></color></size> " +
                $"<color=#FFF3D7>{value.Title}</color> <size=18.5><color=#F6DDBC>{forecast}</color></size>\n" +
                $"<size=20><color=#FAE7C8>{value.Response}</color></size>";
            caption.ForceMeshUpdate(true, true);
        }

        // Keep the name and the response on the same axis as the progress gems,
        // independent of the tag, the number of digits and the fallback font.
        void AlignWarning(TMP_TextInfo text)
        {
            if (!detailing || text.lineCount != 2) return;
            int name = warning.Tag.Length + 1;
            int amount = name + warning.Title.Length + 1;
            int hint = text.lineInfo[1].firstCharacterIndex;
            Place(0, name, -163, 17, 98);
            Place(name, amount, 0, 17, 181);
            Place(amount, hint, 163, 17, 104);
            Place(hint, text.characterCount, 0, -17, 410);

            void Place(int from, int to, float x, float y, float width)
            {
                Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
                for (int i = from; i < to; i++)
                {
                    ref var c = ref text.characterInfo[i];
                    if (!c.isVisible) continue;
                    min = Vector2.Min(min, c.bottomLeft);
                    max = Vector2.Max(max, c.topRight);
                }
                if (max.x <= min.x) return;
                Vector3 centre = (min + max) * .5f;
                float scale = Min(1, width / (max.x - min.x));
                var at = new Vector3(x, y);
                for (int i = from; i < to; i++)
                {
                    ref var c = ref text.characterInfo[i];
                    if (!c.isVisible) continue;
                    var vertices = text.meshInfo[c.materialReferenceIndex].vertices;
                    for (int j = c.vertexIndex; j < c.vertexIndex + 4; j++)
                        vertices[j] = (vertices[j] - centre) * scale + at;
                }
            }
        }

        void WarningFrame(float clock, bool quiet)
        {
            float t = quiet ? 2 : clock;
            float arrival = Ease(0, .34f, t);
            float flash = quiet ? 0 : (1 - Smooth(.06f, .45f, t - changedAt)) * Smooth(0, .077f, t - changedAt);
            float settle = Smooth(2.07f, 2.54f, t);
            float y = 205 - 9 * settle - 7 * (1 - arrival);
            float edge = 251 - 7 * settle;
            float tall = 50 - 4 * settle;
            float k = 1 - .024f * settle;
            caption.rectTransform.localScale = Vector3.one * k;
            caption.rectTransform.anchoredPosition = new Vector2(0, 540 - y);
            visibility.alpha = quiet ? 1 : Smooth(0, .117f, clock);

            // A linen-dark panel behind the type, with a short travelling reflection along the bevel.
            var pale = Ink(0xffe2aa, .94f);
            var bright = Ink(flare, .99f);
            var bronze = Ink(0xac703e, .98f);
            float tip = (edge - 4) * Lerp(.92f, 1, arrival);
            Ribbon(y, edge + 80, tall + 18, Ink(0x050406, .93f), Ink(0x100610, 0));
            WarningBacking(tip - 4, y, tall);
            Bloom(-163, y - 17, 73, 21, Ink(accent, .37f + .18f * flash));
            Bloom(0, y - tall, 171, 34, Ink(accent, .32f + .20f * flash));
            Bloom(0, y + tall, 178, 12, Ink(accent, .14f + .2f * flash));
            for (int s = -1; s <= 1; s += 2)
            {
                float cap = tip - 14;
                Stroke(new Vector2(0, y), new Vector2(212 * s, y), 1, Ink(0xd8b078, .32f), Ink(0xd8b078, 0));
                Gem(98 * s, y - 17, 2.1f, 3.4f, Ink(0xffddb0, .8f), Ink(0x9e6238, .5f));
                for (int j = -1; j <= 1; j += 2)
                {
                    float z = y + tall * j;
                    Stroke(new Vector2(0, z), new Vector2((cap - 13) * s, z), 2, pale, bronze);
                    Stroke(new Vector2(0, z - 4 * j), new Vector2((cap - 18) * s, z - 4 * j),
                        .85f, Ink(0xd79f58, .12f), Ink(0xd79f58, .81f));
                    Rule((cap - 13) * s, z, (cap + 10) * s, z - j * 18, 1.93f, bronze);
                    Rule((cap - 17) * s, z - j * 4, (cap + 1) * s, z - j * 19, 1.15f, pale);
                    Rule((cap + 10) * s, z - j * 18, (cap + 10) * s, y + j * 13, 1.6f, bronze);
                    float glint = (cap - 16) * (1 - (1 - arrival) * .36f);
                    Glint(s * glint, z, .69f * flash, flash, flare);
                }
                Gem(s * (cap + 10), y, 6.6f, 12, bronze, pale);
                Gem(s * (cap + 10), y, 4.4f, 8.7f, Ink(accent), bright);
                Glint(s * (cap + 10), y, .65f * flash, flash, flare);
            }

            float medallion = y - tall - 21 + 4 * (1 - arrival);
            for (int s = -1; s <= 1; s += 2)
            {
                Stroke(new Vector2(s * 20, medallion + 9), new Vector2(s * 48, y - tall), 1.6f, pale, bronze);
                Gem(s * 48, y - tall, 3.4f, 2.9f, pale, bronze);
            }
            DrawWarningSeal(0, medallion, arrival, pale, bronze, bright);
            float lineY = y + tall;
            for (int i = 0; i < warning.Goal; ++i)
            {
                float p = 16 * (i - (warning.Goal - 1) * .5f);
                Gem(p, lineY, 7.67f, 7.72f, pale, bronze);
                Gem(p, lineY, 6.26f, 6.26f, Ink(0x130c12), Ink(0x37201a));
                if (i >= warning.Count) continue;
                Gem(p, lineY, 4.53f, 4.56f, pale, Ink(0x80ecbd));
                Bloom(p, lineY, 15, 15, Ink(0x71e5b9, .24f + flash * .48f));
            }
            Submit(0);
            Submit(1);
            Glint(16, medallion - 18, .78f * flash, flash, flare);
        }

        // Keep the cut corners translucent without letting the stage shine
        // through the last few characters on either side of the plate.
        void WarningBacking(float width, float y, float height)
        {
            var edge = Ink(0x26181c, .93f);
            var middle = Ink(0x100d12, .94f);
            int start = Vertex(new Vector2(23 - width, y - height), edge);
            Vertex(new Vector2(width - 23, y - height), edge);
            Vertex(new Vector2(-width, y - height + 18), middle);
            Vertex(new Vector2(width, y - height + 18), middle);
            Vertex(new Vector2(-width, y + height - 18), middle);
            Vertex(new Vector2(width, y + height - 18), middle);
            Vertex(new Vector2(23 - width, y + height), edge);
            Vertex(new Vector2(width - 23, y + height), edge);
            Quad(start);
            Quad(start + 2);
            Quad(start + 4);
        }

        void DrawWarningSeal(float x, float y, float arrival, Color pale, Color bronze, Color bright)
        {
            const float radius = 25;
            Bloom(x, y, 43, 41, Ink(accent, .52f));
            Arc(x, y, radius * .5f, 0, Tau, radius, Ink(0x120e13, .96f), 56, 0);
            Arc(x, y, radius, 0, Tau, 3.5f, Ink(0x915533), 60, 0);
            Arc(x, y, radius + 1, -2.96f, 3.92f, 1.73f, pale, 44);
            Arc(x, y, radius - 3, 0, Tau, .85f, Ink(flare, .77f), 54, 0);
            Bloom(x, y, radius - 3, radius - 3, Ink(accent, .7f));
            for (int i = 0; i != 4; ++i)
            {
                float a = .25f * Tau * i;
                Arc(x, y, radius + 4, a + .17f + (1 - arrival) * 1.3f, 1.22f, 1.38f, bright, 13);
                var p = Polar(x, y, radius, a);
                Gem(p.x, p.y, 3.2f, 4.5f, pale, bronze);
            }
            if (warning.Done)
            {
                Rule(x - 14, y, x - 3, y + 10, 4.8f, bright);
                Rule(x - 4, y + 10, x + 15, y - 12, 4.8f, pale);
            }
            else Seal(warning.Mark, x, y, pale, bright);
        }
    }
}

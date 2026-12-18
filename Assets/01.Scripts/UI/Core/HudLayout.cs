using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    internal static class HudLayout
    {
        // FHD 원화 기준. 수치가 바뀌어도 아이콘과 테두리 여백 유지
        const float Inset = 46.8f;
        const float EnemyScale = .8f;
        // static void Line(TMP_Text text, float x, float centerY, float width, float size,
        internal static void Line(TMP_Text text, float x, float centerY, float width, float size,
            TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft, float min = 0)
        {
            UiWidget.Place(text.rectTransform, new Rect(x, centerY - 18, width, 36));
            text.alignment = align;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.enableAutoSizing = min > 0;
            text.fontSize = text.fontSizeMax = size;
            text.fontSizeMin = min > 0 ? min : size;
        }

        public static void Header(TMP_Text[] t)
        {
            const float xpEdge = 484.8f;
            Line(t[0], 117, 30, 78, 24);
            Line(t[1], 205, 30, 78, 20.4f);
            Line(t[2], 152, 66, 160, 22);
            Line(t[3], xpEdge - 144, 66, 144, 24, TextAlignmentOptions.MidlineRight, 20);
            Line(t[4], xpEdge - 120, 30, 120, 20.4f, TextAlignmentOptions.MidlineRight);
            Line(t[5], 588, 54, 94, 25.2f, min: 18);
        }

        public static void Traveller(TMP_Text[] t)
        {
            Line(t[0], 140, 20, 82, 25.2f, min: 19.2f);
            Line(t[1], 230, 20, 84, 18);
            Line(t[2], 174, 60, 58, 25.2f, TextAlignmentOptions.MidlineRight, 21);
            Line(t[3], 242, 60, 94, 18);
            Line(t[4], 439, 60, 54, 22.8f, min: 18);
        }

        public static void Enemy(UiWidget plate)
        {
            var data = plate?.EnemyLayout;
            if(data == null) return;
            // 명패의 배경과 글자, 클릭 영역을 한 비율로 유지
            plate.anchor.localScale = new Vector3(EnemyScale, EnemyScale, 1);

            // 상태와 행동 순서가 없는 명패도 같은 태그로 배치
            var labels = data.labels;
            int intent = -1, amount = -1, name = -1, health = -1;
            bool ranked = false;
            for(int i = 0; i < labels.Length; i++){
                switch(labels[i].tag){
                    case "intent": intent = i; break;
                    case "move-rank": ranked = true; break;
                    case "b" when name < 0: amount = i; break;
                    case "foe-label": name = i; break;
                    case "small": health = i; break;
                }
            }
            if(intent < 0 || name < 0 || health < 0) return;
            var t = plate.texts;
            float width = data.rect.width;
            float middle = width * .5f;
            float actionY = labels[intent].rect.center.y - data.rect.y;
            float nameY = data.rect.height - (ranked ? 36 : 41);
            bool showAmount = amount >= 0 && !string.IsNullOrWhiteSpace(t[amount].text);
            if(ranked){
                Line(t[intent], middle - 3.6f, actionY, showAmount ? 44 : 78, 19.2f, TextAlignmentOptions.Midline, 14.4f);
                if(showAmount) Line(t[amount], middle + 43.4f, actionY, 33, 21.6f, TextAlignmentOptions.Midline, 15);
            }
            else if(showAmount){
                Line(t[intent], middle - 36, actionY, 72, 21.6f, TextAlignmentOptions.Midline, 16.8f);
                Line(t[amount], middle + 41, actionY, 40, 22.8f, TextAlignmentOptions.Midline, 18);
            }
            float hpWidth = ranked ? 79 : 112;
            Line(t[name], 18, nameY, width - hpWidth - 43, ranked ? 17.4f : 21.6f, min: 14.4f);
            Line(t[health], width - 18 - hpWidth, nameY, hpWidth, ranked ? 16.8f : 19.2f, TextAlignmentOptions.MidlineRight, 14);
        }

        public static void Forecast(UiWidget w, Image shield, bool withCost)
        {
            var t = w.texts;
            float width = w.anchor.rect.width;
            float row = w.anchor.rect.height * .5f;
            float title = row - (withCost ? 33.6f : 16.8f);
            if(shield) UiWidget.Place(shield.rectTransform, new Rect(Inset - 1, title - 14.5f, 28, 29));
            Line(t[0], Inset + 34, title, 178, 19.2f);
            float edge = width - Inset;
            Line(t[1], edge - 148, title, 56, 24, TextAlignmentOptions.MidlineRight, 19);
            Line(t[2], edge - 85, title, 22, 20.4f, TextAlignmentOptions.Midline);
            Line(t[3], edge - 56, title, 56, 24, TextAlignmentOptions.MidlineLeft, 19);
            Line(t[4], Inset, title + 33.6f, width - 2 * Inset, 19.2f, min: 16.8f);
            if(withCost) Line(t[5], Inset, title + 67.2f, width - 2 * Inset, 19.2f, min: 16);
        }

        public static void Description(TMP_Text t, float width, bool heading)
        {
            Line(t, Inset, heading ? 31.2f : 64.8f, width - 2 * Inset,
                heading ? 22.8f : 19.2f, min: 16);
        }
    }
}

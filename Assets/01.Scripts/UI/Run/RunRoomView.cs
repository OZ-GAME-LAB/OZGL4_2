using System;
using UnityEngine;

namespace GameLab.UI
{
    // 진행 상태를 보관하지 않고 현재 패널에 전달받은 값만 표시한다.
    internal static class RunRoomView
    {
        internal static TMPro.TMP_Text Rest(UiPanel page, int hp, int maxHp, int amount, int attempts)
        {
            SetLabels(page, "panel_j-stats_0", "현재 체력", $"{hp} / {maxHp}",
                "회복량", "+" + amount, "휴식 후", (hp + amount).ToString());
            page.GetComponentInChildren<RestGauge>(true).Display(hp, amount, maxHp);
            var choice = page.Find("control_j-btn_0").anchor;
            var count = choice.Find("Panel/Action").GetComponent<TMPro.TMP_Text>();
            count.text = $"<link=enchant>{attempts}회</link>";
            Button(page, 0, "마력 부여", "go:forge");
            Button(page, 1, amount > 0 ? "휴식하기" : "휴식처 나가기", "rest");
            return count;
        }

        // 제목과 중심선을 맞춘다. 돌아갈 곳은 각 화면의 기존 명령이 결정한다.
        internal static void ReturnLink(UiWidget link)
        {
            const float width = 144, height = 58;
            var face = new Rect(0, 0, width, height);
            UiWidget.Place(link.anchor, new Rect(424, 144 - height * .5f, width, height));
            link.anchor.SetAsLastSibling();
            if (link.graphic && link.graphic.rectTransform != link.anchor)
                UiWidget.Place(link.graphic.rectTransform, face);
            var label = link.texts[0];
            label.text = "뒤로";
            label.fontSize = 22;
            label.alignment = TMPro.TextAlignmentOptions.Midline;
            label.enableAutoSizing = false;
            label.margin = Vector4.zero;
            UiWidget.Place(label.rectTransform, face);
            if (link.control.TryGetComponent<ButtonFinish>(out var finish))
                finish.Present(new UiWidgetState { skin = "secondary" });
        }

        internal static void SetLabels(UiPanel page, string key, params string[] values)
        {
            var widget = page.Find(key);
            if (widget == null) return;
            for (int i = 0; i < Math.Min(widget.texts.Length, values.Length); i++)
                if (values[i] != null) widget.texts[i].text = values[i];
        }

        internal static void Button(UiPanel page, int index, string text, string command, bool enabled = true)
        {
            var widget = page.Find("control_j-btn_" + index);
            widget.texts[0].text = text;
            widget.control.command = command;
            ButtonFinish.SetAvailable(widget.control.button, enabled);
        }
    }
}

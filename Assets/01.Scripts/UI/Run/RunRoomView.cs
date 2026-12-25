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

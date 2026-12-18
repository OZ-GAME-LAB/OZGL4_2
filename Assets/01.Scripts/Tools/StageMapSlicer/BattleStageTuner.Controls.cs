#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.Tools.StageMapSlicer
{
    public sealed partial class BattleStageTuner
    {
        RectTransform window;
        TMP_Text status;
        readonly List<Action> sync = new();
        static readonly Color Gold = new Color32(227, 184, 115, 255);
        static readonly Color Paper = new Color32(245, 233, 211, 255);
        static readonly Color Rule = new Color32(119, 92, 65, 255);

        RectTransform Box(Transform parent, string id, float x, float y, float w, float h)
        {
            var r = (RectTransform)new GameObject(id, typeof(RectTransform)).transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = Vector2.up;
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
            return r;
        }

        Image Panel(Transform parent, string id, float x, float y, float w, float h, Color color)
        {
            var image = Box(parent, id, x, y, w, h).gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        TMP_Text Text(Transform parent, string label, float x, float y, float width, float h,
            float size, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            var text = Box(parent, label, x, y, width, h).gameObject.AddComponent<TextMeshProUGUI>();
            text.raycastTarget = false;
            text.font = hud.panel.style.typography.body;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = color;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.text = label;
            return text;
        }

        void ActionButton(Transform parent, string label, float x, float y, float w, float h,
            Action action, bool primary = false)
        {
            var back = Panel(parent, label, x, y, w, h,
                primary ? new Color32(139, 79, 32, 255) : new Color32(62, 47, 46, 255));
            var button = back.gameObject.AddComponent<Button>();
            button.targetGraphic = back;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.45f, 1.4f, 1.3f);
            colors.pressedColor = new Color(.72f, .72f, .72f);
            colors.fadeDuration = .065f;
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => action());
            Text(back.transform, label, 0, 0, w, h, 18, Paper, TextAlignmentOptions.Midline);
        }

        void Row(int y, string title, float min, float max, float step, string unit,
            Func<Frame, float> read, Func<Frame, float, Frame> change)
        {
            var row = Box(window, title, 24, y, 436, 40);
            Text(row, title, 0, 0, 98, 40, 18, Paper);
            var pad = Panel(row, "조절", 134, 0, 172, 40, Color.clear);
            var track = Panel(pad.transform, "범위", 7, 18, 158, 4, Rule);
            var grip = Panel(track.transform, "손잡이", 0, 0, 12, 18, Gold).rectTransform;
            grip.pivot = Vector2.one * .5f;
            grip.anchoredPosition = Vector2.zero;
            grip.sizeDelta = new Vector2(12, 14);
            var slider = pad.gameObject.AddComponent<Slider>();
            slider.targetGraphic = grip.GetComponent<Image>();
            slider.handleRect = grip;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            slider.minValue = min;
            slider.maxValue = max;
            var amount = Text(row, "", 345, 0, 91, 40, 17, Gold, TextAlignmentOptions.MidlineRight);
            void Refresh()
            {
                float value = read(current);
                slider.SetValueWithoutNotify(value);
                amount.text = value.ToString(step < .1f ? "0.00" : "0.0") + unit;
            }
            sync.Add(Refresh);
            void Adjust(float raw)
            {
                float v = Mathf.Clamp(Mathf.Round(raw / step) * step, min, max);
                if (Mathf.Approximately(v, read(current))) return;
                SetFrame(change(current, v));
                Refresh();
                status.text = "조정 중";
            }
            slider.onValueChanged.AddListener(Adjust);
            ActionButton(row, "-", 100, 5, 30, 30, () => Adjust(read(current) - step));
            ActionButton(row, "+", 310, 5, 30, 30, () => Adjust(read(current) + step));
            Refresh();
        }

        void CreateWindow()
        {
            window = Panel(hud.transform, "전투 구도", 100, 158, 484, 732, Rule).rectTransform;
            Panel(window, "배경", 1, 1, 482, 730, new Color32(26, 21, 25, 255));
            Text(window, "전투 구도", 24, 14, 154, 38, 24, Paper);
            status = Text(window, EditorPrefs.HasKey(key) ? "저장한 구도" : "기본 구도", 185, 14, 139, 38, 16, Gold,
                TextAlignmentOptions.MidlineRight);
            ActionButton(window, "닫기   F3", 346, 15, 114, 36, () => window.gameObject.SetActive(false));
            Panel(window, "구분선", 24, 65, 436, 1, Rule);
            Text(window, "카메라", 24, 75, 120, 28, 19, Gold);
            Row(108, "기울기", 12, 72, .1f, "°", f => f.pitch, (f, v) => { f.pitch = v; return f; });
            Row(148, "좌우 회전", -180, 180, .5f, "°", f => f.yaw, (f, v) => { f.yaw = v; return f; });
            Row(188, "높이 보정", -4, 6, .05f, " m", f => f.rise, (f, v) => { f.rise = v; return f; });
            Row(228, "거리", 8, 36, .1f, " m", f => f.range, (f, v) => { f.range = v; return f; });
            Row(268, "좌우 이동", -6, 6, .05f, " m", f => f.pan, (f, v) => { f.pan = v; return f; });
            Row(308, "화각", 15, 65, .5f, "°", f => f.fov, (f, v) => { f.fov = v; return f; });
            Panel(window, "구분선", 24, 359, 436, 1, Rule);
            Text(window, "맵", 24, 370, 120, 28, 19, Gold);
            Row(402, "좌우   X", -20, 20, .05f, " m", f => f.shift.x, (f, v) => { f.shift.x = v; return f; });
            Row(442, "높이   Y", -5, 5, .05f, " m", f => f.shift.y, (f, v) => { f.shift.y = v; return f; });
            Row(482, "앞뒤   Z", -20, 20, .05f, " m", f => f.shift.z, (f, v) => { f.shift.z = v; return f; });
            Row(522, "배율", .6f, 2f, .01f, "배", f => f.scale, (f, v) => { f.scale = v; return f; });
            Panel(window, "구분선", 24, 573, 436, 1, Rule);
            void Restore(Frame frame, string message)
            {
                SetFrame(frame);
                foreach (var refresh in sync) refresh();
                status.text = message;
            }
            ActionButton(window, "기본값", 24, 589, 104, 44, () => Restore(initial, "기본 구도"));
            ActionButton(window, "불러오기", 138, 589, 130, 44, () => Restore(saved, "불러옴"));
            ActionButton(window, "이 PC에 저장", 278, 589, 182, 44, () =>
            {
                saved = current;
                EditorPrefs.SetString(key, JsonUtility.ToJson(saved));
                status.text = "저장 완료";
            }, true);
            int count = director.stages.PreviewCount;
            ActionButton(window, "이전 맵", 24, 640, 104, 40, () => director.Preview((index + count - 1) % count));
            mapLabel = Text(window, $"Stage {index+1:00}", 129, 640, 226, 40, 18, Gold, TextAlignmentOptions.Midline);
            ActionButton(window, "다음 맵", 356, 640, 104, 40, () => director.Preview((index + 1) % count));
            Text(window, "구도는 맵마다 따로 저장돼요. 전투 진행은 그대로예요.", 24, 688, 436, 30,
                15, new Color32(198, 179, 159, 255), TextAlignmentOptions.Midline);
        }
    }
}
#endif

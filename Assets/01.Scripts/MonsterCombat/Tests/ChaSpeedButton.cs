using UnityEngine;
using UnityEngine.UI;

namespace OZGL4.Monsters
{
    // CHA 복제씬 전용. 전투 시간과 다른 캐릭터의 재생 속도는 그대로 둔다.
    [DisallowMultipleComponent, RequireComponent(typeof(ChaTierView))]
    public sealed class ChaSpeedButton : MonoBehaviour
    {
        ChaTierView view;
        Canvas overlay;
        Image background;
        Text label;
        Font font;
        bool fast;

        void Awake()
        {
            view = GetComponent<ChaTierView>();
            var root = new GameObject("CHA Speed Overlay", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            overlay = root.GetComponent<Canvas>();
            overlay.renderMode = RenderMode.ScreenSpaceOverlay;
            overlay.sortingOrder = 300;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = .65f;

            var control = new GameObject("Monster Speed", typeof(RectTransform), typeof(Image), typeof(Button));
            background = control.GetComponent<Image>();
            var rect = background.rectTransform;
            rect.SetParent(root.transform, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-20, -16);
            rect.sizeDelta = new Vector2(108, 44);
            var button = control.GetComponent<Button>();
            button.targetGraphic = background;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => SelectSpeed(!fast));

            label = new GameObject("Speed Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.rectTransform.SetParent(rect, false);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.sizeDelta = Vector2.zero;
            label.raycastTarget = false;
            label.alignment = TextAnchor.MiddleCenter;
            font = Font.CreateDynamicFontFromOSFont("Malgun Gothic", 22);
            label.font = font ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 22;
            label.fontStyle = FontStyle.Bold;
            label.color = new Color32(16, 25, 36, 255);
            SelectSpeed(false);
        }

        void SelectSpeed(bool doubleSpeed)
        {
            fast = doubleSpeed;
            view.SetPlaybackSpeed(fast ? 2f : 1f);
            background.color = fast ? new Color32(255, 200, 126, 255) : new Color32(156, 243, 205, 255);
            label.text = font ? (fast ? "▶▶ x2" : "▶ x1") : (fast ? ">> x2" : "> x1");
        }

        void OnEnable() => overlay.gameObject.SetActive(true);
        void OnDisable()
        {
            if (overlay) overlay.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (font) Destroy(font);
            if (overlay) Destroy(overlay.gameObject);
        }
    }
}

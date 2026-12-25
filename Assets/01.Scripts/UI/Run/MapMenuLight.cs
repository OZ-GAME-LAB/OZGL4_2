using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 지도 메뉴만 금빛을 올린다. 클릭과 버튼 전체의 움직임은 기존 UiControl이 처리한다.
    [RequireComponent(typeof(UiControl)), DisallowMultipleComponent]
    public sealed class MapMenuLight : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        public RectTransform icon;
        public RawImage glow, glint;
        public HudTrim rule;

        UiRoot root;
        Button button;
        bool over, focused, held, reduced;
        float hover, press, sweep = 1, pulse = 1;

        void Awake()
        {
            button = GetComponent<Button>();
            root = GetComponentInParent<UiRoot>();
        }

        public void OnPointerEnter(PointerEventData e)
        {
            if (!over && !focused) sweep = 0;
            over = true;
        }

        public void OnPointerExit(PointerEventData e) => over = held = false;

        public void OnSelect(BaseEventData e)
        {
            focused = e is not PointerEventData;
            if (focused && !over) sweep = 0;
        }

        public void OnDeselect(BaseEventData e) => focused = held = false;

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || !button.IsInteractable() ||
                root && root.IsBlocked) return;
            // 화면을 바로 여는 메뉴라 눌리는 순간부터 반응한다.
            held = true;
            pulse = 0;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) held = false;
        }

        void OnDisable()
        {
            over = held = focused = false;
            hover = press = 0;
            sweep = pulse = 1;
            if (icon && glow && glint && rule) Paint(false);
        }

        void LateUpdate()
        {
            bool active = button.IsInteractable();
            bool hot = active && (over || focused || held);
            bool quiet = root && root.reduceMotion;
            float target = hot ? 1 : 0, down = held && active ? 1 : 0;
            if (reduced == quiet && hover == target && press == down && sweep == 1 && pulse == 1) return;
            reduced = quiet;
            float dt = Time.unscaledDeltaTime;
            hover = quiet ? target : Mathf.MoveTowards(hover, target, dt / .14f);
            press = quiet ? down : Mathf.MoveTowards(press, down, dt / (held ? .055f : .115f));
            sweep = quiet || !hot ? 1 : Mathf.Min(1, sweep + dt / .34f);
            pulse = quiet || !active ? 1 : Mathf.Min(1, pulse + dt / .21f);
            Paint(quiet);
        }

        static void Fade(Graphic graphic, float alpha)
        {
            var ink = graphic.color;
            ink.a = alpha;
            graphic.color = ink;
        }

        void Paint(bool quiet)
        {
            float t = Mathf.SmoothStep(0, 1, hover);
            float flash = (1 - pulse) * (1 - pulse);
            float scale = quiet ? 1 : 1 + .085f * t - .145f * press;
            icon.localScale = new Vector3(scale, scale, 1);
            Fade(glow, .36f * t + .14f * press + .45f * flash);
            Fade(rule, .86f * t + .14f * press);
            rule.rectTransform.localScale = new Vector3(quiet ? 1 : .22f + .78f * t - .16f * press, 1, 1);

            float shine = sweep < 1 ? Mathf.Sin(Mathf.PI * sweep) * t : 0;
            Fade(glint, Mathf.Max(shine, flash));
            var point = rule.rectTransform.anchoredPosition;
            point.x += flash > 0 ? 0 : Mathf.Lerp(-29, 29, sweep);
            glint.rectTransform.anchoredPosition = point;
        }
    }
}

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameLab.UI
{
    [RequireComponent(typeof(Button)), DisallowMultipleComponent]
    public sealed class ButtonFinish : UIBehaviour
    {
        public ButtonPalette palette;
        public ButtonArt art;
        public Image frame, trim;
        public RectTransform centeredLabel;
        public bool tabSelected;
        Button button;
        ButtonArt? pageArt;
        ButtonArt Current => pageArt ?? art;
        bool allowed;

        protected override void Awake()
        {
            base.Awake();
            if(!TryGetComponent<UiControl>(out _))
                GetComponent<Button>().onClick.AddListener(PlayClick);
        }

        void PlayClick()
        {
            var root=GetComponentInParent<UiRoot>(true);
            if(root)root.PlayButton();
        }

        protected override void OnEnable()
        {
            button = GetComponent<Button>();
            Refresh();
        }

        // The same widget can be a choice, a result action or the selected tab on another page.
        public void Present(UiWidgetState state)
        {
            // Panel data is applied while its hierarchy can still be inactive.
            pageArt = state.skin switch
            {
                "action" => ButtonArt.Action,
                "secondary" => ButtonArt.Secondary,
                "danger" => ButtonArt.Danger,
                _ => null
            };
            if (art == ButtonArt.Tab) tabSelected = state.sprite;
            Refresh();
        }

        protected override void OnRectTransformDimensionsChange()
        {
            if (button && isActiveAndEnabled) Refresh();
        }

        protected override void OnCanvasGroupChanged()
        {
            if (button && allowed != button.IsInteractable()) Refresh();
        }

        public void UpdateAvailability(bool interactive)
        {
            if (interactive != allowed) Refresh();
        }

        public static void SetAvailable(Button target, bool value)
        {
            if (target.interactable == value) return;
            target.interactable = value;
            if (target.TryGetComponent<ButtonFinish>(out var finish)) finish.Refresh();
        }

        public void Refresh()
        {
            if (!enabled || !palette) return;
            if (!button) button = GetComponent<Button>();
            allowed = button.IsInteractable();
            var current = Current;
            var area = (RectTransform)transform;
            var size = area.rect.size;
            if (size.x <= 0 || size.y <= 0) return;

            if (trim)
            {
                bool visible = current == art && (art != ButtonArt.Tab || !tabSelected);
                trim.enabled = visible;
                var edge = art == ButtonArt.Tab ? ButtonArt.Link : art;
                trim.sprite = palette.Fit(edge, trim.rectTransform.rect.size);
                if (art == ButtonArt.Event && visible)
                {
                    frame.type = Image.Type.Filled;
                    frame.fillMethod = Image.FillMethod.Vertical;
                    frame.fillOrigin = (int)Image.OriginVertical.Top;
                    frame.fillAmount = .913f;
                }
                if (art != ButtonArt.Tab && current == art) return;
            }

            if (!frame) return;
            if (current == ButtonArt.Tab && !tabSelected)
            {
                frame.enabled = false;
                return;
            }
            if (area != frame.rectTransform && frame.rectTransform.parent == area && current != ButtonArt.Tab)
            {
                var rect = frame.rectTransform;
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, size.x);
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size.y);
                rect.position = area.TransformPoint(area.rect.center);
            }
            if (centeredLabel) centeredLabel.position = area.TransformPoint(area.rect.center);
            bool mute = !allowed && current is ButtonArt.Action or ButtonArt.Secondary or ButtonArt.Danger;
            var frameSize = frame.rectTransform.rect.size;
            var muted = mute ? palette.Fit(ButtonArt.Muted, frameSize) : null;
            frame.sprite = muted ? muted : palette.Fit(current, frameSize);
            frame.type = frame.sprite && frame.sprite.border != Vector4.zero
                ? Image.Type.Sliced : Image.Type.Simple;
            ButtonSurface.Fit(frame);
            frame.preserveAspect = false;
            frame.enabled = true;
        }
    }
}

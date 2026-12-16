using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameLab.UI
{
    // One non-interactive marker follows the current selection, including reusable grid cells.
    [RequireComponent(typeof(UiRoot)), DisallowMultipleComponent]
    public sealed class KeyboardFocus : MonoBehaviour
    {
        public RectTransform marker;
        readonly List<Selectable> choices = new();
        readonly Vector3[] corners = new Vector3[4];
        UiRoot root;
        bool keyboard;

        void Awake() => root = GetComponent<UiRoot>();

        void LateUpdate()
        {
            var es = EventSystem.current;
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            bool tab = keys != null && keys.tabKey.wasPressedThisFrame;
            bool arrow = keys != null && (keys.leftArrowKey.wasPressedThisFrame ||
                keys.rightArrowKey.wasPressedThisFrame || keys.upArrowKey.wasPressedThisFrame ||
                keys.downArrowKey.wasPressedThisFrame);
            if (tab || arrow || keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame))
                keyboard = true;
            if (Pointer.current?.press.wasPressedThisFrame == true || mouse != null &&
                (mouse.delta.ReadValue().sqrMagnitude > 0 || mouse.scroll.ReadValue() != Vector2.zero ||
                 mouse.rightButton.wasPressedThisFrame))
                keyboard = false;

            var scope = root.NavigationScope;
            if (!keyboard || !scope || !es)
            {
                Hide();
                return;
            }
            var selected = es.currentSelectedGameObject;
            var current = selected ? selected.GetComponent<Selectable>() : null;
            if (arrow && current is TMP_InputField input && input.isFocused) arrow = false;
            if (tab || arrow && !Eligible(current, scope))
            {
                scope.GetComponentsInChildren(false, choices);
                int step = tab && keys.shiftKey.isPressed ? -1 : 1;
                int start = choices.IndexOf(current);
                if (start < 0 && step < 0) start = 0;
                for (int n = 1; n <= choices.Count; n++)
                {
                    var option = choices[(start + choices.Count + n * step) % choices.Count];
                    if (!Eligible(option, scope)) continue;
                    es.SetSelectedGameObject(option.gameObject);
                    current = option;
                    break;
                }
                choices.Clear();
            }
            if (!Eligible(current, scope)) { Hide(); return; }
            var target = (RectTransform)current.transform;
            if (current.TryGetComponent<UiControl>(out var control) && control.visual &&
                control.frame && control.frame.enabled && control.frame.sprite)
                target = control.visual;
            target.GetWorldCorners(corners);
            var layer = marker.parent;
            var lo = layer.InverseTransformPoint(corners[0]);
            var hi = layer.InverseTransformPoint(corners[2]);
            marker.localPosition = (lo + hi) * .5f;
            marker.sizeDelta = new Vector2(Mathf.Abs(hi.x - lo.x), Mathf.Abs(hi.y - lo.y));
            if (!marker.gameObject.activeSelf) marker.gameObject.SetActive(true);
        }

        static bool Eligible(Selectable option, Transform scope) =>
            option && option.isActiveAndEnabled && option.IsInteractable() &&
            option.navigation.mode != Navigation.Mode.None && option.transform.IsChildOf(scope);

        void Hide()
        {
            if (marker && marker.gameObject.activeSelf) marker.gameObject.SetActive(false);
        }

        void OnDisable() { keyboard = false; Hide(); }
    }
}

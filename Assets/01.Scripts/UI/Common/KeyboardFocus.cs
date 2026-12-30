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
        GameObject previousSelection;
        Component pointed, inspected;
        object inspectionData;

        internal static void Point(Component target,bool enter)
        {
            var focus=target.GetComponentInParent<KeyboardFocus>();
            if(!focus){Inspect(target,enter);return;}
            if(enter)focus.pointed=target;
            else if(focus.pointed==target)focus.pointed=null;
            if(!focus.keyboard)focus.Present(focus.pointed);
        }

        static void Inspect(Component target,bool active)
        {
            if(!target)return;
            if(target is BagItemView item && item.owner)item.owner.Hover(active?item:null);
            else if(target is InventoryPickButton drop)drop.Inspect(active);
        }

        void Present(Component target)
        {
            // 회전·정렬 후 같은 뷰에 다시 연결된 아이템 정보 갱신
            object data = target switch
            {
                BagItemView view => view.entry,
                InventoryPickButton pick => pick.Item,
                _ => null
            };
            if (inspected == target && inspectionData == data) return;
            if (inspected != target) Inspect(inspected,false);
            inspected = target;
            inspectionData = data;
            Inspect(inspected,true);
        }

        static int Order(Selectable option)
        {
            if(option is TMP_InputField)return 1;
            if(!option.TryGetComponent<UiControl>(out var c)){
                if(option is Button b && b.GetComponentInParent<ItemBrowser>() is ItemBrowser book && book.ViewerButton(b))return 5;
                return 4;
            }
            var cmd=c.command;
            if(cmd=="tier")return 2;
            if(cmd!=null && cmd.StartsWith("item:"))return 3;
            if(cmd=="go:village" || cmd=="travel")return 6;
            return 0;
        }

        void SortPage()
        {
            // 같은 그룹은 화면에 놓인 순서 유지
            for(int i=1;i<choices.Count;i++){
                var item=choices[i];
                int order=Order(item), j=i;
                while(j>0 && Order(choices[j-1])>order){choices[j]=choices[j-1];j--;}
                choices[j]=item;
            }
        }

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
            var pad = Gamepad.current;
            bool padMove = pad != null && (pad.dpad.ReadValue().sqrMagnitude > .25f ||
                pad.leftStick.ReadValue().sqrMagnitude > .36f);
            var prior = previousSelection;
            previousSelection = es ? es.currentSelectedGameObject : null;
            if (padMove && Pointer.current?.press.wasPressedThisFrame != true) keyboard = true;
            if (!keyboard || !scope || !es)
            {
                if(pointed && !pointed.gameObject.activeInHierarchy)pointed=null;
                Present(scope && pointed && pointed.transform.IsChildOf(scope)?pointed:null);
                Hide();
                return;
            }
            var selected = es.currentSelectedGameObject;
            var current = selected ? selected.GetComponent<Selectable>() : null;
            if (arrow && current is TMP_InputField input && input.isFocused) arrow = false;
            // 패드가 메뉴 밖의 버튼을 가리키면 마지막 선택을 유지해 복귀음이 겹치지 않게 한다.
            if (padMove && !tab && !arrow && current && !current.transform.IsChildOf(scope) &&
                prior && prior.TryGetComponent<Selectable>(out var last) && Eligible(last, scope))
            {
                es.SetSelectedGameObject(prior);
                current = last;
            }
            if (tab || arrow && !Eligible(current, scope))
            {
                scope.GetComponentsInChildren(false, choices);
                choices.RemoveAll(o=>!Eligible(o,scope));
                if(choices.Exists(o=>o.TryGetComponent<UiControl>(out var c) && (c.command=="travel" || c.command=="tier")))
                    SortPage();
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
            previousSelection = es.currentSelectedGameObject;
            if (!Eligible(current, scope)) { Present(null); Hide(); return; }
            if ((tab || arrow || padMove) && prior != previousSelection) root.FocusSound();
            Present(current is InventoryPickButton ? current : current.GetComponent<BagItemView>());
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
            option.navigation.mode != Navigation.Mode.None && option.transform.IsChildOf(scope) &&
            (!option.TryGetComponent<UiControl>(out var c) || c.command!="item-search");

        void Hide()
        {
            if (marker && marker.gameObject.activeSelf) marker.gameObject.SetActive(false);
        }

        void OnDisable() { keyboard = false; pointed=inspected=null; inspectionData=null; Hide(); }
    }
}

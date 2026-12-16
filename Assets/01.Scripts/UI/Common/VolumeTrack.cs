using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameLab.UI
{
    // The rail and thumb use different regions of the authored volume strip.
    [RequireComponent(typeof(Button))]
    public sealed class VolumeTrack : MonoBehaviour, IPointerDownHandler, IDragHandler,
        IInitializePotentialDragHandler, IMoveHandler
    {
        public RectTransform rail;
        public RectTransform fill;
        public RectTransform thumb;
        UiRoot root;
        TMP_Text value;
        Button button;

        public void Bind(UiRoot owner, TMP_Text label)
        {
            root=owner;
            value=label;
            button=GetComponent<Button>();
            var visual=rail.parent.GetComponent<Image>();
            visual.enabled=false;
            ((RectTransform)transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,43.2f);
            visual.rectTransform.anchoredPosition=new Vector2(153.6f,-21.6f);
            Display();
        }

        void Display()
        {
            float t=Mathf.Clamp01(root.volume);
            fill.anchorMax=new Vector2(t,1);
            thumb.anchorMin=thumb.anchorMax=new Vector2(t,.5f);
            value.text=Mathf.RoundToInt(t*100).ToString();
        }

        bool CanAdjust=>root && !root.IsBlocked && button && button.IsInteractable();
        public void OnInitializePotentialDrag(PointerEventData e)=>e.useDragThreshold=false;
        public void OnPointerDown(PointerEventData e)=>OnDrag(e);
        public void OnDrag(PointerEventData e)
        {
            if(e.button!=PointerEventData.InputButton.Left || !CanAdjust)return;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(rail,e.position,e.pressEventCamera,out var local))return;
            root.volume=Mathf.Round(Mathf.InverseLerp(rail.rect.xMin,rail.rect.xMax,local.x)*100)*.01f;
            Display();
        }

        public void OnMove(AxisEventData e)
        {
            if(!CanAdjust || e.moveDir is not (MoveDirection.Left or MoveDirection.Right))return;
            root.volume=Mathf.Clamp01(root.volume+(e.moveDir==MoveDirection.Right?.05f:-.05f));
            Display();
            e.Use();
        }
    }
}

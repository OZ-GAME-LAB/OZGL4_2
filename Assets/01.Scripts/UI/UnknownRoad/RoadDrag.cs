using UnityEngine;
using UnityEngine.EventSystems;

namespace GameLab.UI
{
    public sealed class RoadDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerEnterHandler, IPointerExitHandler
    {
        internal RoadView view;
        Vector2 start, origin;
        bool dragging;
        RectTransform Rect => (RectTransform)transform;

        public void OnPointerEnter(PointerEventData data)
        {
            if (view && this == view.morsel && !dragging) view.InspectMeal(true);
        }

        public void OnPointerExit(PointerEventData data)
        {
            if (view && this == view.morsel) view.InspectMeal(false);
        }

        public void OnBeginDrag(PointerEventData data)
        {
            if (!view.CanPull) return;
            if (this == view.morsel) view.InspectMeal(false);
            dragging = true;
            origin = Rect.anchoredPosition;
            start = Local(data.pressPosition, data);
            OnDrag(data);
        }

        Vector2 Local(Vector2 p, PointerEventData data)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform.parent, p, data.pressEventCamera, out var local);
            return local;
        }

        public void OnDrag(PointerEventData data)
        {
            if (!dragging) return;
            var delta = Local(data.position, data) - start;
            Rect.anchoredPosition = origin + (this == view.morsel ? delta : Vector2.ClampMagnitude(delta, 124));
            if (this == view.morsel) view.bag.face.Look(new Vector2(.2f, .8f), .25f);
        }

        public void OnEndDrag(PointerEventData data)
        {
            if (!dragging) return;
            bool ready = (Rect.anchoredPosition - origin).magnitude > 75;
            if (this == view.morsel)
            {
                var jaw = view.bag.face.jaw.rectTransform;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(jaw, data.position, data.pressEventCamera, out var local);
                var offset = local - jaw.rect.center;
                ready = Mathf.Abs(offset.x) < jaw.rect.width * .57f && Mathf.Abs(offset.y) < Mathf.Max(45, jaw.rect.height * .8f);
            }
            ResetDrag();
            if (ready && view.CanPull) view.Act(true);
        }

        void ResetDrag()
        {
            if (dragging) Rect.anchoredPosition = origin;
            dragging = false;
        }
        void OnDisable() => ResetDrag();
    }
}

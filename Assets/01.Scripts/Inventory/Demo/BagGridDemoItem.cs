using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 데모 화면의 아이템 하나에 붙는 입력 처리기.
/// 클릭·드래그·마우스 올리기를 받아 BagGridDemoView 에 전달한다. (실행 중에 자동으로 붙음)
/// </summary>
public sealed class BagGridDemoItem : MonoBehaviour,
    IPointerDownHandler, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler,
    IBeginDragHandler, IDragHandler, IEndDragHandler
{
    BagGridDemoView view;
    BagItem item;
    Vector2Int grabbed;      // 누른 칸 (아이템 모양 기준)
    Vector2 dragOffset;      // 포인터와 아이템 왼쪽 위 사이 거리
    CanvasGroup group;
    Transform homeParent;

    public void Init(BagGridDemoView owner, BagItem bagItem)
    {
        view = owner;
        item = bagItem;
        group = GetComponent<CanvasGroup>();
    }

    // 누른 순간 어느 칸을 잡았는지 기억한다 (클릭 이동·드래그 모두 이 칸을 기준으로 놓는다)
    public void OnPointerDown(PointerEventData e)
    {
        grabbed = view.GrabbedLocal((RectTransform)transform, e.position, e.pressEventCamera);
    }

    public void OnPointerClick(PointerEventData e)
    {
        if (e.button == PointerEventData.InputButton.Left) view.OnItemClicked(item, grabbed);
    }

    public void OnPointerEnter(PointerEventData e) => view.ShowDetail(item);
    public void OnPointerExit(PointerEventData e) => view.ShowDetail(null);

    // 드래그 시작: 맨 위에 그려지도록 하고, 놓을 칸을 찾을 수 있게 레이캐스트를 끈다.
    public void OnBeginDrag(PointerEventData e)
    {
        if (!view.AllowRearrange || e.button != PointerEventData.InputButton.Left) return;
        homeParent = transform.parent;
        var t = (RectTransform)transform;
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)t.parent, e.position, e.pressEventCamera, out var p);
        dragOffset = t.anchoredPosition - p;
        t.SetAsLastSibling();
        if (group) { group.blocksRaycasts = false; group.alpha = .8f; }
    }

    // 드래그 중: 포인터를 따라 움직인다.
    public void OnDrag(PointerEventData e)
    {
        if (homeParent == null) return;
        var t = (RectTransform)transform;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)t.parent, e.position, e.pressEventCamera, out var p))
            t.anchoredPosition = p + dragOffset;
    }

    // 드래그 끝: 놓은 칸 계산은 화면(View)이 한다. 성공·실패 모두 화면이 다시 그려진다.
    public void OnEndDrag(PointerEventData e)
    {
        if (homeParent == null) return;
        homeParent = null;
        if (group) { group.blocksRaycasts = true; group.alpha = 1; }
        view.OnItemDropped(item, grabbed, e.position, e.pressEventCamera);
    }
}

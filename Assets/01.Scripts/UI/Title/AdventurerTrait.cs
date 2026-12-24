using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 모험가 선택창의 고유 특성. 아이템 설명창의 내용과 표시 설정은 건드리지 않는다.
    public sealed class AdventurerTrait : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] RawImage icon, detailIcon;
        [SerializeField] TMP_Text label, heading, limit, body;
        [SerializeField] RectTransform panel;
        [SerializeField] TitleRelief ribbon;
        [SerializeField] RectTransform hero;
        Canvas surface;

        internal void Bind(int number, string title)
        {
            Hide();
            gameObject.SetActive(number is >= 2 and <= 4);
            if (!gameObject.activeSelf) return;

            // 정사각형 세 칸을 같은 배율로 사용한다.
            icon.uvRect = detailIcon.uvRect = new Rect((number - 2) / 3f, 0, 1f / 3f, 1);
            label.text = heading.text = title;

            limit.text = number == 4 ? "턴당 1회  ·  전투당 최대 6 회복" : "턴당 1회";
            body.text = number switch
            {
                2 => "코어로 무기를 발동하고 마나가 남으면\n턴 종료 시 <color=#FFCF79>마나 1</color>을 써서 <color=#FFCF79>방어도 5</color>를 얻습니다.",
                3 => "여운을 소모하는 첫 근접 무기 공격이\n적의 <color=#FFCF79>그로기를 2</color> 더 쌓습니다.",
                _ => "이미 다친 적에게 활이나 석궁으로 직접 준\n피해만큼 <color=#FFCF79>체력을 최대 2</color> 회복합니다."
            };
        }

        public void OnPointerEnter(PointerEventData e)
        {
            if (!surface) surface = GetComponentInParent<Canvas>();
            panel.gameObject.SetActive(true);
            panel.SetAsLastSibling();
            if (ribbon) ribbon.color = Color.white;
            Follow();
        }

        public void OnPointerExit(PointerEventData e) => Hide();
        void OnDisable() => Hide();

        internal void Hide()
        {
            if (!panel) return;
            panel.gameObject.SetActive(false);
            if (ribbon) ribbon.color = new Color(1,1,1,.80f);
        }

        void LateUpdate()
        {
            if (panel.gameObject.activeSelf) Follow();
        }

        void Follow()
        {
            var badge = (RectTransform)transform;
            BattleItemTip.PlaceByPointer(panel, surface, badge);
            if (!hero) return;
            // 이름과 특성의 왼쪽을 비워 두고, 같은 기준 좌표 안에서 커서를 따라간다.
            var pos = panel.localPosition;
            float right = hero.localPosition.x - 132;
            pos.x = Mathf.Min(pos.x - badge.rect.width * .5f, right - panel.rect.width * .5f);
            panel.localPosition = pos;
        }
    }
}

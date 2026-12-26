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
        [SerializeField] Texture2D originalTraits, berserker, assassin;
        Canvas surface;

        internal void Bind(int number, string title)
        {
            Hide();
            gameObject.SetActive(number is >= 2 and <= 6);
            if (!gameObject.activeSelf) return;

            // 기존 세 칸 원화와 두 장의 단독 원화를 같은 정사각형 안에 표시한다.
            if (!originalTraits) originalTraits = icon.texture as Texture2D;
            icon.texture = detailIcon.texture = number switch
            {
                5 => berserker, 6 => assassin, _ => originalTraits
            };
            icon.uvRect = detailIcon.uvRect = number <= 4
                ? new Rect((number - 2) / 3f, 0, 1f / 3f, 1) : new Rect(0, 0, 1, 1);
            label.text = heading.text = title;
            limit.text = number switch
            {
                4 => "전투당 최대 체력의 12%",
                5 => "적 턴마다 · 최대 3칸",
                _ => "턴당 1회"
            };
            body.text = number switch
            {
                2 => "코어로 무기를 발동하면 턴이 끝날 때\n남은 <color=#FFCF79>마나 1</color>로 <color=#FFCF79>방어도 5</color>를 얻습니다.\n회차에 따라 방어도도 늘어납니다.",
                3 => "여운을 소모하는 첫 근접 무기 공격이\n적의 <color=#FFCF79>그로기를 2</color> 더 쌓습니다.",
                4 => "턴마다 한 번, 다친 적에게 활이나 석궁으로\n준 피해의 <color=#FFCF79>20%</color>를 회복합니다.\n최소 2, 적이 잃은 체력까지만 회복합니다.",
                5 => "체력을 잃으면 처음엔 분노 2칸, 이후 1칸씩.\n도끼는 칸당 <color=#FFCF79>피해 +10%</color>(최소 2)를 얻습니다.\n<color=#FFCF79>3칸</color>이면 무기와 상관없이 피해 증가, 마나 +1.",
                _ => "다른 무기로 이어서 공격할 때 발동합니다.\n같은 적은 두 직격 합계의 <color=#FFCF79>25%</color>(최소 4)만큼\n추가 피해를, 다른 적은 <color=#FFCF79>그로기 +2</color>를 받습니다."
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

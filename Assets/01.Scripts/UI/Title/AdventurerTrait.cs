using TMPro;
using OZGL4.Growth;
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
        [SerializeField] Texture2D originalTraits, berserker, assassin, adventurer;
        Canvas surface;

        internal void Bind(int number, string title, MasteryRanks ranks)
        {
            Hide();
            gameObject.SetActive(number is >= 1 and <= 6);
            if (!gameObject.activeSelf) return;
            MasteryArt.ShowTrait(icon, number, adventurer, originalTraits, berserker, assassin);
            MasteryArt.ShowTrait(detailIcon, number, adventurer, originalTraits, berserker, assassin);
            label.text = heading.text = title;
            limit.text = number switch
            {
                1 => ranks.Active ? "턴당 1회" : "성장으로 개방",
                4 => $"전투당 최대 체력의 {MasteryText.Values[3][1][ranks.second]}",
                5 => "적 턴마다 · 최대 3칸",
                _ => "턴당 1회"
            };
            body.text = number switch
            {
                1 => ranks.Active ? "방패와 공격을 번갈아 사용하면\n투자한 단계에 따라 피해, 방어도 또는\n방어 무시 효과를 얻습니다." :
                    "모험가 성장에서 포인트를 투자하면\n방패와 공격을 번갈아 사용할 때\n추가 효과가 생깁니다.",
                // 2 => $"코어로 무기를 발동하면 턴이 끝날 때\n남은 <color=#FFCF79>마나 1</color>로 <color=#FFCF79>방어도 {5+ranks.first}</color>를 얻습니다.\n회차에 따라 방어도도 늘어납니다.",
                2 => $"코어로 무기를 발동하면 턴이 끝날 때\n남은 <color=#FFCF79>전류</color>로 <color=#FFCF79>방어도 {5+ranks.first}</color>를 얻습니다.\n회차에 따라 방어도도 늘어납니다.",
                3 => $"여운을 소모하는 첫 근접 무기 공격이\n적의 <color=#FFCF79>그로기를 2</color> 더 쌓습니다.\n여운 첫 겹의 피해는 {3+ranks.second}입니다.",
                4 => (ranks.Passive > 0 ? "활이나 석궁으로 적을 맞히면" : "다친 적을 활이나 석궁으로 맞히면") +
                    $"\n직격 피해의 <color=#FFCF79>{20+2*ranks.first}%</color>를 회복합니다.\n최소 {2+ranks.first}, 적이 잃은 체력까지만 회복합니다.",
                5 => "체력을 잃으면 처음엔 분노 2칸, 이후 1칸씩.\n" +
                    (ranks.second > 0 ? "2칸부터 폭주하고 3칸을 쓰면 마나 +1.\n" : "3칸을 쓰면 폭주하고 마나 +1.\n") +
                    $"폭주 피해 <color=#FFCF79>+{30 + ranks.first * 5}%</color> (최소 {6 + ranks.first})",
                _ => $"다른 무기로 이어서 공격할 때 발동합니다.\n같은 적은 두 직격 합계의 <color=#FFCF79>{25+5*ranks.first}%</color>(최소 {4+ranks.first})만큼\n추가 피해를, 다른 적은 <color=#FFCF79>그로기 +{2+ranks.second}</color>를 받습니다."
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

#if UNITY_EDITOR
using System;
using OZGL4.Monsters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    internal enum TrialKit { Current, Wood, Hawk, Sun, Pair, Ruby, Potion, Mana }

    public sealed class BattleTrialPanel : MonoBehaviour
    {
        public MonsterFormationSet book;
        public BernTrialPage bern;
        internal MonsterFormationSet Roster => bern && bern.Selected ? bern.book : book;
        MonsterFormationSet.Group Group => bern && bern.Selected ? bern.Group : book.groups[team];
        public Button[] formations, loadouts, travel;
        public TMP_Text summary, hint, caption;
        public Button enter, close;
        static readonly UiWidgetState Selected = new() { skin = "action" };
        static readonly UiWidgetState Idle = new() { skin = "secondary" };
        int team, kit;
        internal TreantTravel Travel { get; private set; }
        UiRoot root;
        Action<MonsterFormationSet.Group, TrialKit> begin;

        void Awake()
        {
            for (int n = 0; n < formations.Length; n++)
            {
                int i = n;
                formations[i].onClick.AddListener(() => { team = i; Select(); });
            }
            for (int n = 0; n < loadouts.Length; n++)
            {
                int i = n;
                loadouts[i].onClick.AddListener(() => { kit = i; Select(); });
            }
            for (int n = 0; n < travel.Length; n++)
            {
                var way = (TreantTravel)n;
                travel[n].onClick.AddListener(() => { Travel = way; Select(); });
            }
            if (bern) bern.Attach(Select);
            close.onClick.AddListener(Cancel);
            enter.onClick.AddListener(Confirm);
        }

        void Select()
        {
            void Paint(Button[] buttons, int active)
            {
                for (int n = 0; n < buttons.Length; n++)
                {
                    bool selected = n == active;
                    var button = buttons[n];
                    if (button.TryGetComponent<ButtonFinish>(out var finish))
                        finish.Present(selected ? Selected : Idle);
                    if (button.TryGetComponent<UiControl>(out var control))
                    {
                        control.selected = selected;
                        control.Refresh();
                    }
                }
            }
            Paint(formations, team);
            Paint(loadouts, kit);
            Paint(travel, (int)Travel);
            if (bern) bern.Paint(Paint);
            var group = Group;
            hint.text = Guide(group, (TrialKit)kit);
            caption.text = bern && bern.Selected ? bern.Caption : group.code + "   전투 시작";
        }

        static string Guide(MonsterFormationSet.Group group, TrialKit kit)
        {
            if (group.ids.Length == 1) return group.hint;
            bool thorn = Array.IndexOf(group.ids, 54108) >= 0;
            if (thorn || Array.IndexOf(group.ids, 54005) >= 0)
            {
                string name = thorn ? "가시 덩굴목" : "덩굴목";
                if (kit == TrialKit.Sun)
                    return "검을 쓰면 태양 방패를 들 마나가 부족합니다. 이 가방에서는 방패를 잡지 않습니다. 뿌리 공격은 체력을 깎아 끊으세요.";
                if (kit == TrialKit.Current)
                    return $"2턴에 다른 나무부터 치면 {name}이 예고한 아이템을 가져갑니다. {name}을 직접 치면 바로 돌아옵니다.";
                if (kit is TrialKit.Ruby or TrialKit.Potion or TrialKit.Mana)
                {
                    string test = kit == TrialKit.Ruby ? "보석이 잡히면 다음 턴에도 검의 추가 피해가 사라집니다." :
                        "잡힌 물약은 마실 수 없습니다. 되찾으면 다시 마실 수 있습니다.";
                    return $"2턴에 다른 나무부터 치세요. {test}\n{name}을 직접 한 번 쳐서 되찾아 보세요.";
                }
                if (kit == TrialKit.Hawk && group.code is "T01" or "TE3" or "TX")
                    return $"2턴에 {name}의 체력을 먼저 깎고 은매 방패를 한 번 드세요. 뿌리 공격을 끊고 강타 9를 막을 수 있습니다.";
            }
            return group.hint;
        }

        internal void Open(UiRoot ui, bool coreOnly, string message, Action<MonsterFormationSet.Group,TrialKit> ready)
        {
            root = ui;
            begin = ready;
            for (int i = 1; i < loadouts.Length; i++) loadouts[i].interactable = !coreOnly;
            if (coreOnly) kit = 0;
            summary.text = message ?? (coreOnly ? "맥동 코어를 쓰는 모험가는 현재 가방으로 연습합니다." :
                "연습이 끝나면 이 화면으로 돌아옵니다. 원래 체력과 가방은 그대로입니다.");
            Select();
            root.OpenModal(gameObject, bern && bern.Selected ? bern.Focus.gameObject : formations[team].gameObject, Cancel);
        }

        void Cancel()
        {
            if (!gameObject.activeSelf || root.IsBlocked) return;
            begin = null;
            root.DismissModal();
        }

        void Confirm()
        {
            if (!gameObject.activeSelf || root.IsBlocked || begin == null) return;
            var callback = begin;
            begin = null;
            root.CloseModal();
            callback(Group, (TrialKit)kit);
        }
    }
}
#endif

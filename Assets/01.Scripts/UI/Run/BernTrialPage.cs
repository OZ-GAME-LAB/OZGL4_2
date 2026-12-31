#if UNITY_EDITOR
using System;
using OZGL4.Monsters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // PF_BossTrial은 공용 테스트 패널을 상속한다. 트랜트 편성 번호와 가방 선택은 그대로 유지한다.
    public sealed class BernTrialPage : MonoBehaviour
    {
        public MonsterFormationSet book;
        public Button[] tabs, patterns;
        public GameObject[] trees, orders;
        public TMP_Text kits;
        string treeHint;
        int choice;
        internal bool Selected { get; private set; }
        internal MonsterFormationSet.Group Group => book.groups[choice];
        internal Button Focus => patterns[choice];
        internal string Caption => choice == 0 ? "베른   전투 시작" : Practice(Group).Name() + "  시작";

        internal void Attach(Action refresh)
        {
            treeHint = kits.text;
            for (int i = 0; i < tabs.Length; i++)
            {
                bool value = i == 1;
                tabs[i].onClick.AddListener(() => { Selected = value; refresh(); });
            }
            for (int i = 0; i < patterns.Length; i++)
            {
                int index = i;
                patterns[i].onClick.AddListener(() => { choice = index; refresh(); });
            }
        }

        internal void Paint(Action<Button[],int> paint)
        {
            foreach (var o in trees) o.SetActive(!Selected);
            foreach (var o in orders) o.SetActive(Selected);
            kits.text = !Selected ? treeHint : choice == 0
                ? "나무 방패를 고르면 연습용 검과 방패를 함께 받습니다.     F1  패턴 다시 선택"
                : "베른의 체력은 120입니다. 첫 턴을 마치면 선택한 패턴이 시작됩니다.     F1  패턴 다시 선택";
            paint(tabs, Selected ? 1 : 0);
            if (Selected) paint(patterns, choice);
        }

        internal BossMove Practice(MonsterFormationSet.Group group)
        {
            int i = Array.IndexOf(book.groups, group);
            if (i < 1) return BossMove.None;
            if (i == 1) return BossMove.Rally;
            return BossMove.Falling + (i - 2);
        }
    }
}
#endif

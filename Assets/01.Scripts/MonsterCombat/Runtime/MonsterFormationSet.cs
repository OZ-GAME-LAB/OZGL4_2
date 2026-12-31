using System;
using UnityEngine;

namespace OZGL4.Monsters
{
    // 명시적으로 선택한 전투에만 쓰는 목록. 층별 추첨표와 분리한다.
    public sealed class MonsterFormationSet : ScriptableObject
    {
        [Serializable]
        public sealed class Member
        {
            public MonsterUnit prefab;
            public MonsterRecord record;

            internal void Check(DataManager db)
            {
                if (!prefab || !db || !prefab.GetComponent<MonsterAppearance>() ||
                    string.IsNullOrWhiteSpace(record.displayName))
                    throw new InvalidOperationException($"{record.id} 모델 또는 이름 누락");
                _ = new MonsterActionSource(record, prefab, db.TryGetMonsterAction);
            }
        }

        [Serializable]
        public sealed class Group
        {
            public string code;
            public MonsterGrade grade;
            public int[] ids;
            public string hint;
        }

        public Member[] members;
        public Group[] groups;

        internal Member[] Select(Group choice, DataManager db)
        {
            if (choice?.ids == null || choice.ids.Length == 0 || members == null)
                throw new InvalidOperationException("선택한 편성에 몬스터가 없습니다.");
            var selected = new Member[choice.ids.Length];
            for (int slot = 0; slot < selected.Length; slot++)
            {
                int id = choice.ids[slot];
                foreach (var member in members)
                {
                    if (member == null || member.record.id != id) continue;
                    if (selected[slot] != null) throw new InvalidOperationException($"중복된 몬스터 번호 {id}");
                    member.Check(db);
                    selected[slot] = member;
                }
                if (selected[slot] == null) throw new InvalidOperationException($"{slot+1}번 자리의 몬스터 {id} 누락");
            }
            if (selected.Length == 1 && selected[0].record.id == BernPattern.Id &&
                selected[0].record.grade == MonsterGrade.MidBoss && choice.grade == MonsterGrade.MidBoss)
                return selected;
            if (choice.grade != (Array.Exists(selected, m => m.prefab.IsElite) ? MonsterGrade.Elite : MonsterGrade.Normal))
                throw new InvalidOperationException($"{choice.code} 등급 불일치");
            // 세 자리에서 수호목이 하나면 가운데로 보낸다. 둘이면 편성표에 정한 양쪽 자리를 지킨다.
            if (selected.Length == 3)
            {
                static bool Ward(Member m) => m.prefab.TryGetComponent<TreantGrowth>(out var t) && TreantTurn.Protects(t.role);
                if (!Ward(selected[1]) && !(Ward(selected[0]) && Ward(selected[2])))
                {
                    int i = Array.FindIndex(selected, Ward);
                    if (i >= 0) (selected[1], selected[i]) = (selected[i], selected[1]);
                }
            }
            return selected;
        }
    }
}

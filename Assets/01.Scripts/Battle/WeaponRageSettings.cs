// 12/20 전찬우 · 분노 판정은 BattlePack의 불사조의 도끼만 사용 · AI 검토 시 사용자에게 공유
/*
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 무기 분노 수치 설정 (기획 조정용 에셋).
///
/// 규칙
/// - 플레이어가 피해를 받을 때마다 가방 안의 무기마다 분노가 gainPerHit 만큼 쌓인다 (maxRage 까지).
/// - 그 무기로 공격하면 피해가 (분노 × damagePerRage) 만큼 늘고, 그 무기의 분노는 0 이 된다.
///
/// 기본 규칙(defaults)은 모든 무기에 적용되고, 특정 아이템 ID 만 다르게 하려면 overrides 에 한 줄 추가한다.
/// 만들기: Project 창 우클릭 → Create → OZGL4 → Battle → Weapon Rage Settings
/// </summary>
[CreateAssetMenu(menuName = "OZGL4/Battle/Weapon Rage Settings", fileName = "WeaponRageSettings")]
public sealed class WeaponRageSettings : ScriptableObject
{
    /// <summary>무기 한 종류의 분노 규칙</summary>
    [Serializable]
    public struct Rule
    {
        [Tooltip("이 규칙을 쓸 아이템 ID (기본 규칙에서는 쓰지 않음)")]
        public int itemId;
        [Tooltip("플레이어가 피해를 한 번 받을 때 쌓이는 분노. 0 이면 이 무기는 분노를 쓰지 않는다")]
        [Min(0)] public int gainPerHit;
        [Tooltip("분노 최대치. 0 이면 제한 없음")]
        [Min(0)] public int maxRage;
        [Tooltip("분노 1당 늘어나는 공격 피해 (기획의 N)")]
        [Min(0)] public int damagePerRage;

        public Rule(int itemId, int gainPerHit, int maxRage, int damagePerRage)
        {
            this.itemId = itemId;
            this.gainPerHit = gainPerHit;
            this.maxRage = maxRage;
            this.damagePerRage = damagePerRage;
        }
    }

    /// <summary>설정 에셋이 없을 때 쓰는 기본 규칙 (피해 1번당 +1, 최대 5, 분노 1당 피해 +2)</summary>
    public static readonly Rule Fallback = new Rule(0, 1, 5, 2);

    [Tooltip("모든 무기에 적용되는 기본 규칙")]
    [SerializeField] private Rule defaults = Fallback;

    [Tooltip("아이템 ID 별로 다르게 할 규칙 (같은 ID 가 여럿이면 위의 것)")]
    [SerializeField] private List<Rule> overrides = new List<Rule>();

    [Tooltip("켜면 방어도에 전부 막힌 공격도 피해를 받은 것으로 본다")]
    [SerializeField] private bool countBlockedHits = false;

    [Tooltip("켜면 전투가 시작될 때마다 모든 무기의 분노를 0 으로 되돌린다")]
    [SerializeField] private bool resetEachBattle = true;

    public bool CountBlockedHits => countBlockedHits;
    public bool ResetEachBattle => resetEachBattle;

    /// <summary>아이템 ID 에 맞는 규칙. overrides 에 없으면 기본 규칙</summary>
    public Rule RuleFor(int itemId)
    {
        foreach (var rule in overrides)
            if (rule.itemId == itemId) return rule;
        return defaults;
    }
}
*/

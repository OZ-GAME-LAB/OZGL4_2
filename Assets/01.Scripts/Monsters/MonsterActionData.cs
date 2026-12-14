using System;
using UnityEngine;

// ─────────────────────────────────────────────────────────────
// 몬스터 행동 수치 원본 데이터 (읽기 전용)
// 구글 시트 InventoryGame 의 MonsterAction 탭 한 행 = MonsterActionRecord 하나.
// MonsterDatabase.asset 안에 MonsterActionData 서브에셋으로 저장된다.
// 몬스터(MonsterRecord.actions)는 이 행동의 id 와 확률만 가진다.
// ─────────────────────────────────────────────────────────────

/// <summary>행동이 누구에게 적용되는지.</summary>
public enum MonsterActionTarget
{
    Player,    // 플레이어
    Self,      // 행동한 몬스터 자신
    OneAlly,   // 아군 몬스터 하나 (자신 포함, 예: 가장 많이 다친 아군 회복)
    AllAllies, // 아군 몬스터 전체 (자신 포함)
}

/// <summary>
/// 행동 하나의 원본 값. 시트 MonsterAction 탭의 한 행과 1:1로 대응한다.
/// value 의 의미는 key 마다 다르다. MonsterActionInfo.ValueLabel 참고.
/// </summary>
[Serializable]
public struct MonsterActionRecord
{
    [Min(1)] public int id;
    public MonsterActionKey key;
    public string displayName;          // 행동 예고 등 UI 에 보여 줄 이름
    public MonsterActionTarget target;
    [Min(0)] public int value;          // 수치. 공격류는 공격력 대비 %, 회복은 HP 등 (ValueLabel)
    [Min(0)] public int turns;          // 지속 턴. 즉시 효과면 0
    [TextArea] public string description;
}

/// <summary>행동 종류별 이름과 value 의 뜻. UI 표시와 Inspector 안내에 쓴다.</summary>
public static class MonsterActionInfo
{
    /// <summary>행동 종류의 한글 이름.</summary>
    public static string Label(MonsterActionKey key) => key switch
    {
        MonsterActionKey.Attack => "공격",
        MonsterActionKey.Defend => "방어",
        MonsterActionKey.Taunt => "도발",
        MonsterActionKey.ManaBurn => "마나번",
        MonsterActionKey.Heal => "힐",
        MonsterActionKey.ChargeHeavyAttack => "쉬고 강공격",
        MonsterActionKey.StealGold => "돈 훔치기",
        MonsterActionKey.DamageTakenUp => "디버프(받피증)",
        MonsterActionKey.AllyDamageUp => "버프(적 대미지 증가)",
        MonsterActionKey.HeavyAttack => "강공격",
        MonsterActionKey.SelfBuff => "자버프",
        MonsterActionKey.ReflectBuff => "반사 버프",
        _ => key.ToString(),
    };

    /// <summary>
    /// 행동 종류별 value 와 turns 의 뜻.
    /// 전투 코드는 이 설명대로 값을 해석한다.
    /// </summary>
    public static string ValueLabel(MonsterActionKey key) => key switch
    {
        MonsterActionKey.Attack => "value = 몬스터 공격력 대비 피해 % (100 = 공격력 그대로)",
        MonsterActionKey.HeavyAttack => "value = 몬스터 공격력 대비 피해 % (예: 200 = 2배)",
        MonsterActionKey.ChargeHeavyAttack => "value = 쉰 뒤 강공격 피해 % (공격력 대비), turns = 쉬는 턴 수",
        MonsterActionKey.Defend => "value = 받는 피해 감소 %, turns = 지속 턴",
        MonsterActionKey.Taunt => "value 사용 안 함(0), turns = 도발 지속 턴",
        MonsterActionKey.ManaBurn => "value = 플레이어 마나 감소량",
        MonsterActionKey.Heal => "value = 회복량 (HP)",
        MonsterActionKey.StealGold => "value = 훔치는 골드",
        MonsterActionKey.DamageTakenUp => "value = 플레이어 받는 피해 증가 %, turns = 지속 턴",
        MonsterActionKey.AllyDamageUp => "value = 아군 몬스터 공격력 증가 %, turns = 지속 턴",
        MonsterActionKey.SelfBuff => "value = 자신 공격력 증가 %, turns = 지속 턴",
        MonsterActionKey.ReflectBuff => "value = 받은 피해 중 되돌려 주는 %, turns = 지속 턴",
        _ => "",
    };
}

/// <summary>
/// 행동 하나 서브에셋. MonsterDatabase.asset 안에 몬스터와 함께 들어 있다.
/// 게임 코드는 Data 로 값을 읽기만 한다.
/// </summary>
public sealed class MonsterActionData : ScriptableObject
{
    [SerializeField] private MonsterActionRecord data;
    public MonsterActionRecord Data => data;

#if UNITY_EDITOR
    // 에디터 동기화 도구(MonsterActionAssets)만 값을 바꾼다.
    public void SetData(MonsterActionRecord record) => data = record;
#endif
}

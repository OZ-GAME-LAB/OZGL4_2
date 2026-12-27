using System;
using System.Globalization;
using System.Linq;
using UnityEngine;

// ─────────────────────────────────────────────────────────────
// 몬스터 원본 데이터 (읽기 전용)
// 구글 시트 InventoryGame 의 Monster 탭 한 행 = MonsterRecord 하나.
// MonsterDatabase.asset 안에 MonsterData 서브에셋으로 저장된다.
// 아이템(ItemData)과 같은 구조를 따르되, 에셋은 따로 둔다.
// ─────────────────────────────────────────────────────────────

/// <summary>몬스터 등급. 플로우차트의 일반 / 엘리트 / 중간보스 / 최종보스.</summary>
public enum MonsterGrade { Normal, Elite, MidBoss, FinalBoss }

/// <summary>
/// 몬스터 유형.
/// Physical = 물리 기반(마법에 약함), Magic = 마법 기반(물리에 약함),
/// Buffer = 아군 지원형, Boss = 보스 전용(중간보스·최종보스만 사용).
/// </summary>
public enum MonsterType { Physical, Magic, Buffer, Boss }

/// <summary>
/// 행동 종류. 전투 코드가 이 값으로 어떤 효과를 낼지 정한다.
/// 시트 MonsterAction 탭의 key 열에 이 이름 그대로 적고, 수치는 같은 행의 value, turns 에 적는다.
/// </summary>
public enum MonsterActionKey
{
    Attack,            // 공격
    Defend,            // 방어
    Taunt,             // 도발
    ManaBurn,          // 마나번 (플레이어 마나 감소)
    Heal,              // 힐 (아군 회복)
    ChargeHeavyAttack, // 쉬고 강공격 (한 턴 쉬고 다음 턴 강공격)
    StealGold,         // 돈 훔치기
    DamageTakenUp,     // 디버프: 플레이어 받는 피해 증가 [받피증]
    AllyDamageUp,      // 버프: 아군(적) 대미지 증가 [적 대미지 증가]
    HeavyAttack,       // 강공격
    SelfBuff,          // 자버프: 2턴 동안 공격 50% 증가
    ReflectBuff,       // 반사 버프: 2턴 동안 공격받으면 데미지 되돌려 주기
}

/// <summary>
/// 보스 특수 패턴.
/// HideIntent   = specialValue 턴마다 한 번 행동 예고를 숨김 (중간보스, 3)
/// ForceEndTurn = 누적 행동 specialValue 회마다 턴 종료. 연계는 발동한 장비별로 세고 전투 종료가 우선이다.
/// </summary>
public enum MonsterSpecialKey { None, HideIntent, ForceEndTurn }

/// <summary>
/// 행동 하나와 그 행동이 뽑힐 확률(%)의 쌍.
/// actionId 는 MonsterAction 탭의 id 이다. 행동의 종류와 수치는 그 행에서 찾는다.
/// </summary>
[Serializable]
public struct MonsterActionWeight
{
    [Min(1)] public int actionId;
    [Range(0, 100)] public int weight; // 확률(%). 한 몬스터의 weight 합은 100 이어야 한다.

    public MonsterActionWeight(int actionId, int weight)
    {
        this.actionId = actionId;
        this.weight = weight;
    }
}

/// <summary>몬스터 한 마리의 원본 값. 시트의 한 행과 1:1로 대응한다.</summary>
[Serializable]
public struct MonsterRecord
{
    [Min(1)] public int id;
    public string displayName;
    public MonsterGrade grade;
    public MonsterType type;

    [Header("기본 능력치")]
    [Min(1)] public int hp;
    [Min(0)] public int attack;
    [Min(0)] public int defense;

    [Header("받는 피해 비율(%) · 100 = 그대로, 80 = 20% 감소")]
    [Min(0)] public int physicalTaken;
    [Min(0)] public int magicTaken;
    [Min(0)] public int chaosTaken;

    [Header("행동 ID 와 확률(%) · 합계 100")]
    public MonsterActionWeight[] actions;

    [Header("보스 특수 패턴")]
    public MonsterSpecialKey specialKey;
    [Min(0)] public int specialValue;

    [TextArea] public string description;

    // 시트에 들어가는 문자열 형식: "행동ID:확률" 을 / 로 이어 붙인다. 예: "31003:20/31001:45/31002:35"
    public string ActionsText => actions == null ? "" :
        string.Join("/", actions.Select(a => a.actionId.ToString(CultureInfo.InvariantCulture) + ":" + a.weight.ToString(CultureInfo.InvariantCulture)));

    /// <summary>모든 행동 확률의 합. 정상 데이터라면 100.</summary>
    public int TotalWeight => actions == null ? 0 : actions.Sum(a => Mathf.Max(0, a.weight));

    /// <summary>
    /// 확률에 따라 이번 턴 행동을 하나 골라 그 행동 ID 를 돌려준다.
    /// roll 은 0 이상 1 미만의 난수 (예: UnityEngine.Random.value).
    /// 행동이 비어 있으면 0 을 돌려준다.
    /// 행동의 종류와 수치는 DataManager.GetMonsterAction(행동 ID) 로 꺼낸다.
    /// </summary>
    public int PickActionId(float roll)
    {
        int total = TotalWeight;
        if (total <= 0) return 0;

        // roll(0~1)을 0 ~ total-1 사이 정수로 바꾼 뒤, 누적 확률을 넘는 첫 행동을 고른다.
        int target = Mathf.Clamp((int)(roll * total), 0, total - 1);
        int sum = 0;
        foreach (var action in actions)
        {
            sum += Mathf.Max(0, action.weight);
            if (target < sum) return action.actionId;
        }
        return actions[actions.Length - 1].actionId;
    }

    /// <summary>UnityEngine.Random 을 써서 행동 ID 를 고르는 편의 함수.</summary>
    public int PickActionId() => PickActionId(UnityEngine.Random.value);

    /// <summary>받는 피해 비율을 공격 종류별로 꺼낸다. (예: 100 → 1.0배)</summary>
    public float TakenMultiplier(DamageKind kind) => kind switch
    {
        DamageKind.Physical => physicalTaken / 100f,
        DamageKind.Magic => magicTaken / 100f,
        _ => chaosTaken / 100f,
    };
}

/// <summary>피해 종류. 무기 설명(물리 즉시 / 마법 지속 / 카오스 방어 무시)과 맞춘다.</summary>
public enum DamageKind { Physical, Magic, Chaos }

/// <summary>
/// 몬스터 한 마리 서브에셋. MonsterDatabase.asset 안에 들어 있다.
/// 게임 코드는 Data 로 값을 읽기만 한다. 전투 중 바뀌는 HP 등은 전투 스크립트에 따로 둔다.
/// </summary>
public sealed class MonsterData : ScriptableObject
{
    [SerializeField] private MonsterRecord data;
    public MonsterRecord Data => data;

#if UNITY_EDITOR
    // 에디터 동기화 도구(MonsterAssets)만 값을 바꾼다.
    public void SetData(MonsterRecord record) => data = record;
#endif
}

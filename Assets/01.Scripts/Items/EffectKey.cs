using System;
using System.Collections.Generic;
using System.Reflection;
using OZGL4.BattleCore;
using UnityEngine;

/// <summary>
/// 아이템 시트 effectKey 칸에 쓸 수 있는 효과 목록.
/// 시트·에셋에는 지금처럼 글자("Burn")로 저장하고, 코드에서는 ItemRecord.Effect 로 이 값을 꺼내 쓴다.
///
/// 새 효과 추가 = 여기에 한 줄 추가.
/// 상태 효과(화상·약화처럼 플레이어나 몬스터에게 남는 효과)는 [Status(받는 쪽)] 를 붙이면
/// 전투 쪽이 알아서 상태 중계기(BattleStatusRelay)로 넘긴다. 남은 일은 받는 쪽 구현뿐이다.
/// </summary>
public enum EffectKey
{
    Unknown = -1,           // 시트 글자를 알아볼 수 없음 (오타 등)
    None = 0,               // 효과 없음

    // 즉시 효과 (전투가 직접 처리)
    PhysicalDamage,         // 대상 몬스터에게 피해
    Pierce,                 // 대상 몬스터에게 관통 피해
    Block,                  // 플레이어 방어도
    Heal,                   // 플레이어 체력 회복
    Mana,                   // 플레이어 마나 회복

    // 상태 효과 (상태 중계기로 넘긴다)
    [Status(StatusTarget.Enemy)] Burn,   // 화상: 몬스터가 턴마다 피해
    [Status(StatusTarget.Enemy)] Weaken, // 약화: 몬스터 공격력 감소
    [Status(StatusTarget.Player)] Boost, // 강화: 플레이어 공격 피해 증가

    // 12/20 전찬우 · 보석 등 기존 효과 번호가 밀리지 않도록 ManaCharge를 끝으로 이동 · AI 검토 시 사용자에게 공유
    // [Status(StatusTarget.Player)] ManaCharge, // 마나 충전: 쓰는 즉시 마나 회복, 지속 턴 동안 턴 시작마다 다시 회복
    // 보석 효과 (가방에 놓아 두면 옆 아이템을 강화. 전투에서 직접 쓰지 않음)
    AdjacentAttackBonus,    // 붙어 있는 무기 공격 +
    RowBlockBonus,          // 같은 줄 방어구 방어도 +
    ColumnAttackBonus,      // 같은 칸 줄 무기 공격 +

    // 12/18 전찬우 수정 · 가방 조합 21종 효과 키 추가 · AI 확인 시 사용자에게 변경 안내
    ArcaneDamage, SealBuff, MassWeaken,
    SiegeHammer, WindBow, SteelCrossbow, Flail, Censer,
    Crescent, Feather, TwinRuby, EchoPearl,
    // PulseCore, StraightPipe, ElbowPipe, ForkPipe, Gate, Ember, Moonwell,
    // 맥동 코어의 전류 부품. 새 관은 [Current(CurrentPart.Pipe)] 를 붙이면 관으로 인식되고 덩굴에 묶이지 않는다
    [Current(CurrentPart.Core)] PulseCore,
    [Current(CurrentPart.Pipe)] StraightPipe,
    [Current(CurrentPart.Pipe)] ElbowPipe,
    [Current(CurrentPart.Pipe)] ForkPipe,
    Gate, Ember, Moonwell,
    RemedyPouch, GamblerDie, BladeWheel, SealedPact, ArenaToken,
    // 12/19 전찬우 · 인접 그로기 보석, 기존 순번 유지 · AI 확인 시 사용자에게 변경 안내
    WedgeAmber,
    // 12/20 전찬우 · 기존 효과 번호 유지 · AI 검토 시 사용자에게 공유
    [Status(StatusTarget.Player)] ManaCharge, // 마나 충전: 쓰는 즉시 마나 회복, 지속 턴 동안 턴 시작마다 다시 회복
    [Current(CurrentPart.Pipe)] ChargePipe, // 증폭관: 직선으로 잇고, 지나가는 맥동 코어 전류를 한 번 늘린다
    [Current(CurrentPart.Pipe)] ValvePipe,  // 밸브관: T자의 두 갈래 중 열린 쪽으로만 전류를 모두 보내고, 전투 중 누르면 열린 쪽이 바뀐다
    [Current(CurrentPart.Pipe)] CopyPipe,   // 복제관: 직선으로 잇고, 전류가 다음에 발동하는 장비를 줄어든 효과로 한 번 더 발동시킨다
    [Current(CurrentPart.Pipe)] ResetPipe,  // 초기화관: 직선으로 잇고, 지나는 전류를 정해진 양으로 되돌려 이미 쓴 무기를 다시 발동할 수 있게 한다
    [Current(CurrentPart.Pipe)] CrossPipe,  // 교차관: 가로 전류와 세로 전류를 섞지 않고 각각 곧게 통과시킨다
    [Current(CurrentPart.Pipe)] ResonancePipe, // 공명관: 직선으로 잇고, 상하좌우에 놓인 보석 수만큼 다음에 발동하는 무기의 피해나 방패의 방어도를 늘린다
    [Current(CurrentPart.Pipe)] OverheatPipe, // 과열관: 직선으로 잇고, 지나간 전류로 발동하는 무기의 피해와 방패의 방어도를 가까울수록 크게 늘린다
}

/// <summary>상태 효과 표시: 이 효과는 상태 중계기를 통해 target 쪽에 걸린다</summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class StatusAttribute : Attribute
{
    public StatusTarget Target { get; }
    public StatusAttribute(StatusTarget target) => Target = target;
}

/// <summary>전류 부품의 종류. Core 는 전류를 내보내는 맥동 코어, Pipe 는 전류를 잇는 관</summary>
public enum CurrentPart { Core, Pipe }

/// <summary>전류 부품 표시: 이 효과는 맥동 코어의 전류를 만들거나 잇는다</summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class CurrentAttribute : Attribute
{
    public CurrentPart Part { get; }
    public CurrentAttribute(CurrentPart part) => Part = part;
}

/// <summary>EffectKey 보조 기능 (시트 글자 ↔ enum, 상태 효과 정보, 전류 부품 정보)</summary>
public static class EffectKeys
{
    private static Dictionary<EffectKey, StatusTarget> statusTargets; // 상태 효과 → 받는 쪽 (처음 쓸 때 한 번 만든다)
    private static Dictionary<EffectKey, CurrentPart> currentParts; // 전류 부품 → 종류 (처음 쓸 때 한 번 만든다)
    private static readonly HashSet<string> warned = new HashSet<string>(); // 경고를 이미 띄운 글자

    /// <summary>
    /// 시트 글자를 EffectKey 로 바꾼다. 비어 있으면 None, 알아볼 수 없으면 Unknown (콘솔 경고 한 번).
    /// 대소문자·앞뒤 공백은 무시한다.
    /// </summary>
    public static EffectKey Parse(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return EffectKey.None;
        if (TryParse(text, out EffectKey key)) return key;
        if (warned.Add(text)) Debug.LogWarning($"[EffectKey] 알 수 없는 effectKey '{text}'. EffectKey enum 에 있는 이름인지 확인하세요.");
        return EffectKey.Unknown;
    }

    /// <summary>시트 글자가 EffectKey 의 이름이면 true (Unknown 은 제외)</summary>
    public static bool TryParse(string text, out EffectKey key)
    {
        key = EffectKey.Unknown;
        if (string.IsNullOrWhiteSpace(text)) return false;
        return Enum.TryParse(text.Trim(), true, out key) && key != EffectKey.Unknown && Enum.IsDefined(typeof(EffectKey), key);
    }

    /// <summary>상태 효과이면 true 와 받는 쪽</summary>
    public static bool IsStatus(this EffectKey key, out StatusTarget target)
    {
        if (statusTargets == null) BuildStatusTargets();
        return statusTargets.TryGetValue(key, out target);
    }

    /// <summary>전류 부품이면 true 와 부품의 종류</summary>
    public static bool IsCurrent(this EffectKey key, out CurrentPart part)
    {
        if (currentParts == null) BuildCurrentParts();
        return currentParts.TryGetValue(key, out part);
    }

    /// <summary>시트에 쓸 수 있는 이름 목록 (Unknown 제외). 오류 메시지·에디터 드롭다운용</summary>
    public static string[] Names()
    {
        var names = new List<string>();
        foreach (EffectKey key in Enum.GetValues(typeof(EffectKey)))
            if (key != EffectKey.Unknown) names.Add(key.ToString());
        return names.ToArray();
    }

    // [Current] 가 붙은 enum 값을 모아 표를 만든다
    private static void BuildCurrentParts()
    {
        currentParts = new Dictionary<EffectKey, CurrentPart>();
        foreach (FieldInfo field in typeof(EffectKey).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            var current = field.GetCustomAttribute<CurrentAttribute>();
            if (current != null) currentParts[(EffectKey)field.GetValue(null)] = current.Part;
        }
    }

    // [Status] 가 붙은 enum 값을 모아 표를 만든다
    private static void BuildStatusTargets()
    {
        statusTargets = new Dictionary<EffectKey, StatusTarget>();
        foreach (FieldInfo field in typeof(EffectKey).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            var status = field.GetCustomAttribute<StatusAttribute>();
            if (status != null) statusTargets[(EffectKey)field.GetValue(null)] = status.Target;
        }
    }
}

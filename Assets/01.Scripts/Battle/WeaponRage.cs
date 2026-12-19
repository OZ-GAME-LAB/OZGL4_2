// 12/20 전찬우 · 분노 판정은 BattlePack의 불사조의 도끼만 사용 · AI 검토 시 사용자에게 공유
/*
using System;
using System.Collections.Generic;

/// <summary>
/// 무기 분노 수치 보관. 분노는 플레이어가 아니라 가방 안의 무기 한 개(BagItem 인스턴스)마다 따로 쌓인다.
/// 같은 종류 무기가 두 개 있어도 각각 따로 센다 (BagItem.Uid 로 구분).
///
/// 규칙 수치는 WeaponRageSettings 에서 읽는다. 설정이 없으면 WeaponRageSettings.Fallback 을 쓴다.
/// 전투 연결(BattleHudBridge)이 피격 시 AddHit, 무기 공격 시 BonusOf → Consume 순서로 부른다.
/// </summary>
public sealed class WeaponRage
{
    private readonly Dictionary<int, int> rageByUid = new Dictionary<int, int>(); // 무기 Uid → 지금 분노
    private WeaponRageSettings settings;

    /// <summary>분노가 바뀜 (가방 설명 갱신용)</summary>
    public event Action Changed;

    public WeaponRage(WeaponRageSettings settings) => this.settings = settings;

    /// <summary>사용할 설정 에셋을 바꾼다 (null 이면 기본 규칙)</summary>
    public WeaponRageSettings Settings
    {
        get => settings;
        set => settings = value;
    }

    /// <summary>방어도에 막힌 공격도 피격으로 셀지</summary>
    public bool CountBlockedHits => settings != null && settings.CountBlockedHits;

    /// <summary>전투가 시작될 때 분노를 비울지</summary>
    public bool ResetEachBattle => settings == null || settings.ResetEachBattle;

    /// <summary>분노를 쓰는 무기인지 (무기 분류 + 피해 효과 + 쌓이는 양이 1 이상)</summary>
    public bool Uses(BagItem item) =>
        item != null
        && item.Record.category == ItemCategory.Weapon
        && item.Record.Effect is EffectKey.PhysicalDamage or EffectKey.Pierce
        && RuleOf(item).gainPerHit > 0;

    /// <summary>이 무기의 지금 분노</summary>
    public int Get(BagItem item) =>
        item != null && rageByUid.TryGetValue(item.Uid, out int rage) ? rage : 0;

    /// <summary>이 무기로 지금 공격하면 더해질 피해 (분노 × 분노당 피해)</summary>
    public int BonusOf(BagItem item) => Uses(item) ? Get(item) * RuleOf(item).damagePerRage : 0;

    /// <summary>
    /// 플레이어가 피해를 한 번 받음: 가방 안의 분노 무기마다 분노를 쌓는다 (최대치까지).
    /// 하나라도 바뀌었으면 true.
    /// </summary>
    public bool AddHit(IEnumerable<BagItem> bagItems)
    {
        if (bagItems == null) return false;
        bool changed = false;
        foreach (var item in bagItems)
        {
            if (!Uses(item)) continue;
            WeaponRageSettings.Rule rule = RuleOf(item);
            int before = Get(item);
            int after = before + rule.gainPerHit;
            if (rule.maxRage > 0 && after > rule.maxRage) after = rule.maxRage;
            if (after == before) continue;
            rageByUid[item.Uid] = after;
            changed = true;
        }
        if (changed) Changed?.Invoke();
        return changed;
    }

    /// <summary>이 무기로 공격함: 분노를 0 으로 되돌린다</summary>
    public void Consume(BagItem item)
    {
        if (item == null || !rageByUid.Remove(item.Uid)) return;
        Changed?.Invoke();
    }

    /// <summary>모든 무기의 분노를 비운다</summary>
    public void Clear()
    {
        if (rageByUid.Count == 0) return;
        rageByUid.Clear();
        Changed?.Invoke();
    }

    // 아이템 ID 에 맞는 규칙 (설정이 없으면 기본 규칙)
    private WeaponRageSettings.Rule RuleOf(BagItem item) =>
        settings != null ? settings.RuleFor(item.Record.id) : WeaponRageSettings.Fallback;
}
*/

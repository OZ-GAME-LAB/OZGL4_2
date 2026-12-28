using System;
using System.Linq;
using UnityEngine;

// 12/18 전찬우 수정 · 보조·이벤트 분류 추가, 기존 순번 유지 · AI 확인 시 사용자에게 변경 안내
// public enum ItemCategory { Weapon, Armor, Gem, Consumable }
public enum ItemCategory { Weapon, Armor, Gem, Consumable, Support, Event }
public enum WeaponType { None, AllTiers, FromTier2, Tier3Only, Special }
public enum ItemTier { Tier1, Tier2, Tier3 }
public enum AttackStyle { Melee, Ranged, Magic } // 12/22 신영준 수정 공격 무기 분류

[Serializable]
public struct ItemRecord
{
    [Min(1)] public int id;
    public string displayName;
    public ItemCategory category;
    public ItemTier tier;
    [Min(0)] public int manaCost;
    [EffectKeyPopup] public string effectKey; // 시트·에셋에는 글자로 저장. 코드에서는 Effect(enum)로 읽는다
    public int value;
    [Min(0)] public int duration;
    [Min(1)] public int width, height;
    [TextArea] public string description;
    public string shape;
    public WeaponType weaponType;
    [Min(0)] public int weaponFamilyId;

    // 획득·저장은 고유 id로 구분하고 전투 규칙과 해금은 원형을 공유한다.
    public int FamilyId => IsTierWeapon ? weaponFamilyId : id;
    public bool IsTierWeapon => category == ItemCategory.Weapon && weaponFamilyId > 0;
    public int WeaponTier => IsTierWeapon ? (int)tier + 1 : WeaponTiers.SingleRank(id);
    public bool HasWeaponTiers => weaponType is WeaponType.AllTiers or WeaponType.FromTier2 or WeaponType.Tier3Only;

    /// <summary>effectKey 글자를 enum 으로 읽은 값. 알아볼 수 없는 글자면 EffectKey.Unknown</summary>
    public EffectKey Effect => EffectKeys.Parse(effectKey);

    public string ShapeText => string.IsNullOrEmpty(shape) && (long)width * height <= 1024
        ? string.Join("/", Enumerable.Repeat(new string('1', width), height))
        : shape;

    public bool IsOccupied(int x, int y)
    {
        if (x < 0 || y < 0 || x >= width || y >= height) return false;
        if (string.IsNullOrEmpty(shape)) return true;
        long index = y * ((long)width + 1) + x;
        return index < shape.Length && shape[(int)index] == '1';
    }
}

public sealed class ItemData : ScriptableObject
{
    [SerializeField] private ItemRecord data;
    public ItemRecord Data => data;

    // 아이템 이미지. 시트와 동기화하지 않는 Unity 전용 값이라 ItemRecord 밖에 둔다.
    // 여러 칸 아이템은 이 이미지를 width x height 영역 전체에 그린다.
    [SerializeField] private Sprite icon;
    public Sprite Icon => icon;

    [SerializeField] private AttackStyle _attackStyle; // 12/22 신영준 수정 공격 무기 분류
    public AttackStyle AttackStyle => _attackStyle;

#if UNITY_EDITOR
    public void SetData(ItemRecord record, AttackStyle? attackStyle = null)
    {
        data = record;
        if (attackStyle.HasValue) _attackStyle = attackStyle.Value;
    }
#endif
}

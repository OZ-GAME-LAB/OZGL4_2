using UnityEngine;

public class PlayerWeaponVisual : MonoBehaviour
{
    [Header("무기 모델 (프리팹 안에서 연결)")]
    [SerializeField] private GameObject _sword;
    [SerializeField] private GameObject _shield;
    [SerializeField] private GameObject _bow;

    private AttackStyle _currentStyle = AttackStyle.Melee;

    public AttackStyle CurrentStyle
    {
        get { return _currentStyle; }
    }

    private void Awake()
    {
        ApplyStyle();
    }

    public void Equip(AttackStyle style)
    {
        if (_currentStyle == style) return;

        _currentStyle = style;
        ApplyStyle();
    }

    private void ApplyStyle()
    {
        bool isMelee = _currentStyle == AttackStyle.Melee;
        bool isRanged = _currentStyle == AttackStyle.Ranged;

        SetModelActive(_sword, isMelee, "Sword");
        SetModelActive(_shield, isMelee, "Shield");
        SetModelActive(_bow, isRanged, "Bow");
    }

    private void SetModelActive(GameObject model, bool isActive, string slotName)
    {
        if (model == null)
        {
            Debug.LogWarning($"PlayerWeaponVisual 의 {slotName} 칸이 비어 있습니다.", this);
            return;
        }

        model.SetActive(isActive);
    }

#if UNITY_EDITOR

    [ContextMenu("테스트: 근거리")]
    private void TestMelee()
    {
        Equip(AttackStyle.Melee);
    }

    [ContextMenu("테스트: 원거리")]
    private void TestRanged()
    {
        Equip(AttackStyle.Ranged);
    }

    [ContextMenu("테스트: 마법")]
    private void TestMagic()
    {
        Equip(AttackStyle.Magic);
    }
#endif
}

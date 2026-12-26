using UnityEngine;
// 12/26 전찬우 · 모험가 무기 표시와 전환 처리. AI 검토 시 사용자에게 공유.
using UnityEngine.Animations;

public class PlayerWeaponVisual : MonoBehaviour
{
    [Header("무기 모델 (프리팹 안에서 연결)")]
    [SerializeField] private GameObject _sword;
    [SerializeField] private GameObject _shield;
    [SerializeField] private GameObject _bow;

    private AttackStyle _currentStyle = AttackStyle.Melee;

    internal bool HasLoadout => _sword && _shield && _bow;
    internal Transform Sword => _sword.transform;
    internal Transform Shield => _shield.transform;
    internal Transform Bow => _bow.transform;

    internal MeshRenderer EquippedBlade => _sword ? _sword.GetComponentInChildren<MeshRenderer>() : null;

    // 검기와 강화광이 같은 날끝을 따라가도록 장착된 검의 로컬 좌표로 구한다.
    internal Vector3 BladeTip(MeshRenderer blade)
    {
        var b = blade.localBounds;
        var e = b.extents;
        var length = e.x > e.y && e.x > e.z ? Vector3.right * e.x :
            e.y > e.z ? Vector3.up * e.y : Vector3.forward * e.z;
        var a = Sword.InverseTransformPoint(blade.transform.TransformPoint(b.center - length));
        var z = Sword.InverseTransformPoint(blade.transform.TransformPoint(b.center + length));
        return a.sqrMagnitude > z.sqrMagnitude ? a : z;
    }

    public AttackStyle CurrentStyle
    {
        get { return _currentStyle; }
    }

    // P09의 무기 보조 본은 원본 클립의 root/add_weapon_* 경로와 달라 움직이지 않는다.
    // 임시 장착 구간만 실제 등과 손 소켓 사이에서 넘기고, 회전은 손목을 그대로 따른다.
    private static readonly int Draw = Animator.StringToHash("BattleStart");
    private static readonly int Stow = Animator.StringToHash("Victory");
    private Animator _rig;
    private ParentConstraint _bladeLink, _shieldLink;

    private void Awake()
    {
        _rig = GetComponent<Animator>();
        if (_sword) _bladeLink = Sword.GetComponent<ParentConstraint>();
        if (_shield && Shield.parent) _shieldLink = Shield.parent.GetComponent<ParentConstraint>();
        ApplyStyle();
    }

    private void LateUpdate()
    {
        if (!_rig || !_rig.isActiveAndEnabled || !_rig.runtimeAnimatorController || _currentStyle != AttackStyle.Melee) return;
        var pose = _rig.IsInTransition(0) ? _rig.GetNextAnimatorStateInfo(0) : _rig.GetCurrentAnimatorStateInfo(0);
        float t = pose.normalizedTime;
        if (pose.shortNameHash == Draw)
        {
            // SS_Take 110프레임. 오른손이 먼저 손잡이에 닿고 왼손이 방패를 잡는다.
            Transfer(_bladeLink, Mathf.InverseLerp(3f, 5.5f, t * 110));
            Transfer(_shieldLink, Mathf.InverseLerp(6.5f, 14f, t * 110));
        }
        else if (pose.shortNameHash == Stow)
        {
            // SS_Put 60프레임. 방패를 먼저 고정하고 검을 돌려 등 뒤로 보낸다.
            Transfer(_shieldLink, Mathf.InverseLerp(18f, 7f, t * 60));
            Transfer(_bladeLink, Mathf.InverseLerp(49f, 42f, t * 60));
        }
    }

    private static void Transfer(ParentConstraint link, float grip)
    {
        if (!link || !link.constraintActive || link.sourceCount < 3) return;
        var hand = link.GetSource(0).sourceTransform;
        var back = link.GetSource(1).sourceTransform;
        if (!hand || !back) return;
        float weight = Mathf.SmoothStep(0, 1, grip);
        link.transform.SetPositionAndRotation(Vector3.Lerp(back.position, hand.position, weight),
            Quaternion.Slerp(back.rotation, hand.rotation, weight));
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

using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 머리 위에 뜨는 체력바. 채우기 이미지와 HP 글자, 상태 글자를 갱신한다.
/// HealthBar 프리팹(02.Prefabs/HealthBar)의 루트에 WorldUIFollower 와 함께 붙어 있다.
/// 몬스터·플레이어 등 어떤 대상이든 Create() 로 생성해서 붙일 수 있다.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public sealed class OverheadHealthBar : MonoBehaviour
{
    [SerializeField] private Image fill;
    [SerializeField] private TMP_Text healthText, statusText;

    private WorldUIFollower follower;

    /// <summary>
    /// 체력바 프리팹을 생성해서 대상을 따라가게 한다.
    /// parent 는 World Space 캔버스(예: WorldCanvas)여야 화면에 보인다.
    /// cam 을 비우면 Camera.main 을 쓴다.
    /// </summary>
    public static OverheadHealthBar Create(OverheadHealthBar prefab, Transform parent, Transform target, Camera cam = null)
    {
        if (prefab == null) return null;

        // 캔버스 기준 크기를 그대로 쓰도록 로컬 값을 유지한 채 붙인다.
        OverheadHealthBar bar = Instantiate(prefab, parent, false);
        bar.name = target != null ? $"{prefab.name} ({target.name})" : prefab.name;
        bar.Follow(target, cam);
        return bar;
    }

    /// <summary>따라갈 대상과 카메라를 바꾼다. 프리팹에 WorldUIFollower 가 없으면 아무것도 하지 않는다.</summary>
    public void Follow(Transform target, Camera cam = null)
    {
        if (follower == null && !TryGetComponent(out follower)) return;

        follower.SetTarget(target);
        follower.SetCamera(cam != null ? cam : Camera.main);
    }

    /// <summary>채우기 비율과 "HP 현재 / 최대" 글자를 갱신한다.</summary>
    public void SetHealth(int hp, int maxHP)
    {
        fill.fillAmount = Mathf.Clamp01((float)hp / maxHP);
        healthText.text = $"HP  {hp} / {maxHP}";
    }

    /// <summary>체력바 아래 상태 글자(다음 행동, 방어도 등)를 바꾼다.</summary>
    public void SetStatus(string status)
    {
        statusText.text = status;
    }
}

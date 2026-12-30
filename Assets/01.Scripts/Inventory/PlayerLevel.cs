using System;
using UnityEngine;

/// <summary>
/// 플레이어 경험치와 레벨.
/// 전투 보상으로 AddExp 를 부르면, 필요 경험치를 채울 때마다 레벨이 오르고 LeveledUp 이벤트가 발생한다.
/// 가방 확장(PlayerBag)은 이 이벤트를 받아 확장 칸을 지급한다.
/// </summary>
public class PlayerLevel : MonoBehaviour
{
    [SerializeField, Min(1)] private int startLevel = 1;

    [Tooltip("레벨 n → n+1 에 필요한 경험치. 0번 칸이 1→2레벨. 목록보다 높은 레벨은 마지막 값을 계속 쓴다.")]
    [SerializeField] private int[] expToNextLevel = { 10, 20, 30, 40 };

    static readonly int[] StoryExpToNextLevel = { 10, 14, 18, 18 };
    internal bool UsesStoryGrowth { get; private set; }

    [Tooltip("최대 레벨. 0 이하이면 제한 없음. 기획 초안은 5레벨(24칸)까지.")]
    [SerializeField] private int maxLevel = 5;

    /// <summary>(현재 경험치, 다음 레벨까지 필요 경험치)</summary>
    public event Action<int, int> ExpChanged;

    /// <summary>(새 레벨, 이번에 오른 레벨 수). 경험치를 한꺼번에 많이 받으면 2 이상일 수 있다.</summary>
    public event Action<int, int> LeveledUp;

    public int Level { get; private set; }
    public int Exp { get; private set; }
    public bool IsMaxLevel => maxLevel > 0 && Level >= maxLevel;

    /// <summary>현재 레벨에서 다음 레벨까지 필요한 경험치</summary>
    public int ExpToNext
    {
        get
        {
            var costs = UsesStoryGrowth ? StoryExpToNextLevel : expToNextLevel;
            if (costs == null || costs.Length == 0) return int.MaxValue;
            int index = Mathf.Clamp(Level - 1, 0, costs.Length - 1);
            return Mathf.Max(1, costs[index]);
        }
    }

    private void Awake()
    {
        Level = startLevel;
        Exp = 0;
    }

    /// <summary>경험치를 더하고, 필요한 만큼 레벨을 올린다.</summary>
    public void AddExp(int amount)
    {
        if (amount <= 0 || IsMaxLevel) return;

        Exp += amount;
        int gained = 0;
        while (!IsMaxLevel && Exp >= ExpToNext)
        {
            Exp -= ExpToNext;
            Level++;
            gained++;
        }
        if (IsMaxLevel) Exp = 0;

        ExpChanged?.Invoke(Exp, ExpToNext);
        if (gained > 0) LeveledUp?.Invoke(Level, gained);
    }

    /// <summary>회차 재시작 등에서 레벨을 처음으로 되돌린다.</summary>
    public void ResetLevel() => ResetLevel(false);

    internal void ResetLevel(bool storyGrowth) => RestoreRun(startLevel, 0, storyGrowth);

    /// <summary>저장된 판의 레벨과 경험치로 맞춘다. 레벨업 보상은 다시 주지 않는다</summary>
    internal void RestoreRun(int level, int exp, bool storyGrowth)
    {
        UsesStoryGrowth = storyGrowth;
        Level = level;
        Exp = exp;
        ExpChanged?.Invoke(Exp, ExpToNext);
    }

    // 인스펙터 우클릭 메뉴: 플레이 중 레벨업을 바로 시험할 때 사용
    [ContextMenu("테스트/레벨업 1회")]
    private void DebugLevelUp() => AddExp(ExpToNext - Exp);
}

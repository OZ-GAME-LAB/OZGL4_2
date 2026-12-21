using System;
using System.Collections;
using System.Collections.Generic;
using OZGL4.BattleCore;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// 투기장 전투 규칙. BattleDemo 하나로 전투를 연속으로 이어 간다.
///
/// 규칙 (수치는 Inspector 에서 조정)
/// - 연속 fights 개(기본 3전)의 전투를 차례로 치른다.
/// - 전투 사이에 HP 를 회복하지 않는다 (PlayerStatus 를 건드리지 않고 다음 전투를 바로 연다).
///   MP 채우기·방어도 초기화는 평소처럼 전투 턴 규칙이 한다.
/// - 이긴 횟수를 기록한다: 이번 도전(Wins), 최고 기록(BestWins), 누적 승리(TotalWins). 최고·누적은 PlayerPrefs 에 저장.
/// - 한 번이라도 지면 그 자리에서 도전이 끝난다 (Failed). 모두 이기면 Cleared.
///
/// 연결
/// - 같은 씬의 BattleDemo 를 넣고, 투기장 입장 버튼 등에서 StartArena() 를 부른다.
/// - 투기장 중에는 BattleDemo 의 won / lost UnityEvent(지도 쪽)를 막고, 끝나면 cleared / failed 를 부른다.
/// - 전투 결과 버튼(BattleDemo.Finish)을 누를 때마다 다음 전투로 넘어간다.
/// </summary>
public sealed class ArenaRun : MonoBehaviour
{
    /// <summary>투기장 한 판의 상대 (층 = 몬스터 시트 라운드, 등급)</summary>
    [Serializable]
    public struct Fight
    {
        [Tooltip("몬스터 시트 라운드(층). 이 라운드의 무리가 나온다")]
        [Min(0)] public int round;
        [Tooltip("몬스터 등급")]
        public MonsterGrade grade;
    }

    [Header("연결")]
    [SerializeField] private BattleDemo battleDemo;
    [Tooltip("도전 시작 시 HP·MP 를 가득 채울 플레이어 (비우거나 Reset Player On Start 를 끄면 지금 상태 그대로 시작)")]
    [SerializeField] private PlayerStatus playerStatus;

    [Header("규칙")]
    [Tooltip("연속으로 치를 전투 상대. 개수 = 전투 수 (기본 3전)")]
    [SerializeField] private List<Fight> fights = new List<Fight>
    {
        new Fight { round = 1, grade = MonsterGrade.Normal },
        new Fight { round = 2, grade = MonsterGrade.Normal },
        new Fight { round = 3, grade = MonsterGrade.Normal },
    };
    [Tooltip("켜면 도전을 시작할 때 플레이어 HP·MP 를 가득 채운다. 전투 사이에는 어느 쪽이든 회복하지 않는다")]
    [SerializeField] private bool resetPlayerOnStart = false;

    [Header("기록 (PlayerPrefs 키)")]
    [SerializeField] private string bestWinsKey = "Arena.BestWins";
    [SerializeField] private string totalWinsKey = "Arena.TotalWins";

    [Header("결과 (지도·보상 쪽에서 연결)")]
    [Tooltip("한 판 이길 때마다 (지금까지 이긴 횟수)")]
    [SerializeField] private UnityEvent<int> fightWon;
    [Tooltip("모든 전투를 이김 (이긴 횟수)")]
    [SerializeField] private UnityEvent<int> cleared;
    [Tooltip("중간에 짐 (그때까지 이긴 횟수)")]
    [SerializeField] private UnityEvent<int> failed;

    /// <summary>도전 중인지</summary>
    public bool Running { get; private set; }

    /// <summary>이번 도전에서 이긴 횟수</summary>
    public int Wins { get; private set; }

    /// <summary>지금 몇 번째 전투인지 (1부터. 도전 전이면 0)</summary>
    public int CurrentFight { get; private set; }

    /// <summary>전체 전투 수</summary>
    public int FightCount => fights.Count;

    /// <summary>지금까지의 최고 연승 기록 (저장됨)</summary>
    public int BestWins => PlayerPrefs.GetInt(bestWinsKey, 0);

    /// <summary>투기장에서 이긴 전투 누적 수 (저장됨)</summary>
    public int TotalWins => PlayerPrefs.GetInt(totalWinsKey, 0);

    /// <summary>한 판 이김 (이긴 횟수)</summary>
    public event Action<int> FightWon;

    /// <summary>도전이 끝남 (true = 전부 이김, 이긴 횟수)</summary>
    public event Action<bool, int> Ended;

    private void OnDisable()
    {
        // 도전 중에 꺼지면 BattleDemo 를 원래대로 돌려 놓는다
        if (Running) StopArena();
    }

    // ───────────── 도전 시작 / 중단 ─────────────

    /// <summary>투기장 도전을 시작한다. 첫 전투를 바로 연다.</summary>
    public void StartArena()
    {
        if (battleDemo == null)
        {
            Debug.LogError("[ArenaRun] Battle Demo 를 넣어 주세요.", this);
            return;
        }
        if (fights.Count == 0)
        {
            Debug.LogError("[ArenaRun] 전투 상대(fights)가 비어 있습니다.", this);
            return;
        }
        if (Running) StopArena();

        if (resetPlayerOnStart && playerStatus != null) playerStatus.ResetStatus();

        Running = true;
        Wins = 0;
        CurrentFight = 0;
        battleDemo.HoldResultEvents = true;
        battleDemo.Finished += OnBattleFinished;
        BeginNextFight();
    }

    /// <summary>도전을 중단한다 (기록은 남기지 않는다). 지도 쪽 이벤트 막기를 푼다.</summary>
    public void StopArena()
    {
        StopAllCoroutines();
        if (battleDemo != null)
        {
            battleDemo.Finished -= OnBattleFinished;
            battleDemo.HoldResultEvents = false;
        }
        Running = false;
    }

    // ───────────── 진행 ─────────────

    // 다음 상대와 전투를 연다. HP 는 이전 전투가 끝난 상태 그대로다.
    private void BeginNextFight()
    {
        Fight fight = fights[CurrentFight];
        CurrentFight++;
        Debug.Log($"[ArenaRun] {CurrentFight}/{fights.Count} 번째 전투 ({fight.round}층 {fight.grade})", this);
        battleDemo.Begin(fight.round, fight.grade);
    }

    // 결과 버튼을 눌러 전투가 끝남: 이기면 기록 후 다음 전투, 지면 도전 끝
    private void OnBattleFinished(bool victory)
    {
        if (!Running) return;

        if (!victory)
        {
            Finish(false);
            return;
        }

        Wins++;
        PlayerPrefs.SetInt(totalWinsKey, TotalWins + 1);
        SaveBest();
        FightWon?.Invoke(Wins);
        fightWon?.Invoke(Wins);

        if (CurrentFight >= fights.Count)
        {
            Finish(true);
            return;
        }

        // BattleDemo.Finish 가 이 이벤트 뒤에 무대의 몬스터를 지우므로, 한 프레임 뒤에 다음 전투를 연다
        StartCoroutine(BeginNextFightLater());
    }

    private IEnumerator BeginNextFightLater()
    {
        yield return null;
        if (Running) BeginNextFight();
    }

    // 도전 끝: 지도 쪽 이벤트 막기를 풀고 결과를 알린다
    private void Finish(bool allWon)
    {
        int wins = Wins;
        StopArena();
        PlayerPrefs.Save();
        Debug.Log($"[ArenaRun] 투기장 {(allWon ? "완주" : "패배")} · {wins}승 (최고 {BestWins}승)", this);
        Ended?.Invoke(allWon, wins);
        if (allWon) cleared?.Invoke(wins);
        else failed?.Invoke(wins);
    }

    // 이번 도전 승리 수가 최고 기록보다 크면 저장한다
    private void SaveBest()
    {
        if (Wins > BestWins) PlayerPrefs.SetInt(bestWinsKey, Wins);
    }
}

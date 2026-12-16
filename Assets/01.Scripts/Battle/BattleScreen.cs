using OZGL4.BattleCore;
using TMPro;
using UnityEngine.UI;

/// <summary>
/// 전투 UI (플레이어 체력바, 공용 적 체력바, 공격·방어·턴 종료 버튼, 결과 버튼).
/// 전투 진행의 Changed 이벤트와 플레이어 상태 이벤트를 듣고 화면만 갱신한다. HP를 직접 바꾸지 않는다.
/// 버튼 입력은 BattleDemo 가 받아 진행의 명령으로 넘긴다.
/// </summary>
public sealed class BattleScreen
{
    private readonly PlayerStatus player;
    private readonly OverheadHealthBar playerBar, enemyBar;      // enemyBar 는 없어도 된다
    private readonly Button attackButton, blockButton, turnEndButton, restartButton;
    private readonly TMP_Text restartText;
    private BattleController bound;

    public BattleScreen(PlayerStatus player, OverheadHealthBar playerBar, OverheadHealthBar enemyBar,
        Button attackButton, Button blockButton, Button turnEndButton, Button restartButton, TMP_Text restartText)
    {
        this.player = player;
        this.playerBar = playerBar;
        this.enemyBar = enemyBar;
        this.attackButton = attackButton;
        this.blockButton = blockButton;
        this.turnEndButton = turnEndButton;
        this.restartButton = restartButton;
        this.restartText = restartText;
    }

    /// <summary>플레이어 HP·MP·방어도 이벤트 구독 (BattleDemo 가 살아 있는 동안 한 번)</summary>
    public void ListenPlayer()
    {
        player.HpChanged += OnHpChanged;
        player.MpChanged += OnMpChanged;
        player.BlockChanged += OnBlockChanged;
        player.Died += Refresh;
    }

    /// <summary>플레이어 이벤트 구독 해제</summary>
    public void StopListeningPlayer()
    {
        player.HpChanged -= OnHpChanged;
        player.MpChanged -= OnMpChanged;
        player.BlockChanged -= OnBlockChanged;
        player.Died -= Refresh;
    }

    /// <summary>이번 전투 진행을 구독한다. 이전 전투 구독은 풀린다.</summary>
    public void Bind(BattleController controller)
    {
        Unbind();
        bound = controller;
        bound.Changed += Refresh;
        Refresh();
    }

    /// <summary>전투 진행 구독을 푼다.</summary>
    public void Unbind()
    {
        if (bound == null) return;
        bound.Changed -= Refresh;
        bound = null;
    }

    /// <summary>현재 상태로 버튼·글자를 다시 그린다.</summary>
    public void Refresh()
    {
        if (bound == null) return;

        // 버튼·체력바는 씬에서 빼도 되도록 비어 있으면 건너뛴다
        if (attackButton) attackButton.interactable = bound.CanAct;
        if (blockButton) blockButton.interactable = bound.CanAct;
        if (turnEndButton) turnEndButton.interactable = !bound.Finished;

        if (playerBar)
        {
            playerBar.SetHealth(player.CurrentHp, player.MaxHp);
            playerBar.SetStatus($"MP {player.CurrentMp}/{player.MaxMp}   Block {player.CurrentBlock}");
        }

        // 씬에 공용 적 체력바가 연결되어 있을 때만 적 전체 HP를 보여 준다.
        if (enemyBar)
        {
            enemyBar.SetHealth(bound.EnemyHp, bound.EnemyMaxHp);
            enemyBar.SetStatus(bound.Finished ? "Battle over" : $"Next: Attack  {bound.PendingDamage}");
        }

        if (restartButton) restartButton.gameObject.SetActive(bound.Finished);
        if (bound.Finished && restartText)
            restartText.text = bound.Phase == BattlePhase.Lost ? "Defeat / Title" : "Victory / Continue";
    }

    private void OnHpChanged(int current, int max)
    {
        if (playerBar) playerBar.SetHealth(current, max);
    }
    private void OnMpChanged(int current, int max) => Refresh();
    private void OnBlockChanged(int block) => Refresh();
}

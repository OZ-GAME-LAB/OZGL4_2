using OZGL4.BattleCore;

/// <summary>
/// 플레이어 담당의 PlayerStatus 를 전투 진행이 쓰는 IBattlePlayer 로 이어 준다.
/// 전투 코드는 PlayerStatus 를 직접 알지 않고, 플레이어 코드는 전투 코드를 알지 않는다.
///
/// 상태 효과: PlayerStatus 가 IPlayerStatusReceiver 를 구현하면 플레이어 대상 상태(중독, 마나 봉인 ...)를 그대로 넘긴다.
/// 구현하지 않았으면 아무 상태도 받지 않는다고 답하고, 강화(Boost)처럼 전투 안에서만 쓰는 상태는
/// BattleController 의 기본 수신기(PlayerBattleBuffs)가 처리한다.
/// PlayerStatus 가 IStatusTurnListener / IStatusReset 도 구현하면 턴 시작 알림·전투 끝 정리도 넘긴다.
/// </summary>
public sealed class PlayerStatusBattleAdapter : IBattlePlayer, IPlayerStatusReceiver, IStatusTurnListener, IStatusReset
{
    private readonly PlayerStatus status;

    public PlayerStatusBattleAdapter(PlayerStatus status) => this.status = status;

    public bool IsDead => status.IsDead;
    public int CurrentHp => status.CurrentHp;
    public int CurrentBlock => status.CurrentBlock;

    public bool CanUseMp(int amount) => status.CanUseMp(amount);
    public void UseMp(int amount) => status.UseMp(amount);
    public void AddBlock(int amount) => status.AddBlock(amount);
    public void TakeDamage(int amount) => status.TakeDamage(amount);
    public void Heal(int amount) => status.Heal(amount);
    public void RestoreMp(int amount) => status.RestoreMp(amount);
    public void RefillMp() => status.RefillMp();
    public void ResetBlock() => status.ResetBlock();

    // ───────────── 상태 효과 → 플레이어 쪽 ─────────────

    // 플레이어 쪽 상태 수신기 (PlayerStatus 가 구현했을 때만)
    private IPlayerStatusReceiver PlayerStatuses => (object)status as IPlayerStatusReceiver;

    public bool Accepts(EffectKey key) => PlayerStatuses != null && PlayerStatuses.Accepts(key);

    public bool Apply(BattleStatus battleStatus, out string result)
    {
        if (PlayerStatuses == null)
        {
            result = "플레이어 쪽에서 아직 상태 효과를 받을 수 없습니다.";
            return false;
        }
        return PlayerStatuses.Apply(battleStatus, out result);
    }

    public void OnPlayerTurnStarted(int turn)
    {
        if ((object)status is IStatusTurnListener listener) listener.OnPlayerTurnStarted(turn);
    }

    public void ClearStatuses()
    {
        if ((object)status is IStatusReset reset) reset.ClearStatuses();
    }
}

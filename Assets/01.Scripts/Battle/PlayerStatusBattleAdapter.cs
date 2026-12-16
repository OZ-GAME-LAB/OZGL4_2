using OZGL4.BattleCore;

/// <summary>
/// 플레이어 담당의 PlayerStatus 를 전투 진행이 쓰는 IBattlePlayer 로 이어 준다.
/// 전투 코드는 PlayerStatus 를 직접 알지 않고, 플레이어 코드는 전투 코드를 알지 않는다.
/// </summary>
public sealed class PlayerStatusBattleAdapter : IBattlePlayer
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
}

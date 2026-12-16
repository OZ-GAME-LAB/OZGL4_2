namespace OZGL4.BattleCore
{
    /// <summary>
    /// 전투 진행이 플레이어에게 요구하는 기능.
    /// 진행은 이 인터페이스만 알고, 실제 플레이어(PlayerStatus)는 PlayerStatusBattleAdapter 가 이어 준다.
    /// 테스트할 때는 가짜 구현을 넣어 플레이어 오브젝트 없이 전투를 돌릴 수 있다.
    /// </summary>
    public interface IBattlePlayer
    {
        bool IsDead { get; }
        int CurrentHp { get; }
        int CurrentBlock { get; }

        bool CanUseMp(int amount);
        void UseMp(int amount);
        void AddBlock(int amount);
        void TakeDamage(int amount);

        // 아이템 효과: HP 회복, MP 회복
        void Heal(int amount);
        void RestoreMp(int amount);

        // 플레이어 턴 시작 시 MP 채우기·방어도 초기화
        void RefillMp();
        void ResetBlock();
    }
}

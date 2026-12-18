namespace OZGL4.BattleCore
{
    /// <summary>
    /// 플레이어 쪽 상태 수신기. 플레이어에게 거는 상태(강화, 중독 ...)를 실제로 적용하는 쪽이 구현한다.
    /// BattleStatusRelay.AddPlayerReceiver 로 등록한다.
    /// </summary>
    public interface IPlayerStatusReceiver
    {
        /// <summary>이 상태 이름을 처리할 수 있는지</summary>
        bool Accepts(EffectKey key);

        /// <summary>상태를 건다. 적용했으면 true 와 결과 문장(로그용)</summary>
        bool Apply(BattleStatus status, out string result);
    }

    /// <summary>
    /// 몬스터 쪽 상태 수신기. 몬스터에게 거는 상태(화상, 약화 ...)를 실제로 적용하는 쪽이 구현한다.
    /// 적 쪽(IEnemySide)이 이 인터페이스도 구현하면 전투 시작 때 자동으로 등록된다.
    /// </summary>
    public interface IEnemyStatusReceiver
    {
        /// <summary>이 상태 이름을 처리할 수 있는지</summary>
        bool Accepts(EffectKey key);

        /// <summary>slot 몬스터에게 상태를 건다. 적용했으면 true 와 결과 문장(로그용)</summary>
        bool Apply(int slot, BattleStatus status, out string result);
    }

    /// <summary>
    /// (선택) 플레이어 턴이 시작될 때마다 알림을 받는다. 지속 턴 줄이기, 턴마다 피해 주기 등에 쓴다.
    /// 수신기가 이 인터페이스도 구현하면 중계기가 매 플레이어 턴 시작에 부른다.
    /// </summary>
    public interface IStatusTurnListener
    {
        void OnPlayerTurnStarted(int turn);
    }

    /// <summary>
    /// (선택) 플레이어가 주는 피해를 바꾼다 (강화 등). 수신기가 이 인터페이스도 구현하면
    /// 플레이어 공격·공격 아이템의 피해가 몬스터에게 들어가기 전에 차례로 거친다.
    /// </summary>
    public interface IPlayerDamageModifier
    {
        int ModifyPlayerDamage(int damage);
    }

    /// <summary>
    /// 상태를 "걸어 달라"고 요청하는 쪽 (몬스터 행동이 플레이어에게 디버프를 거는 경우 등).
    /// 적 쪽(IEnemySide)이 이것을 구현하면 BattleController 가 요청을 받아 중계기로 넘긴다.
    /// slot = 몬스터 대상이면 그 몬스터 slot, 플레이어 대상이면 -1.
    /// </summary>
    public interface IStatusSource
    {
        event System.Action<BattleStatus, int> StatusRequested;
    }

    /// <summary>
    /// (선택) 전투가 끝날 때 상태를 지운다. 수신기가 이 인터페이스도 구현하면 전투 끝에 부른다.
    /// </summary>
    public interface IStatusReset
    {
        void ClearStatuses();
    }
}

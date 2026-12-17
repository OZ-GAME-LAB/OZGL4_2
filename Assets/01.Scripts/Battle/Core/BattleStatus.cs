namespace OZGL4.BattleCore
{
    /// <summary>상태 효과를 받는 쪽</summary>
    public enum StatusTarget
    {
        Enemy,  // 몬스터 한 마리 (slot 으로 지정)
        Player  // 플레이어
    }

    /// <summary>
    /// 전투 중에 플레이어나 몬스터에게 거는 상태 효과 하나 (화상, 약화, 강화 ...).
    /// 중계기(BattleStatusRelay)는 Key 를 해석하지 않고, Key 를 받을 수 있다고 한 쪽에 그대로 넘긴다.
    /// 상태 종류는 EffectKey enum 의 [Status] 가 붙은 값이다 (아이템 시트 effectKey 와 같은 이름).
    /// </summary>
    public readonly struct BattleStatus
    {
        public readonly EffectKey Key;       // 상태 종류
        public readonly int Amount;          // 수치 (턴당 피해, 깎을 공격력, 더할 공격력 등. 뜻은 받는 쪽이 정한다)
        public readonly int Turns;           // 지속 턴. 0 이하면 이번 전투가 끝날 때까지
        public readonly StatusTarget Target; // 받는 쪽

        public BattleStatus(EffectKey key, int amount, int turns, StatusTarget target)
        {
            Key = key;
            Amount = amount;
            Turns = turns;
            Target = target;
        }

        /// <summary>
        /// EffectKey 에 [Status(받는 쪽)] 가 붙어 있으면 그 받는 쪽으로 상태를 만든다.
        /// 상태 효과가 아니면 false.
        /// </summary>
        public static bool TryCreate(EffectKey key, int amount, int turns, out BattleStatus status)
        {
            if (key.IsStatus(out StatusTarget target))
            {
                status = new BattleStatus(key, amount, turns, target);
                return true;
            }
            status = default;
            return false;
        }

        /// <summary>지속 턴이 정해져 있는지 (false 면 전투 끝까지)</summary>
        public bool HasDuration => Turns > 0;

        public override string ToString() => HasDuration ? $"{Key} {Amount} ({Turns}턴)" : $"{Key} {Amount}";
    }
}

namespace OZGL4.BattleCore
{
    /// <summary>
    /// 전투 중 적 한 명의 현재 상태 (화면에 보여 줄 값).
    /// 실제 HP 계산은 적 쪽 구현(IEnemySide)이 하고, BattleController 가 결과를 여기에 옮겨 적는다.
    /// 무대·UI는 읽기만 하고, 바뀐 순간은 BattleController 의 이벤트로 알게 된다.
    /// </summary>
    public sealed class EnemyState
    {
        public int Slot { get; }
        public int MonsterId { get; }
        public string Name { get; }
        public int MaxHp { get; }
        public int Attack { get; }
        public int Hp { get; private set; }
        public bool IsDead => Hp == 0;

        public EnemyState(EnemySpec spec)
        {
            Slot = spec.Slot;
            MonsterId = spec.MonsterId;
            Name = spec.Name;
            MaxHp = spec.MaxHp;
            Attack = spec.Attack;
            Hp = spec.MaxHp;
        }

        // 적 쪽 구현에서 읽은 HP로 맞춘다. BattleController 안에서만 부른다.
        internal void SetHp(int hp) => Hp = hp < 0 ? 0 : (hp > MaxHp ? MaxHp : hp);
    }
}

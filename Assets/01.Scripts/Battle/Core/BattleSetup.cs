using System.Collections.Generic;

namespace OZGL4.BattleCore
{
    /// <summary>
    /// 전투에 나오는 적 한 명의 시작 값.
    /// slot 은 진행(BattleController)과 화면(BattleStage·BattleScreen)을 잇는 유일한 키다 (0부터).
    /// </summary>
    public readonly struct EnemySpec
    {
        public readonly int Slot;       // 적 자리 번호 (0, 1, 2 ...)
        public readonly int MonsterId;  // 데이터 몬스터 ID. 데이터 없이 만든 적은 0
        public readonly string Name;    // 화면에 보여 줄 이름
        public readonly int MaxHp;      // 최대 HP
        public readonly int Attack;     // 턴마다 플레이어에게 주는 피해

        public EnemySpec(int slot, int monsterId, string name, int maxHp, int attack)
        {
            Slot = slot;
            MonsterId = monsterId;
            Name = name;
            MaxHp = maxHp < 1 ? 1 : maxHp;
            Attack = attack < 0 ? 0 : attack;
        }
    }

    /// <summary>
    /// 전투 한 판의 시작 정보 (데이터만, 씬 오브젝트 참조 없음).
    /// BattleStage 가 몬스터를 만들면서 채우고, BattleController 가 이 값으로 전투를 시작한다.
    /// </summary>
    public sealed class BattleSetup
    {
        public int Round { get; }                          // 지도 층 = 몬스터 시트 라운드. 칸 정보 없이 시작하면 0
        public MonsterGrade Grade { get; }                 // 이번 전투 몬스터 등급
        public IReadOnlyList<EnemySpec> Enemies { get; }   // 적 목록 (slot 순서)
        public int PlayerAttack { get; }                   // 공격 버튼 한 번의 피해
        public int PlayerGuard { get; }                    // 방어 버튼 한 번의 방어도

        public BattleSetup(int round, MonsterGrade grade, IReadOnlyList<EnemySpec> enemies, int playerAttack, int playerGuard)
        {
            Round = round;
            Grade = grade;
            Enemies = enemies;
            PlayerAttack = playerAttack < 1 ? 1 : playerAttack;
            PlayerGuard = playerGuard < 0 ? 0 : playerGuard;
        }
    }
}

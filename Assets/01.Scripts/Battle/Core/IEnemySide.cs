using System;

namespace OZGL4.BattleCore
{
    /// <summary>적 턴에 몬스터 한 명이 한 행동의 결과 (화면·연출용)</summary>
    public readonly struct EnemyTurnStep
    {
        public readonly int Slot;          // 행동한 몬스터 slot
        public readonly string Action;     // 행동 이름 (공격, 방어, 회복 ...)
        public readonly int PlayerDamage;  // 이 행동으로 플레이어 HP가 깎인 양 (방어도에 막힌 양 제외)

        internal readonly Monsters.MonsterActionResolver.Step Ticket;

        internal EnemyTurnStep(int slot, string action, int playerDamage, Monsters.MonsterActionResolver.Step ticket)
            : this(slot, action, playerDamage) => Ticket = ticket;

        public EnemyTurnStep(int slot, string action, int playerDamage)
        {
            Slot = slot;
            Action = action;
            PlayerDamage = playerDamage;
            Ticket = null;
        }
    }

    /// <summary>
    /// 전투 진행(BattleController)이 적 쪽에 요구하는 기능.
    /// 진행은 몬스터 규칙을 모르고 이 인터페이스로 요청만 보낸다.
    ///
    /// 구현
    /// - SimpleEnemySide   : 공격력만큼 때리는 단순 규칙 (데이터가 부족할 때 대신 쓰는 것)
    /// - EncounterEnemySide: 몬스터 담당의 MonsterEncounter (시트 행동·특수 패턴)
    ///
    /// HP의 주인은 구현 쪽이다. 진행은 GetHp 로 읽어서 EnemyState 에 옮겨 적기만 한다.
    /// </summary>
    public interface IEnemySide : IDisposable
    {
        /// <summary>slot 몬스터의 현재 HP</summary>
        int GetHp(int slot);

        // 12/21 전찬우 · 도발 기본 후보와 개별 선택 구분 · AI 검토 시 사용자에게 공유
        // /// <summary>도발 등으로 반드시 때려야 하는 slot. 없으면 -1</summary>
        // int ForcedTarget { get; }
        /// <summary>선택을 유지할 수 없을 때 우선할 첫 도발자. 없으면 -1</summary>
        int ForcedTarget { get; }
        bool IsTaunting(int slot);

        /// <summary>이번 턴을 끝내면 플레이어가 받을 예상 피해 (방어도 반영). 의도가 숨겨져 있으면 0</summary>
        int PendingDamage { get; }

        /// <summary>slot 몬스터의 다음 행동 예고 글자. 숨겨져 있으면 "?"</summary>
        string GetIntent(int slot);

        /// <summary>플레이어 공격을 slot 몬스터에게 넣고 실제로 깎인 HP를 돌려준다. 막히면 0</summary>
        int Hit(int slot, int damage);

        /// <summary>플레이어가 행동 하나를 마쳤음을 알린다. true 면 진행이 바로 턴을 끝내야 한다 (최종보스 패턴)</summary>
        bool NotifyPlayerAction();

        /// <summary>적 턴 시작. usedGuard = 이번 턴에 플레이어가 방어를 썼는지</summary>
        void BeginEnemyTurn(bool usedGuard);

        /// <summary>다음 몬스터 행동을 하나 실행한다. 남은 행동이 없으면 false</summary>
        bool TryPlayNext(out EnemyTurnStep step);

        /// <summary>플레이어 턴 시작 처리 (진행이 MP 채우기·방어도 초기화를 한 직후 부른다)</summary>
        void OnPlayerTurnStarted();

        /// <summary>몬스터 쪽 전투 기록 문장 (사망, 회복, 반사 등)</summary>
        event Action<string> Log;
    }
}

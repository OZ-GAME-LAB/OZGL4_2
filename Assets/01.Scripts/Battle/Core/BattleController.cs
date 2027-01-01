using System;
using System.Collections.Generic;

namespace OZGL4.BattleCore
{
    /// <summary>전투 단계</summary>
    public enum BattlePhase
    {
        NotStarted, // Start() 전
        PlayerTurn, // 플레이어 입력을 받는 중
        EnemyTurn,  // 적이 행동하는 중
        Won,        // 적 전멸
        Lost        // 플레이어 사망
    }

    /// <summary>
    /// 전투 진행 (순서와 승패만). GameObject·UI·MonsterUnit 을 참조하지 않는다.
    ///
    /// - 입력: Attack(slot), Defend(), EndTurn() 명령
    /// - 요청: 플레이어(IBattlePlayer)와 적 쪽(IEnemySide)에 계산을 맡기고 결과를 받는다
    /// - 상태: Enemies(EnemyState 목록), Phase, Turn
    /// - 출력: 이벤트. 무대(BattleStage)와 화면(BattleScreen)이 구독해서 각자 보여 준다.
    /// - 상태 효과: Statuses(BattleStatusRelay)가 아이템·외부에서 건 상태를 플레이어·몬스터 쪽 수신기에 넘긴다.
    ///
    /// 한 턴 순서
    /// 1. 플레이어 턴 시작: MP 채우기, 방어도 0 → 적 쪽에 알림 (마나 감소 등) → 달샘 등불 추가 회복
    /// 2. 공격(MP 1) / 방어(MP 1) 를 원하는 만큼
    /// 3. 턴 종료 → 적 쪽이 몬스터 행동을 하나씩 실행 → 승패 확인 → 1로
    /// </summary>
    // 12/18 전찬우 수정 · 가방 효과 별도 파일 연결 · AI 확인 시 사용자에게 변경 안내
    // public sealed class BattleController
    public sealed partial class BattleController
    {
        private readonly IBattlePlayer player;
        private readonly IEnemySide enemySide;
        private readonly List<EnemyState> enemies = new List<EnemyState>();
        private bool guardedThisTurn; // 이번 턴에 방어를 썼는지 (골드 탈취 방어 판정용)

        public BattleSetup Setup { get; }
        public IReadOnlyList<EnemyState> Enemies => enemies;

        /// <summary>상태 효과 중계기. 플레이어·몬스터 쪽 상태 수신기를 여기에 등록한다</summary>
        public BattleStatusRelay Statuses { get; } = new BattleStatusRelay();

        /// <summary>기본 플레이어 상태 수신기 (강화 등 전투 안에서만 유지되는 효과)</summary>
        public PlayerBattleBuffs PlayerBuffs { get; } = new PlayerBattleBuffs();

        /// <summary>마나 충전(ManaCharge) 상태 수신기. 아이템으로 마나를 회복하는 효과를 처리한다</summary>
        public PlayerManaCharge ManaCharge { get; }
        public BattlePhase Phase { get; private set; } = BattlePhase.NotStarted;

        /// <summary>몇 번째 플레이어 턴인지 (1부터)</summary>
        public int Turn { get; private set; }

        public bool Finished => Phase == BattlePhase.Won || Phase == BattlePhase.Lost;
        internal OZGL4.Collection.BossRecord BossRecord { get; set; }
        internal OZGL4.Monsters.Knights.KnightCombat Knights => (enemySide as EncounterEnemySide)?.ItemTarget.Knights;
        internal event Action KnightTurnStarted;
        internal bool KnightBusy => Knights?.Busy == true;
        public bool CanAct => Phase == BattlePhase.PlayerTurn && !KnightBusy && player.CanUseMp(1);
        private readonly HashSet<int> creditedSlots = new();
        internal bool FirstBody(int slot) => Knights == null || Knights.Fight.State(slot).Generation <= 1;

        /// <summary>적 전체의 남은 HP 합</summary>
        public int EnemyHp
        {
            get
            {
                int sum = 0;
                foreach (var enemy in enemies) sum += enemy.Hp;
                return sum;
            }
        }

        /// <summary>적 전체의 최대 HP 합</summary>
        public int EnemyMaxHp
        {
            get
            {
                int sum = 0;
                foreach (var enemy in enemies) sum += enemy.MaxHp;
                return sum;
            }
        }

        /// <summary>이번 턴을 끝내면 플레이어가 받을 예상 피해 (방어도 반영)</summary>
        public int PendingDamage => Finished ? 0 : enemySide.PendingDamage;

        /// <summary>대상을 고르지 않고 공격할 때 맞는 적의 slot. 도발 중이면 도발한 적. 모두 쓰러졌으면 -1</summary>
        public int DefaultTargetSlot
        {
            get
            {
                int forced = enemySide.ForcedTarget;
                if (forced >= 0 && GetEnemy(forced) is EnemyState f && !f.IsDead) return forced;
                foreach (var enemy in enemies)
                    if (!enemy.IsDead) return enemy.Slot;
                return -1;
            }
        }

        /// <summary>도발 중인 살아 있는 적의 slot. 도발이 없으면 -1 (대상 고르기 UI 가 도발 대상을 강제할 때 사용)</summary>
        public int ForcedTargetSlot
        {
            get
            {
                int forced = enemySide.ForcedTarget;
                return forced >= 0 && GetEnemy(forced) is EnemyState f && !f.IsDead ? forced : -1;
            }
        }

        // 12/21 전찬우 · 직접 공격과 대상 미리보기 공통 기준 · AI 검토 시 사용자에게 공유
        public bool CanTarget(int slot) => Knights != null ? Knights.Fight.CanTarget(slot) : GetEnemy(slot) is { IsDead: false } &&
            (enemySide.IsTaunting(slot) || ForcedTargetSlot < 0);

        public int ResolveTarget(int slot) => CanTarget(slot) ? slot : DefaultTargetSlot;
        internal int PhysicalTarget(int requested) => Knights?.Actual(requested) ?? requested;

        /// <summary>slot 몬스터의 다음 행동 예고 글자</summary>
        public string GetIntent(int slot) => Finished ? "" : enemySide.GetIntent(slot);

        // ───────────── 이벤트 (진행 → 무대·화면·플레이어) ─────────────

        /// <summary>플레이어 턴 시작 (턴 번호)</summary>
        public event Action<int> TurnStarted;

        /// <summary>적이 피해를 받음 (slot, 깎인 양, 남은 HP)</summary>
        public event Action<int, int, int> EnemyDamaged;

        /// <summary>적이 쓰러짐 (slot)</summary>
        public event Action<int> EnemyDied;

        /// <summary>적이 행동함 (행동 결과 하나)</summary>
        public event Action<EnemyTurnStep> EnemyActed;

        /// <summary>플레이어가 방어도를 얻음 (얻은 양)</summary>
        public event Action<int> PlayerGuarded;

        /// <summary>전투 기록 문장 (몬스터 쪽에서 오는 사망·회복·반사 등)</summary>
        public event Action<string> Log;

        /// <summary>전투 끝 (true = 승리, false = 패배). 한 번만 불린다</summary>
        public event Action<bool> BattleEnded;

        /// <summary>플레이어가 HP를 회복함 (회복량)</summary>
        public event Action<int> PlayerHealed;

        /// <summary>상태가 바뀜. 화면 갱신용 (버튼 활성화, 예고 피해, 적 HP 등)</summary>
        public event Action Changed;

        public BattleController(BattleSetup setup, IBattlePlayer player, IEnemySide enemySide)
        {
            Setup = setup ?? throw new ArgumentNullException(nameof(setup));
            this.player = player ?? throw new ArgumentNullException(nameof(player));
            this.enemySide = enemySide ?? throw new ArgumentNullException(nameof(enemySide));
            foreach (var spec in setup.Enemies)
                enemies.Add(new EnemyState(spec));
            this.enemySide.Log += RelayLog;

            // 상태 수신기 자동 등록: 기본 플레이어 버프·마나 충전, 그리고 플레이어·적 쪽이 수신기 인터페이스를 구현했으면 그것도
            Statuses.AddPlayerReceiver(PlayerBuffs);
            ManaCharge = new PlayerManaCharge(player);
            Statuses.AddPlayerReceiver(ManaCharge);
            if ((object)player is IPlayerStatusReceiver playerReceiver) Statuses.AddPlayerReceiver(playerReceiver);
            if ((object)enemySide is IEnemyStatusReceiver enemyReceiver) Statuses.AddEnemyReceiver(enemyReceiver);
            Statuses.StatusApplied += OnStatusApplied;

            // 적 쪽이 상태 요청을 보낼 수 있으면 (몬스터 행동 → 플레이어 디버프 등) 받아서 중계기로 넘긴다
            if ((object)enemySide is IStatusSource source) source.StatusRequested += OnStatusRequested;
        }

        /// <summary>전투를 시작한다. 구독을 마친 뒤에 부른다.</summary>
        public void Start()
        {
            if (Phase != BattlePhase.NotStarted) return;
            SyncEnemies();
            if (CheckEnd()) return;
            StartPlayerTurn();
        }

        /// <summary>전투를 정리한다 (적 쪽 구독·등록 해제). 새 전투를 만들기 전에 부른다.</summary>
        public void Dispose()
        {
            Statuses.StatusApplied -= OnStatusApplied;
            if ((object)enemySide is IStatusSource source) source.StatusRequested -= OnStatusRequested;
            // 12/18 전찬우 수정 · 가방 피격 구독 해제 · AI 확인 시 사용자에게 변경 안내
            Pack?.Dispose();
            enemySide.Log -= RelayLog;
            enemySide.Dispose();
        }

        /// <summary>slot 의 적 상태. 없으면 null</summary>
        public EnemyState GetEnemy(int slot) => enemies.Find(e => e.Slot == slot);

        // ───────────── 명령 (UI → 진행) ─────────────

        /// <summary>
        /// MP 1을 써서 적을 공격한다.
        /// slot 이 -1 이거나 쓰러진 적이면 기본 대상을, 도발 중이면 도발한 적을 때린다.
        /// </summary>
        public void Attack(int slot = -1)
        {
            if (!CanAct) return;

            // 12/21 전찬우 · 기본 공격의 도발 대상 유지 · AI 검토 시 사용자에게 공유
            // int forced = enemySide.ForcedTarget;
            // EnemyState target = forced >= 0 ? GetEnemy(forced) : GetEnemy(slot);
            // if (target == null || target.IsDead) target = GetEnemy(DefaultTargetSlot);
            EnemyState target = GetEnemy(ResolveTarget(slot));
            if (target == null) return;
            if (Encounter?.Boss is { Intercepts: true } knight) target = GetEnemy(knight.Protect(target.Slot));

            int requested = target.Slot;
            target = GetEnemy(PhysicalTarget(requested));
            player.UseMp(1);
            bool empty = BossRecord != null && !player.CanUseMp(1);
            // 12/18 전찬우 수정 · 기본 공격도 여운·표식 사용 · AI 확인 시 사용자에게 변경 안내
            // int applied = enemySide.Hit(target.Slot, Statuses.ModifyPlayerDamage(Setup.PlayerAttack));
            var response = Encounter?.Fish?.Intercept(requested, true) ?? Monsters.FishmanPattern.Contact.Hit;
            if (response != Monsters.FishmanPattern.Contact.Hit)
            {
                Encounter.AfterStrike(requested, response);
                AfterPlayerAction(target.Slot);
                return;
            }
            int applied = Pack != null ? Pack.Basic(requested,Setup.PlayerAttack) :
                enemySide.Hit(requested, Statuses.ModifyPlayerDamage(Setup.PlayerAttack));
            bool wasAlive = !target.IsDead;
            target.SetHp(enemySide.GetHp(target.Slot));
            if (wasAlive && target.IsDead && applied > 0 && !IsCompanion(target.Slot) && FirstBody(target.Slot)) BossRecord?.BasicKill(target.MonsterId, empty);
            EnemyDamaged?.Invoke(target.Slot, applied, target.Hp);
            if (wasAlive && target.IsDead) ReportDeath(target.Slot);
            // 12/18 전찬우 · 기본 공격 명중 후 표식과 여운을 한 번만 소모 · AI 검토 시 사용자에게 공유
            Pack?.FinishBasic(target.Slot);
            if (enemySide is EncounterEnemySide encounter) encounter.ItemTarget.AfterStrike(target.Slot);

            AfterPlayerAction(target.Slot);
        }

        /// <summary>MP 1을 써서 방어도를 얻는다.</summary>
        public void Defend()
        {
            if (!CanAct) return;

            player.UseMp(1);
            player.AddBlock(Setup.PlayerGuard);
            guardedThisTurn = true;
            PlayerGuarded?.Invoke(Setup.PlayerGuard);

            AfterPlayerAction();
        }

        /// <summary>
        /// 아이템 하나를 쓴다. effect.ManaCost 만큼 MP를 쓰고 피해·방어도·회복·MP 회복을 차례로 적용한다.
        /// 피해는 slot 적에게 (도발 중이면 도발한 적, 쓰러진 적이면 기본 대상).
        /// 쓸 수 없으면 false 와 이유를 돌려주고 아무것도 바꾸지 않는다.
        /// </summary>
        public bool UseItem(BattleItemEffect effect, int slot, out string reason)
        {
            if (Phase != BattlePhase.PlayerTurn || KnightBusy) { reason = "지금은 아이템을 쓸 수 없습니다."; return false; }
            if (!player.CanUseMp(effect.ManaCost)) { reason = "마나가 부족합니다."; return false; }

            // 대상 고르기: 피해나 몬스터 대상 상태가 있으면 필요하다
            EnemyState target = null;
            if (effect.Damage > 0 || effect.HasEnemyStatus)
            {
                // 12/21 전찬우 · 기존 아이템의 도발 대상 유지 · AI 검토 시 사용자에게 공유
                // int forced = enemySide.ForcedTarget;
                // target = forced >= 0 ? GetEnemy(forced) : GetEnemy(slot);
                // if (target == null || target.IsDead) target = GetEnemy(DefaultTargetSlot);
                target = GetEnemy(ResolveTarget(slot));
                if (target == null) { reason = "공격할 대상이 없습니다."; return false; }
            }

            // 상태를 받을 쪽이 없으면 MP를 쓰기 전에 거절한다 (아이템도 소모되지 않는다)
            foreach (var status in effect.Statuses)
                if (!Statuses.CanApply(status, out reason)) return false;

            if (effect.ManaCost > 0) player.UseMp(effect.ManaCost);

            // 피해 (강화 등 피해 보정 반영)
            bool missed = target != null && effect.Damage > 0 && Encounter?.Fish?.CanDodge(target.Slot) == true;
            if (!missed && target != null && effect.Damage > 0)
            {
                int requested = target.Slot;
                target = GetEnemy(PhysicalTarget(requested));
                int applied = enemySide.Hit(requested, Statuses.ModifyPlayerDamage(effect.Damage));
                bool wasAlive = !target.IsDead;
                target.SetHp(enemySide.GetHp(target.Slot));
                EnemyDamaged?.Invoke(target.Slot, applied, target.Hp);
                if (wasAlive && target.IsDead) ReportDeath(target.Slot);
            }

            // 상태 효과: 몬스터 대상은 피해를 준 대상에게 (그 사이 쓰러졌으면 건너뜀), 플레이어 대상은 플레이어에게
            foreach (var status in effect.Statuses)
            {
                if (status.Target == StatusTarget.Enemy && (missed || target == null || target.IsDead)) continue;
                Statuses.Apply(status, target != null ? target.Slot : -1, out _);
            }

            // 방어도
            if (effect.Block > 0)
            {
                player.AddBlock(effect.Block);
                guardedThisTurn = true;
                PlayerGuarded?.Invoke(effect.Block);
            }

            // 회복
            if (effect.Heal > 0)
            {
                player.Heal(effect.Heal);
                PlayerHealed?.Invoke(effect.Heal);
            }

            // MP 회복
            if (effect.Mana > 0) player.RestoreMp(effect.Mana);
            if (effect.Damage > 0 && target != null && enemySide is EncounterEnemySide encounter)
                encounter.ItemTarget.AfterStrike(target.Slot, missed ? Monsters.FishmanPattern.Contact.Dodged : Monsters.FishmanPattern.Contact.Hit);

            reason = "";
            AfterPlayerAction();
            return true;
        }

        /// <summary>
        /// 아이템 밖에서 상태를 건다 (몬스터 행동이 플레이어에게 거는 디버프, 이벤트 칸 효과 등).
        /// 몬스터 대상이면 slot 몬스터에게 (쓰러졌거나 없으면 실패). 적용되면 화면 갱신을 알린다.
        /// </summary>
        public bool ApplyStatus(BattleStatus status, int slot, out string result)
        {
            if (Finished) { result = "전투가 끝났습니다."; return false; }
            if (status.Target == StatusTarget.Enemy && (GetEnemy(slot) is not EnemyState enemy || enemy.IsDead))
            {
                result = "상태를 걸 몬스터가 없습니다.";
                return false;
            }
            if (!Statuses.Apply(status, slot, out result)) return false;
            Changed?.Invoke();
            return true;
        }

        /// <summary>턴을 끝낸다. 적 쪽이 몬스터 행동을 하나씩 실행한 뒤 다음 플레이어 턴을 시작한다.</summary>
        public void EndTurn()
        {
            if (Phase != BattlePhase.PlayerTurn || KnightBusy) return;

            Phase = BattlePhase.EnemyTurn;
            // 12/18 전찬우 · 화상으로 전투가 끝나면 적 행동 생략 · AI 검토 시 사용자에게 공유
            Pack?.BeforeEnemy();
            CollectCompanions();
            if (Pack != null && CheckEnd()) return;
            enemySide.BeginEnemyTurn(guardedThisTurn);
            if (Knights?.Playback is { } theatre)
            {
                KnightTurnStarted?.Invoke();
                theatre.PlayTurn(this);
                return;
            }
            while (PlayEnemyStep()) { }
            FinishEnemyTurn();
        }

        internal bool PlayEnemyStep()
        {
            if (Phase != BattlePhase.EnemyTurn || player.IsDead || !enemySide.TryPlayNext(out var step)) return false;
            if (!IsCompanion(step.Slot) && (step.Ticket?.Part ?? 0) == 0) BossRecord?.EnemyAction();
            Pack?.AfterEnemy(step);
            EnemyActed?.Invoke(step);
            return true;
        }

        internal void FinishEnemyTurn()
        {
            if (Phase != BattlePhase.EnemyTurn) return;
            // 회복·반사 등으로 바뀐 적 HP를 옮겨 적는다
            SyncEnemies();
            if (CheckEnd()) return;

            StartPlayerTurn();
        }

        // ───────────── 내부 ─────────────

        // 공격·방어 한 번이 끝난 뒤: 승패 확인 → 적 쪽 패턴(강제 턴 종료) 확인 → 화면 갱신
        private void AfterPlayerAction(int meleeSlot = 0)
        {
            CollectCompanions(meleeSlot);
            if (CheckEnd()) return;

            Knights?.SetGuard(guardedThisTurn);
            if (enemySide.NotifyPlayerAction())
            {
                Log?.Invoke("적의 패턴으로 턴이 강제로 끝납니다");
                EndTurn();
                return;
            }
            Changed?.Invoke();
        }

        private void StartPlayerTurn()
        {
            Turn++;
            Phase = BattlePhase.PlayerTurn;
            guardedThisTurn = false;
            // 12/18 전찬우 수정 · 등불 충전과 태양 방패 이월 · AI 확인 시 사용자에게 변경 안내
            // player.RefillMp();
            // player.ResetBlock();
            if (Pack == null || Turn == 1) player.RefillMp();
            // else player.RestoreMp(Pack.ManaRefill);
            // 기본 마나 회복. 달샘 등불의 추가 회복은 적의 마나 감소가 끝난 뒤에 따로 적용한다
            else player.RestoreMp(Pack.BaseManaRefill);
            int keep = Pack?.CarryBlock ?? 0;
            player.ResetBlock();
            if (keep > 0) player.AddBlock(keep);
            enemySide.OnPlayerTurnStarted();
            SyncCompanions();
            // 달샘 등불: 적이 깎은 마나를 되돌릴 수 있도록 마나 감소 뒤에 추가 회복 (최대 MP 까지, 첫 턴 제외)
            if (Turn > 1) Pack?.RestoreLanternMana(player);
            Statuses.NotifyPlayerTurnStarted(Turn);
            // 12/18 전찬우 · 턴 시작 알림 전에 가방의 턴당 사용 제한 초기화 · AI 검토 시 사용자에게 공유
            if (Knights != null) { Knights.Observe(); SyncEnemies(); }
            Pack?.BeginTurn();
            TurnStarted?.Invoke(Turn);
            Changed?.Invoke();
        }

        // 적 쪽 HP를 EnemyState 에 옮겨 적고, 그사이 쓰러진 적이 있으면 알린다
        private void SyncEnemies()
        {
            foreach (var enemy in enemies)
            {
                bool wasAlive = !enemy.IsDead;
                enemy.SetHp(enemySide.GetHp(enemy.Slot));
                if (wasAlive && enemy.IsDead) ReportDeath(enemy.Slot);
            }
        }

        // 무한 모드의 전투 포기도 HP와 전투 종료 이벤트를 일반 패배와 같은 순서로 처리한다.
        internal void Concede()
        {
            if (Phase != BattlePhase.PlayerTurn) return;
            player.ResetBlock();
            player.TakeDamage(player.CurrentHp);
            CheckEnd();
        }

        // 승패가 났으면 단계를 바꾸고 BattleEnded 를 알린 뒤 true
        private bool CheckEnd()
        {
            if (Finished) return true;

            if (player.IsDead) Phase = BattlePhase.Lost;
            else if (Encounter?.Boss != null ? enemies[0].IsDead : EnemyHp == 0) Phase = BattlePhase.Won;
            else return false;

            // 12/18 전찬우 · 전투 종료 후 피격으로 이전 무기에 분노가 쌓이는 문제 방지 · AI 검토 시 사용자에게 공유
            if (Encounter?.Boss != null)
            {
                Encounter.Dismiss();
                for (int i = 1; i < enemies.Count; i++) enemies[i].SetHp(0);
            }
            Pack?.Dispose();
            Statuses.ClearAll();
            BattleEnded?.Invoke(Phase == BattlePhase.Won);
            Changed?.Invoke();
            return true;
        }

        private void RelayLog(string message) => Log?.Invoke(message);

        // 적 쪽의 상태 요청: 중계기로 걸고, 받을 쪽이 없어 실패하면 이유를 기록에 남긴다
        private void OnStatusRequested(BattleStatus status, int slot)
        {
            if (!ApplyStatus(status, slot, out string result))
                Log?.Invoke($"상태 {status.Key} 적용 실패: {result}");
        }

        // 상태가 걸리면 전투 기록에 남긴다
        private void OnStatusApplied(StatusTarget target, int slot, BattleStatus status, string result)
        {
            string who = target == StatusTarget.Player ? "플레이어" : GetEnemy(slot)?.Name ?? $"slot {slot}";
            Log?.Invoke($"{who} ← {status.Key}: {result}");
        }
    }
}

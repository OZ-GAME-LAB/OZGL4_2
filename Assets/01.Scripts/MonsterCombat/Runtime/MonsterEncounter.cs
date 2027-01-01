using System;
using System.Collections.Generic;
using System.Linq;
using Step = OZGL4.Monsters.MonsterActionResolver.Step;

namespace OZGL4.Monsters
{
    public interface IPartyGold
    {
        int WithdrawUpTo(int amount);
        void Deposit(int amount);
    }

    // 12/18 전찬우 수정 · 아이템 상태 수신 · AI 확인 시 사용자에게 변경 안내
    // public sealed class MonsterEncounter : IDisposable
    public sealed partial class MonsterEncounter : IDisposable, OZGL4.BattleCore.IEnemyStatusReceiver, OZGL4.BattleCore.IStatusReset
    {
        enum Phase { Player, Enemy, Applying, Refill, Closed }

        sealed class Receiver : IMonsterActionReceiver
        {
            public readonly PlayerStatus Player;
            readonly IPartyGold gold;
            public bool Guarded { get; set; }
            int pendingLoss;
            public Receiver(PlayerStatus player, IPartyGold gold)
            {
                Player = player;
                this.gold = gold;
            }
            public int TakeHit(int amount)
            {
                int before = Player.CurrentHp;
                Player.TakeDamage(amount);
                return before - Player.CurrentHp;
            }
            public void QueueManaLoss(int amount) => pendingLoss += amount;
            public void AfterRefill()
            {
                int loss = Math.Min(Player.CurrentMp, pendingLoss);
                pendingLoss = 0;
                Guarded = false;
                if (loss > 0) Player.UseMp(loss);
            }
            public int Steal(int amount) => gold.WithdrawUpTo(amount);
            public void Refund(int amount) => gold.Deposit(amount);
        }

        MonsterTurnPlanner[] slots;
        readonly MonsterActionResolver battle;
        readonly Receiver receiver;
        readonly EncounterBossPattern[] patterns;
        readonly BernPattern bern;
        Phase phase;
        Step pending;
        public int Round => battle.Round;
        public bool Finished => phase == Phase.Closed || !receiver.Player || receiver.Player.IsDead ||
            slots.Any(s => !s.Unit) || (Boss != null ? slots[0].Unit.IsDead : slots.All(s => s.Unit.IsDead));
        public bool IntentHidden => !Finished && battle.IntentHidden;
        public bool ForceEndRequested => !Finished && battle.ForceEndRequested;
        public int ItemUses => slots.Max(s => s.ItemUses);

        // 실제 전투와 예측이 참조하는 보스의 누적 횟수에서 바로 읽는다.
        internal int? ActionsLeft
        {
            get
            {
                if (Finished) return null;
                int? left = null;
                foreach (var slot in slots)
                {
                    var row = slot.Source.Record;
                    if (slot.Unit.IsDead || row.specialKey != MonsterSpecialKey.ForceEndTurn) continue;
                    int remaining = row.specialValue - slot.ItemUses;
                    left = Math.Min(left ?? remaining, remaining);
                }
                return ForceEndRequested ? 0 : left;
            }
        }
        // 모든 효과 처리 후 한 번만 호출. true이면 호출자가 평소의 적 턴을 시작한다.
        public bool NotifyItemUsed()
        {
            if (phase != Phase.Player || Finished) return false;
            if (Knights != null) { Knights.Observe(); Knights.SyncGauge(); return false; }
            return battle.ItemUsed();
        }
        public int ForcedTarget => battle.Taunt;
        // 12/21 전찬우 · 도발 상태 개별 조회 · AI 검토 시 사용자에게 공유
        public bool IsTaunting(int slot) => battle.IsTaunting(slot);
        public int PendingDamage => Finished ? 0 :
            Knights != null ? phase == Phase.Player ? Knights.Forecast?.Invoke(-1) ?? 0 : 0 :
            phase == Phase.Player && Fish?.PlayerForecast != null ? Fish.PlayerForecast(-1) :
            Math.Min(receiver.Player.CurrentHp,
            Math.Max(0, battle.Incoming() - receiver.Player.CurrentBlock));
        public event Action<string> Log { add => battle.Log += value; remove => battle.Log -= value; }

        // 이미 스포너가 DB 초기화를 완료한 개체만 인계받는다. 기존 HP를 보존한다.
        public MonsterEncounter(IEnumerable<MonsterSpawner.SpawnedMonster> spawned, DataManager data,
            PlayerStatus player, IPartyGold gold, Func<float> testRoll = null)
        {
            if (!player || gold == null) throw new ArgumentException("플레이어 또는 재화 관리 누락");
            if (spawned == null) throw new ArgumentNullException(nameof(spawned));
            receiver = new Receiver(player, gold);
            slots = spawned.Select(x => x.Record is { } row
                ? new MonsterTurnPlanner(x.Unit, new MonsterActionSource(row, x.Unit, data.TryGetMonsterAction), true)
                : new MonsterTurnPlanner(x.Unit, data, x.MonsterId, true)).ToArray();
            if (slots.Any(s => s.Unit.BattleAttached)) throw new InvalidOperationException("이미 등록된 몬스터");
            if (slots.Length == 1 && slots[0].Source.Record.id == BernPattern.Id)
            {
                bern = new BernPattern();
                slots[0].ScriptedIntent = _ => slots[0].Source.Attack;
            }
            else if (testRoll == null && slots.All(p => p.Unit.KnightFight == null))
            {
                for (int i = 0; i < slots.Length; i++)
                {
                    var pattern = EncounterBossPattern.Attach(slots[i], data, player);
                    if (pattern == null) continue;
                    patterns ??= new EncounterBossPattern[slots.Length];
                    patterns[i] = pattern;
                }
            }
            battle = new MonsterActionResolver(slots, receiver, testRoll) { Hero = player };
            battle.AttachKnights(player, gold);
            foreach (var s in slots) s.Unit.BattleAttached = true;
            try { battle.BeginAttached(); PrepareBoss(); }
            catch { Dispose(); throw; }
        }

        public Step Preview(int slot) => Finished || slot < 0 || slot >= slots.Length ? null : battle.Preview(slot);
        public int PreviewDamage(int slot) => Finished || slot < 0 || slot >= slots.Length ? 0 :
            Knights != null ? Knights.Forecast?.Invoke(slot) ?? 0 :
            phase == Phase.Player && Fish?.PlayerForecast != null ? Fish.PlayerForecast(slot) : battle.AttackPreview(slot);
        public bool Acted(int slot) => battle.Finished(slot);
        internal FishmanPattern Fish => battle.Fish;
        internal Knights.KnightCombat Knights => battle.Knights;
        internal void AfterStrike(int slot, FishmanPattern.Contact contact = FishmanPattern.Contact.Hit)
        {
            Knights?.SyncGauge();
            if (phase == Phase.Player && Fish != null) battle.RespondToStrike(slot, contact, () => Finished);
        }

        // 12/18 전찬우 · 명패용 활성 효과 조회
        // 후속 AI 인계 · 변경 내용과 이유를 사용자에게 안내
        internal (bool interrupted, int guard, int reflect, int turns) ActiveEffects(int slot)
        {
            if (Finished || slot < 0 || slot >= slots.Length || slots[slot].Unit.IsDead) return default;
            var actor = slots[slot];
            int mirror = Boss?.ReturnRate(slot) ?? 0;
            return (actor.Interrupted, Ward(slot, Boss, battle.Conditions[0]),
                Math.Max(actor.Reflect, mirror), mirror > 0 ? 1 : actor.ReflectTurns);
        }

        // 12/18 전찬우 수정 · 반사·시전 차단 없이 대상 체력 감소량 조회
        // 후속 AI 인계 · 이 파일 검토 시 사용자에게 변경 내용과 이유 안내
        internal int PreviewHit(int slot, int power)
        {
            // 12/21 전찬우 · 기본 공격 예측 대상 통일 · AI 검토 시 사용자에게 공유
            // if (phase != Phase.Player || Finished || ForceEndRequested || slot < 0 || slot >= slots.Length ||
            //     (ForcedTarget >= 0 && ForcedTarget != slot)) return 0;
            if (phase != Phase.Player || Finished || ForceEndRequested || !battle.CanTarget(slot)) return 0;
            if (Knights != null) slot = Knights.Actual(slot);
            if (Fish != null && Fish.Intercept(slot, true) != FishmanPattern.Contact.Hit) return 0;
            return Math.Clamp(battle.HitPower(slot, power, false), 0, slots[slot].Unit.CurrentHp);
        }

        public bool TryHit(int slot, int damage, bool magic, out int applied)
        {
            applied = 0;
            if (Knights != null)
            {
                if (damage <= 0 || phase != Phase.Player || !Knights.Fight.CanTarget(slot)) return false;
                applied = Knights.Direct(Knights.Fight.Select(slot), damage, false);
                return true;
            }
            // 12/21 전찬우 · 기본 공격 대상 통일 · AI 검토 시 사용자에게 공유
            // if (phase != Phase.Player || Finished || ForceEndRequested || damage <= 0 || slot < 0 || slot >= slots.Length ||
            //     slots[slot].Unit.IsDead || (ForcedTarget >= 0 && ForcedTarget != slot)) return false;
            if (phase != Phase.Player || Finished || ForceEndRequested || damage <= 0 || !battle.CanTarget(slot)) return false;
            applied = battle.Hit(slot, damage, magic);
            return true;
        }

        public bool BeginEnemyTurn(bool usedGuard)
        {
            if (phase != Phase.Player || Finished) return false;
            battle.CaptureMana();
            Knights?.Begin(usedGuard);
            receiver.Guarded = usedGuard;
            phase = Phase.Enemy;
            return true;
        }

        public Step Next()
        {
            if (phase != Phase.Enemy || Finished) return null;
            pending = battle.Next();
            if (pending == null) phase = Phase.Refill;
            return pending;
        }

        public bool Impact(Step ticket)
        {
            if (phase != Phase.Enemy || Finished || ticket == null || ticket != pending) return false;
            pending = null;
            phase = Phase.Applying;
            try { return battle.Impact(ticket); }
            finally { if (phase == Phase.Applying) phase = Phase.Enemy; }
        }

        // 코어가 RefillMp와 ResetBlock을 호출한 직후 한 번만 호출.
        public bool AfterPlayerRefill()
        {
            if (phase != Phase.Refill || Finished) return false;
            phase = Phase.Applying;
            if (Knights != null) receiver.QueueManaLoss(Knights.Finish());
            receiver.AfterRefill();
            if (phase == Phase.Closed) return false;
            // Read the outgoing turn before CompleteRound clears stagger and the forced-turn flag.
            if (patterns != null)
                for (int i = 0; i < patterns.Length; i++)
                    patterns[i]?.Observe(battle.Round, battle.Conditions[i].SkipAction, battle.ForceEndRequested);
            bool interrupted = bern != null && battle.Conditions[0].SkipAction;
            battle.CompleteRound();
            PrepareBoss(interrupted);
            Knights?.Observe();
            phase = Phase.Player;
            return true;
        }

        public void Dispose()
        {
            if (phase == Phase.Closed) return;
            phase = Phase.Closed;
            pending = null;
            battle.Dispose();
            ReleaseDeparted(true);
            foreach (var s in slots) if (s.Unit) s.Unit.BattleAttached = false;
            if (Boss != null)
                for (int i = 1; i < slots.Length; i++) ReleaseCompanion(slots[i].Unit);
        }
    }
}

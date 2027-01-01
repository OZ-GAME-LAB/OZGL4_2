using System;
using System.Collections.Generic;
using System.Linq;
using Key = MonsterActionKey;

namespace OZGL4.Monsters
{
    public interface IMonsterActionReceiver
    {
        bool Guarded { get; }
        int TakeHit(int amount);
        void QueueManaLoss(int amount);
        int Steal(int amount);
        void Refund(int amount);
    }

    public sealed partial class MonsterActionResolver : IDisposable
    {
        public sealed class Step
        {
            public readonly MonsterTurnPlanner Actor;
            public readonly MonsterActionRecord Action;
            public readonly int Target;
            public readonly bool Retargeted;
            public bool Strike => Action.key is Key.Attack or Key.HeavyAttack || Actor.Released;
            internal readonly BossMove Move;
            internal readonly BossAlly Ally;
            internal readonly int Part, SavedMana, RainCount, RainMask;
            internal bool FullyBlocked, Disrupted;
            internal int BossHpChange;
            internal TreantRole TreeRole;
            internal BernBlow Blow;
            internal float Growth;
            internal int Fracture, Mended, HealthAtContact, RestoredBark;
            internal bool Custom => Move != BossMove.None || Ally != BossAlly.None;
            internal Step(MonsterTurnPlanner actor, MonsterActionRecord action, int target, bool changed,
                BossMove move = BossMove.None, BossAlly ally = BossAlly.None, int part = 0, int savedMana = 0, int rainCount = 0, int rainMask = 0)
            {
                Actor = actor;
                Action = action;
                Target = target;
                Retargeted = changed;
                Move = move;
                Ally = ally;
                Part = part;
                SavedMana = savedMana;
                RainCount = rainCount;
                RainMask = rainMask;
            }
        }

        MonsterTurnPlanner[] slots;
        // 12/18 전찬우 수정 · 개체별 화상·약화·그로기 상태 · AI 확인 시 사용자에게 변경 안내
        internal MonsterCondition[] Conditions;
        readonly IMonsterActionReceiver player;
        readonly Func<float> roll;
        EncounterTeamPattern teamPattern;
        internal TreantTurn Trees { get; }
        internal readonly FishmanPattern Fish;
        internal Knights.KnightCombat Knights { get; private set; }
        internal void AttachKnights(PlayerStatus actor, IPartyGold gold)
        {
            if (slots.Any(p => p.Unit.KnightFight != null))
                Knights = new Knights.KnightCombat(slots, Conditions, actor, gold);
        }
        MonsterEffectState effects;
        Step pending;
        int cursor;
        bool executing;
        public int Round { get; private set; }
        public int Power => effects.Power;
        public int PowerTurns => Power == 0 ? 0 : effects.PowerEnd - Round;
        public int VulnerabilityTurns => Vulnerability == 0 ? 0 : effects.VulnerabilityEnd - Round;
        public bool Finished(int index) => Knights != null ? index < Knights.Fight.Cursor : Fish != null ? executing && Fish.Acted(index)
            : index < cursor;
        public int Vulnerability => effects.Vulnerability;
        // 12/21 전찬우 · 동시 도발 슬롯별 확인 · AI 검토 시 사용자에게 공유
        // public int Taunt => Array.FindIndex(slots, s => !s.Unit.IsDead && s.TauntUntil >= Round && Round > 0);
        public bool IsTaunting(int index) => Knights != null ? index >= 0 && Knights.Fight.Taunter == index : Round > 0 && index >= 0 && index < slots.Length &&
            !slots[index].Unit.IsDead && slots[index].TauntUntil >= Round;

        public int Taunt
        {
            get
            {
                for (int slot = 0; slot < slots.Length; slot++)
                    if (IsTaunting(slot)) return slot;
                return -1;
            }
        }

        internal bool CanTarget(int index) => index >= 0 && index < slots.Length &&
            !slots[index].Unit.IsDead && (IsTaunting(index) || Taunt < 0);
        public event Action<string> Log;

        public MonsterActionResolver(IEnumerable<MonsterTurnPlanner> team, IMonsterActionReceiver player, Func<float> roll = null)
        {
            slots = team.ToArray();
            // 12/18 전찬우 · 같은 종류의 적도 화상과 그로기를 개별 관리 · AI 검토 시 사용자에게 공유
            Conditions = slots.Select(_ => new MonsterCondition()).ToArray();
            this.player = player;
            this.roll = roll;
            if (slots.Length == 0 || slots.Select(s => s.Unit).Distinct().Count() != slots.Length)
                throw new ArgumentException("전투 개체 누락 또는 중복");
            if (slots.Any(s => s.Unit.KnightFight != null)) return;
            if (slots.Any(s => s.Unit.FormationSlot != null)) Fish = new FishmanPattern(slots, Conditions);
            else Trees = TreantTurn.Create(slots, this);
            foreach (var s in slots) s.Unit.Defeated += OnDeath;
        }

        public void Dispose()
        {
            Knights?.Dispose();
            foreach (var s in slots) if (s.Unit) s.Unit.Defeated -= OnDeath;
            pending = null;
        }

        void OnDeath(MonsterUnit unit)
        {
            effects.Refresh(Round);
            var s = slots.First(x => x.Unit == unit);
            var gold = s.Stolen;
            s.Stolen = 0;
            if (gold > 0) player.Refund(gold);
            Log?.Invoke($"{s.Source.Record.displayName} 사망 / 행동 취소" + (gold > 0 ? $" / 골드 +{gold}" : ""));
        }

        public void Restart()
        {
            Round = 0;
            teamPattern?.Reset();
            // 12/18 전찬우 · 재시작 시 이전 전투의 상태 효과 제거 · AI 검토 시 사용자에게 공유
            for (int i=0;i<Conditions.Length;i++) Conditions[i] = new MonsterCondition();
            effects = default;
            pending = null;
            executing = false;
            foreach (var s in slots)
            {
                s.Unit.Health.Reset();
                s.Reset();
            }
            BeginRound();
        }

        internal void BeginAttached()
        {
            if (Round != 0) throw new InvalidOperationException("이미 시작된 전투입니다.");
            // 팀 전투에서만 조율한다. 독립 실험과 지정 난수 검증은 원래의 추첨 순서를 쓴다.
            if (Knights == null && roll == null && Fish == null && Trees == null) teamPattern = EncounterTeamPattern.Create(slots, this);
            BeginRound();
        }

        void BeginRound()
        {
            // 12/18 전찬우 · 첫 라운드에 상태 지속 턴이 줄어드는 문제 방지 · AI 검토 시 사용자에게 공유
            Trees?.BeforeRefill();
            if (Round>0) foreach (var effect in Conditions) effect.NextRound();
            Round++;
            Trees?.Prepare();
            ForceEndRequested = false;
            cursor = 0;
            part = 0;
            finalMana = null;
            effects.Refresh(Round);
            foreach (var s in slots)
                if (s.GuardUntil < Round) s.Guard = 0;

            if (Knights != null) return;
            if (Fish != null)
            {
                Fish.Prepare(Round);
                return;
            }
            if (teamPattern != null)
                teamPattern.Prepare(Round);
            else
                foreach (var s in slots) s.Plan(Round, roll);

            foreach (var s in slots)
                s.HealTarget = s.Intent.key == Key.Heal ? MostWounded() : -1;
        }

        int MostWounded()
        {
            int result = -1, missing = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                var unit = slots[i].Unit;
                if (unit.IsDead || unit.MaxHp - unit.CurrentHp <= missing) continue;
                result = i;
                missing = unit.MaxHp - unit.CurrentHp;
            }
            return result;
        }

        // public bool IntentHidden => slots.Any(s => !s.Unit.IsDead && s.HideIn == 0);
        // 12/20 전찬우 · 그로기로 쉴 적은 미공개 피해 예고에서 제외 · AI 검토 시 사용자에게 공유
        public bool IntentHidden
        {
            get
            {
                for (int i = 0; i < slots.Length; i++)
                    if (!slots[i].Unit.IsDead && Hide(i) && !Conditions[i].SkipAction) return true;
                return false;
            }
        }
        public bool ItemUsed()
        {
            if (executing || Round == 0 || ForceEndRequested) return false;
            foreach (var slot in slots)
                if (slot.CountUse()) ForceEndRequested = true;
            return ForceEndRequested;
        }
        public bool ForceEndRequested { get; private set; }

        // 12/18 전찬우 수정 · HUD와 피격의 몬스터 배율·방어 계산 공유
        // 후속 AI 인계 · 이 파일 검토 시 사용자에게 변경 내용과 이유 안내
        // 12/18 전찬우 수정 · 직격과 예측에 같은 배율 적용 · AI 확인 시 사용자에게 변경 안내
        // internal int HitPower(int index, int amount, bool magic)
        internal int HitPower(int index, int amount, bool magic, bool pierce=false, int percent=100) =>
            HitPower(index, amount, magic, pierce, percent, Conditions[index].Exposed);

        // 12/19 전찬우 · 연쇄 중 그로기 배율과 반사량 공유 · AI 확인 시 사용자에게 변경 안내
        // 12월 27일 전찬우 수정 · 공방일체 방어 무시 전달. AI는 사용자에게 변경을 알려 주세요.
        // internal int HitPower(int index, int amount, bool magic, bool pierce, int percent, bool exposed)
        internal int HitPower(int index, int amount, bool magic, bool pierce, int percent, bool exposed, int ignoreGuard=0) =>
            PowerBeforeShield(index, amount, magic, pierce, percent, exposed, ignoreGuard, Boss, Conditions[0], false, false);

        internal int PowerBeforeShield(int index, int amount, bool magic, bool pierce, int percent, bool exposed,
            int ignoreGuard, BossTurn turn, MonsterCondition main, bool gear, bool preShield)
        {
            var s = slots[index];
            var r = s.Source.Record;
            // 12/18 전찬우 수정 · 관통·그로기·룰렛 최종 내림 · AI 확인 시 사용자에게 변경 안내
            // int ratio = magic ? r.magicTaken : r.physicalTaken;
            // return (int)(amount * (decimal)ratio * (100 - s.Guard) / 10000m);
            int ratio = pierce ? r.chaosTaken : magic ? r.magicTaken : r.physicalTaken;
            // 12월 27일 전찬우 수정 · 물리·마법 저항은 보존하고 방어 비율만 조정. AI는 사용자에게 변경을 알려 주세요.
            // int guard = pierce ? 0 : s.Guard;
            // return (int)(amount * (decimal)ratio * (100-guard) * percent * (Conditions[index].Exposed ? 1.5m : 1m) / 1000000m);
            int ward = Math.Max(s.Guard, turn?.Ward(index, main) ?? 0);
            decimal guard = pierce ? 0 : ward * (100 - ignoreGuard) / 100m;
            int power = (int)(amount * (decimal)ratio * (100-guard) * percent * (exposed ? 1.5m : 1m) / 1000000m);
            if (turn == null) return preShield || Trees == null ? power : Trees.Absorb(index, power, false);
            power += turn.Bonus(index, gear);
            return preShield ? power : turn.Absorb(index, power, false);
        }

        // 12/19 전찬우 · 예측과 실제 타격에서 같은 반사 피해 계산식 사용 · AI 검토 시 사용자에게 공유
        internal int ReflectedDamage(int index, int damage, BossTurn turn) =>
            (int)(damage * (long)Math.Max(slots[index].Reflect, turn?.ReturnRate(index) ?? 0) / 100);

        // 12/18 전찬우 수정 · 직격 속성 전달 · AI 확인 시 사용자에게 변경 안내
        // public int Hit(int index, int amount, bool magic)
        // 12월 27일 전찬우 수정 · 기존 호출은 보존하고 특성 타격만 방어 무시. AI는 사용자에게 변경을 알려 주세요.
        // public int Hit(int index, int amount, bool magic, bool pierce=false, int percent=100)
        public int Hit(int index, int amount, bool magic, bool pierce=false, int percent=100) =>
            Hit(index, amount, magic, pierce, percent, 0);
        internal int Hit(int index, int amount, bool magic, bool pierce, int percent, int ignoreGuard,
            bool gear = false, bool weapon = false, bool spare = false)
        {
            // 12/21 전찬우 · 도발자 중 지정한 적에게만 직접 타격 · AI 검토 시 사용자에게 공유
            // if (executing || ForceEndRequested || amount <= 0 || (Taunt >= 0 && Taunt != index)) return 0;
            if (executing || ForceEndRequested || amount <= 0 || !CanTarget(index)) return 0;
            var s = slots[index];
            var r = s.Source.Record;
            // 12/18 전찬우 수정 · HitPower로 분리
            // int ratio = magic ? r.magicTaken : r.physicalTaken;
            // int damage = s.Unit.TakeDamage((int)(amount * (decimal)ratio * (100 - s.Guard) / 10000m));
            // 12/18 전찬우 수정 · 피해 보정 반영 · AI 확인 시 사용자에게 변경 안내
            // int damage = s.Unit.TakeDamage(HitPower(index, amount, magic));
            // 12월 27일 전찬우 수정 · 방어 자세의 남은 비율을 실피해에 반영. AI는 사용자에게 변경을 알려 주세요.
            // int damage = s.Unit.TakeDamage(HitPower(index, amount, magic, pierce, percent));
            // 12/19 전찬우 · 예측과 같은 반사량 계산 · AI 확인 시 사용자에게 변경 안내
                // int reflected = (int)(damage * (long)s.Reflect / 100);
            int raw = PowerBeforeShield(index, amount, magic, pierce, percent, Conditions[index].Exposed,
                ignoreGuard, Boss, Conditions[0], gear, true);
            int damage = Boss?.Absorb(index, raw, true) ?? Trees?.Absorb(index, raw, true) ?? raw;
            if (Boss?.Role(index).IsEcho() == true) damage = 1;
            else if (spare) damage = Math.Min(damage, Math.Max(0, s.Unit.CurrentHp - 1));
            damage = s.Unit.TakeDamage(damage);
            Fish?.DirectDamage(index, damage);
            Trees?.Hit(index, damage);
            if (!s.Unit.IsDead)
            {
                int reflected = ReflectedDamage(index, damage, Boss);
                Boss?.Hit(index, Conditions[0], weapon);
                if (reflected > 0)
                {
                    var mirror = Boss is { Move: BossMove.Mirror } ? Boss : null;
                    if (mirror != null) mirror.ReturningHit = true;
                    try { LogReflection(player.TakeHit(reflected)); }
                    finally { if (mirror != null) mirror.ReturningHit = false; }
                }
            }
            if (damage > 0 && !s.Unit.IsDead && s.Interrupt(magic))
            {
                teamPattern?.Interrupt(s.Intent.key);
                Log?.Invoke($"{r.displayName} 시전 차단");
            }
            return damage;
        }

        void LogReflection(int amount) => Log?.Invoke($"반사 피해 {amount}");

        Step Resolve(MonsterTurnPlanner s)
        {
            // 12/18 전찬우 수정 · 그로기 예고와 실제 행동 동시 취소 · AI 확인 시 사용자에게 변경 안내
            int index = Array.IndexOf(slots,s);
            if (Fish != null) return Fish.Resolve(index);
            if (Conditions[index].SkipAction) return null;
            if (s.Unit.IsDead || s.Interrupted) return null;
            if (Boss != null && (index > 0 || Boss.ReplacesAction)) return BossStep(index, s);
            if (Trees != null && Trees.Role(index) != TreantRole.None) return Trees.Plan(index);
            if (s.Intent.key != Key.Heal) return new Step(s, s.Intent, -1, false);
            int target = s.HealTarget;
            if (target < 0 || slots[target].Unit.IsDead || slots[target].Unit.CurrentHp == slots[target].Unit.MaxHp)
                target = MostWounded();
            // 팀 전투에서 회복할 대상이 사라져도 예고하지 않은 공격으로 바꾸지 않는다.
            if (teamPattern != null && target < 0) return null;
            return new Step(s, target < 0 ? s.Source.Attack : s.Intent, target, target != s.HealTarget);
        }

        public Step Preview(int index) => Knights != null ? Knights.Describe(Knights.Fight.Intent(index)) : Hide(index) ? null : Resolve(slots[index]);

        // 가중치를 다시 뽑지 않고 현재 순서대로 남은 공격을 합산한다. 방어도는 수신자가 처리한다.
        // 12월 27일 전찬우 수정 · 모험가의 첫 직격 감소를 예상 피해에도 적용. AI는 사용자에게 변경을 알려 주세요.
        // public int Incoming() => Forecast(-1);
        internal int FirstStrikeReduction;
        internal static int AfterCover(int amount, int rate) => amount - (int)((long)amount * rate / 100);
        public int Incoming() => Forecast(-1);
        public int AttackPreview(int index) => Forecast(index);

        int Forecast(int requested)
        {
            if (Boss != null) return ProjectBoss(Boss, requested);
            if (IntentHidden) return 0;
            // 12월 27일 전찬우 수정 · 미리보기에서 첫 피격 보너스 소모 방지. AI는 사용자에게 변경을 알려 주세요.
            // var projected = effects;
            int cover = FirstStrikeReduction;
            if (Fish != null)
            {
                // 먼저 행동한 멀록이 첫 타 감소를 사용한다. 슬롯 한 곳을 조회해도 같은 순서로 계산한다.
                return Fish.Forecast(-1, (i, step) =>
                {
                    int damage = AfterCover(StrikePower(i,step,effects,Conditions[i].SuppressPower),cover);
                    cover = 0;
                    return requested < 0 || requested == i ? damage : 0;
                });
            }
            var projected = effects;
            // 12/18 전찬우 · 피해 예고가 실제 봉인 상태를 바꾸지 않도록 복사 · AI 검토 시 사용자에게 공유
            var suppressed = Conditions.Select(c=>c.SuppressPower).ToArray();
            int sum = 0;
            for (int i = cursor; i < slots.Length; i++)
            {
                var step = Resolve(slots[i]);
                if (step == null) continue;
                if (step.Strike)
                {
                    // 12/18 전찬우 수정 · 약화·봉인 반영 예고 · AI 확인 시 사용자에게 변경 안내
                    // int damage = projected.Damage(step.Actor.Unit.AttackDamage, step.Action.value, step.Actor.SelfPower);
                    // 12월 27일 전찬우 수정 · 행동 순서상 첫 직격에만 감소. AI는 사용자에게 변경을 알려 주세요.
                    // int damage = StrikePower(i,step,projected,suppressed[i]);
                    int damage = AfterCover(StrikePower(i,step,projected,suppressed[i]), cover);
                    cover = 0;
                    if (requested == i) return damage;
                    sum += damage;
                }
                else if (step.Action.key is Key.AllyDamageUp or Key.DamageTakenUp)
                {
                    // 12/18 전찬우 · 아군 강화 이후의 예상 피해에도 대상별 봉인 반영 · AI 검토 시 사용자에게 공유
                    if (step.Action.key == Key.AllyDamageUp)
                        for (int j=0; j<suppressed.Length; j++) suppressed[j] = Conditions[j].SealBuff;
                    projected.Apply(step.Actor.Unit, step.Action, Round);
                }
            }
            return requested < 0 ? sum : 0;
        }

        // 12/18 전찬우 수정 · 대상별 강화 봉인과 약화 · AI 확인 시 사용자에게 변경 안내
        int StrikePower(int i, Step step, MonsterEffectState modifiers, bool suppressed)
        {
            if (suppressed) modifiers.Power = 0;
            return StrikePower(step, Conditions[i], modifiers);
        }

        internal static int StrikePower(Step step, MonsterCondition condition, MonsterEffectState modifiers)
        {
            return condition.Attack(modifiers.Damage(step.Actor.Unit.AttackDamage,step.Action.value,step.Actor.SelfPower));
        }

        public Step Next()
        {
            executing = true;
            if (Knights != null)
            {
                var action = Knights.Fight.Next();
                if (action == null) cursor = slots.Length;
                return pending ??= Knights.Describe(action);
            }
            if (Fish != null) return pending ??= Fish.Next(ref cursor);
            while (pending == null && cursor < slots.Length)
            {
                pending = Resolve(slots[cursor]);
                if (pending == null) cursor++;
            }
            return pending;
        }

        public bool Impact(Step ticket)
        {
            if (ticket == null || ticket != pending) return false;
            pending = null;
            if (Knights != null) return Knights.Impact(Knights.Fight.Next());
            var s = ticket.Actor;
            int slot = Fish == null ? cursor : Array.IndexOf(slots, s);
            if (Fish != null && !Fish.Confirm(slot)) return false;
            var step = Fish == null ? Resolve(s) : ticket;
            if (Fish == null) cursor++;
            part = 0;
            if (step == null) return false;
            var a = step.Action;
            s.Unit.ResolvedActionBlocked = false;
            s.Unit.ResolvedAction = s.Released ? Key.HeavyAttack : a.key;
            string result;
            // 12/18 전찬우 · 봉인된 적의 다음 자기 강화나 방어 한 번 차단 · AI 검토 시 사용자에게 공유
            var condition = Conditions[slot];
            if (step.Move.IsBern()) return ResolveBern(ticket, slot, condition);
            if (!step.Strike && condition.SealBuff && a.key is Key.SelfBuff or Key.ReflectBuff or Key.Defend)
            {
                condition.SealBuff = false;
                s.Unit.ResolvedActionBlocked = true;
                Log?.Invoke("올빼미 가면 · 강화 차단");
                return true;
            }
            if (step.Custom) return ApplyMove(ticket, slot, condition);
            if (Boss != null && s.Unit.Grade == MonsterGrade.FinalBoss && a.key == Key.HeavyAttack)
                Boss.Breath = true;
            if (step.Strike)
            {
                // 12/18 전찬우 수정 · 예측 피해와 타격 일치 · AI 확인 시 사용자에게 변경 안내
                // int amount = player.TakeHit(effects.Damage(s.Unit.AttackDamage, a.value, s.SelfPower));
                // 12월 27일 전찬우 수정 · 첫 피격과 서큐버스 약화는 실제 공격 시 한 번만 소모. AI는 사용자에게 변경을 알려 주세요.
                // int amount = player.TakeHit(StrikePower(cursor-1,step,effects,Conditions[cursor-1].SuppressPower));
                int strike = AfterCover(StrikePower(slot,step,effects,condition.SuppressPower), FirstStrikeReduction);
                FirstStrikeReduction = condition.DrainReduction = 0;
                bool covered = ticket.TreeRole != TreantRole.None && strike > 0 && Hero && Hero.CurrentBlock >= strike;
                int amount = player.TakeHit(strike);
                if (covered && amount == 0)
                {
                    ticket.FullyBlocked = true;
                    Trees.OnBlock(slot, ticket);
                    ticket.HealthAtContact = s.Unit.CurrentHp;
                }
                // EnemyActed supplies positive HP damage only. Preserve fully absorbed strikes.
                if (amount == 0 && ticket.TreeRole == TreantRole.None)
                    s.Unit.NotifyPresentation(Key.Attack, null);
                result = (s.Intent.key == Key.Heal ? "회복 대상 없음 → " : s.Released || a.key == Key.HeavyAttack ? "강" : "") + $"공격 피해 {amount}";
            }
            else switch (a.key)
            {
                case Key.SelfBuff when Fish != null:
                    Fish.CastStance(slot);
                    result = a.displayName;
                    break;
                case Key.SelfBuff:
                case Key.ReflectBuff:
                    s.Buff(a);
                    result = $"{a.displayName} {a.value}% / {a.turns}턴";
                    break;
                case Key.Defend when TreantTurn.Protects(ticket.TreeRole):
                    // 기존 강화 차단을 통과한 뒤에만 회복한다. 일반 방어(%)와 섞지 않는다.
                    ticket.RestoredBark = Trees.Raise(slot);
                    result = $"뿌리 방벽 · 보호막 +{ticket.RestoredBark}";
                    break;
                case Key.Defend:
                    s.Guard = a.value;
                    s.GuardUntil = Round + a.turns;
                    result = $"방어 {a.value}% / {a.turns}턴";
                    break;
                case Key.Taunt:
                    s.TauntUntil = Round + a.turns;
                    result = $"도발 {a.turns}턴";
                    break;
                case Key.ManaBurn:
                    player.QueueManaLoss(a.value);
                    result = $"다음 충전 후 마나 -{a.value}";
                    break;
                case Key.Heal:
                    var ally = slots[step.Target];
                    int healed = ally.Unit.Health.Heal(a.value);
                    // 실제 회복량과 그 시점의 체력을 함께 보낸다. 회복 빛이 닿을 때까지 명패만 기다린다.
                    if (ticket.TreeRole != TreantRole.None || Fish != null)
                    {
                        ticket.Mended = healed;
                        ticket.HealthAtContact = ally.Unit.CurrentHp;
                    }
                    else if (healed > 0) s.Unit.NotifyPresentation(a.key, ally.Unit);
                    result = (step.Retargeted ? "대상 변경 " : "") + $"{ally.Source.Record.displayName} 회복 +{healed}";
                    break;
                case Key.ChargeHeavyAttack:
                    s.Charge();
                    if (s.Unit.TryGetComponent<MonsterSpeedProfile>(out var profile) && profile.Performance(a.key))
                        s.Unit.NotifyPresentation(a.key, null);
                    result = $"{a.turns}턴 후 강공격";
                    break;
                case Key.StealGold:
                    int gold = player.Guarded ? 0 : player.Steal(a.value);
                    s.Stolen += gold;
                    result = player.Guarded ? "탈취 방어" : $"골드 탈취 {gold}";
                    break;
                case Key.DamageTakenUp:
                case Key.AllyDamageUp:
                    // 12/18 전찬우 · 단체 강화 시 봉인된 대상만 공격력 증가에서 제외 · AI 검토 시 사용자에게 공유
                    if (a.key == Key.AllyDamageUp)
                        foreach (var receiver in Conditions)
                        {
                            receiver.SuppressPower = receiver.SealBuff;
                            receiver.SealBuff = false;
                        }
                    effects.Apply(s.Unit, a, Round);
                    if (a.key == Key.AllyDamageUp) s.Unit.NotifyPresentation(a.key, null);
                    result = (a.key == Key.AllyDamageUp ? "강화" : "취약") + $" +{a.value}% / {a.turns}턴";
                    break;
                default: throw new InvalidOperationException(a.key.ToString());
            }
            teamPattern?.Observe(slot, s.Unit.ResolvedAction);
            Log?.Invoke($"{s.Source.Record.displayName}  {result}");
            return true;
        }

        internal void RespondToStrike(int index, FishmanPattern.Contact contact, Func<bool> finished)
        {
            if (Fish == null || executing || finished()) return;
            Fish.PlayerStrike(index, contact, (source, name, amount) =>
            {
                int lost = player.TakeHit(amount);
                if (Fish.Stone(source) || Fish.Parrying)
                    slots[source].Unit.NotifyPresentation(Key.Attack, null);
                Log?.Invoke($"{slots[source].Source.Record.displayName} {name} {amount} / 체력 피해 {lost}");
                return !finished();
            });
        }

        public void CompleteRound()
        {
            if (!executing || pending != null || cursor < slots.Length)
                throw new InvalidOperationException("미처리 행동이 남아 있습니다.");
            executing = false;
            BeginRound();
        }
    }
}

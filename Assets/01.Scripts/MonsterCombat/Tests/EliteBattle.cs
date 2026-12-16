using System;
using System.Collections.Generic;
using OZGL4.Monsters;
using UnitType = global::OZGL4.Monsters.MonsterType;

namespace OZGL4.MonsterTest
{
    public enum EliteMove
    {
        PhysicalAttack,
        MagicAttack,
        Guard,
        Wait
    }

    public enum EliteAction
    {
        PhysicalAttack,
        MagicAttack,
        Guard,
        Taunt,
        ManaBurn,
        Heal,
        Steal,
        Curse,
        Buff,
        Interrupt
    }

    public sealed class EliteStep
    {
        private Func<int> apply;
        private int result;

        public EliteAction Action { get; }
        public MonsterUnit Actor { get; }
        public MonsterUnit Target { get; }
        public IReadOnlyList<MonsterUnit> Targets { get; }
        public int Amount { get; }
        internal bool IsInvalid => (Actor != null && Actor.IsDead) || (Target != null && Target.IsDead);
        internal bool IsApplied { get; private set; }

        internal EliteStep(EliteAction action, MonsterUnit actor, MonsterUnit target, int amount,
            Func<int> apply, IReadOnlyList<MonsterUnit> targets = null)
        {
            Action = action;
            Actor = actor;
            Target = target;
            Amount = amount;
            Targets = targets ?? Array.Empty<MonsterUnit>();
            this.apply = apply;
        }

        public int Apply()
        {
            if (apply == null)
                return result;

            Func<int> impact = apply;
            apply = null;
            if (IsInvalid) return 0;
            IsApplied = true;
            result = impact();
            return result;
        }

        internal void Cancel() => apply = null;
    }

    public sealed class EliteMonster
    {
        public MonsterUnit Unit { get; }
        public string DisplayName { get; }
        public bool IsGuarding { get; internal set; }
        public bool IsBuffed { get; internal set; }
        public EliteAction Intent { get; internal set; }
        public int IntentAmount { get; internal set; }
        public MonsterUnit HealTarget { get; internal set; }

        internal EliteAction PlannedAction { get; set; }

        internal EliteMonster(MonsterUnit unit, string displayName)
        {
            Unit = unit;
            DisplayName = displayName;
        }
    }

    public sealed class EliteBattle : IDisposable
    {
        private const string PlayerName = "플레이어";
        private const int StartingHp = 100;
        private const int StartingMana = 3;
        private const int StartingGold = 20;
        private const int AttackDamage = 14;
        private const int WeaknessDamage = 21;
        private const int GuardPercent = 50;
        private const int StolenAmount = 5;
        private const int CursePercent = 50;
        private const int BuffAmount = 4;
        internal const int HealAmount = 10;
        private const int EventLimit = 16;

        private static readonly EliteAction[,] Actions =
        {
            { EliteAction.Taunt, EliteAction.PhysicalAttack, EliteAction.Guard, EliteAction.Steal },
            { EliteAction.ManaBurn, EliteAction.MagicAttack, EliteAction.Guard, EliteAction.Curse },
            { EliteAction.Heal, EliteAction.PhysicalAttack, EliteAction.Guard, EliteAction.Buff }
        };

        private static readonly int[] DemoOrder = { 3, 1, 2, 0 };
        private static readonly int[] WeightThresholds = { 20, 55, 80 };

        private readonly EliteMonster[] enemies;
        private readonly int[] actionOrder = new int[3];
        private readonly Random random;
        private readonly List<MonsterBattleEvent> events = new List<MonsterBattleEvent>();
        private int curseThroughRound;
        private int tauntThroughRound;

        public int PlayerHp { get; private set; }
        public int PlayerMaxHp => StartingHp;
        public int PlayerMana { get; private set; }
        public int PlayerMaxMana => StartingMana;
        public int PlayerGold { get; private set; }
        public int StolenGold { get; private set; }
        public bool PlayerGuarding { get; private set; }
        public bool IsVulnerable => curseThroughRound >= Round;
        public bool IsTaunted => tauntThroughRound >= Round && !enemies[0].Unit.IsDead;
        public int Round { get; private set; }
        public bool HasWon => Target == null;
        public bool HasLost => PlayerHp == 0;
        public bool IsOver => HasWon || HasLost;
        public bool IsBusy { get; private set; }
        public MonsterUnit Target { get; private set; }
        public UnitType Focus { get; private set; }
        public bool Weighted { get; private set; }
        public IReadOnlyList<EliteMonster> Enemies { get; }
        public IReadOnlyList<MonsterBattleEvent> Events { get; }

        public EliteBattle(MonsterUnit[] units, UnitType focus = UnitType.Physical, bool weighted = false, Random random = null)
        {
            if (units == null)
                throw new ArgumentNullException(nameof(units));
            if (units.Length != 3 ||
                units[0] == null || units[0].Type != UnitType.Physical ||
                units[1] == null || units[1].Type != UnitType.Magic ||
                units[2] == null || units[2].Type != UnitType.Support)
            {
                throw new ArgumentException("물리형, 마법형, 버퍼형 순서로 몬스터 3마리가 필요합니다.", nameof(units));
            }

            this.random = random ?? new Random();
            enemies = new[]
            {
                new EliteMonster(units[0], "물리형"),
                new EliteMonster(units[1], "마법형"),
                new EliteMonster(units[2], "버퍼형")
            };
            Enemies = Array.AsReadOnly(enemies);
            Events = events.AsReadOnly();
            Restart(focus, weighted);
            foreach (var enemy in enemies)
                enemy.Unit.Health.Damaged += OnDamaged;
        }

        public event Action StateChanged;

        public void Dispose()
        {
            foreach (var enemy in enemies)
                enemy.Unit.Health.Damaged -= OnDamaged;
            StateChanged = null;
        }

        public void Restart(UnitType focus, bool weighted)
        {
            if (IsBusy)
                return;
            if (focus != UnitType.Physical && focus != UnitType.Magic && focus != UnitType.Support)
                throw new ArgumentOutOfRangeException(nameof(focus));

            Focus = focus;
            Weighted = weighted;
            actionOrder[0] = (int)focus;
            int slot = 1;
            for (int i = 0; i < enemies.Length; i++)
            {
                if (i != (int)focus)
                    actionOrder[slot++] = i;
                enemies[i].Unit.Health.Reset();
                enemies[i].IsGuarding = false;
                enemies[i].IsBuffed = false;
            }

            Target = enemies[(int)focus].Unit;
            PlayerHp = StartingHp;
            PlayerMana = StartingMana;
            PlayerGold = StartingGold;
            StolenGold = 0;
            PlayerGuarding = false;
            Round = 1;
            curseThroughRound = 0;
            tauntThroughRound = 0;
            events.Clear();
            Plan();
            Record("round", PlayerName, "플레이어 턴 시작");
        }

        public void SetWeighted(bool weighted)
        {
            if (IsBusy || IsOver || Weighted == weighted)
                return;

            Weighted = weighted;
            Plan();
        }

        public bool Select(MonsterUnit unit)
        {
            if (IsBusy || IsOver || unit == null || unit.IsDead ||
                (IsTaunted && unit != enemies[0].Unit) || FindEnemy(unit) == null)
            {
                return false;
            }

            Target = unit;
            return true;
        }

        public bool CanPlay(EliteMove move)
        {
            if (IsOver || IsBusy)
                return false;

            return move switch
            {
                EliteMove.PhysicalAttack => !Target.IsDead,
                EliteMove.MagicAttack => PlayerMana > 0 && !Target.IsDead,
                EliteMove.Guard => true,
                EliteMove.Wait => true,
                _ => false
            };
        }

        public int PreviewAttack(EliteMove move)
        {
            if (Target == null || (move != EliteMove.PhysicalAttack && move != EliteMove.MagicAttack))
                return 0;

            bool weak = move == EliteMove.PhysicalAttack
                ? Target.Type == UnitType.Magic
                : Target.Type == UnitType.Physical;
            int damage = weak ? WeaknessDamage : AttackDamage;
            return FindEnemy(Target).IsGuarding ? damage / 2 : damage;
        }

        public int PreviewHp(bool guarding) => Forecast(guarding, null, out _, out _);

        public int PreviewDamage(EliteMonster actor, out int bonus)
        {
            if (actor == null || actor.Unit.IsDead || !IsAttack(actor.Intent))
            {
                bonus = 0;
                return 0;
            }
            if (IsBusy)
            {
                // 처리 중에는 이미 적용된 강화와 방어만 사용한다.
                bonus = actor.IntentAmount - actor.Unit.AttackDamage;
                return IncomingDamage(actor.IntentAmount, PlayerGuarding, IsVulnerable);
            }
            Forecast(false, actor, out int damage, out bonus);
            return damage;
        }

        private int Forecast(bool guarding, EliteMonster actor, out int damage, out int bonus)
        {
            damage = bonus = 0;
            int hp = PlayerHp;
            bool vulnerable = IsVulnerable;
            bool reinforced = false;
            foreach (int i in actionOrder)
            {
                EliteMonster enemy = enemies[i];
                if (enemy.Unit.IsDead)
                    continue;
                if (enemy.Intent == EliteAction.Curse)
                    vulnerable = true;
                else if (enemy.Intent == EliteAction.Buff)
                    reinforced = true;
                else if (IsAttack(enemy.Intent))
                {
                    bool buffed = enemy.IsBuffed || (reinforced && i != 2);
                    int raw = AttackAmount(enemy, buffed);
                    int hit = IncomingDamage(raw, guarding, vulnerable);
                    if (enemy == actor)
                    {
                        damage = hit;
                        bonus = raw - enemy.Unit.AttackDamage;
                    }
                    if (actor == null && hit >= hp) return 0;
                    if (actor == null) hp -= hit;
                }
            }

            return hp;
        }

        public IEnumerable<EliteStep> Play(EliteMove move)
        {
            if (!CanPlay(move))
                yield break;

            IsBusy = true;
            bool enemyTurnStarted = false;
            EliteStep step = null;
            try
            {
                EliteMonster victim = FindEnemy(Target);
                bool interrupt = (victim.PlannedAction == EliteAction.Curse && move == EliteMove.PhysicalAttack) ||
                    (victim.PlannedAction == EliteAction.Buff && move == EliteMove.MagicAttack);
                step = CreatePlayerStep(move, victim);
                if (step != null)
                {
                    yield return step;
                    step.Apply();
                }

                if (IsOver)
                    yield break;

                enemyTurnStarted = true;
                foreach (EliteMonster enemy in enemies)
                    enemy.IsGuarding = false;

                foreach (int index in actionOrder)
                {
                    EliteMonster enemy = enemies[index];
                    if (enemy.Unit.IsDead)
                        continue;
                    if (HasLost)
                        break;

                    step = CreateEnemyStep(enemy, victim == enemy && interrupt);
                    yield return step;
                    step.Apply();
                }
            }
            finally
            {
                bool committed = enemyTurnStarted || step?.IsApplied == true;
                step?.Cancel();
                if (committed)
                    FinishTurn();
                IsBusy = false;
            }
        }

        private void Plan()
        {
            int focus = (int)Focus;
            for (int i = 0; i < enemies.Length; i++)
            {
                int action = Weighted ? RollAction() :
                    i == focus ? DemoOrder[(Round - 1) % DemoOrder.Length] :
                    (Round + i + focus) % 2 == 0 ? 1 : 2;
                enemies[i].PlannedAction = Actions[i, action];
            }

            RefreshIntents();
        }

        private int RollAction()
        {
            int value = random.Next(100);
            for (int i = 0; i < WeightThresholds.Length; i++)
            {
                if (value < WeightThresholds[i])
                    return i;
            }

            return WeightThresholds.Length;
        }

        private void RefreshIntents()
        {
            foreach (EliteMonster enemy in enemies)
            {
                enemy.HealTarget = null;
                EliteAction action = enemy.PlannedAction;
                if (action == EliteAction.Heal)
                {
                    enemy.HealTarget = FindHealTarget()?.Unit;
                    if (enemy.HealTarget == null)
                        action = EliteAction.PhysicalAttack;
                }

                enemy.Intent = action;
                enemy.IntentAmount = action switch
                {
                    EliteAction.PhysicalAttack or EliteAction.MagicAttack => AttackAmount(enemy, enemy.IsBuffed),
                    EliteAction.Guard => GuardPercent,
                    EliteAction.Taunt or EliteAction.ManaBurn => 1,
                    EliteAction.Heal => Math.Min(HealAmount, enemy.HealTarget.MaxHp - enemy.HealTarget.CurrentHp),
                    EliteAction.Steal => StolenAmount,
                    EliteAction.Curse => CursePercent,
                    EliteAction.Buff => BuffAmount,
                    _ => 0
                };
            }
        }

        private EliteStep CreatePlayerStep(EliteMove move, EliteMonster victim)
        {
            if (move == EliteMove.Wait)
                return null;
            if (move == EliteMove.Guard)
                return new EliteStep(EliteAction.Guard, null, null, GuardPercent, ApplyPlayerGuard);

            int amount = PreviewAttack(move);
            EliteAction action = move == EliteMove.MagicAttack ? EliteAction.MagicAttack : EliteAction.PhysicalAttack;
            return new EliteStep(action, null, victim.Unit, amount, () => ApplyPlayerAttack(action, victim, amount));
        }

        private EliteStep CreateEnemyStep(EliteMonster enemy, bool interrupted)
        {
            MonsterUnit unit = enemy.Unit;
            if (interrupted)
                return new EliteStep(EliteAction.Interrupt, unit, unit, 0, () => ApplyInterrupt(enemy));

            EliteAction action = enemy.Intent;
            int amount = enemy.IntentAmount;
            switch (action)
            {
                case EliteAction.PhysicalAttack:
                case EliteAction.MagicAttack:
                    return new EliteStep(action, unit, null, amount, () => ApplyEnemyAttack(enemy, amount));
                case EliteAction.Guard:
                    return new EliteStep(action, unit, unit, amount, () => ApplyGuard(enemy));
                case EliteAction.Taunt:
                    return new EliteStep(action, unit, null, amount, () => ApplyTaunt(enemy));
                case EliteAction.ManaBurn:
                    return new EliteStep(action, unit, null, Math.Min(amount, PlayerMana), () => ApplyManaBurn(enemy));
                case EliteAction.Heal:
                    EliteMonster ally = FindEnemy(enemy.HealTarget);
                    return new EliteStep(action, unit, ally.Unit, amount, () => ApplyHeal(enemy, ally, amount));
                case EliteAction.Steal:
                    int stolen = PlayerGuarding ? 0 : Math.Min(amount, PlayerGold);
                    return new EliteStep(action, unit, null, stolen, () => ApplySteal(enemy));
                case EliteAction.Curse:
                    return new EliteStep(action, unit, null, amount, () => ApplyCurse(enemy));
                case EliteAction.Buff:
                    var allies = new List<MonsterUnit>(2);
                    for (int i = 0; i < 2; i++)
                    {
                        if (!enemies[i].Unit.IsDead)
                            allies.Add(enemies[i].Unit);
                    }
                    return new EliteStep(action, unit, null, amount, () => ApplyBuff(enemy), allies.AsReadOnly());
                default:
                    throw new InvalidOperationException("알 수 없는 엘리트 행동입니다.");
            }
        }

        private int ApplyPlayerGuard()
        {
            PlayerGuarding = true;
            Record("guard", PlayerName, "플레이어 방어 · 이번 턴 피해 절반", amount: GuardPercent);
            return GuardPercent;
        }

        private int ApplyPlayerAttack(EliteAction action, EliteMonster victim, int amount)
        {
            bool magic = action == EliteAction.MagicAttack;
            if (magic)
                PlayerMana--;
            string attack = magic ? "마법 공격" : "물리 공격";
            return victim.Unit.Health.TakeDamage(amount, actual =>
                Record(magic ? "magicAttack" : "attack", PlayerName,
                    $"{attack} · {victim.DisplayName} 피해 {actual}", victim.DisplayName, actual));
        }

        private void OnDamaged(MonsterHealth health)
        {
            if (IsOver) return;
            var victim = Array.Find(enemies, enemy => enemy.Unit.Health == health);
            if (victim.Unit.IsDead)
            {
                victim.IsGuarding = false;
                Record("defeated", PlayerName, $"{victim.DisplayName} 처치", victim.DisplayName);
                if (victim.Unit.Type == UnitType.Physical)
                {
                    tauntThroughRound = 0;
                    if (StolenGold > 0)
                    {
                        PlayerGold += StolenGold;
                        Record("recoverGold", PlayerName, $"골드 {StolenGold} 회수", victim.DisplayName, StolenGold);
                        StolenGold = 0;
                    }
                }
                else if (victim.Unit.Type == UnitType.Support)
                {
                    foreach (EliteMonster enemy in enemies)
                        enemy.IsBuffed = false;
                }

                if (Target == victim.Unit)
                    Target = Array.Find(enemies, enemy => !enemy.Unit.IsDead)?.Unit;
            }

            if (HasWon)
                Record("won", PlayerName, "전투 승리");
            else
                RefreshIntents();
            StateChanged?.Invoke();
        }

        private int ApplyEnemyAttack(EliteMonster enemy, int amount)
        {
            int unguarded = IncomingDamage(amount, false, IsVulnerable);
            int guarded = IncomingDamage(amount, PlayerGuarding, IsVulnerable);
            int actual = Math.Min(PlayerHp, guarded);
            PlayerHp -= actual;
            enemy.IsBuffed = false;
            Record(enemy.Intent == EliteAction.MagicAttack ? "magicAttack" : "attack", enemy.DisplayName,
                $"{enemy.DisplayName} 공격 · 플레이어 피해 {actual}", PlayerName, actual, unguarded - guarded);
            RefreshIntents();
            return actual;
        }

        private int ApplyGuard(EliteMonster enemy)
        {
            enemy.IsGuarding = true;
            Record("guard", enemy.DisplayName, $"{enemy.DisplayName} 방어 · 다음 턴 받는 피해 50% 감소", amount: GuardPercent);
            return GuardPercent;
        }

        private int ApplyTaunt(EliteMonster enemy)
        {
            tauntThroughRound = Round + 1;
            Target = enemy.Unit;
            Record("taunt", enemy.DisplayName, "도발 · 다음 대상 물리형 고정", PlayerName, 1);
            return 1;
        }

        private int ApplyManaBurn(EliteMonster enemy)
        {
            int burned = Math.Min(1, PlayerMana);
            PlayerMana -= burned;
            Record("manaBurn", enemy.DisplayName, $"마나번 · 마나 −{burned}", PlayerName, burned);
            return burned;
        }

        private int ApplyHeal(EliteMonster enemy, EliteMonster ally, int amount)
        {
            int healed = ally.Unit.Health.Heal(amount);
            Record("heal", enemy.DisplayName, $"{enemy.DisplayName} → {ally.DisplayName} 회복 +{healed}", ally.DisplayName, healed);
            RefreshIntents();
            return healed;
        }

        private int ApplySteal(EliteMonster enemy)
        {
            int stolen = PlayerGuarding ? 0 : Math.Min(StolenAmount, PlayerGold);
            PlayerGold -= stolen;
            StolenGold += stolen;
            string message = PlayerGuarding ? "훔치기 차단 · 골드 유지" : $"물리형이 골드 {stolen} 탈취";
            Record("steal", enemy.DisplayName, message, PlayerName, stolen, PlayerGuarding ? Math.Min(StolenAmount, PlayerGold) : 0);
            return stolen;
        }

        private int ApplyCurse(EliteMonster enemy)
        {
            curseThroughRound = Round + 1;
            Record("curse", enemy.DisplayName, "마법형 · 다음 라운드까지 받는 피해 +50%", PlayerName, CursePercent);
            return CursePercent;
        }

        private int ApplyBuff(EliteMonster enemy)
        {
            bool hasAllies = false;
            for (int i = 0; i < 2; i++)
            {
                if (enemies[i].Unit.IsDead)
                    continue;
                enemies[i].IsBuffed = true;
                hasAllies = true;
            }

            int amount = hasAllies ? BuffAmount : 0;
            string message = hasAllies ? "버퍼형 · 생존 아군 다음 공격 +4" : "버퍼형 · 강화할 아군 없음";
            Record("buff", enemy.DisplayName, message, amount: amount);
            RefreshIntents();
            return amount;
        }

        private int ApplyInterrupt(EliteMonster enemy)
        {
            string message = enemy.PlannedAction == EliteAction.Curse ? "낙인 시전 차단" : "강화 연결 차단";
            Record("interrupt", enemy.DisplayName, $"{message} · 이번 행동 취소", enemy.DisplayName);
            return 0;
        }

        private void FinishTurn()
        {
            PlayerGuarding = false;
            if (IsOver)
            {
                if (HasLost) Record("lost", PlayerName, "전투 패배");
                return;
            }

            if (curseThroughRound == Round)
                Record("curseExpired", PlayerName, "취약 해제", PlayerName);
            Round++;
            Plan();
            Record("round", PlayerName, "플레이어 턴 시작");
        }

        private EliteMonster FindEnemy(MonsterUnit unit)
        {
            foreach (EliteMonster enemy in enemies)
            {
                if (enemy.Unit == unit)
                    return enemy;
            }
            return null;
        }

        private EliteMonster FindHealTarget()
        {
            EliteMonster target = null;
            int greatestLoss = 0;
            for (int i = 0; i < 2; i++)
            {
                EliteMonster ally = enemies[i];
                int lost = ally.Unit.MaxHp - ally.Unit.CurrentHp;
                if (!ally.Unit.IsDead && lost > greatestLoss)
                {
                    target = ally;
                    greatestLoss = lost;
                }
            }
            return target;
        }

        private static bool IsAttack(EliteAction action) =>
            action == EliteAction.PhysicalAttack || action == EliteAction.MagicAttack;

        private static int AttackAmount(EliteMonster enemy, bool buffed) =>
            (int)Math.Min(int.MaxValue, (long)enemy.Unit.AttackDamage + (buffed ? BuffAmount : 0));

        private static int IncomingDamage(int raw, bool guarding, bool vulnerable)
        {
            long scaled = vulnerable ? raw * 3L : raw * 2L;
            return (int)Math.Min(int.MaxValue, scaled / (guarding ? 4 : 2));
        }

        private void Record(string kind, string actor, string text, string target = null, int amount = 0, int blocked = 0)
        {
            events.Insert(0, new MonsterBattleEvent(Round, kind, actor, target, amount, blocked, text));
            if (events.Count > EventLimit)
                events.RemoveAt(EventLimit);
        }
    }
}

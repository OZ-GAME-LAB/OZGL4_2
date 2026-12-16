using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OZGL4.Monsters;

namespace OZGL4.MonsterTest
{
    public enum MonsterKind
    {
        Physical,
        Magic,
        Support
    }

    public enum MonsterAction
    {
        Attack,
        Guard,
        Heal,
        Taunt,
        ManaBurn,
        Charge,
        HeavyAttack
    }

    public readonly struct MonsterHit
    {
        public int Amount { get; }
        public int Blocked { get; }

        internal MonsterHit(int amount, int blocked)
        {
            Amount = amount;
            Blocked = blocked;
        }
    }

    public sealed class MonsterBattleEvent
    {
        public int Round { get; }
        public string Kind { get; }
        public string Actor { get; }
        public string Target { get; }
        public int Amount { get; }
        public int Blocked { get; }
        public string Text { get; }

        internal MonsterBattleEvent(int round, string kind, string actor, string target, int amount, int blocked, string text)
        {
            Round = round;
            Kind = kind;
            Actor = actor;
            Target = target;
            Amount = amount;
            Blocked = blocked;
            Text = text;
        }
    }

    public sealed class MonsterState
    {
        private readonly MonsterHealth health;

        public MonsterKind Kind { get; }
        public string DisplayName { get; }
        public int MaxHp => health.MaxHp;
        public int AttackDamage { get; }
        public int Hp => health.CurrentHp;
        public bool IsAlive => Hp > 0;
        public bool IsGuarding { get; internal set; }
        public MonsterAction NextAction { get; private set; }
        public int NextAmount { get; private set; }
        public MonsterState HealTarget { get; private set; }

        public MonsterState(MonsterKind kind, int maxHp, int attackDamage)
            : this(kind, new MonsterHealth(maxHp), attackDamage)
        {
        }

        internal MonsterState(MonsterKind kind, MonsterHealth health, int attackDamage)
        {
            if (attackDamage < 0)
                throw new ArgumentOutOfRangeException(nameof(attackDamage));

            this.health = health;
            Kind = kind;
            DisplayName = kind switch
            {
                MonsterKind.Physical => "물리형",
                MonsterKind.Magic => "마법형",
                MonsterKind.Support => "버퍼형",
                _ => throw new ArgumentOutOfRangeException(nameof(kind))
            };
            AttackDamage = attackDamage;
        }

        internal void SetIntent(MonsterAction action, int amount, MonsterState healTarget = null)
        {
            NextAction = action;
            NextAmount = amount;
            HealTarget = healTarget;
        }

        internal MonsterHealth Health => health;

        internal void TakeDamage(int amount, Action<MonsterHit> recordHit)
        {
            int afterGuard = IsGuarding ? amount / 2 : amount;
            int blocked = amount - afterGuard;
            health.TakeDamage(afterGuard, value => recordHit(new MonsterHit(value, blocked)));
        }

        internal int Heal(int amount) => health.Heal(amount);
    }

    public sealed class MonsterBattle : IDisposable
    {
        private const string PlayerName = "플레이어";
        private const string EnemyName = "몬스터";
        private const int PlayerStartingHp = 100;
        private const int PlayerStartingMana = 3;
        private const int PlayerAttackDamage = 14;
        private const int GuardPercent = 50;
        internal const int HealLimit = 8;
        private const int HeavyAttackDamage = 12;
        private const int LogLimit = 12;
        private const int EventRoundLimit = 5;

        private readonly MonsterState[] monsters;
        private readonly List<string> log = new List<string>();
        private readonly List<MonsterBattleEvent> events = new List<MonsterBattleEvent>();
        private int enemyTurnActive;

        public int PlayerHp { get; private set; } = PlayerStartingHp;
        public int PlayerMaxHp => PlayerStartingHp;
        public int PlayerMana { get; private set; } = PlayerStartingMana;
        public int PlayerMaxMana => PlayerStartingMana;
        public bool PlayerGuarding { get; private set; }
        public int Round { get; private set; } = 1;
        public bool HasActed { get; private set; }
        public bool IsEnemyTurn => Volatile.Read(ref enemyTurnActive) != 0;
        public bool HasWon => Target == null;
        public bool HasLost => PlayerHp == 0;
        public bool IsOver => HasWon || HasLost;
        public MonsterState Target { get; private set; }
        public MonsterState Taunter { get; private set; }
        public IReadOnlyList<string> Log { get; }
        public IReadOnlyList<MonsterBattleEvent> Events { get; }

        public MonsterBattle(IReadOnlyList<MonsterState> monsters)
        {
            if (monsters == null)
                throw new ArgumentNullException(nameof(monsters));
            if (monsters.Count != 3 ||
                monsters[0]?.Kind != MonsterKind.Physical ||
                monsters[1]?.Kind != MonsterKind.Magic ||
                monsters[2]?.Kind != MonsterKind.Support)
            {
                throw new ArgumentException("물리형, 마법형, 버퍼형 순서로 몬스터 3마리가 필요합니다.", nameof(monsters));
            }

            this.monsters = new[] { monsters[0], monsters[1], monsters[2] };
            Target = Array.Find(this.monsters, monster => monster.IsAlive);
            Log = log.AsReadOnly();
            Events = events.AsReadOnly();
            if (HasWon)
            {
                Record("won", PlayerName, "생존한 몬스터가 없어 전투가 종료되었습니다.");
                return;
            }

            foreach (var monster in this.monsters)
                monster.Health.Damaged += OnDamaged;
            RefreshIntents();
            RecordRound(PlayerName);
        }

        public bool Select(MonsterState target)
        {
            if (IsEnemyTurn || IsOver || target == null || !target.IsAlive || Array.IndexOf(monsters, target) < 0)
                return false;
            if (Taunter != null && Taunter != target)
                return false;

            Target = target;
            return true;
        }

        public bool Attack()
        {
            if (IsEnemyTurn || IsOver || HasActed || !Target.IsAlive)
                return false;

            HasActed = true;
            MonsterState victim = Target;
            victim.TakeDamage(PlayerAttackDamage, hit =>
                Record("attack", PlayerName, $"{victim.DisplayName}에게 피해 {hit.Amount}을 줬습니다.",
                    victim.DisplayName, hit.Amount, hit.Blocked));
            return true;
        }

        public event Action StateChanged;

        public void Dispose()
        {
            foreach (var monster in monsters)
                monster.Health.Damaged -= OnDamaged;
            StateChanged = null;
        }

        private void OnDamaged(MonsterHealth health)
        {
            if (IsOver) return;
            var victim = Array.Find(monsters, monster => monster.Health == health);
            if (!victim.IsAlive)
            {
                victim.IsGuarding = false;
                Record("defeated", EnemyName, $"{victim.DisplayName} 처치.", victim.DisplayName);
                if (Taunter == victim) Taunter = null;
                if (Target == victim)
                    Target = Array.Find(monsters, monster => monster.IsAlive);
            }

            if (HasWon)
                Record("won", PlayerName, "전투 승리. 몬스터 3마리를 모두 쓰러뜨렸습니다.");
            else if (!IsEnemyTurn)
                RefreshIntents();
            StateChanged?.Invoke();
        }

        public bool Guard()
        {
            if (IsEnemyTurn || IsOver || HasActed)
                return false;

            HasActed = true;
            PlayerGuarding = true;
            Record("guard", PlayerName, "이번 몬스터 턴에 받는 피해가 절반으로 줄어듭니다.", amount: GuardPercent);
            return true;
        }

        internal MonsterHit PreviewIncomingDamage(bool guarding)
        {
            if (IsEnemyTurn || IsOver)
                return default;

            int remainingHp = PlayerHp;
            int blocked = 0;
            foreach (MonsterState monster in monsters)
            {
                if (remainingHp == 0)
                    break;
                if (!monster.IsAlive || !IsAttack(monster.NextAction))
                    continue;

                MonsterHit hit = CalculateEnemyHit(remainingHp, monster.NextAmount, guarding);
                remainingHp -= hit.Amount;
                blocked += hit.Blocked;
            }

            return new MonsterHit(PlayerHp - remainingHp, blocked);
        }

        public bool EndTurn() => EndTurnAsync(null).GetAwaiter().GetResult();

        public async Task<bool> EndTurnAsync(
            Func<MonsterState, MonsterAction, Func<MonsterHit>, Task> animateAttack,
            CancellationToken cancellationToken = default,
            Func<MonsterState, MonsterState, Func<int>, Task> animateHeal = null,
            Func<MonsterState, MonsterAction, Func<int>, Task> animateUtility = null)
        {
            if (Interlocked.CompareExchange(ref enemyTurnActive, 1, 0) != 0)
                return false;

            try
            {
                if (IsOver || cancellationToken.IsCancellationRequested)
                    return false;

                Taunter = null;
                RecordRound(EnemyName);
                foreach (MonsterState monster in monsters)
                {
                    if (cancellationToken.IsCancellationRequested || IsOver)
                        break;
                    if (!monster.IsAlive)
                        continue;

                    monster.IsGuarding = false;
                    MonsterAction action = monster.NextAction;
                    if (IsAttack(action))
                        await ResolveAttackAsync(monster, action, animateAttack, cancellationToken);
                    else if (action == MonsterAction.Heal)
                        await ResolveHealAsync(monster, animateHeal, cancellationToken);
                    else if (animateUtility != null && (action == MonsterAction.ManaBurn || action == MonsterAction.Charge))
                        await ResolveImpactAsync(() => ResolveAction(monster), impact => animateUtility(monster, action, impact), cancellationToken);
                    else
                        ResolveAction(monster);
                }

                PlayerGuarding = false;
                if (HasWon) return true;
                if (HasLost)
                {
                    Taunter = null;
                    Record("lost", PlayerName, "전투 패배. 플레이어 체력이 0이 되었습니다.");
                }
                else
                {
                    // Close an interrupted turn without replaying actions that already resolved.
                    Round++;
                    HasActed = false;
                    RefreshIntents();
                    RecordRound(PlayerName);
                }

                return !cancellationToken.IsCancellationRequested;
            }
            finally
            {
                Volatile.Write(ref enemyTurnActive, 0);
            }
        }

        private void RefreshIntents()
        {
            MonsterState physical = monsters[0];
            MonsterState magic = monsters[1];
            MonsterState support = monsters[2];
            switch ((Round - 1) % 3)
            {
                case 0:
                    physical.SetIntent(MonsterAction.Attack, physical.AttackDamage);
                    magic.SetIntent(MonsterAction.Guard, GuardPercent);
                    MonsterState ally = Array.Find(monsters, monster =>
                        monster != support && monster.IsAlive && monster.Hp < monster.MaxHp);
                    if (support.IsAlive && ally != null)
                        support.SetIntent(MonsterAction.Heal, Math.Min(HealLimit, ally.MaxHp - ally.Hp), ally);
                    else
                        support.SetIntent(MonsterAction.Attack, support.AttackDamage);
                    break;
                case 1:
                    physical.SetIntent(MonsterAction.Taunt, 1);
                    magic.SetIntent(MonsterAction.ManaBurn, 1);
                    support.SetIntent(MonsterAction.Charge, HeavyAttackDamage);
                    break;
                case 2:
                    physical.SetIntent(MonsterAction.Guard, GuardPercent);
                    magic.SetIntent(MonsterAction.Attack, magic.AttackDamage);
                    support.SetIntent(MonsterAction.HeavyAttack, HeavyAttackDamage);
                    break;
            }
        }

        private Task ResolveAttackAsync(
            MonsterState monster,
            MonsterAction action,
            Func<MonsterState, MonsterAction, Func<MonsterHit>, Task> animateAttack,
            CancellationToken cancellationToken)
        {
            int damage = monster.NextAmount;
            return ResolveImpactAsync(
                () => ApplyEnemyHit(monster, action, damage),
                animateAttack == null ? null : impact => animateAttack(monster, action, impact),
                cancellationToken);
        }

        private Task ResolveHealAsync(
            MonsterState monster,
            Func<MonsterState, MonsterState, Func<int>, Task> animateHeal,
            CancellationToken cancellationToken)
        {
            MonsterState ally = monster.HealTarget;
            int amount = monster.NextAmount;
            return ResolveImpactAsync(
                () => ApplyHeal(monster, ally, amount),
                animateHeal != null && ally?.IsAlive == true ? impact => animateHeal(monster, ally, impact) : null,
                cancellationToken);
        }

        private static async Task ResolveImpactAsync<T>(
            Func<T> applyImpact,
            Func<Func<T>, Task> animate,
            CancellationToken cancellationToken) where T : struct
        {
            var impactLock = new object();
            T? result = null;

            T Impact()
            {
                lock (impactLock)
                {
                    if (result.HasValue)
                        return result.Value;
                    if (cancellationToken.IsCancellationRequested)
                        return default;

                    result = applyImpact();
                    return result.Value;
                }
            }

            if (animate != null && !cancellationToken.IsCancellationRequested)
            {
                try
                {
                    Task animation = animate(Impact);
                    if (animation != null)
                        await WaitForAnimationAsync(animation, cancellationToken);
                }
                catch (Exception)
                {
                    // A failed animation falls back to the same impact as the preview.
                }
            }

            Impact();
        }

        private static async Task WaitForAnimationAsync(Task animation, CancellationToken cancellationToken)
        {
            if (!animation.IsCompleted && cancellationToken.CanBeCanceled)
            {
                var canceled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                using (cancellationToken.Register(() => canceled.TrySetResult(true)))
                {
                    if (await Task.WhenAny(animation, canceled.Task) != animation)
                    {
                        // A callback that ignores cancellation may still fault after the turn closes.
                        _ = animation.ContinueWith(faulted => { _ = faulted.Exception; }, CancellationToken.None,
                            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                        return;
                    }
                }
            }

            await animation;
        }

        private static bool IsAttack(MonsterAction action) => action == MonsterAction.Attack || action == MonsterAction.HeavyAttack;

        private static MonsterHit CalculateEnemyHit(int hp, int damage, bool guarding)
        {
            int afterGuard = guarding ? damage / 2 : damage;
            return new MonsterHit(Math.Min(hp, afterGuard), damage - afterGuard);
        }

        private MonsterHit ApplyEnemyHit(MonsterState monster, MonsterAction action, int damage)
        {
            if (!monster.IsAlive || IsOver) return default;
            MonsterHit hit = CalculateEnemyHit(PlayerHp, damage, PlayerGuarding);
            PlayerHp -= hit.Amount;

            bool heavy = action == MonsterAction.HeavyAttack;
            string kind = heavy ? "heavyAttack" : "attack";
            string label = heavy ? "강공격" : "공격";
            Record(kind, monster.DisplayName, $"{monster.DisplayName} {label}. 플레이어가 피해 {hit.Amount}을 받았습니다.",
                PlayerName, hit.Amount, hit.Blocked);
            return hit;
        }

        private int ApplyHeal(MonsterState monster, MonsterState ally, int amount)
        {
            if (!monster.IsAlive)
                return 0;

            string actor = monster.DisplayName;
            if (ally == null || !ally.IsAlive)
            {
                Record("heal", actor, $"{actor} 회복 건너뜀. 회복 대상이 쓰러졌습니다.", ally?.DisplayName);
                return 0;
            }

            int restored = ally.Heal(amount);
            Record("heal", actor, $"{actor} 회복. {ally.DisplayName}의 체력이 {restored} 올랐습니다.", ally.DisplayName, restored);
            return restored;
        }

        private int ResolveAction(MonsterState monster)
        {
            if (!monster.IsAlive || IsOver) return 0;
            string actor = monster.DisplayName;
            switch (monster.NextAction)
            {
                case MonsterAction.Guard:
                    monster.IsGuarding = true;
                    Record("guard", actor, $"{actor} 방어. 다음 플레이어 턴에 받는 피해가 절반으로 줄어듭니다.", amount: GuardPercent);
                    break;
                case MonsterAction.Taunt:
                    Taunter = monster;
                    Target = monster;
                    Record("taunt", actor, $"{actor} 도발. 다음 플레이어 턴의 공격 대상이 고정됩니다.", PlayerName, monster.NextAmount);
                    break;
                case MonsterAction.ManaBurn:
                    int burned = Math.Min(PlayerMana, monster.NextAmount);
                    PlayerMana -= burned;
                    string message = burned > 0
                        ? $"{actor} 마나번. 플레이어가 마나 {burned}을 잃었습니다."
                        : $"{actor} 마나번. 남은 마나가 0입니다.";
                    Record("manaBurn", actor, message, PlayerName, burned);
                    return burned;
                case MonsterAction.Charge:
                    Record("charge", actor, $"{actor} 쉬기. 다음 턴에 강공격을 합니다.");
                    break;
            }

            return 0;
        }

        private void RecordRound(string actor) => Record("round", actor, $"{Round}라운드. {actor} 턴입니다.");

        private void Record(string kind, string actor, string message, string target = null, int amount = 0, int blocked = 0)
        {
            log.Insert(0, message);
            if (log.Count > LogLimit)
                log.RemoveAt(LogLimit);

            events.Insert(0, new MonsterBattleEvent(Round, kind, actor, target, amount, blocked, message));
            int oldestRound = Round - EventRoundLimit + 1;
            while (events[events.Count - 1].Round < oldestRound)
                events.RemoveAt(events.Count - 1);
        }
    }
}

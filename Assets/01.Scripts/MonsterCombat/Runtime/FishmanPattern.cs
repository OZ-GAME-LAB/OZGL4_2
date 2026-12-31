using System;
using System.Linq;
using Move = OZGL4.Monsters.EncounterSet.Move;
using Key = MonsterActionKey;
using Step = OZGL4.Monsters.MonsterActionResolver.Step;

namespace OZGL4.Monsters
{
    // 본 행동의 슬롯과 실제 공격자는 다를 수 있다. 예고도 같은 순회 함수를 복사한 위치로 읽는다.
    internal sealed class FishmanPattern
    {
        readonly MonsterTurnPlanner[] team;
        readonly MonsterCondition[] conditions;
        readonly Move[] moves;
        readonly int thrower;
        bool alone, attacked;
        int spiked = -1;
        internal bool Reacting { get; private set; }
        internal event Action<int> CounterStoneStarting;
        internal bool Stone(int i) => i == thrower;
        internal bool ShowStrikeValue(int i) => moves[i] == Move.Spear;
        internal bool Preparing(int i) => CanAct(i) && moves[i] is Move.Spear or Move.Drain;
        internal int Thorns(int i) => i == spiked && CanAct(i) ? team[i].Unit.FormationSlot.Thorns : 0;
        internal bool LastWasStone { get; private set; }
        // 가방이 연결된 플레이어 턴에서만 장비와 화상을 포함해 예측한다.
        internal Func<int, int> PlayerForecast;
        internal bool CancelOnAttack(int i) => !alone && moves[i] == Move.Spear;
        internal bool Acted(int slot)
        {
            if (Stone(slot))
            {
                var copy = position;
                while (Read(ref copy) is { } step)
                    if (step.Actor == team[slot]) return false;
                return true;
            }
            return position.owner > slot || position.owner == slot &&
                position.hits >= (moves[slot] == Move.Double ? 2 : 1);
        }

        internal FishmanPattern(MonsterTurnPlanner[] team, MonsterCondition[] conditions)
        {
            this.team = team;
            this.conditions = conditions;
            moves = new Move[team.Length];
            if (team.Any(s => s.Unit.FormationSlot == null))
                throw new ArgumentException("기존 전투와 멀록 편성을 혼합할 수 없습니다.");
            thrower = Array.FindIndex(team, s => s.Unit.FormationSlot.Cycle.Contains(Move.Stone));
        }

        int WoundedAlly(int actor)
        {
            int target = -1, loss = 0;
            for (int i = 0; i < team.Length; i++)
            {
                var unit = team[i].Unit;
                if (i == actor || unit.IsDead || unit.MaxHp - unit.CurrentHp <= loss) continue;
                target = i;
                loss = unit.MaxHp - unit.CurrentHp;
            }
            return target;
        }

        internal void Prepare(int round)
        {
            position = default;
            LastWasStone = attacked = false;
            alone = team.Count(s => !s.Unit.IsDead) == 1;
            spiked = -1;
            for (int i = 0; i < team.Length; i++)
            {
                var actor = team[i];
                if (actor.Unit.IsDead) continue;
                var slot = actor.Unit.FormationSlot;
                if (actor.TauntUntil >= round && slot.Cycle.Contains(Move.Spike)) spiked = i;
                // 한 라운드에 본 차례가 정확히 한 번이다. 차단, 그로기도 차례를 소모한다.
                var move = slot.Cycle[(slot.Offset + round - 1) % slot.Cycle.Length];
                if (alone && move is Move.Taunt or Move.Spike) move = Move.Hit;
                actor.HealTarget = move == Move.Heal6 ? WoundedAlly(i) : -1;
                if (move == Move.Heal6 && actor.HealTarget < 0) move = Move.Hit;
                moves[i] = move;
                var action = move switch
                {
                    Move.Drain => actor.Source.ByKey(Key.ManaBurn),
                    Move.Heal6 => actor.Source.ByKey(Key.Heal),
                    Move.Taunt or Move.Spike => actor.Source.ByKey(Key.Taunt),
                    _ => actor.Source.Attack
                };
                if (move == Move.Heal6) action.value = 6;
                action.displayName = move switch
                {
                    Move.Stone => "돌팔매", Move.Spear => "투창", Move.Spike => "가시 도발",
                    Move.Double => "작살", _ => action.displayName
                };
                actor.Plan(round, null, action);
            }
        }

        internal void DirectDamage(int slot, int damage)
        {
            if (moves[slot] == Move.Drain && damage > 0) team[slot].CancelCast();
        }

        bool CanAct(int i) => !team[i].Unit.IsDead && !conditions[i].SkipAction && !team[i].Interrupted;

        internal Step Resolve(int i)
        {
            if (!CanAct(i) || Stone(i)) return null;
            var actor = team[i];
            int target = actor.HealTarget;
            if (target >= 0 && (team[target].Unit.IsDead || team[target].Unit.CurrentHp == team[target].Unit.MaxHp))
                return null;
            return new Step(actor, actor.Intent, target, false);
        }

        internal string Hint(int i)
        {
            if (!CanAct(i)) return null;
            return moves[i] switch
            {
                Move.Stone => "돌 대기 " + StoneDamage(conditions[i]),
                Move.Double => "작살 " + conditions[i].Attack(team[i].Unit.AttackDamage) + "×2",
                Move.Spear => alone ? "투창 확정" : "투창 대기",
                Move.Spike => "가시 도발",
                Move.Heal6 when Resolve(i) == null => "회복 취소",
                _ => null
            };
        }

        internal string Detail(int i) => moves[i] switch
        {
            Move.Stone => "플레이어나 동료가 직접 공격할 때마다 돌 한 발. 처치하거나 그로기로 막을 수 있습니다.",
            Move.Double => thrower >= 0 && CanAct(thrower)
                ? "작살로 두 번 찌릅니다. 각 공격 뒤에 돌팔매가 반응합니다."
                : "작살로 두 번 찌릅니다.",
            Move.Spear => alone ? "혼자 시작한 턴에는 반드시 던집니다." : "적을 한 번이라도 직접 공격하면 취소됩니다.",
            Move.Spike => "다음 턴 도발 중 첫 직격에만 가시로 반격합니다.",
            Move.Heal6 => Resolve(i) == null ? "대상이 쓰러졌거나 이미 완전히 회복했습니다."
                : $"{team[i].HealTarget + 1}번 동료를 최대 6 회복합니다. 대상을 바꾸지 않습니다.",
            Move.Drain => "체력 피해를 주는 직격으로 물방울을 터뜨리면 마나 감소가 취소됩니다.",
            _ => null
        };

        int StoneDamage(MonsterCondition condition) => condition.Attack(team[thrower].Unit.AttackDamage);

        // 플레이어 무기 한 단계의 직격, 추가 피해, 그로기 처리가 모두 끝난 뒤 호출한다.
        internal void Respond(int slot, Func<int, bool> alive, Func<int, MonsterCondition> state,
            ref bool spent, Func<int, string, int, bool> damage, Action<int> beforeStone = null)
        {
            bool Ready(int i) => i >= 0 && alive(i) && !state(i).SkipAction;
            if (slot == spiked && !spent && Ready(slot))
            {
                spent = true;
                if (!damage(slot, "가시", Thorns(slot))) return;
            }
            if (!Ready(thrower)) return;
            int power = StoneDamage(state(thrower));
            beforeStone?.Invoke(power);
            damage(thrower, "돌팔매", power);
        }

        internal void PlayerStrike(int slot, Func<int, string, int, bool> damage)
        {
            if (Reacting) return;
            if (!attacked)
                for (int i = 0; i < team.Length; i++)
                    if (CancelOnAttack(i)) team[i].CancelCast();
            attacked = true;
            bool spent = false;
            Reacting = true;
            // 미리보기는 반응을 계산만 하고, 실제 공격에서만 투척 직전 상태를 알린다.
            try { Respond(slot, i => !team[i].Unit.IsDead, i => conditions[i], ref spent, damage, CounterStoneStarting); }
            finally
            {
                if (spent) spiked = -1;
                Reacting = false;
            }
        }

        struct Position
        {
            internal int owner, hits;
            internal bool stone;
        }
        Position position, reserved;

        Step Read(ref Position at, Func<int, bool> available = null)
        {
            while (at.owner < team.Length)
            {
                if (at.stone)
                {
                    at.stone = false;
                    if (thrower >= 0 && CanAct(thrower) && (available == null || available(thrower)))
                        return new Step(team[thrower], team[thrower].Intent, -1, false);
                }
                int i = at.owner;
                int count = moves[i] == Move.Double ? 2 : 1;
                if (at.hits < count && (available == null || available(i)) && Resolve(i) is { } action)
                {
                    at.hits++;
                    at.stone = action.Strike;
                    return action;
                }
                at.hits = 0;
                at.owner++;
            }
            return null;
        }

        internal Step Next(ref int cursor)
        {
            // 표적 조회나 애니메이션 대기 중에는 아직 맞지 않은 피해까지 예측한다.
            reserved = position;
            var step = Read(ref reserved);
            cursor = reserved.owner;
            return step;
        }

        internal bool Confirm(int actual)
        {
            position = reserved;
            LastWasStone = Stone(actual);
            if (LastWasStone) return CanAct(actual);
            if (Resolve(actual) != null) return true;
            position.stone = false;
            return false;
        }

        // 실제 순서와 같은 순회로 무기 사용 후의 생존, 그로기와 시전 차단을 반영한다.
        internal void Project(Func<int, bool> available, Action<int, Step> visit)
        {
            var copy = position;
            while (Read(ref copy, available) is { } step)
                visit(Array.IndexOf(team, step.Actor), step);
        }

        internal int Forecast(int requested, Func<int, Step, int> power)
        {
            int sum = 0;
            Project(null, (i, step) =>
            {
                if (step.Strike && (requested < 0 || requested == i)) sum += power(i, step);
            });
            return sum;
        }
    }
}

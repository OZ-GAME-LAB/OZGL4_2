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
        int spiked = -1, points;
        // 첫 기회는 등장할 때 이미 있다. 쓴 기회는 짝수 적 턴에 각자 행동을 마치면서 다시 준비한다.
        readonly bool[] prepared;
        int round;
        internal enum Contact { Hit, Dodged, Retreat, Parried }
        internal event Action<int> Dodged;
        internal bool ReturningStone { get; private set; }

        internal bool Elite(int i) => i >= 0 && i < team.Length && team[i].Unit.IsElite;
        internal bool Parrying { get; private set; }
        internal bool ShieldBearer(int i) => Elite(i) && moves[i] == Move.Double;
        internal bool CanDodge(int i) => Stone(i) && i >= 0 && prepared[i] && CanAct(i);
        internal bool CanParry(int i) => ShieldBearer(i) && prepared[i] && CanAct(i);
        internal int CounterPower(int i) => conditions[i].Attack(team[i].Unit.AttackDamage);
        internal Contact Intercept(int i, bool melee) =>
            CanDodge(i) ? (melee ? Contact.Retreat : Contact.Dodged) :
            melee && CanParry(i) ? Contact.Parried : Contact.Hit;

        bool UsesStance(int i) => (Stone(i) && Elite(i)) || ShieldBearer(i);
        internal bool WillPrepare(int i) =>
            (round & 1) == 0 && UsesStance(i) && !prepared[i] && CanAct(i);
        internal string StanceName(int i) => Stone(i) ? "회피 준비" : "방패 반격 준비";
        internal void CastStance(int i) => prepared[i] = true;
        internal int Points(int i) => i == spiked && CanAct(i) ? points : 0;
        internal int Hits(int i) => moves[i] == Move.Double ? 2 : 1;

        // 턴 시작 이후 처치된 동료는 제외한다. 기절한 동료는 살아 있다.
        int LivingAllies(int slot, Func<int, bool> alive)
        {
            int count = 0;
            for (int j = 0; j < team.Length; j++)
                if (j != slot && (alive?.Invoke(j) ?? !team[j].Unit.IsDead)) count++;
            return count;
        }

        internal bool Supporting(int slot, Func<int, bool> alive = null) =>
            slot >= 0 && Stone(slot) && LivingAllies(slot, alive) > 0;

        internal bool Reacting { get; private set; }
        internal bool ReflectingThorns { get; private set; }
        internal event Action<int> CounterStoneStarting;
        internal event Action<int> CounterSpearStarting;
        internal bool Stone(int i) => i == thrower;
        // 명패는 이번에 정해진 행동을 읽는다. 순환 순서나 다음 표적을 다시 계산하지 않는다.
        internal Move Planned(int i) => moves[i];
        internal bool Puffer(int i) => team[i].Unit.FormationSlot.Cycle.Contains(Move.Spike);
        internal bool WaitingForAlly(int i) => team[i].HealTarget < 0;
        internal bool WithSupport => Supporting(thrower) && CanAct(thrower);
        internal int StoneHit(int i) => Stone(i) ? StoneDamage(conditions[i]) : 0;
        internal int SpikePower(int i) => team[i].Unit.FormationSlot.Thorns;
        internal bool ShowStrikeValue(int i) => moves[i] == Move.Spear;
        internal bool Preparing(int i) => CanAct(i) && moves[i] is Move.Spear or Move.Drain;
        internal int Thorns(int i) => Points(i) > 0 ? SpikePower(i) : 0;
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
                position.hits >= Hits(slot) && !WillPrepare(slot);
        }

        internal FishmanPattern(MonsterTurnPlanner[] team, MonsterCondition[] conditions)
        {
            this.team = team;
            this.conditions = conditions;
            moves = new Move[team.Length];
            prepared = new bool[team.Length];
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
            points = 0;
            this.round = round;
            if (round == 1) Array.Clear(prepared, 0, prepared.Length);
            for (int i = 0; i < team.Length; i++)
            {
                var actor = team[i];
                if (actor.Unit.IsDead) continue;
                var slot = actor.Unit.FormationSlot;
                if (actor.TauntUntil >= round && slot.Cycle.Contains(Move.Spike))
                {
                    spiked = i;
                    points = Elite(i) ? 2 : 1;
                }
                // 한 라운드에 본 차례가 정확히 한 번이다. 차단, 그로기도 차례를 소모한다.
                var move = slot.Cycle[(slot.Offset + round - 1) % slot.Cycle.Length];
                if (alone && move is Move.Taunt or Move.Spike) move = Move.Hit;
                actor.HealTarget = move == Move.Heal6 ? WoundedAlly(i) : -1;
                // 주술사의 빈 턴에도 회복 의도를 유지한다. 기본 공격과 돌팔매 연계가 생기지 않는다.
                moves[i] = move;
                if (round == 1 && UsesStance(i) && !conditions[i].SkipAction) CastStance(i);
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
                    Move.Double => "연속 찌르기", _ => action.displayName
                };
                actor.Plan(round, null, action);
            }
        }

        internal void DirectDamage(int slot, int damage)
        {
            if (moves[slot] == Move.Drain && damage > 0) team[slot].CancelCast();
        }

        bool CanAct(int i) => !team[i].Unit.IsDead && !conditions[i].SkipAction && !team[i].Interrupted;

        internal Step Resolve(int i, Func<int, bool> alive = null)
        {
            if (!CanAct(i) || Supporting(i, alive)) return null;
            var actor = team[i];
            int target = actor.HealTarget;
            if (moves[i] == Move.Heal6 && target < 0) return null;
            if (target >= 0 && (team[target].Unit.IsDead || team[target].Unit.CurrentHp == team[target].Unit.MaxHp))
                return null;
            return new Step(actor, actor.Intent, target, false);
        }

        internal string Hint(int i)
        {
            if (!CanAct(i)) return null;
            return moves[i] switch
            {
                Move.Stone when CanDodge(i) => "회피 · 돌팔매 " + StoneHit(i),
                Move.Stone => "돌팔매 " + StoneHit(i),
                Move.Double => "찌르기 " + conditions[i].Attack(team[i].Unit.AttackDamage) + "×" + Hits(i),
                Move.Spear => alone ? "투창 확정" : "투창 대기",
                Move.Spike => "가시 도발",
                Move.Heal6 when WaitingForAlly(i) => "회복 대기",
                Move.Heal6 when Resolve(i) == null => "회복 취소",
                _ => null
            };
        }

        internal string Detail(int i) => moves[i] switch
        {
            Move.Stone when !Supporting(i) => CanDodge(i)
                ? "자기 차례에 돌을 한 발 던집니다. 근접 공격을 피하면 별도로 반격합니다."
                : "혼자 남아 지원 공격 대신 자기 차례에 돌을 한 발 던집니다.",
            Move.Stone when Elite(i) => CanDodge(i)
                ? "다른 멀록이 공격할 때마다 돌을 한 발 던집니다. 다음 직격을 피합니다. 근접 연타를 끊고 모험가가 돌아갈 때 한 발로 반격합니다."
                : "다른 멀록이 공격할 때마다 돌을 한 발 던집니다. 두 턴마다 회피를 준비합니다.",
            Move.Spike when Elite(i) => "다음 턴에 도발합니다. 직격을 버틸 때마다 한 번씩, 최대 두 번 반격합니다.",
            Move.Stone => "다른 멀록이 공격할 때마다 돌을 한 발 던집니다. 돌팔매 멀록을 그로기 상태로 만들면 멈춥니다.",
            Move.Double when CanParry(i) => $"첫 근접 공격을 쳐내고 창으로 한 번 반격합니다. 피해 {CounterPower(i)}. 원거리와 마법은 막지 못합니다.",
            Move.Double => WithSupport
                ? "창으로 두 번 찌릅니다. 각 공격 뒤에 돌팔매가 반응합니다."
                : "창으로 두 번 찌릅니다.",
            Move.Spear => alone ? "혼자 시작한 턴에는 반드시 던집니다." : "적을 한 번이라도 직접 공격하면 취소됩니다.",
            Move.Spike => "다음 턴 도발 중 첫 직격에만 가시로 반격합니다.",
            Move.Heal6 when team[i].HealTarget < 0 => "다친 동료가 없어 이번 턴은 쉽니다.",
            Move.Heal6 => Resolve(i) == null ? "대상이 쓰러졌거나 이미 완전히 회복했습니다."
                : $"{team[i].HealTarget + 1}번 동료를 최대 6 회복합니다. 대상을 바꾸지 않습니다.",
            Move.Drain => "체력 피해를 주는 직격으로 물방울을 터뜨리면 마나 감소가 취소됩니다.",
            _ => null
        };

        int StoneDamage(MonsterCondition condition) => condition.Attack(team[thrower].Unit.AttackDamage);

        // 플레이어 무기 한 단계의 직격, 추가 피해, 그로기 처리가 모두 끝난 뒤 호출한다.
        internal void Respond(int slot, Func<int, bool> alive, Func<int, MonsterCondition> state,
            ref int spent, Func<int, string, int, bool> damage, Contact contact, Action<int> beforeCounter = null)
        {
            bool Ready(int i) => i >= 0 && alive(i) && !state(i).SkipAction;
            // 원거리 공격을 피하면 반격하지 않는다.
            if (contact == Contact.Dodged) return;
            if (contact == Contact.Parried)
            {
                if (!ShieldBearer(slot) || !Ready(slot)) return;
                int thrust = state(slot).Attack(team[slot].Unit.AttackDamage);
                beforeCounter?.Invoke(thrust);
                damage(slot, "창 반격", thrust);
                return;
            }
            if (slot == spiked && spent < points && Ready(slot))
            {
                spent++;
                if (!damage(slot, "가시", Thorns(slot))) return;
            }
            // 반격은 지원 사격을 부르지 않는다. 날쌘 돌팔매는 근접을 피했을 때만 한 발을 던진다.
            if (contact != Contact.Retreat || slot != thrower || !Elite(thrower) || !Ready(thrower)) return;
            int power = StoneDamage(state(thrower));
            beforeCounter?.Invoke(power);
            damage(thrower, "돌팔매", power);
        }

        internal void PlayerStrike(int slot, Contact contact, Func<int, string, int, bool> damage)
        {
            if (Reacting) return;
            if (contact != Contact.Hit && Intercept(slot, contact != Contact.Dodged) != contact) return;
            if (!attacked)
                for (int i = 0; i < team.Length; i++)
                    if (CancelOnAttack(i)) team[i].CancelCast();
            attacked = true;
            int spent = 0;
            Reacting = true;
            // 미리보기는 반응을 계산만 하고, 실제 공격에서만 투척 직전 상태를 알린다.
            bool Apply(int source, string name, int amount)
            {
                if (source != spiked)
                    return damage(source, name, amount);
                // 가시 피해를 처리하는 동안에만 전용 피격음을 쓴다.
                ReflectingThorns = true;
                try { return damage(source, name, amount); }
                finally { ReflectingThorns = false; }
            }
            try
            {
                if (contact != Contact.Hit)
                {
                    prepared[slot] = false;
                    Parrying = contact == Contact.Parried;
                    ReturningStone = contact == Contact.Retreat;
                    if (!Parrying) Dodged?.Invoke(slot);
                }
                Respond(slot, i => !team[i].Unit.IsDead, i => conditions[i], ref spent, Apply, contact,
                    Parrying ? CounterSpearStarting : CounterStoneStarting);
            }
            finally
            {
                points -= spent;
                ReturningStone = Parrying = false;
                Reacting = false;
            }
        }

        struct Position
        {
            internal int owner, hits;
            internal bool stone, stance;
        }
        Position position, reserved;

        Step Read(ref Position at, Func<int, bool> available = null, Func<int, bool> alive = null)
        {
            at.stance = false;
            while (at.owner < team.Length)
            {
                if (at.stone)
                {
                    at.stone = false;
                    if (Supporting(thrower, alive) && CanAct(thrower) && (available == null || available(thrower)))
                        return new Step(team[thrower], team[thrower].Intent, -1, false);
                }
                int i = at.owner;
                int count = Hits(i);
                if (at.hits < count && (available == null || available(i)) && Resolve(i, alive) is { } action)
                {
                    at.hits++;
                    at.stone = action.Strike && !Stone(i);
                    return action;
                }
                // 이 멀록의 연타와 마지막 지원 투척까지 끝났다. 다음 슬롯으로 넘어가기 전에
                // 자기 준비를 한 번만 내보낸다. 지원으로 던진 돌은 돌팔매 본인의 차례가 아니다.
                at.hits = 0;
                at.owner++;
                if (!WillPrepare(i) || (available != null && !available(i))) continue;
                at.stance = true;
                var cast = team[i].Source.Attack;
                cast.key = Key.SelfBuff;
                cast.displayName = StanceName(i);
                cast.value = 1;
                return new Step(team[i], cast, -1, false);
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
            if (position.stance)
            {
                LastWasStone = false;
                return WillPrepare(actual);
            }
            // 지원 투척만 동료의 슬롯을 쓴다. 혼자 던지는 한 발은 일반 방어와 반사 판정을 거친다.
            LastWasStone = Stone(actual) && position.owner != actual;
            if (LastWasStone) return CanAct(actual);
            if (Resolve(actual) != null) return true;
            position.stone = false;
            return false;
        }

        // 실제 순서와 같은 순회로 무기 사용 후의 생존, 그로기와 시전 차단을 반영한다.
        internal void Project(Func<int, bool> available, Action<int, Step> visit, Func<int, bool> alive = null)
        {
            var copy = position;
            while (Read(ref copy, available, alive) is { } step)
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

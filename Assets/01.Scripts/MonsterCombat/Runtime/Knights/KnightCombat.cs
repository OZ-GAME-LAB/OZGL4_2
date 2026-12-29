using System;
using System.Linq;
using Key = MonsterActionKey;

namespace OZGL4.Monsters.Knights
{
    public sealed partial class KnightBattle
    {
        // 전투 화면에서는 공용 플레이어가 유일한 피해 계산자다. 예측 사본에는 호스트가 없다.
        internal KnightCombat Host;
        internal KnightSlot State(int index) => s.Slots[index];
        internal int Count => s.Slots.Length;
        internal int Cursor => s.Cursor;
        internal int Health => s.Hp;
        internal int Block => s.Block;
        internal int Wallet => s.Gold;
        internal int ManaLoss => s.Reserved;
        internal void Observe(int hp, int block, int mana, int max, int gold, bool guarded)
        {
            s.Hp = hp;
            s.Block = block;
            s.MaxMana = max;
            s.Mana = mana;
            s.Gold = gold;
            s.Guarded = guarded;
        }

        void ApplyStrike(EnemyStep step, out int blocked, out int taken)
        {
            int before = s.Hp, shield = s.Block;
            if (Host != null) Host.Receive(step);
            else
            {
                int power = ProjectedPower?.Invoke(step) ?? step.Power;
                s.Block = Math.Max(0, shield - power);
                s.Hp = Math.Max(0, before - Math.Max(0, power - shield));
            }
            blocked = Math.Max(0, shield - s.Block);
            taken = Math.Max(0, before - s.Hp);
        }

        internal Func<EnemyStep,int> ProjectedPower;
        internal int Redirect(int slot) => CanTarget(slot) ? ResolveTarget(Select(slot)) : -1;

        internal void MatchGauge(int slot, MonsterCondition c)
        {
            var body = State(slot);
            if (body.Body && c.Stagger > body.Gauge) Stagger(slot, c.Stagger - body.Gauge);
        }

        internal static bool Attacks(EnemyStep step) => step != null && step.Cancel.Length == 0 &&
            step.Move is Move.Hit or Move.Order or Move.Double or Move.Cleave;
    }

    // 가방과 기사 규칙 사이의 전투 단위 연결. 새 전투마다 새로 만든다.
    internal sealed class KnightCombat : IDisposable
    {
        readonly MonsterTurnPlanner[] team;
        readonly MonsterCondition[] conditions;
        readonly PlayerStatus player;
        readonly RunGold gold;
        int receipt;
        bool guarded;
        internal readonly KnightBattle Fight;
        internal Func<int,int> Forecast;
        internal KnightPlayback Playback;
        internal Action<Action> Contact;
        internal bool Busy => Playback?.Playing == true;
        internal bool IsSoul(int i) => i >= 0 && i < team.Length && Fight.State(i).Form == Form.Soul;
        internal bool Visible(int i) => Fight.State(i).Form != Form.Out;
        internal int Actual(int i) => Fight.Redirect(i);

        internal KnightCombat(MonsterTurnPlanner[] team, MonsterCondition[] conditions, PlayerStatus player, IPartyGold wallet)
        {
            this.team = team;
            this.conditions = conditions;
            this.player = player;
            gold = wallet as RunGold ?? throw new ArgumentException("기사 전투 지갑 누락");
            Fight = team[0].Unit.KnightFight;
            if (Fight == null || team.Length != Fight.Count || Fight.Host != null ||
                team.Where((p,i) => p.Unit.KnightFight != Fight || p.Source.Record.id != Fight.State(i).Id ||
                    p.Unit.CurrentHp != Fight.State(i).Hp || p.Unit.FormationSlot != null).Any())
                throw new ArgumentException("기사 전투 혼합 또는 중복");
            Fight.Host = this;
        }

        internal void Observe()
        {
            if (Fight.Phase is Phase.Player or Phase.Enemy)
                Fight.Observe(player.CurrentHp, player.CurrentBlock, player.CurrentMp, player.MaxMp, gold.Gold, guarded);
        }

        internal void Receive(EnemyStep step)
        {
            player.TakeDamage(conditions[step.Actor].Attack(step.Power));
            Observe();
        }

        internal void SyncGauge()
        {
            for (int i = 0; i < team.Length; ++i) Fight.MatchGauge(i, conditions[i]);
        }

        internal void SetGuard(bool value) => guarded = value;

        internal void Begin(bool guard)
        {
            guarded = guard;
            Observe();
            SyncGauge();
            if (!Fight.BeginEnemy()) throw new InvalidOperationException("중복 기사 턴");
        }

        internal int Direct(Target selected, int power, bool followUp)
        {
            int slot = Fight.ResolveTarget(selected, followUp);
            if (slot < 0) return 0;
            int hp = Fight.State(slot).Hp;
            Observe();
            // 가방에서 이미 비용을 지불했다.
            if (!Fight.Strike(selected, Fight.NextInput, power, followUp:followUp))
                throw new InvalidOperationException("기사 타격 요청 만료");
            Flush();
            return hp - Fight.State(slot).Hp;
        }

        internal int Extra(int slot, int amount, Origin source)
        {
            int before = Fight.State(slot).Hp;
            if (Fight.Indirect(slot, amount, source)) Flush();
            return before - Fight.State(slot).Hp;
        }

        internal bool Impact(EnemyStep step)
        {
            if (!Fight.Impact(step)) return false;
            Flush();
            return true;
        }

        internal int Finish()
        {
            int drain = Fight.ManaLoss;
            if (!Fight.FinishEnemy()) throw new InvalidOperationException("기사 행동 미완료");
            guarded = false;
            Flush();
            return drain;
        }

        void Flush()
        {
            var events = Fight.Events;
            while (receipt < events.Count)
            {
                var e = events[receipt++];
                if (e.Number != receipt) throw new InvalidOperationException("기사 이벤트 순서 오류");
                int slot = e.Actual;
                var unit = slot >= 0 ? team[slot].Unit : null;
                switch (e.Kind)
                {
                    case Signal.Hit:
                        unit.TakeDamage(e.Amount);
                        break;
                    case Signal.Healing:
                        unit.Health.Heal(e.Amount);
                        break;
                    case Signal.Theft:
                        if (gold.WithdrawUpTo(e.Amount) != e.Amount) throw new InvalidOperationException("골드 불일치");
                        break;
                    case Signal.RecoveredGold:
                        gold.Deposit(e.Amount);
                        break;
                    case Signal.Death:
                        conditions[slot] = new MonsterCondition();
                        break;
                    case Signal.Revived:
                        unit.Health.Reassemble(e.Amount);
                        break;
                }
                Playback?.OnEvent(e, Contact);
            }
        }

        internal string Hint(int i)
        {
            var n = Fight.State(i);
            if (n.Form == Form.Soul) return $"영혼 {n.Remaining}턴";
            var step = Fight.Intent(i);
            if (step == null) return "";
            return Caption(step);
        }

        string Caption(EnemyStep step)
        {
            if (step.Cancel.Length != 0) return step.Cancel;
            var n = Fight.State(step.Owner);
            int i = step.Owner;
            int value = conditions[step.Actor].Attack(step.Power);
            return step.Move switch {
                Move.Order => $"{step.Actor+1}번 지휘 {value}", Move.Cover => $"{step.Aim+1}번 보호",
                Move.Heal10 => $"{step.Aim+1}번 회복 {step.Power}", Move.Double => $"쾌검 {value}×2",
                Move.Drain => "마나 흡수 1", Move.Raise => $"강공격 준비 {conditions[i].Attack(n.Attack*2)}",
                Move.Cleave => $"강공격 {value}", Move.Steal => $"골드 탈취 {step.Power}",
                Move.Taunt => "도발", _ => $"공격 {value}"
            };
        }

        internal MonsterActionResolver.Step Describe(EnemyStep step)
        {
            if (step == null) return null;
            int slot = step.Actor < 0 ? step.Owner : step.Actor;
            var actor = team[slot];
            var action = actor.Source.Attack;
            action.key = KnightRows.ActionKey(step.Move) ?? (step.Move == Move.Order ? Key.Attack : Key.Defend);
            if (step.Cancel.Length != 0) action.key = Key.Defend;
            action.displayName = Caption(step);
            action.value = step.Power;
            return new MonsterActionResolver.Step(actor, action, step.Aim, false);
        }

        public void Dispose()
        {
            Fight.Host = null;
            Fight.Abandon();
            Contact = null;
            Playback?.Dispose();
            Playback = null;
        }
    }
}

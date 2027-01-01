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
            // 가방의 이번 타격에 기절 동작을 연결한다. 예측 사본에는 Host가 없다.
            if (body.Body && c.Stagger > body.Gauge && Stagger(slot, c.Stagger - body.Gauge))
                Host?.Flush();
        }

        internal static bool Attacks(EnemyStep step) => step != null && step.Cancel.Length == 0 &&
            step.Move is Move.Hit or Move.Double or Move.Triple or Move.Bash or Move.Raise or Move.Cleave;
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
        internal event Action<int,int,int> HealthPresented;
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
            Flush();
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

        internal void Flush()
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
                        // 적 차례의 화상은 장비의 명중을 기다리지 않는다. 직격과 반격은 기존 표시 순서를 따른다.
                        if (e.Source == Origin.Burn && e.Amount > 0 && Contact == null)
                            HealthPresented?.Invoke(slot, unit.CurrentHp, 0);
                        break;
                    case Signal.Healing:
                        unit.Health.Heal(e.Amount);
                        if (e.Amount > 0) HealthPresented?.Invoke(slot, unit.CurrentHp, e.Amount);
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

        // 부활 판정은 턴 경계에서 끝낸다. 명패만 무기가 손에 돌아오는 순간에 맞춘다.
        internal void PresentReassembly(int i)
        {
            var n=Fight.State(i);
            if (n.Rising && n.Body) HealthPresented?.Invoke(i,n.Hp,0);
        }

        internal (string Title,string Value) Tell(int i)
        {
            var n=Fight.State(i);
            if (n.Form==Form.Soul) return ("턴 끝 부활",$"{n.ReturnHp}");
            if (n.Rising) return ("부활","");
            return Fight.Intent(i) is { } step ? Words(step) : ("","");
        }

        internal string Hint(int i) => Label(Tell(i));

        // 약화와 직격 감소는 최종 공격력에 적용된다. 표시한 숫자를 다시 반으로 나누지 않는다.
        internal int CutPower(int i) => conditions[i].Attack(Fight.State(i).Attack);
        static string Label((string Title,string Value) cue) =>
            cue.Value.Length==0 ? cue.Title : cue.Title+" "+cue.Value;

        (string,string) Words(EnemyStep step)
        {
            var n = Fight.State(step.Owner);
            // 이미 막은 뒤에 동료가 쓰러져도 첫 직격을 막은 사실은 그대로 표시한다.
            if (step.Move == Move.Cover && n.Body && n.Spent && !n.Stunned)
                return ("엄호 소진","");
            if (step.Cancel.Length!=0) return (step.Cancel,"");
            var filter = conditions[step.Actor];
            int value = filter.Attack(step.Power);
            return step.Move switch {
                Move.Cover => ($"{step.Aim+1}번 엄호",""),
                Move.Heal10 => ($"{step.Aim+1}번 회복", $"+{step.Power}"),
                Move.Double => ("연속 베기",$"{value}×{n.Blows}"),
                Move.Triple => ("연속 공격",$"{value}×{n.Blows}"),
                Move.Bash => ("방패 연격",$"{filter.Attack((n.Attack+1)/2)}+{filter.Attack(n.Attack)}"),
                Move.Raise => ("올려베기",value.ToString()),
                Move.Cleave when n.Charged => (n.Id==52106 ? "흡마 강타" : "내려베기",value.ToString()),
                Move.Cleave => ("약한 베기",value.ToString()),
                _ => (Fight.Room.Members[step.Actor].Arm switch {
                    Weapon.Staff => "혼불탄", Weapon.Spear => "찌르기", _ => "베기"
                },value.ToString())
            };
        }

        internal MonsterActionResolver.Step Describe(EnemyStep step)
        {
            if (step == null) return null;
            int slot = step.Actor < 0 ? step.Owner : step.Actor;
            var actor = team[slot];
            var action = actor.Source.Attack;
            action.key = KnightRows.ActionKey(step.Move) ?? Key.Defend;
            if (step.Move == Move.Cleave && !Fight.State(slot).Charged) action.key = Key.Attack;
            if (step.Cancel.Length != 0) action.key = Key.Defend;
            action.displayName = Label(Words(step));
            action.value = step.Power;
            return new MonsterActionResolver.Step(actor, action, step.Aim, false);
        }

        public void Dispose()
        {
            Fight.Host = null;
            HealthPresented = null;
            Fight.Abandon();
            Contact = null;
            Playback?.Dispose();
            Playback = null;
        }
    }
}

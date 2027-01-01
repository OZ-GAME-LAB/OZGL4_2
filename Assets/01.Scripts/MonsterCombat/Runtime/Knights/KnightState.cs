using System;
using System.Collections.Generic;
using System.Linq;

namespace OZGL4.Monsters.Knights
{
    public enum Form { Body, Soul, Out }
    public enum Phase { Player, Enemy, Won, Lost, Abandoned }
    public enum Origin { Direct, FollowUp, Splash, Burn, Reflect }
    public enum Signal
    {
        Strike, Hit, BlockedFor, OrbBroken, Missed, Death, Credit, Soul, Removed, Revived,
        RecoveredGold, Stagger, Healing, Charge, Theft, ManaLoss, Taunted, Refill, Victory, Defeat, Burn, Blessing
    }

    // 예전 전투 기록과 플래그 값을 공유한다. 모든 모드에서 쓰러진 턴에 영혼을 직접 선택할 수 있다.
    [Flags]
    public enum Rules { Text = 0, AllowSameRoundManualSoul = 1, SoloCoverSoul = 2, Web = 3 }

    [Serializable]
    public sealed class KnightSlot
    {
        public int Id, MaxHp, Hp, Attack, Position, Generation, Fell, Remaining, Held, Gauge;
        public int Aim = -1, AimGeneration = -1, TauntUntil;
        public bool Returned, Credited, Fresh, Charged, Spent, Stunned, Exposed, Follow, Rising;
        public int Blows => Intent == Move.Triple ? 3 : Intent is Move.Double or Move.Bash ? 2 : 1;
        public Move Intent;
        public Form Form;
        public string Cancel = "";
        // 체력은 정수만 표시하므로 최대 체력의 20%를 올림한다.
        public int ReturnHp => (int)((MaxHp + 4L) / 5);
        public bool Body => Form == Form.Body;
        public KnightSlot Copy() => (KnightSlot)MemberwiseClone();
    }

    // Plain fields allow both Unity JsonUtility and the standalone test runner to round-trip the same snapshot.
    [Serializable]
    public sealed class KnightSave
    {
        public int Version = 2, Key, Round = 1, Hp, Mana, MaxMana, Block, Gold, Reserved, Cursor, Swing;
        public int EventId, LastInput;
        public bool Guarded;
        public Rules Rules;
        public Phase Phase;
        public KnightSlot[] Slots;
        public KnightSave Copy()
        {
            var copy = (KnightSave)MemberwiseClone();
            copy.Slots = Slots.Select(n => n.Copy()).ToArray();
            return copy;
        }
    }

    public readonly struct Target
    {
        public readonly int Slot, Generation, Round;
        internal readonly object Battle;
        internal Target(object battle, int slot, int version, int round)
        { Battle = battle; Slot = slot; Generation = version; Round = round; }
    }

    public readonly struct Receipt
    {
        public readonly int Number, Round, Owner, Actor, Requested, Actual, Amount, Blocked, Generation;
        public readonly Signal Kind;
        public readonly Origin? Source;
        public readonly string Reason;
        internal Receipt(int id, int round, Signal kind, int owner, int actor, int asked, int actual,
            int amount, int blocked, int generation, Origin? source, string why)
        {
            Number = id; Round = round; Kind = kind; Owner = owner; Actor = actor;
            Requested = asked; Actual = actual; Amount = amount; Blocked = blocked;
            Generation = generation; Source = source; Reason = why;
        }
    }

    public sealed class EnemyStep
    {
        public readonly int Owner, Actor, Aim, Swing, Power;
        public readonly Move Move;
        public readonly string Cancel;
        internal EnemyStep(int owner, int actor, int aim, int swing, Move move, int power, string cancel)
        {
            Owner = owner; Actor = actor; Aim = aim; Swing = swing; Move = move;
            Power = power; Cancel = cancel;
        }
    }

    public sealed partial class KnightBattle
    {
        readonly KnightSave s;
        readonly object identity = new object();
        readonly List<Receipt> history = new List<Receipt>();
        EnemyStep pending;
        public KnightRoom Room { get; }
        public Phase Phase => s.Phase;
        public int Round => s.Round;
        public int NextInput => s.LastInput + 1;
        public int Kills => s.Slots.Count(n => n.Credited);
        public KnightSlot Slot(int slot) => s.Slots[slot].Copy();
        public KnightSave Save() => s.Copy();
        public IReadOnlyList<Receipt> Events => history.AsReadOnly();
        public KnightBattle Fork() => new KnightBattle(s.Copy());

        public KnightBattle(int key, Rules rules, int playerHp = 100, int maxMana = 3, int gold = 20,
            int[] initialHp = null, float enemyScale = 1f)
        {
            Room = KnightRoster.Room(key);
            if (playerHp < 1 || maxMana < 0 || gold < 0 || (rules & ~Rules.Web) != 0 ||
                float.IsNaN(enemyScale) || float.IsInfinity(enemyScale) || enemyScale < 1 ||
                initialHp != null && initialHp.Length != Room.Members.Count) throw new ArgumentException("잘못된 초기 상태");
            s = new KnightSave { Key=key, Rules=rules, Hp=playerHp, MaxMana=maxMana, Mana=maxMana, Gold=gold,
                Slots=new KnightSlot[Room.Members.Count] };
            // RunMode.ForEncounter uses the same float product and nearest-even rounding. Scale only raw rows.
            int Scale(int raw) => checked((int)Math.Round(raw * enemyScale, MidpointRounding.ToEven));
            for (int i=0; i<s.Slots.Length; i++)
            {
                var spec = Room.Members[i];
                int max=Scale(spec.Hp), hp=initialHp?[i] ?? max;
                if (hp < 1 || hp > max) throw new ArgumentOutOfRangeException(nameof(initialHp));
                s.Slots[i] = new KnightSlot { Id=spec.Id, MaxHp=max, Hp=hp, Attack=Scale(spec.Attack), Position=Room.Offsets[i] };
            }
            Prepare();
        }

        KnightBattle(KnightSave copy) { s=copy; Room=KnightRoster.Room(copy.Key); }
        public static KnightBattle Restore(KnightSave source)
        {
            if (source?.Slots == null || source.Slots.Any(n=>n==null)) throw new ArgumentException("슬롯 누락");
            var battle=new KnightBattle(source.Copy());
            // 이전 기록에는 마법기사가 영혼을 회복하도록 예약한 행동이 있을 수 있다.
            if(battle.s.Version==1)
            {
                foreach(var n in battle.s.Slots)
                {
                    if(n.Body && n.Intent==Move.Heal10 && n.Cancel=="" && battle.Valid(n.Aim) &&
                       battle.s.Slots[n.Aim].Form==Form.Soul) n.Cancel="대상 소멸";
                    if(n.Form==Form.Soul && n.Remaining==2) n.Remaining=1;
                }
                battle.s.Version=2;
            }
            battle.Validate();
            return battle;
        }

        public void Validate()
        {
            void Require(bool valid) { if (!valid) throw new ArgumentException("기사 상태 불일치 " + Room.Code); }
            Require(s.Version==2 && s.Round>0 && s.Hp>=0 && s.Block>=0 && s.Gold>=0 && s.Mana>=0 &&
                s.Mana<=s.MaxMana && s.Slots.Length==Room.Members.Count && (s.Rules & ~Rules.Web)==0 &&
                Enum.IsDefined(typeof(Phase),s.Phase) && s.LastInput>=0 && s.EventId>=0 && s.Reserved>=0);
            Require(s.Cursor>=0 && s.Cursor<=s.Slots.Length && s.Swing>=0 && s.Swing<=2);
            Require(s.Phase==Phase.Enemy || s.Cursor==0 && s.Swing==0 && s.Reserved==0);
            Require(s.Swing==0 || s.Cursor<s.Slots.Length && s.Swing<s.Slots[s.Cursor].Blows);
            if (s.Phase!=Phase.Abandoned) {
                Require((s.Hp==0)==(s.Phase==Phase.Lost));
                Require((s.Phase==Phase.Won)==!s.Slots.Any(n=>n.Body));
            }
            for (int i=0; i<s.Slots.Length; i++)
            {
                var n=s.Slots[i]; var def=Room.Members[i];
                Require(n.Id==def.Id && n.Hp>=0 && n.MaxHp>0 && n.Attack>0 && n.Hp<=n.MaxHp &&
                    n.Position>=0 && n.Position<def.Cycle.Count && n.Gauge>=0 && n.Gauge<=10 &&
                    n.Generation>=0 && n.Held>=0 && n.Cancel!=null && Enum.IsDefined(typeof(Form),n.Form) &&
                    (n.Intent==Move.Hit || def.Cycle.Contains(n.Intent) ||
                        def.Id==52104 && n.Intent==Move.Bash || def.Id==52105 && n.Intent==Move.Triple));
                Require(n.Body==(n.Hp>0) && (n.Form==Form.Soul)==(n.Remaining>0) && n.Remaining>=0 && n.Remaining<=2);
                Require(n.Body || n.Credited || s.Phase==Phase.Abandoned);
                Require(n.Form!=Form.Soul || !n.Returned && n.Fell>0 && n.Fell<=s.Round);
                Require(!n.Returned || n.Credited);
                Require(n.Aim>=-1 && n.Aim<s.Slots.Length && n.Aim!=i);
                if (n.Body && (s.Phase==Phase.Player || s.Phase==Phase.Enemy))
                {
                    bool aimed=n.Intent==Move.Cover || n.Intent==Move.Heal10;
                    Require(aimed==(n.Aim>=0));
                    if(aimed && n.Cancel.Length==0) {
                        var target=s.Slots[n.Aim];
                        Require(target.Generation==n.AimGeneration &&
                            (target.Body || n.Intent==Move.Cover && target.Form==Form.Soul));
                    }
                }
                Require(!n.Fresh || n.Returned && n.Body && n.Intent==Move.Hit);
                Require(!n.Stunned || n.Exposed);
                Require(!n.Charged || n.Body && def.Arm==Weapon.Greatsword);
                Require(!n.Rising || n.Fresh && s.Phase==Phase.Enemy);
                Require(!n.Follow || n.Body && def.Id is 52104 or 52105);
            }
        }

        void Log(Signal kind, int actor=-1, int actual=-1, int amount=0, int blocked=0, int asked=-1,
            int owner=-1, Origin? source=null, string reason="")
        {
            history.Add(new Receipt(++s.EventId,s.Round,kind,owner,actor,asked,actual,amount,blocked,
                actual<0 ? -1 : s.Slots[actual].Generation,source,reason));
        }

        public void Abandon()
        {
            if (s.Phase!=Phase.Player && s.Phase!=Phase.Enemy) return;
            Close(Phase.Abandoned);
        }

        void Close(Phase phase)
        {
            pending=null;
            s.Phase=phase;
            s.Cursor=s.Swing=s.Reserved=0;
            foreach(var n in s.Slots)
            {
                if (n.Form==Form.Soul) { n.Form=Form.Out; n.Generation++; Log(Signal.Removed,actual:Array.IndexOf(s.Slots,n)); }
                n.Remaining=n.TauntUntil=n.Gauge=0;
                n.Aim=n.AimGeneration=-1;
                n.Stunned=n.Exposed=n.Charged=n.Fresh=n.Follow=n.Rising=false;
            }
            if (phase!=Phase.Abandoned) Log(phase==Phase.Won?Signal.Victory:Signal.Defeat);
        }
    }
}

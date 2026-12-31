using System;
using System.Linq;

namespace OZGL4.Monsters.Knights
{
    public sealed partial class KnightBattle
    {
        bool Valid(int i) => i>=0 && i<s.Slots.Length;
        bool HasSouls => s.Slots.Any(n=>n.Form==Form.Soul);
        bool Selectable(KnightSlot n) => n.Body || n.Form==Form.Soul &&
            (n.Fell < s.Round || (s.Rules & Rules.AllowSameRoundManualSoul)!=0);

        void Prepare()
        {
            int bodies=s.Slots.Count(n=>n.Body);
            for(int i=0;i<s.Slots.Length;i++)
            {
                var n=s.Slots[i];
                if (!n.Body) continue;
                n.Cancel="";
                n.Spent=false;
                n.Aim=n.AimGeneration=-1;
                var a=n.Fresh ? Move.Hit : Room.Members[i].Cycle[n.Position];
                if (a==Move.Cleave && !n.Charged || a==Move.Taunt && HasSouls)
                    a=Move.Hit;
                if (bodies==1 && (a==Move.Taunt || a==Move.Steal || a==Move.Heal10 || a==Move.Order ||
                    a==Move.Cover && (s.Rules & Rules.SoloCoverSoul)==0)) a=Move.Hit;

                // Freeze recipient and generation before the player acts. Ties keep the leftmost slot.
                if (a==Move.Cover || a==Move.Order || a==Move.Heal10)
                {
                    long best=long.MinValue;
                    for(int j=0;j<s.Slots.Length;j++)
                    {
                        if (j==i) continue;
                        var ally=s.Slots[j];
                        long score;
                        if (a==Move.Cover && ally.Form==Form.Soul) score=long.MaxValue-ally.Remaining;
                        else if (!ally.Body) continue;
                        else if (a==Move.Cover) score=ally.Attack;
                        else if (a==Move.Order && !ally.Charged) score=1;
                        else if (a==Move.Heal10 && ally.Hp<ally.MaxHp) score=ally.MaxHp-ally.Hp;
                        else continue;
                        if (score<=best) continue;
                        best=score; n.Aim=j; n.AimGeneration=ally.Generation;
                    }
                    if (n.Aim<0) a=Move.Hit;
                }
                n.Intent=a;
            }
            if (s.Slots.Any(n=>n.Body && n.Intent==Move.Raise))
                foreach(var n in s.Slots)
                    if (n.Body && n.Intent==Move.Taunt) n.Intent=Move.Hit;
        }

        public int Taunter => s.Phase==Phase.Player ?
            Array.FindIndex(s.Slots,n=>n.Body && n.TauntUntil>=s.Round) : -1;
        public bool CanTarget(int i) => s.Phase==Phase.Player && Valid(i) && Selectable(s.Slots[i])
            && (Taunter<0 || Taunter==i);
        public Target Select(int slot)
        {
            if (!CanTarget(slot)) throw new InvalidOperationException("직접 선택할 수 없는 슬롯");
            return new Target(identity,slot,s.Slots[slot].Generation,s.Round);
        }

        public int ResolveTarget(Target t, bool followUp=false)
        {
            if (t.Battle!=identity || t.Round!=s.Round || !CanTarget(t.Slot) ||
                s.Slots[t.Slot].Generation!=t.Generation || followUp && !s.Slots[t.Slot].Body) return -1;
            int shield=Array.FindIndex(s.Slots,n=>n.Body && !n.Stunned && !n.Spent && n.Cancel.Length==0
                && n.Intent==Move.Cover && n.Aim==t.Slot && n.AimGeneration==t.Generation);
            return shield<0 ? t.Slot : shield;
        }

        // The host supplies the final attack power before the exposed multiplier.
        // A repeated or stale player input cannot consume mana, protection or a new generation.
        public bool Strike(Target t, int input, int power, int stagger=0, int manaCost=0, bool followUp=false)
        {
            int i=ResolveTarget(t,followUp);
            if (i<0 || input!=NextInput || power<0 || stagger<0 || manaCost<0 || manaCost>s.Mana) return false;
            var n=s.Slots[i];
            var source=followUp?Origin.FollowUp:Origin.Direct;
            int damage=n.Exposed ? (int)Math.Min((long)n.Hp,3L*power/2) : power;
            s.LastInput=input; s.Mana-=manaCost;
            if (i!=t.Slot)
            {
                n.Spent=true;
                Log(Signal.BlockedFor,i,i,asked:t.Slot,source:source);
            }
            if (n.Form==Form.Soul)
            {
                n.Form=Form.Out; n.Remaining=0; n.Generation++;
                Log(Signal.Removed,actual:i,asked:t.Slot,source:source);
                Unlink(i);
                return true;
            }
            Damage(i,damage,source,t.Slot);
            if(n.Body) Stagger(i,stagger);
            return true;
        }

        public bool Guard(int input, int value, int cost=0)
        {
            if(s.Phase!=Phase.Player || input!=NextInput || cost<0 || cost>s.Mana || value<=0) return false;
            s.Block=checked(s.Block+value); s.Guarded=true; s.Mana-=cost; s.LastInput=input;
            return true;
        }

        // Secondary damage has already been calculated by the host. It never selects or intercepts a soul.
        public bool Indirect(int index, int damage, Origin source)
        {
            if (source!=Origin.Burn && source!=Origin.Splash && source!=Origin.Reflect)
                throw new ArgumentException("직격은 Strike 사용");
            if ((s.Phase!=Phase.Player && s.Phase!=Phase.Enemy) || !Valid(index) ||
                !s.Slots[index].Body || damage<=0) return false;
            Damage(index,damage,source,index);
            return true;
        }

        public bool Stagger(int index, int points)
        {
            if ((s.Phase!=Phase.Player && s.Phase!=Phase.Enemy) || !Valid(index) || points<=0) return false;
            var n=s.Slots[index];
            if (!n.Body || n.Exposed) return false;
            n.Gauge+=Math.Min(10-n.Gauge,points);
            if(n.Gauge<10) return false;
            n.Stunned=n.Exposed=true; n.Charged=false;
            n.Cancel="그로기";
            Log(Signal.Stagger,actual:index);
            return true;
        }

        public int HealBody(int index, int value)
        {
            if ((s.Phase!=Phase.Player && s.Phase!=Phase.Enemy) || !Valid(index) || value<=0) return 0;
            var n=s.Slots[index];
            if(!n.Body) return 0;
            int applied=Math.Min(n.MaxHp-n.Hp,value);
            n.Hp+=applied;
            if(n.Hp==n.MaxHp)
                foreach(var h in s.Slots)
                    if(h.Body && h.Intent==Move.Heal10 && h.Aim==index) h.Cancel="완전 회복";
            return applied;
        }

        void Damage(int i, int amount, Origin source, int asked)
        {
            var n=s.Slots[i];
            int applied=Math.Min(n.Hp,amount);
            n.Hp-=applied;
            Log(Signal.Hit,actual:i,asked:asked,amount:applied,source:source);
            if(n.Hp==0) Die(i);
            else if(applied>0 && (source==Origin.Direct || source==Origin.FollowUp)
                && n.Intent==Move.Drain && n.Cancel.Length==0)
            {
                n.Cancel="구슬 파괴";
                Log(Signal.OrbBroken,actual:i);
            }
        }

        void Unlink(int slot)
        {
            foreach(var n in s.Slots)
                if(n.Body && n.Aim==slot) n.Cancel="대상 소멸";
        }

        void Die(int i)
        {
            var n=s.Slots[i];
            bool soul=!n.Returned && s.Slots.Any(other=>other!=n && other.Body);
            n.Form=soul ? Form.Soul : Form.Out;
            n.Generation++; n.Remaining=soul?2:0; n.Fell=s.Round;
            n.Stunned=n.Exposed=n.Charged=n.Fresh=false;
            n.TauntUntil=n.Gauge=0;
            n.Aim=n.AimGeneration=-1;
            Unlink(i);
            Log(Signal.Death,actual:i);
            if(n.Held>0)
            {
                s.Gold+=n.Held;
                Log(Signal.RecoveredGold,actual:i,amount:n.Held);
                n.Held=0;
            }
            if(!n.Credited) { n.Credited=true; Log(Signal.Credit,actual:i); }
            if(soul)
            {
                Log(Signal.Soul,actual:i,amount:2);
                foreach(var ally in s.Slots)
                    if(ally.Body && ally.Intent==Move.Taunt) ally.Cancel="영혼 등장";
            }
            if(!s.Slots.Any(x=>x.Body)) Close(Phase.Won);
        }
    }
}

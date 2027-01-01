using System;
using System.Linq;

namespace OZGL4.Monsters.Knights
{
    public sealed partial class KnightBattle
    {
        public bool BeginEnemy(int playerBurn=0, int[] enemyBurn=null)
        {
            if(s.Phase!=Phase.Player) return false;
            if(playerBurn<0 || enemyBurn!=null && (enemyBurn.Length!=s.Slots.Length || enemyBurn.Any(x=>x<0)))
                throw new ArgumentException("잘못된 화상 입력");
            s.Phase=Phase.Enemy;
            if(enemyBurn!=null)
                for(int i=0; i<enemyBurn.Length && s.Phase==Phase.Enemy; i++)
                    Indirect(i,enemyBurn[i],Origin.Burn);
            if(s.Phase!=Phase.Enemy) return true;
            if(playerBurn>0)
            {
                int applied=Math.Min(s.Hp,playerBurn);
                s.Hp-=applied;
                Log(Signal.Burn,amount:applied);
                if(s.Hp==0) Close(Phase.Lost);
            }
            return true;
        }

        EnemyStep Describe(int owner, int swing)
        {
            var n=s.Slots[owner];
            var move=n.Intent;
            int actor=owner;
            string why=n.Cancel;
            if(!n.Body) why="행동자 소멸";
            else if(n.Stunned) why="그로기";
            else if(n.Aim>=0)
            {
                var ally=s.Slots[n.Aim];
                if(ally.Generation!=n.AimGeneration || ally.Form==Form.Out) why="대상 소멸";
                else if(move==Move.Heal10 && (n.MendingSoul ? ally.Form!=Form.Soul || ally.Remaining!=1 :
                         !ally.Body || ally.Hp==ally.MaxHp)) why="회복 대상 없음";
                else if(move==Move.Cover && n.Spent) why="엄호 소진";
            }
            int power=0;
            if(why.Length==0)
            {
                switch(move)
                {
                    case Move.Hit: case Move.Double: case Move.Triple: case Move.Raise:
                        power=n.Attack; break;
                    case Move.Bash: power=swing==0 ? (n.Attack+1)/2 : n.Attack; break;
                    case Move.Cleave: power=n.Charged ? checked(2*n.Attack) : n.Attack; break;
                    case Move.Heal10:
                        var ally=s.Slots[n.Aim];
                        power=Math.Min(10,ally.MaxHp-(n.MendingSoul ? ReviveHp(ally) : ally.Hp));
                        break;
                }
            }
            return new EnemyStep(owner,actor,n.Aim,swing+1,move,power,why);
        }

        public EnemyStep Intent(int index)
        {
            if (!Valid(index) || !s.Slots[index].Body || s.Phase!=Phase.Player) return null;
            return Describe(index,0);
        }

        public EnemyStep Next()
        {
            if(s.Phase!=Phase.Enemy) return null;
            if(pending!=null) return pending;
            while(s.Cursor<s.Slots.Length && !s.Slots[s.Cursor].Body)
            {
                s.Cursor++; s.Swing=0;
            }
            return s.Cursor<s.Slots.Length ? pending=Describe(s.Cursor,s.Swing) : null;
        }

        // Reference identity prevents old animation callbacks, replayed impacts and preview tickets.
        // A caller may resolve a counter against ticket.Actor between two impacts.
        public bool Impact(EnemyStep ticket)
        {
            if(s.Phase!=Phase.Enemy || ticket==null || ticket!=pending) return false;
            pending=null;
            int i=s.Cursor;
            var n=s.Slots[i];
            var step=Describe(i,s.Swing);
            if(step.Cancel.Length!=0)
                Log(Signal.Missed,step.Actor,step.Aim,owner:i,reason:step.Cancel);
            else switch(step.Move)
            {
                case Move.Bash:
                case Move.Triple:
                case Move.Double:
                case Move.Hit:
                case Move.Raise:
                case Move.Cleave:
                    ApplyStrike(step, out int blocked, out int taken);
                    Log(Signal.Strike,step.Actor,amount:taken,blocked:blocked,owner:i);
                    if(s.Hp==0) { Close(Phase.Lost); return true; }
                    if(n.Body && ++s.Swing<n.Blows) return true;
                    if(n.Id==52105 && step.Move==Move.Double && step.Swing==2 && taken>0 && n.Body)
                        n.Follow=true;
                    if(step.Move==Move.Raise && n.Body)
                    {
                        n.Charged=true;
                        Log(Signal.Charge,i,amount:2*n.Attack,owner:i);
                    }
                    if(step.Move==Move.Cleave && n.Charged && n.Id==52106)
                    {
                        s.Reserved++;
                        Log(Signal.ManaLoss,i,amount:1,owner:i);
                    }
                    break;
                case Move.Heal10:
                    if(n.MendingSoul)
                    {
                        s.Slots[step.Aim].Blessed=true;
                        Log(Signal.Blessing,i,step.Aim,amount:step.Power,owner:i);
                    }
                    else
                    {
                        int restored=HealBody(step.Aim,step.Power);
                        Log(Signal.Healing,i,step.Aim,amount:restored,owner:i);
                    }
                    break;
                case Move.Cover: break; // Protection is consumed on the player's strike.
                default: throw new InvalidOperationException("알 수 없는 기사 행동");
            }
            if(n.Body)
            {
                if(step.Move==Move.Cleave) n.Charged=false;
                // 검을 들지 못한 턴에는 다음 강타도 준비되지 않는다.
                n.Position=n.Fresh || step.Move==Move.Raise && !n.Charged ? 0 :
                    (n.Position+1)%Room.Members[i].Cycle.Count;
                n.Fresh=false;
            }
            s.Swing=0; s.Cursor++;
            return true;
        }

        static int ReviveHp(KnightSlot n) => (int)((n.MaxHp+2L)/3);

        public bool FinishEnemy(int lamp=0)
        {
            if(s.Phase!=Phase.Enemy || lamp<0 || Next()!=null) return false;
            for(int i=0;i<s.Slots.Length;i++)
            {
                var n=s.Slots[i];
                if(n.Stunned) n.Stunned=false;
                else if(n.Exposed) { n.Exposed=false; n.Gauge=0; }
                if(n.Form!=Form.Soul || n.Fell>=s.Round || --n.Remaining!=0) continue;
                n.Form=Form.Body;
                n.Generation++;
                n.Hp=ReviveHp(n);
                n.Fresh=n.Returned=true; n.Position=0; n.Cancel="";
                n.Intent=Move.Hit;
                Log(Signal.Revived,actual:i,amount:n.Hp);
                if(n.Blessed)
                {
                    n.Blessed=false;
                    int mage=Array.FindIndex(s.Slots,x => x.Body && x.MendingSoul && x.Aim==i && x.Cancel.Length==0);
                    if(mage>=0) Log(Signal.Healing,mage,i,amount:HealBody(i,10),owner:mage);
                }
            }
            int charged=Math.Max(0,s.MaxMana-s.Reserved);
            s.Mana=charged+Math.Min(s.MaxMana-charged,lamp);
            Log(Signal.Refill,amount:s.Mana);
            s.Block=s.Reserved=s.Cursor=s.Swing=0;
            s.Guarded=false;
            s.Round++;
            s.Phase=Phase.Player;
            Prepare();
            return true;
        }

        public bool EndTurn(int playerBurn=0,int[] enemyBurn=null,int lamp=0)
        {
            if(lamp<0 || !BeginEnemy(playerBurn,enemyBurn)) return false;
            EnemyStep step;
            while((step=Next())!=null) Impact(step);
            if(s.Phase==Phase.Enemy && !FinishEnemy(lamp)) throw new InvalidOperationException("미완료 행동");
            return true;
        }

        public KnightBattle Forecast(int playerBurn=0,int[] enemyBurn=null,int lamp=0)
        {
            var copy=Fork();
            if(!copy.EndTurn(playerBurn,enemyBurn,lamp)) throw new InvalidOperationException("플레이어 차례가 아님");
            return copy;
        }
    }
}

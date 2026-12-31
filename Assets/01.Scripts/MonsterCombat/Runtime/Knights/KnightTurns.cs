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
            int actor=move==Move.Order?n.Aim:owner;
            string why=n.Cancel;
            if(!n.Body) why="행동자 소멸";
            else if(n.Stunned) why="그로기";
            else if(n.Aim>=0)
            {
                var ally=s.Slots[n.Aim];
                if(ally.Generation!=n.AimGeneration || ally.Form==Form.Out) why="대상 소멸";
                else if(move==Move.Order && (!ally.Body || ally.Stunned)) why="지휘 대상 행동 불가";
                else if(move==Move.Heal10 && (!ally.Body || ally.Hp==ally.MaxHp)) why="회복 대상 없음";
                else if(move==Move.Cover && n.Spent) why="보호 소진";
            }
            if(move==Move.Taunt && HasSouls) why="영혼 등장";
            if(move==Move.Cleave && !n.Charged) why="준비 해제";
            int power=0;
            if(why.Length==0)
            {
                switch(move)
                {
                    case Move.Hit: case Move.Order: case Move.Double: power=s.Slots[actor].Attack; break;
                    case Move.Cleave: power=checked(2*n.Attack); break;
                    case Move.Heal10: power=Math.Min(10,s.Slots[n.Aim].MaxHp-s.Slots[n.Aim].Hp); break;
                    case Move.Steal: power=s.Guarded?0:Math.Min(s.Gold,5); break;
                    case Move.Drain: power=1; break;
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
                case Move.Order:
                case Move.Double:
                case Move.Hit:
                case Move.Cleave:
                    ApplyStrike(step, out int blocked, out int taken);
                    Log(Signal.Strike,step.Actor,amount:taken,blocked:blocked,owner:i);
                    if(s.Hp==0) { Close(Phase.Lost); return true; }
                    if(step.Move==Move.Double && s.Swing==0) { s.Swing=1; return true; }
                    break;
                case Move.Drain:
                    s.Reserved+=step.Power;
                    Log(Signal.ManaLoss,i,amount:step.Power,owner:i);
                    break;
                case Move.Taunt:
                    n.TauntUntil=s.Round+1;
                    Log(Signal.Taunted,i,amount:1,owner:i);
                    break;
                case Move.Steal:
                    s.Gold-=step.Power; n.Held+=step.Power;
                    Log(Signal.Theft,i,amount:step.Power,owner:i);
                    break;
                case Move.Heal10:
                    int restored=HealBody(step.Aim,step.Power);
                    Log(Signal.Healing,i,step.Aim,amount:restored,owner:i);
                    break;
                case Move.Raise:
                    n.Charged=true;
                    Log(Signal.Charge,i,amount:2*n.Attack,owner:i);
                    break;
                case Move.Cover: break; // Protection is consumed on the player's strike.
                default: throw new InvalidOperationException("알 수 없는 기사 행동");
            }
            if(n.Body)
            {
                if(step.Move==Move.Cleave) n.Charged=false;
                n.Position=n.Fresh ? 0 : (n.Position+1)%Room.Members[i].Cycle.Count;
                n.Fresh=false;
            }
            s.Swing=0; s.Cursor++;
            return true;
        }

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
                n.Hp=(int)((n.MaxHp+2L)/3);
                n.Fresh=n.Returned=true; n.Position=0; n.Cancel="";
                Log(Signal.Revived,actual:i,amount:n.Hp);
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

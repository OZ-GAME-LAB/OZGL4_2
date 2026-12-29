using System;
namespace OZGL4.Monsters.Knights
{
    // Source frames at 1x. The host owns the clock, cancellation and one Impact per ticket.
    public readonly struct KnightTiming
    {
        public const int Fps=60;
        public readonly int Start, Contact, End, Trim;
        public bool Crossed(int previous, int current) => previous < Contact && current >= Contact;
        KnightTiming(int start,int contact,int end,int trim=0)
        { Start=start; Contact=contact; End=end; Trim=trim; }

        public static KnightTiming For(KnightRoom room, EnemyStep step)
        {
            if (step==null || room==null) throw new ArgumentNullException();
            if (step.Cancel.Length!=0 || step.Move==Move.Cover) return default;
            switch(step.Move)
            {
                // Order plays a 230..420 cue on Owner first. Only Actor's strike resolves.
                case Move.Order:
                case Move.Hit:
                    return room.Members[step.Actor].Id==52007
                        ? new KnightTiming(230,316,420) : new KnightTiming(53,126,213);
                case Move.Double:
                    return step.Swing==1 ? new KnightTiming(48,112,119) : new KnightTiming(120,138,219);
                case Move.Raise: return new KnightTiming(230,332,332);
                case Move.Cleave: return new KnightTiming(332,346,421);
                case Move.Drain: return new KnightTiming(225,325,425);
                case Move.Heal10: return new KnightTiming(225,320,425);
                case Move.Taunt: return new KnightTiming(230,294,420,1);
                case Move.Steal: return new KnightTiming(230,344,420,2);
                default: throw new ArgumentOutOfRangeException(nameof(step));
            }
        }
    }
}

using System;

namespace OZGL4.Monsters.Knights
{
    // 타격 사이에는 한 클립의 다음 프레임부터 이어간다. 배속과 무관하게 한 타에 티켓 하나만 넘긴다.
    public readonly struct KnightTiming
    {
        public const int Fps=60;
        public readonly int Start, Contact, End;
        public readonly KnightPose Pose;
        public bool Crossed(int previous, int current) => previous < Contact && current >= Contact;

        internal int Release => Pose switch
        {
            KnightPose.Spark => 53,
            KnightPose.Benediction => 52,
            _ => Contact
        };

        // 준비와 회수는 공용 전투 배속을 따른다. 지팡이에서 불이 떨어진 뒤에는 비행 시간을 지킨다.
        internal float Advance(float frame, float seconds, float speed)
        {
            float until = frame < Release ? Release-frame : frame < Contact ? 0 : Contact-frame;
            float rate = GameLab.UI.BattlePace.Around(speed,until/Fps,seconds);
            float to = frame + seconds * Fps * rate;
            if (frame<Release && to>=Release) return Release;
            if (frame<Contact && to>=Contact) return Contact;
            return to;
        }

        // 효과음은 원래 빠르기로 재생된다. 배속 때도 쇳소리의 가장 센 부분이 날이 닿을 때 들리게 한다.
        internal float Lead(float frames, float speed)
        {
            if (speed<=1 || frames<=0) return frames;
            float distance=0;
            for(float j=0;j<frames;j++)
            {
                float amount = Math.Min(1,frames-j);
                distance+=amount*GameLab.UI.BattlePace.Before(speed,(distance+.5f*amount)/Fps,amount/Fps);
            }
            return distance;
        }

        KnightTiming(KnightArsenal.Take take, int swing)
        {
            var beats=take.contacts;
            Pose=take.pose;
            Contact=beats[swing];
            Start=swing==0 ? 0 : (beats[swing-1]+Contact)/2+1;
            End=swing+1==beats.Length ? take.End : (Contact+beats[swing+1])/2;
        }

        internal static KnightTiming For(KnightArsenal book, KnightSpec spec, KnightSlot slot, EnemyStep step)
        {
            if (step.Cancel.Length!=0 || step.Move==Move.Cover) return default;
            var pose=step.Move switch {
                Move.Double => KnightPose.Cross,
                Move.Triple => KnightPose.Flurry,
                Move.Bash => KnightPose.ShieldRush,
                Move.Heal10 => KnightPose.Benediction,
                Move.Raise => KnightPose.Lift,
                Move.Cleave when slot.Charged => KnightPose.Cleave,
                _ => spec.Arm switch {
                    Weapon.Spear => KnightPose.Thrust,
                    Weapon.Sword => KnightPose.Slice,
                    Weapon.Greatsword => KnightPose.Short,
                    Weapon.Staff => KnightPose.Spark,
                    _ => throw new ArgumentOutOfRangeException(nameof(spec))
                }
            };
            return new KnightTiming(book[pose],step.Swing-1);
        }
    }
}

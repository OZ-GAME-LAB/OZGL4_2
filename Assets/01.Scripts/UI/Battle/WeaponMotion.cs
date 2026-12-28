using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // 위치는 아이콘 중심에서 잰 칸 단위다. 회전은 가방 배치 각도보다 먼저 적용한다.
    internal static class WeaponMotion
    {
        internal const float FaceSize=.833f;

        internal readonly struct Die
        {
            internal readonly Vector2 position;
            internal readonly float angle, scale;
            internal Die(Vector2 point, float angle, float scale)
            {
                position=point;
                this.angle=angle;
                this.scale=scale;
            }
        }

        internal static float Ease(float a,float b,float t)
        {
            float u=Clamp01((t-a)/(b-a));
            return u*u*(3-2*u);
        }

        internal static Vector2 Turn(Vector2 p,float angle)
        {
            float c=Cos(angle*Deg2Rad),s=Sin(angle*Deg2Rad);
            return new Vector2(c*p.x-s*p.y,s*p.x+c*p.y);
        }

        // 굴릴 때만 공중에서 눈이 바뀐다. 공격 중에는 두 주사위와 줄의 위치만 바꾼다.
        internal static Die Roll(int side,float phase)
        {
            float u=Clamp01(phase);
            float bounce=Abs(Sin(PI*2*u))*(1-u);
            float travel=Sin(PI*u);
            float spin=Ease(0,.83f,u);
            return new Die(new Vector2(side*(.438f+.033f*travel),-.039f+.16f*bounce),
                side*(360*spin+13*Sin(PI*3*u)*(1-u)),1-.23f*travel);
        }

        internal static Die Toss(int side,int grade,float t,float contact)
        {
            float age=t-contact;
            float draw=Ease(0,.53f*contact,t)*(1-Ease(.53f*contact,contact,t));
            float hit=Ease(.52f*contact,contact,t)*(1-Ease(.012f,.19f,age));
            float recoil=Ease(0,.106f,age)*(1-Ease(.106f,.38f,age));
            float r=.438f, y=-.039f;
            float angle=0, size=1;
            if(grade==0)
            {
                r+=.042f*draw-.047f*hit;
                y+=(side<0?.08f:.016f)*draw-.09f*hit+.034f*recoil;
                angle=side*(11*draw-7*hit);
                size-=.12f*draw+.09f*hit;
            }
            else if(grade==1)
            {
                r+=.11f*draw-.139f*hit+.07f*recoil;
                angle=side*(-16*draw+9*hit-8*recoil);
                size-=.15f*draw+.19f*hit+.10f*recoil;
            }
            else
            {
                bool jackpot=grade==3;
                float sweep=InverseLerp(.06f*contact,contact,t)+Ease(.01f,.33f,age);
                float orbit=sweep*(jackpot?2:1)*PI;
                float flying=Ease(0,.34f*contact,t)*(1-Ease(.16f,.36f,age));
                float s=Sin(orbit);
                r=(r+.08f*draw-.14f*hit+.077f*recoil)*Cos(orbit);
                y+=side*(jackpot?.196f:.174f)*s+(jackpot?.062f:.048f)*draw-.032f*hit;
                angle=side*(jackpot?sweep*360:32*s);
                size-=flying*(.268f+.065f*side*s)+.065f*hit;
            }
            return new Die(new Vector2(side*r,y),angle,size);
        }

        internal static float Jaw(float t,float contact) =>
            43*Ease(.57f*contact,contact,t)*(1-Ease(contact+.047f,contact+.30f,t));

        internal static void Thrust(float t,float contact,out float angle,out Vector2 shift,out float size)
        {
            float age=t-contact;
            float load=Ease(0,.61f*contact,t)*(1-Ease(.61f*contact,contact,t));
            float snap=Ease(.61f*contact,contact,t)*(1-Ease(0,.17f,age));
            float recoil=Ease(.018f,.119f,age)*(1-Ease(.119f,.34f,age));
            angle=-11*load+7*snap-3*recoil;
            shift=Vector2.up*(-.085f*load+.126f*snap-.022f*recoil);
            size=1-.066f*load-.059f*snap;
        }
    }
}

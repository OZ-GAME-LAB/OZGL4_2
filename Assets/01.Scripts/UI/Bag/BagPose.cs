using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public enum BagExpression { None, Idle, Empty, Hurt, Strap }

    internal struct BagPose
    {
        internal Vector2 gaze;
        internal float smile, wide, pupil, squint, brow, blink, mouth;
        internal float lean, rise, zip, tassel, key, star;
        internal readonly bool Resting => Abs(smile)+Abs(wide)+Abs(pupil)+Abs(squint)+Abs(brow)+mouth < .001f;

        static float Ease(float t) => SmoothStep(0,1,Clamp01(t));
        static float Pulse(float t,float at,float width)
        {
            float x=(t-at)/width;
            return Exp(-x*x);
        }
        internal static float Blink(float t,float when,float duration=.17f)
        {
            float u=(t-when)/duration;
            return u<=0 || u>=1 ? 0 : u<.36f ? Ease(u/.36f) : 1-Ease((u-.36f)/.64f);
        }

        internal void Act(BagExpression reaction,float t)
        {
            switch (reaction)
            {
                case BagExpression.Idle:
                    gaze=Vector2.Lerp(new Vector2(.76f,.45f),new Vector2(-.55f,.22f),Ease((t-.56f)*8));
                    gaze=Vector2.Lerp(gaze,new Vector2(.035f,-.06f),Ease((t-1.28f)*8));
                    gaze+=new Vector2(-.074f*Pulse(t,1.51f,.082f)+.046f*Pulse(t,2.98f,.12f),-.044f*Pulse(t,2.13f,.24f));
                    blink=Blink(t,1.15f,.21f);
                    brow=.73f*Ease((t-1.4f)*3);
                    squint=.44f*Ease((t-2.4f)*4);
                    lean=.64f*Ease((t-1.36f)*4)-.37f*Ease((t-2.75f)*3);
                    rise=1.12f*Pulse(t,1.6f,.27f)-.82f*Pulse(t,2.14f,.18f);
                    pupil=.11f*Pulse(t,1.75f,.34f);
                    smile=.16f*Ease((t-2.43f)*3.8f);
                    break;
                case BagExpression.Empty:
                    gaze=Vector2.Lerp(new Vector2(-.31f,.88f),new Vector2(.15f,.03f),Ease((t-.58f)*7));
                    gaze+=new Vector2(-.15f*Ease((t-1.77f)*6),-.07f*Pulse(t,1.93f,.3f));
                    blink=Blink(t,.5f,.18f);
                    smile=1.07f*Ease((t-.62f)*2.25f)+.105f*Pulse(t,2.34f,.25f);
                    squint=.87f*Ease((t-.42f)*3);
                    pupil=-.12f+.10f*Pulse(t,.21f,.12f);
                    lean=-.71f*Ease((t-.71f)*3.25f)+.21f*Ease((t-2.42f)*2.9f);
                    rise=-1.65f*Pulse(t,.35f,.2f)+1.28f*Pulse(t,1f,.26f)+.57f*Pulse(t,2.04f,.18f);
                    break;
                case BagExpression.Hurt:
                    gaze=new Vector2(t<.6f?.71f:t<1.02f?-.67f:t<1.53f?.41f:0,t<1.53f?.5f:-.11f);
                    gaze+=new Vector2(.037f*Sin(t*33),.046f*Cos(t*24))*(1-.81f*Ease((t-1.53f)*1.3f));
                    smile=-.89f+.24f*Ease((t-2.32f)*2);
                    wide=.86f-.39f*Ease((t-1.75f)*1.56f);
                    pupil=-.28f;
                    brow=-.61f;
                    blink=Max(Blink(t,0,.24f),Max(Blink(t,1.04f,.12f),.75f*Blink(t,1.265f,.16f)));
                    lean=.4f*Pulse(t,.83f,.2f)-.27f*Pulse(t,1.43f,.28f);
                    rise=1.85f*Pulse(t,.36f,.16f)-.76f*Pulse(t,.66f,.21f)+1.21f*Pulse(t,1.54f,.24f)-1.18f*Pulse(t,2.5f,.39f);
                    break;
                case BagExpression.Strap:
                    gaze=Vector2.Lerp(new Vector2(.64f,.61f),new Vector2(.93f,-.17f),Ease((t-.45f)*6));
                    gaze=Vector2.Lerp(gaze,new Vector2(.04f,-.1f),Ease((t-1.45f)*6));
                    float glance=Ease((t-2.09f)*8)*(1-Ease((t-2.53f)*7));
                    gaze=Vector2.Lerp(gaze,new Vector2(.89f,-.28f),glance);
                    gaze.y-=.095f*Pulse(t,2.84f,.31f);
                    blink=Max(Blink(t,.33f),Blink(t,2.47f,.16f));
                    lean=-.38f*Ease((t-.42f)*5)+.28f*Ease((t-1.61f)*4)-.27f*glance+.71f*Ease((t-2.69f)*3.7f);
                    rise=.87f*Pulse(t,.81f,.24f)-.94f*Pulse(t,1.72f,.22f)+1.72f*Pulse(t,2.36f,.15f)-1.11f*Pulse(t,2.55f,.115f)+.69f*Ease((t-2.64f)*4);
                    brow=.65f*Ease((t-2.65f)*4);
                    smile=.32f*Ease((t-2.64f)*3.4f);
                    pupil=.13f*Pulse(t,2.92f,.36f);
                    break;
            }
        }

        internal void Chest(float t)
        {
            float awe=Ease((t-.32f)*2);
            gaze=new Vector2(.86f-.15f*Sin(t*3),.55f-1.03f*Ease((t-.94f)*3)+1.2f*Ease((t-1.68f)*2.5f));
            blink=Blink(t,.27f);
            mouth=.39f*Ease((t-.59f)*4)*(1-Ease((t-1.42f)*3));
            smile=.24f*awe; wide=.75f*awe; pupil=.23f*awe;
            lean=-.5f*awe; rise=1.2f*awe;
        }

        internal void Carry(float seconds,bool rare)
        {
            float watch=Ease(seconds*6);
            float gleam=rare?watch:0;
            float curiosity=.48f*Pulse(seconds,.23f,.18f)*watch;
            float kick=rare?.24f*Pulse(seconds,.36f,.14f):0;
            smile=.45f*gleam;
            wide=.87f*gleam+.12f*watch+kick;
            pupil=.49f*gleam;
            mouth=.19f*gleam*watch;
            brow=.15f*watch;
            lean=-.72f*gleam-.54f*curiosity;
            rise=curiosity+kick;
        }

        internal void Land(float t,bool rare,Vector2 at)
        {
            float joy=Exp(-2.3f*Max(0,t-.48f));
            float glance=rare?Ease((t-.64f)*4)*(1-Ease((t-1.25f)*3)):0;
            float gleam=rare?Max(joy,.49f*glance):0;
            gaze=Vector2.Lerp(gaze,at, Ease(joy*1.3f));
            gaze=Vector2.Lerp(gaze,new Vector2(.01f,-.08f),glance);
            blink=Blink(t,.14f,.14f);
            smile=.45f*gleam+.35f*joy;
            wide=.87f*gleam;
            pupil=.49f*gleam;
            lean=-.72f*gleam;
            rise=-.74f*Pulse(t,.16f,.108f)+.62f*Pulse(t,.37f,.15f);
        }
    }
}

using UnityEngine;
using UnityEngine.Rendering.Universal;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossSequence
    {
        AnimationClip takeoff;

        void Triumph(float t)
        {
            if (dragon) Ascend(t);
            else Taunt(t);
            if (profile.TryGet<ColorAdjustments>(out var grade))
                grade.postExposure.Override(-1.65f * Ease(3.26f,3.6f,t));
            last = t;
        }

        void Taunt(float t)
        {
            // 가슴을 치고 고개를 젖힌 뒤 쓰러진 플레이어를 내려다본다.
            float p = t < 2.7f ? t / 3.6f : Lerp(.75f,.91f,Ease(2.7f,3.56f,t));
            body.SamplePresentation(null,0,0,celebration,p*celebration.length,1,Vector3.zero);
            Footprint(footL);
            Footprint(footR);
            const float slam = .59f;
            float shock=Jolt(slam)+Jolt(1.26f)*.35f+Jolt(1.62f)*.34f+Jolt(1.98f)*.31f+Jolt(2.34f)*.35f;
            if(Crossed(slam))
            {
                particles.Impact(footR.position,slam,.76f);
                particles.Impact(footL.position,slam,.55f);
                particles.Impact(hand.position,slam,.59f,false,true);
            }
            if(Crossed(2.34f)) particles.Impact(hand.position,2.34f,.42f,false,true);
            if(Crossed(3.18f)) particles.Impact(footL.position,3.18f,.56f);
            float heave=Ease(.66f,1.27f,t);
            if(t<2.49f)
            {
                float pan=Ease(-.28f,2.9f,t);
                Frame(new Vector3(-4.93f+5.89f*pan,1.36f-.85f*Ease(0,.69f,t),5.37f+2.1f*pan),
                    new Vector3(0,2.15f+.23f*heave,.07f),44-.4f*heave,-4+5*pan,shock);
            }
            else
            {
                float low=Ease(2.7f,3.41f,t);
                Frame(new Vector3(2.19f-1.57f*low,2.28f+.11f*low,4.23f-.61f*low),
                    new Vector3(-.13f,3.82f-.48f*low,.1f),37-4*low,1.4f,Jolt(3.18f)*.46f);
            }
            key.intensity=69+shock*26+27*Ease(2.45f,3.3f,t);
            key.transform.position=World(-3.1f+1.36f*Ease(2.4f,3.3f,t),3.85f,3.45f);
            particles.Air(t,World(0,0,.95f),.9f,false);
        }

        void Ascend(float t)
        {
            // 발이 떨어진 뒤에는 날개 끝이 지면의 기준점이 되지 않도록 목 높이를 따라간다.
            float launch=Ease(.54f,1.47f,t);
            float spread=Ease(1.77f,2.45f,t);
            float dive=Ease(2.69f,3.3f,t);
            float flyTime=Min(t*.84f,takeoff.length-.001f);
            float roarTime=Clamp01((t-1.94f)/3)*celebration.length;
            body.SamplePresentation(takeoff,flyTime,1,celebration,roarTime,spread,Vector3.zero);
            float rise=7.88f+.32f*Sin(5.2f*(t-1.01f))+.68f*spread-2.2f*dive;
            float hang=Ease(.81f,1.16f,t);
            body.Facing.position+=Vector3.up*((rise-Local(head).y)*hang)+basis*Vector3.forward*(dive*.81f);
            Footprint(footL);
            Footprint(footR);
            particles.Contact(origin,3.5f+launch,1-.74f*launch);
            if(Crossed(.72f))
            {
                particles.Impact(World(1.64f,0,1),.72f,1.15f,true);
                particles.Impact(World(-1.64f,0,1),.72f,1.15f,true);
            }
            if(Crossed(1.12f)) particles.Impact(origin,1.12f,1.3f,true);
            float pull=Ease(.05f,1.07f,t);
            float canopy=Ease(.19f,.69f,t);
            float apex=Ease(1.29f,1.77f,t);
            if(t<2.21f)
                Frame(new Vector3(4.46f-6.6f*Ease(0,2.26f,t),1.12f+1.26f*pull,9.83f+4.63f*pull),
                    new Vector3(0,2.56f+2.29f*canopy+1.46f*launch+1.39f*apex,1.57f),45+8*canopy-7*launch+2.8f*apex,-1+3*pull,Jolt(.76f));
            else
            {
                float approach=Ease(2.13f,3.54f,t);
                Frame(new Vector3(-6.63f+1.76f*approach,5.06f+.61f*approach,11.1f-1.75f*approach),
                    new Vector3(0,7.95f-1.31f*dive,3.88f),41-6*approach,-2+2*approach,.51f*Jolt(3.02f));
            }
            var axis=(head.forward-jaw.up-Vector3.up*.48f*dive).normalized;
            var mouth=jaw.position+(head.forward-jaw.up).normalized*.54f;
            float glow=(.31f+.66f*Ease(2.35f,2.95f,t))*(1-Ease(3.24f,3.6f,t));
            float flare=Ease(2.86f,3.07f,t)*(1-Ease(3.13f,3.51f,t));
            heat.transform.position=mouth;
            heat.intensity=glow*21+flare*19;
            bounce.transform.position=mouth+axis*1.64f;
            bounce.intensity=flare*49;
            key.transform.position=World(-3,3.42f+launch*3.01f,4.62f);
            edge.transform.position=World(2.35f,5.23f+launch*4.38f,-.69f);
            particles.Fire(mouth,axis,t,glow,flare*.79f,flare*2.25f);
            particles.Air(t,World(0,launch*3.74f,3.7f),.6f+flare*.5f,true);
        }
    }
}

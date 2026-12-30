using UnityEngine;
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
            particles.Glint(head,dragon,(.38f+.52f*Ease(2.46f,2.94f,t))*(1-Ease(3.35f,3.6f,t)));
            grade.postExposure.Override((dragon ? -.17f-.52f*Ease(2.58f,2.87f,t)*(1-Ease(2.94f,3.02f,t))
                +.54f*Jolt(2.97f) : .28f) - 2.38f * Ease(3.32f,3.6f,t));
            last = t;
        }

        void Taunt(float t)
        {
            // 두 주먹을 맞부딪치고 고개를 젖힌 뒤 쓰러진 플레이어를 내려다본다.
            float p = t < 2.7f ? t / 3.6f : Lerp(.75f,.91f,Ease(2.7f,3.56f,t));
            body.SamplePresentation(null,0,0,celebration,p*celebration.length,1,Vector3.zero);
            Footprint(footL);
            Footprint(footR);
            // 변신은 본 계층만 키운다. 기본 트렌트의 머리뼈 배율을 기준으로
            // 지면에서부터 카메라와 목표 지점을 함께 올려 두 주먹과 눈이 한 화면에 남게 한다.
            const float restingScale = 1.4915f;
            float size = Clamp(Abs(head.lossyScale.y) / restingScale, .9f, 1.25f);
            const float slam = .59f;
            float shock=Jolt(slam)+Jolt(1.26f)*.35f+Jolt(1.62f)*.34f+Jolt(1.98f)*.31f+Jolt(2.34f)*.35f;
            if(Crossed(slam))
            {
                particles.Impact(footR.position,slam,.76f);
                particles.Impact(footL.position,slam,.55f);
                particles.Impact(World(.02f,Local(hand).y+.04f,1.06f*size),slam,.68f,false,true);
            }
            if(Crossed(2.34f)) particles.Impact(World(.03f,Local(hand).y,1.02f*size),2.34f,.42f,false,true);
            if(Crossed(3.18f)) particles.Impact(footL.position,3.18f,.56f);
            float heave=Ease(.66f,1.27f,t);
            if(t<.92f)
            {
                float down=Ease(.04f,.65f,t);
                Frame(size*new Vector3(-3.24f+.87f*down,1.71f-1.25f*down,5.23f+.79f*down),
                    size*new Vector3(.09f,2.99f-.75f*down+.17f*heave,.53f),43+7*down,1-6*down,shock);
            }
            else if(t<2.49f)
            {
                float pan=Ease(.29f,3.03f,t);
                Frame(size*new Vector3(-2.39f+4.04f*pan,1.47f+.52f*pan,4.65f+.36f*pan),
                    size*new Vector3(.02f,3.11f+.18f*heave,.43f),38-3*heave,-3+5*pan,shock*.73f);
            }
            else
            {
                float low=Ease(2.58f,3.46f,t);
                Frame(size*new Vector3(1.76f-1.51f*low,3.49f-.53f*low,4.05f-.94f*low),
                    Local(head)+size*new Vector3(-.12f,-.16f,.31f),34-8*low,2.54f*(1-low),Jolt(3.18f)*.44f);
            }
            key.intensity=97+shock*59+18*Ease(2.45f,3.3f,t);
            key.transform.position=World(-3.1f+1.36f*Ease(2.4f,3.3f,t),3.85f*size,3.45f*size);
            particles.Canopy(origin,basis,t,1);
            particles.Leaves(origin,basis,t,Ease(.54f,1.33f,t),1);
            if(Crossed(2.54f)) particles.Impact(World(.05f,3.44f*size,.87f*size),2.54f,.57f,false,true);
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
            // 활공 자세는 유지하고 분사 구간에만 하강을 멈춘다.
            float brace=Ease(2.74f,2.963f,t);
            var baseHead=Local(head);
            body.Facing.position+=basis*new Vector3(0,7.23f-baseHead.y,4.79f-baseHead.z)*brace;
            Brace(t-2.97f,brace,World(0,7.21f,4.683f),1.8f,14.2f,.77f);
            particles.Contact(origin,3.5f+launch,1-.74f*launch);
            if(Crossed(.72f))
            {
                particles.Impact(World(1.64f,0,1),.72f,1.15f,true);
                particles.Impact(World(-1.64f,0,1),.72f,1.15f,true);
            }
            if(Crossed(1.12f)) particles.Impact(origin,1.12f,1.3f,true);
            // 도약 직전의 웅크림과 첫 날갯짓을 분리하고, 정점에서 성벽을 내려다본다.
            if(t<.54f)
            {
                float crouch=Ease(-.12f,.71f,t);
                Frame(new Vector3(4.95f-.94f*crouch,1.49f-.73f*crouch,5.91f+1.43f*crouch),
                    Vector3.Lerp(new Vector3(-.11f,2.77f,2.58f),Local(head),.63f),
                    31+8*crouch,2-5*crouch,Jolt(.24f)*.5f);
            }
            else if(t<1.82f)
            {
                float pull=Ease(.34f,1.34f,t);
                float apex=Ease(.96f,1.88f,t);
                Frame(new Vector3(2.72f-5.86f*Ease(.29f,1.96f,t),.51f+.82f*pull,10.46f+3.05f*pull),
                    new Vector3(0,4.56f+1.83f*launch+1.25f*apex,1.85f),51-5*launch,2.4f-4.1f*pull,Jolt(.76f));
            }
            else if(t<2.7f)
            {
                float bank=Ease(1.57f,2.97f,t);
                Frame(new Vector3(-6.65f+3.76f*bank,13.42f-2.31f*bank,11.24f+1.09f*bank),
                    new Vector3(0,7.03f+.53f*bank,2.24f+.47f*bank),46-5*bank,-5.5f+6.8f*bank);
            }
            else
            {
                float approach=Ease(2.52f,2.998f,t);
                Frame(new Vector3(-3.67f+1.38f*approach,6.52f-1.63f*approach,10.36f-.98f*approach),
                    Vector3.Lerp(Local(head),new Vector3(0,7.21f,4.683f),brace)+new Vector3(-.16f,-.14f,.49f),
                    37-4*approach,-2+2*approach,.19f*Jolt(2.97f));
            }
            var axis=Vector3.Slerp((head.forward-jaw.up).normalized,SprayDirection(-12f),brace);
            var mouth=Ember(Ease(2.43f,2.79f,t));
            float glow=(.16f+.54f*Ease(2.35f,2.95f,t))*(1-Ease(3.24f,3.6f,t));
            float flare=Ease(2.97f,3.052f,t)*(1-Ease(3.13f,3.51f,t));
            heat.transform.position=mouth+axis*.061f;
            heat.intensity=glow*3.7f+flare*17;
            bounce.transform.position=mouth+axis*1.64f;
            bounce.intensity=flare*49;
            key.transform.position=World(-3,3.42f+launch*3.01f,4.62f);
            edge.transform.position=World(2.35f,5.23f+launch*4.38f,-.69f);
            edge.intensity+=Jolt(1.48f)*317;
            particles.Storm(World(-8.74f,10.88f,-10.42f),basis,t-1.48f,1-Ease(1.69f,1.82f,t));
            particles.WingSparks(origin,basis,t-.87f);
            Gather(mouth,axis,t,2.39f,2.97f,1.05f);
            particles.Fire(mouth,axis,t,glow*(.44f+.56f*flare),flare,flare*4.62f);
            particles.Air(t,World(0,launch*3.74f,3.7f),.6f+flare*.5f,true);
        }
    }
}

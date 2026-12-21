using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossSequence
    {
        float last = -1;

        bool Crossed(float cue) => last < cue && clock >= cue;
        float Jolt(float cue) => clock < cue ? 0 : Exp((cue-clock)*9);

        void Footprint(Transform joint)
        {
            float lift=joint.position.y-Ground(joint.position);
            particles.Contact(joint.position,dragon ? .62f : .81f,1-Ease(.21f,.71f,lift));
        }

        void Punch(float t)
        {
            // SlowWalk의 두 디딤 뒤 정지. 원점은 슬롯에 남겨 두고 외형의 이동만 상쇄한다.
            float walk = 1-Ease(1.46f,2.05f,t);
            float wind = Ease(2.58f,3.08f,t);
            float blend = wind*(1-Ease(5.17f,5.8f,t));
            float seconds = t<3.72f ? .85f*InverseLerp(2.65f,3.72f,t) :
                t<4.07f ? Min(1.115f,.85f+(t-3.72f)*1.03f) :
                t<4.54f ? Lerp(1.115f,1.45f,InverseLerp(4.07f,4.54f,t)) :
                Lerp(1.45f,2.99f,InverseLerp(4.54f,5.75f,t));

            // Playable은 좌우 반전과 루트 모션 추출을 이미 적용한다.
            // 원본 보폭을 적용해 디딘 발이 바닥에서 밀리지 않게 한다.
            float advance = Min(1.62f,t)*1.91f;
            body.SamplePresentation(body.Move,Min(t,1.66f),walk,body.Attack,seconds,blend,
                basis*Vector3.back*((3.1f-advance)*walk));
            // 오른발을 지지점으로 삼아 추출된 돌진 거리를 되돌린다.
            float plant=Ease(3.28f,3.61f,t)*(1-Ease(4.7f,5.12f,t));
            body.Facing.position+=basis*Vector3.forward*((.59f-Local(footR).z)*plant);
            Footprint(footL);
            Footprint(footR);
            if(Crossed(.64f)) particles.Impact(footL.position,.64f,.79f);
            if(Crossed(1.45f)) particles.Impact(footR.position,1.45f,1);
            if(Crossed(3.67f)) particles.Impact(footR.position,3.67f,.77f);
            if(Crossed(3.98f)) particles.Impact(hand.position,3.98f,.91f,false,true);
            if(Crossed(5.19f)) particles.Impact(footL.position,5.19f,.65f);
            float dodge=Ease(3.81f,4.02f,t);
            float hit=Jolt(3.98f);
            if(t<1.58f)
            {
                float lift=Ease(.25f,1.87f,t);
                float arc=Ease(-.47f,1.95f,t);
                Frame(new Vector3(-7.76f+4.47f*arc,1.44f+lift*.3f,1.31f+5.02f*arc),
                    new Vector3(.97f*(1-arc),2.06f+lift*.61f,-2.4f+t*1.91f),40+lift*5,0,Jolt(.64f)+Jolt(1.45f));
            }
            else if(t<2.65f)
                Frame(new Vector3(1.87f-.58f*(t-1.58f),3,4.4f),Local(head)+new Vector3(0,.04f,.3f),32);
            else if(t<5.6f)
            {
                float recover=Ease(4.34f,5.66f,t);
                var eye=new Vector3(-1.58f+1.63f*dodge+1.3f*recover,2.01f-1.47f*dodge+recover*1.63f,
                    6.72f-1.04f*wind+2.53f*recover);
                Frame(eye,new Vector3(-.18f,2.93f-.98f*dodge+.76f*recover,.7f+1.25f*dodge),
                    42+15*dodge-17*recover,-4.3f*dodge*(1-recover),hit);
            }
            else
                Frame(new Vector3(2,2,9),new Vector3(0,2.4f,.1f),40,exit:Ease(5.6f,6.4f,t));

            Caption("주먹 온다! 숙여!",Ease(2.58f,2.72f,t)*(1-Ease(3.87f,4.04f,t)));
            particles.Air(t,origin,.77f*(1-Ease(5,6,t)),false);
            last=t;
        }

        void Breath(float t)
        {
            float inhale=Ease(1.46f,3.01f,t);
            float exhale=Ease(2.98f,3.27f,t);
            float tail=1-Ease(4.62f,5.09f,t);
            float fold=Ease(4.79f,5.8f,t);
            float unfurl=.65f*(1-Ease(.2f,1.61f,t));
            float pose=t<3.01f ? .206f*inhale : t<3.28f ? Lerp(.206f,.32f,InverseLerp(3.01f,3.28f,t)) :
                t<4.87f ? Lerp(.32f,.72f,InverseLerp(3.28f,4.87f,t)) : Lerp(.72f,.999f,InverseLerp(4.87f,5.86f,t));
            body.SamplePresentation(body.Move,Min(.91f,.22f+t*.6f),unfurl,body.Attack,pose*body.Attack.length,
                Ease(1.4f,1.92f,t)*(1-Ease(5.6f,6,t)),Vector3.zero);

            // 오른발을 내디딜 때 왼발에서 지지를 옮긴다. 대기 자세로 돌아오면서 보폭을 회수한다.
            if (t < 1.36f)
            {
                float left = 1.09f-Local(footL).z;
                float right = 2.13f-Local(footR).z;
                float stride = Lerp(left,right,Ease(.22f,.4f,t));
                float heel = Min(Local(footL).y,Local(footR).y);
                body.Facing.position += (basis*Vector3.forward*stride -
                    Vector3.up*Clamp(heel-.423f,0,.115f))*(1-Ease(.96f,1.36f,t));
            }
            if(Crossed(.36f)) particles.Impact(footR.position,.36f,.48f,true);
            if(Crossed(1.15f)) particles.Impact(footL.position,1.15f,.42f,true);
            Footprint(footL);
            Footprint(footR);
            // 위턱의 전방과 벌어진 아래턱 사이에서 시작해 불길이 입 안에서 끊기지 않게 한다.
            var axis=(head.forward-jaw.up).normalized;
            var mouth=jaw.position+axis*.57f;
            float flicker=.93f+.07f*Sin(41*t)+.042f*Sin(65*t);
            float glow=Ease(2.29f,2.94f,t)*(1-Ease(4.87f,5.53f,t))*flicker;
            float fire=Ease(3.015f,3.13f,t)*tail;
            heat.transform.position=mouth+axis*.06f;
            heat.intensity=glow*(8+fire*25);
            bounce.transform.position=mouth+axis*(1.3f+2.35f*exhale);
            bounce.intensity=fire*flicker*109;
            float duck=Ease(2.76f,3.12f,t);
            if(t<1.43f)
                Frame(new Vector3(-6.93f+t*1.97f,1.79f+t*.3f,9.12f+t*.84f),
                    new Vector3(.54f-.36f*t,2.35f+.095f*t,2.28f),39-1.18f*t);
            else if(t<3.11f)
                Frame(new Vector3(-2.93f+.6f*inhale,3.25f-inhale,7.42f+.73f*inhale),
                    Local(head)+new Vector3(0,.05f,.55f),31+3*inhale,-2*duck);
            else if(t<4.18f)
                Frame(new Vector3(-4.75f-(t-3.11f)*2,1.37f,8.65f),
                    new Vector3(0,2.16f,5.34f),36+4*(t-3.11f),2,Jolt(3.12f)*.68f);
            else
            {
                float retreat=Ease(4.17f,5.77f,t);
                Frame(new Vector3(-1.41f-retreat*1.36f,1.35f-.87f*Ease(4.18f,4.46f,t)+1.46f*retreat,10.68f+1.75f*retreat),
                    new Vector3(0,2.05f+1.1f*fold,3.5f),46-7*retreat,-3*(1-retreat),
                    .14f*tail, Ease(5.63f,6.4f,t));
            }
            Caption("불 뿜는다! 엎드려!",Ease(1.49f,1.64f,t)*(1-Ease(2.98f,3.13f,t)));
            particles.Air(t,World(0,0,4.7f),(.15f+glow*.68f+.7f*exhale)*(1-Ease(5.1f,6.15f,t)),true);
            particles.Fire(mouth,axis,t,glow,fire,(.15f+9*exhale)*tail);
            if(Crossed(3.08f)) particles.Impact(footL.position,3.08f,.59f,true);
            if(Crossed(5.25f)) particles.Impact(footR.position,5.25f,.62f,true);
            last=t;
        }

        void Fall(float t)
        {
            const float hit=.94f;
            float impactPose=dragon ? .69f : .303f;
            float p=t<hit ? impactPose*Pow(t/hit,1.43f) :
                Lerp(impactPose,.999f,InverseLerp(hit+.063f,dragon?1.93f:2.42f,t));
            body.DefeatTime=p*body.DeathLength;
            float settle=Ease(.86f,2.8f,t);
            // 입과 손끝보다 몸통에 무게가 실리도록 쓰러진 뒤에만 살짝 가라앉힌다.
            if(!dragon)
            {
                // 피벗에서 루트 이동이 추출돼도 넘어지는 동안 두 발이 앞으로 쓸려가지 않는다.
                float z=(Local(footL).z+Local(footR).z)*.5f;
                body.Facing.position-=basis*Vector3.forward*((z+.35f)*Ease(.25f,.56f,t));
                Footprint(footL);
                Footprint(footR);
            }
            float contact=Ease(.8f,1.16f,t);
            body.Facing.position-=Vector3.up*((dragon ? .22f : .32f)*contact);
            particles.Contact(head.position,1.34f,contact);
            particles.Contact(hand.position,1.3f,contact);
            particles.Contact(World(0,0,dragon?1:-2.58f),2.56f,contact);
            particles.Contact(World(dragon?-1.8f:0,0,dragon?2.7f:-1.12f),1.84f,contact);
            float drop=Ease(.19f,1.11f,t);
            float shock=Jolt(hit)*1.36f+.45f*Jolt(1.14f);
            if(Crossed(hit))
            {
                particles.Impact(head.position,hit,1.21f,dragon);
                particles.Impact(hand.position,hit+.11f,1,dragon);
                particles.Impact(World(0,0,dragon?1:-2.6f),hit,.9f,dragon);
            }
            if(dragon)
            {
                Frame(new Vector3(3.3f-4.4f*settle,2.2f-1.17f*drop+1.35f*settle,13-2*settle),
                    new Vector3(-.6f-1.88f*drop,3.55f-2.25f*drop,2.1f+1.26f*drop),41-6*settle,0,shock);
                particles.Air(t,head.position,1-Ease(.81f,2.78f,t),true);
                heat.transform.position=jaw.position+Vector3.up*.16f;
                heat.intensity=6*(1-Ease(.3f,2,t));
            }
            else
            {
                Frame(new Vector3(6.4f+1.56f*drop-.44f*settle,1.92f+1.35f*settle,3.6f-2.21f*drop-2.8f*settle),
                    new Vector3(0,2.5f-1.69f*drop,-.31f-2.19f*drop),39-3*settle,0,shock);
                particles.Air(t,World(0,0,-3.8f),.67f,false);
            }
            last=t;
        }
    }
}

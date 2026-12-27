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
            if(Crossed(.56f)) particles.Impact(footL.position,.56f,.79f);
            if(Crossed(1.45f)) particles.Impact(footR.position,1.45f,1);
            if(Crossed(3.67f)) particles.Impact(footR.position,3.67f,.77f);
            if(Crossed(3.98f)) particles.Impact(hand.position,3.98f,.91f,false,true);
            if(Crossed(5.32f)) particles.Impact(footL.position,5.32f,.65f);
            // 먼저 발의 무게를 보여 준 다음 두 번째 디딤에 맞춰 얼굴까지 올려 잡는다.
            float hit=Jolt(3.98f);
            if(t<.82f)
            {
                float glide=Ease(-.4f,1.17f,t);
                Frame(new Vector3(-3.62f+.73f*glide,.53f,1.28f+.48f*glide),
                    new Vector3(-.5f,.78f,-2.66f+1.61f*glide),32+4*glide,-2,Jolt(.56f)*.8f);
            }
            else if(t<1.67f)
            {
                float lift=Ease(.57f,1.87f,t);
                Frame(new Vector3(-4.75f+2.04f*lift,.88f+.41f*lift,4.77f+1.02f*lift),
                    new Vector3(.27f,2.23f+.76f*lift,-.94f+1.08f*lift),44-3*lift,1,Jolt(1.45f)*.84f);
            }
            else if(t<2.68f)
            {
                float gaze=Ease(1.34f,2.95f,t);
                Frame(new Vector3(1.92f-.97f*gaze,3.66f-.31f*gaze,3.79f-.49f*gaze),
                    Local(head)+new Vector3(-.08f,.01f,.33f),27-2*gaze);
            }
            else
            {
                float dodge=Ease(3.78f,4.04f,t);
                float recover=Ease(4.31f,5.66f,t);
                float pull=Ease(2.68f,3.74f,t);
                var eye=new Vector3(-2.94f+1.75f*pull+1.26f*dodge+1.28f*recover,
                    1.09f+.99f*pull-1.52f*dodge+1.61f*recover,6.25f+.05f*pull-.94f*dodge+2.85f*recover);
                Frame(eye,new Vector3(-.18f,2.85f-.77f*dodge+.63f*recover,.7f+1.25f*dodge),
                    41+18*dodge-19*recover,-1.8f*(1-pull)-5.4f*dodge*(1-recover),hit*.91f,Ease(5.29f,6.4f,t));
            }
            float gust=Ease(3.81f,4.38f,t);
            particles.Canopy(origin,basis,t,1-Ease(5.05f,5.93f,t));
            particles.Glint(head,false,(.18f+.82f*Ease(1.86f,2.18f,t))*(1-Ease(3.17f,4.31f,t)));
            particles.Leaves(origin,basis,t,gust,1-Ease(5,5.95f,t));
            particles.Air(t,origin,.79f*(1-Ease(5,6,t)),false);
            last=t;
        }

        void Fall(float t)
        {
            const float hit=.94f;
            float impactPose=dragon ? .69f : .303f;
            float p=t<hit ? impactPose*Pow(t/hit,1.43f) :
                Lerp(impactPose,.999f,InverseLerp(hit+.063f,dragon?1.93f:2.42f,t));
            body.DefeatTime=p*body.DeathLength;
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
            float drop=Ease(.37f,1.04f,t);
            float shock=Jolt(hit)*1.36f+.45f*Jolt(1.14f);
            if(Crossed(hit))
            {
                particles.Impact(head.position,hit,1.21f,dragon);
                particles.Impact(hand.position,hit+.11f,1,dragon);
                particles.Impact(World(0,0,dragon?1:-2.6f),hit,.9f,dragon);
            }
            // 몸을 지면까지 따라가고 충격의 첫 반동이 끝나면 마지막 숨을 가까이에서 담는다.
            var face=Local(head);
            float drift=Ease(1.05f,3.14f,t);
            if(dragon)
            {
                // 강화된 흑룡이 마지막으로 목을 젖힐 때도 뿔과 턱이 화면 안에 남는다.
                float recoil=Ease(.51f,.78f,t)*(1-Ease(.81f,1.07f,t));
                if(t<1.48f)
                    Frame(new Vector3(2.84f-3.62f*drop,2.85f-1.63f*drop,12.79f-.93f*drop),
                        new Vector3(-.43f-1.97f*drop,3.46f-2.29f*drop+.48f*recoil,2.32f+1.13f*drop),
                        40-3*drop+3.3f*recoil,0,shock);
                else
                    Frame(face+new Vector3(4.16f-.59f*drift,1.21f-.47f*drift,.86f-1.73f*drift),
                        face+new Vector3(.31f,.08f,.36f),32-5*drift,1-drift);
                particles.Air(t,head.position,1-Ease(.81f,2.78f,t),true);
                var axis=(head.forward-jaw.up).normalized;
                var muzzle=jaw.position+axis*.52f;
                muzzle.y=Max(muzzle.y,Ground(muzzle)+.19f);
                float sigh=Ease(1.36f,1.66f,t)*(1-Ease(1.69f,2.38f,t));
                heat.transform.position=muzzle+Vector3.up*.14f;
                heat.intensity=8*(1-Ease(.3f,1.47f,t))+sigh*9;
                particles.LastBreath(muzzle,axis,t,sigh);
            }
            else
            {
                float reach=1-Ease(.66f,1.04f,t);
                if(t<1.49f)
                    Frame(new Vector3(5.98f+1.01f*drop,2.25f-.59f*drop,3.41f-2.33f*drop),
                        new Vector3(0,2.91f-1.89f*drop+.23f*reach,-.21f-2.1f*drop),
                        39-3*drop+2.7f*reach,1.2f*drop,shock);
                else
                    Frame(new Vector3(3.52f-.41f*drift,2.57f+.33f*drift,-6.73f+.77f*drift),
                        face+new Vector3(.05f,.06f,.36f),34-5*drift,1.4f*(1-drift));
                particles.Canopy(origin,basis,t,(1-Ease(.78f,1.47f,t))*.89f);
                particles.Leaves(World(0,0,-3.6f),basis,t+.7f,contact,.93f);
                particles.Air(t,World(0,0,-3.8f),.67f,false);
            }
            particles.Glint(head,dragon,(1-Ease(1.61f,2.36f,t))*(.73f+.37f*Jolt(1.83f)),Ease(1.79f,2.55f,t));
            last=t;
        }
    }
}

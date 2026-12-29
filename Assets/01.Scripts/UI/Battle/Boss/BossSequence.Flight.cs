using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossSequence
    {
        const float RearTouch = 2.92f, ClawTouch = 3.10f;
        AnimationClip sail, beat, land, flame;
        Transform airRoot, spine, heelL, heelR;
        Quaternion groundFacing;
        float gateTime;

        bool PrepareArrival(AnimationClip glide, AnimationClip flight, AnimationClip landing)
        {
            if (!body.AddPresentationClip(glide) || !body.AddPresentationClip(flight) ||
                !body.AddPresentationClip(landing)) return false;
            sail=glide;
            beat=flight;
            land=landing;
            flame=body.Attack;
            airRoot=body.Facing;
            groundFacing=airRoot.localRotation;
            foreach (var bone in airRoot.GetComponentsInChildren<Transform>(true))
            {
                if (bone.name=="YoungDragonSpine2") spine=bone;
                else if (bone.name=="LLegPoint") heelL=bone;
                else if (bone.name=="RLegPoint") heelR=bone;
            }
            return spine && heelL && heelR;
        }

        void RestoreFacing()
        {
            if (airRoot) airRoot.localRotation=groundFacing;
        }

        // 직선과 원호의 접선 속도를 잇는다. 마지막 날갯짓에 수평 속도를 0까지 줄인다.
        static Vector3 Approach(float t, out float yaw)
        {
            const float start=.86f, turn=2.06f, radius=9.3f;
            const float speed=radius*PI*.5f/(turn-start);
            const float run=speed*(RearTouch-turn)*.5f;
            float angle=InverseLerp(start,turn,t)*PI*.5f;
            yaw=angle*Rad2Deg-90;
            float coast=1-InverseLerp(turn,RearTouch,t);
            float x=radius*(1-Sin(angle))+speed*Max(0,start-t);
            float z=-radius*Cos(angle)-run*coast*coast;
            float drop=InverseLerp(2.14f,RearTouch,t);
            float y=11.5f-3.5f*Ease(.11f,1.91f,t)-.83f*Ease(1.54f,2.22f,t);
            y+=.28f*Sin(6.82f*(t-.53f))*(1-Ease(1.89f,2.32f,t));
            return new Vector3(x,y-4.32f*drop*drop,z);
        }

        void TouchDown(float t)
        {
            var track=Approach(t,out float yaw);
            float bank=Ease(.31f,1.12f,t)*(1-Ease(1.36f,2.19f,t));
            float pull=Ease(1.55f,2.19f,t)*(1-Ease(2.46f,ClawTouch,t));
            float pitch=10*bank-8*pull;
            airRoot.localRotation=groundFacing*Quaternion.Euler(pitch,yaw,-34*bank);
            if (t<1.68f)
            {
                float stroke=Repeat((t-.53f)/.93f,1);
                body.SamplePresentation(sail,Repeat(.36f+t*.7f,sail.length),1,beat,stroke*beat.length,
                    Ease(.65f,1.11f,t),Vector3.zero,null,true);
            }
            else
            {
                // IdleLanding의 58프레임에 뒷발이 멎는다. 62프레임에 앞발을 내리고 64프레임까지 눌린다.
                float landPose=t<RearTouch ? Lerp(.397f,.725f,InverseLerp(1.68f,RearTouch,t)) :
                    t<ClawTouch ? Lerp(.725f,.775f,InverseLerp(RearTouch,ClawTouch,t)) :
                    t<3.23f ? Lerp(.775f,.8f,InverseLerp(ClawTouch,3.23f,t)) :
                    t<3.97f ? Lerp(.8f,.903f,InverseLerp(3.23f,3.97f,t)) :
                    Lerp(.903f,1,InverseLerp(3.97f,4.43f,t));
                float pose=landPose*land.length;
                if (t<2.12f)
                    body.SamplePresentation(beat,Repeat((t-.53f)/.93f,1)*beat.length,1,land,pose,
                        Ease(1.68f,2.12f,t),Vector3.zero,null,true);
                else
                {
                    // 숨을 들이쉴 때 미리 입을 벌린다. 불덩이를 압축할 때만 목의 진행을 늦춘다.
                    float roar=t<4.18f ? .183f*Ease(3.61f,4.18f,t) : t<4.69f ?
                        Lerp(.183f,.213f,InverseLerp(4.18f,4.69f,t)) : t<4.91f ?
                        Lerp(.213f,.32f,InverseLerp(4.69f,4.91f,t)) : t<5.36f ?
                        Lerp(.32f,.72f,InverseLerp(4.91f,5.36f,t)) : Lerp(.72f,.999f,InverseLerp(5.36f,5.94f,t));
                    float weight=Ease(3.64f,4.16f,t)*(1-Ease(5.68f,6.1f,t));
                    body.SamplePresentation(land,pose,1-Ease(4.34f,4.62f,t),flame,flame.length*roar,
                        weight,Vector3.zero,null,t<RearTouch);
                }
            }
            // 날개가 몸통보다 아래로 내려오는 구간에도 등뼈를 중심으로 비행한다.
            if (t<RearTouch)
            {
                var chest=Local(spine);
                float approach=Ease(2.37f,RearTouch,t);
                float left=1-InverseLerp(2.46f,RearTouch,t);
                float clearance=4.35f*left;
                var delta=track-chest;
                delta.x=Lerp(delta.x,track.x,approach);
                delta.z=Lerp(delta.z,track.z,approach);
                delta.y=Max(0,Lerp(delta.y,clearance,Ease(2.71f,RearTouch,t)));
                airRoot.position+=basis*delta;
            }
        }

        // 머리뼈의 로컬 좌표에서 윗니와 아랫니 사이를 잡는다. 불길은 턱에 맞춰 회전한다.
        Vector3 Ember(float open) => head.TransformPoint(new Vector3(0,Lerp(.099f,.144f,open),Lerp(.376f,.432f,open)));

        Transform throat, nape, atlas;

        bool LinkNeck()
        {
            if (throat && nape && atlas) return true;
            for (var joint=head.parent; joint; joint=joint.parent)
            {
                if (joint.name=="YoungDragonNeck3") atlas=joint;
                else if (joint.name=="YoungDragonNeck2") nape=joint;
                else if (joint.name=="YoungDragonNeck1") { throat=joint; break; }
            }
            return throat && nape && atlas;
        }

        // 목뼈 길이와 어깨의 원래 움직임을 유지한다. 머리가 뒤로 밀릴 때 목이 활처럼 휜다.
        void BendNeck(Vector3 goal,float weight,Vector3 lateral)
        {
            var start=throat.position;
            var span=goal-start;
            float a=Vector3.Distance(start,nape.position);
            float b=Vector3.Distance(nape.position,atlas.position);
            float c=Vector3.Distance(atlas.position,head.position);
            if (Min(Min(a,b),c)<.001f || span.sqrMagnitude<.001f) return;
            var dir=span.normalized;
            float length=a+b+c;
            float distance=Clamp(span.magnitude,.46f*length,length-.00025f);
            float fold=a+b-.235f*(length-distance);
            // 두 삼각형을 같은 평면에 풀어 목의 굽힘을 세 마디에 분배한다.
            Vector3 Joint(Vector3 v,float reach,float first,float last)
            {
                float along=(reach*reach+first*first-last*last)/(2f*reach);
                float lift=Sqrt(Max(0,first*first-along*along));
                return start+v*along+Vector3.Cross(v,lateral).normalized*lift;
            }
            var upper=Joint(dir,distance,fold,c);
            var middle=Joint((upper-start).normalized,fold,a,b);
            void Aim(Transform joint,Transform next,Vector3 to)
            {
                var delta=Quaternion.FromToRotation(next.position-joint.position,to-joint.position);
                joint.rotation=Quaternion.Slerp(Quaternion.identity,delta,weight)*joint.rotation;
            }
            Aim(throat,nape,middle);
            Aim(nape,atlas,upper);
            Aim(atlas,head,start+dir*distance);
        }

        // 분사축과 목의 반동을 분리한다. 날개와 다리 동작은 계속 재생한다.
        Vector3 SprayDirection(float angle)
        {
            float a=angle*Deg2Rad;
            return basis*new Vector3(0,Sin(a),Cos(a));
        }

        void Brace(float age,float weight,Vector3 rest,float pitch,float opening,float force)
        {
            if (weight<=0 || !head || !jaw || !LinkNeck()) return;
            age=Max(0,age);
            var side=basis*Vector3.right;
            var axis=SprayDirection(pitch);
            var lift=Vector3.Cross(axis,side);
            // 첫 압력에 목이 접히고 뒤늦게 근육으로 눌러 버틴다.
            float kick=Ease(0,.092f,age)*(1-Ease(.092f,.304f,age));
            float push=Ease(.105f,.283f,age)*(1-Ease(.28f,.43f,age));
            float strain=Ease(.042f,.143f,age)*(1-Ease(.61f,.85f,age));
            float shake=strain*(.72f*Sin(age*61+.76f*Sin(19*age))+.39f*Sin(age*83+.45f));
            float buzz=strain*(.65f*Sin(48*age+1.38f)+.48f*Sin(72*age));
            float recoil=.274f*kick-.052f*push+.036f*strain+.032f*shake;
            float rise=.044f*kick-.024f*push+.014f*buzz;
            var target=rest+force*(-axis*recoil+lift*rise+side*(.018f*buzz));
            var skull=head.rotation;
            BendNeck(target,weight,side);
            // 반동을 머리와 턱에 서로 다른 위상으로 남긴다. 불기둥의 높이는 유지한다.
            float tilt=force*(1.44f*kick-.79f*push+.48f*buzz);
            var snout=SprayDirection(pitch+opening+tilt);
            var facing=Quaternion.AngleAxis(.61f*shake,snout)*Quaternion.LookRotation(snout,-lift);
            head.rotation=Quaternion.Slerp(skull,facing,weight);
            var lower=SprayDirection(pitch-opening+tilt+.81f*shake);
            var delta=Quaternion.FromToRotation(-jaw.up,lower);
            jaw.rotation=Quaternion.Slerp(Quaternion.identity,delta,weight)*jaw.rotation;
        }

        void Gather(Vector3 mouth,Vector3 axis,float t,float start,float ignite,float strength)
        {
            float u=InverseLerp(start,ignite,t);
            float pinch=Ease(.76f,.958f,u);
            float pop=Jolt(ignite);
            float pull=Ease(0,.42f,u)*(1-Ease(.84f,.999f,u));
            float ball=Ease(.27f,.76f,u)*(1-Ease(ignite,ignite+.095f,t));
            if(pull<=0&&ball<=0&&pop<=.001f)return;
            float dark=ball*strength;
            key.intensity*=1-.53f*dark;
            edge.intensity*=1-.48f*dark;
            grade.postExposure.Override(grade.postExposure.value-.85f*dark+.64f*pop);
            particles.Inhale(mouth,axis,t,pull,ball,pinch,strength);
            heat.intensity+=pop*27;
        }

        void Arrival(float t)
        {
            // 지도 원이 열리는 동안에도 먼 하늘에서 날아온다. 지도 전환이 없으면 바로 본 궤도에서 시작한다.
            if (!started) gateTime += Min(.07f, BattleOrnament.FrameStep);
            float preRoll = gateTime > 0 ? 1.18f*Exp(-1.72f*gateTime)*(1-Ease(-.08f,.91f,t)) : 0;
            TouchDown(t-preRoll);
            const float ignite=4.73f;
            float inhale=Ease(3.7f,4.53f,t);
            float burst=Ease(ignite,ignite+.068f,t);
            float tail=1-Ease(5.22f,5.57f,t);
            float thud=.73f*Jolt(RearTouch)+1.39f*Jolt(ClawTouch);
            const float direction=-2.15f;
            float brace=Ease(4.39f,4.71f,t)*(1-Ease(5.57f,5.99f,t));
            Brace(t-ignite,brace,World(.02f,2.055f,4.159f),direction,15.3f,1);
            var chest=Local(spine);
            var face=Local(head);
            var axis=Vector3.Slerp((head.forward-jaw.up).normalized,SprayDirection(direction),brace);
            var mouth=Ember(Ease(3.91f,4.23f,t)*(1-Ease(5.57f,5.86f,t)));
            mouth+=head.forward*(.041f*Ease(4.05f,4.47f,t)-.064f*Ease(4.48f,4.68f,t)+.071f*burst);
            if(t<1.22f)
            {
                float u=(t-.46f*preRoll)/1.22f;
                var eye=new Vector3(2.58f+u*1.71f,4.73f-.67f*u,5.13f-1.86f*u);
                var mark=chest+new Vector3(-5.09f+7.37f*u,-.3f+.48f*u,.34f);
                Frame(eye,mark,34-3*u,2.4f-5.1f*u);
                particles.Storm(World(11.67f,10.88f,-21.7f),basis,t-.44f,1-Ease(.96f,1.22f,t));
            }
            else if(t<2.08f)
            {
                // 날개 너머로 성벽과 착지 지점을 내려다본다.
                float rush=Ease(1.07f,2.25f,t);
                var eye=new Vector3(3.45f-7.44f*rush,18.02f-5.38f*rush,-19.53f+5.87f*rush);
                Frame(eye,Vector3.Lerp(chest,face,.44f),50-8*rush,9-16*rush,.29f*Jolt(1.52f));
                float lead=chest.y*(1.14f-.24f*rush);
                particles.PassOver(World(chest.x-.26f*lead,0,chest.z+lead),
                    basis*Quaternion.Euler(0,-48*(1-rush),0),t);
            }
            else if(t<3.64f)
            {
                float pull=Ease(1.97f,3.02f,t);
                float hit=Ease(ClawTouch,3.21f,t)*(1-Ease(3.21f,3.61f,t));
                float push=Ease(3.02f,3.6f,t);
                var eye=new Vector3(-4.32f+.32f*pull-.46f*push,1.62f-.83f*pull-.31f*hit,9.35f-.67f*pull+hit*.31f-1.05f*push);
                float headroom=.31f*Ease(2.47f,2.76f,t)*(1-Ease(2.89f,3.1f,t));
                var at=new Vector3(.03f,6.31f-4.35f*Ease(2.48f,3.15f,t)-.31f*hit-.32f*push+headroom,chest.z*.57f+1.12f);
                Frame(eye,at,51+3*pull-3*hit-19*push,1.69f-2*pull,thud);
            }
            else if(t<4.72f)
            {
                float rise=Ease(3.52f,4.77f,t);
                float coil=Ease(4.39f,4.68f,t);
                var focus=Quaternion.Inverse(basis)*(mouth-origin);
                Frame(new Vector3(-3.63f+.94f*rise,1.91f+.54f*rise-.88f*brace,7.57f-.37f*rise+.14f*coil),
                    Vector3.Lerp(face+new Vector3(-.11f,-.07f,.51f),focus,.88f*inhale),
                    31-2.2f*rise-1.6f*coil,-1.38f*rise,Jolt(ignite)*.76f);
            }
            else
            {
                float pull=Ease(5.49f,6.025f,t);
                Frame(new Vector3(-5.27f+2.31f*pull,1.58f+.55f*pull,8.64f+3.03f*pull),
                    new Vector3(0,2.24f+.8f*pull,4.75f-1.92f*pull),36+10*pull,-1.3f*(1-pull),
                    Jolt(ignite)*.19f,Ease(5.58f,6.4f,t));
            }
            float flight=1-Ease(2.39f,3.21f,t);
            var back=spine.position;
            key.transform.position=Vector3.Lerp(World(-3.1f,4.52f,3.45f),back+basis*new Vector3(-4,3.21f,3.83f),flight);
            edge.transform.position=Vector3.Lerp(World(2.6f,5.1f,-1.67f),back+basis*new Vector3(1.62f,3.42f,-3.34f),flight);
            key.intensity*=.42f+.58f*Ease(.93f,1.87f,t);
            edge.intensity+=Jolt(.44f)*542+thud*43;
            float glow=(.09f*flight+.7f*inhale)*(1-Ease(5.34f,5.84f,t))*(.92f+.08f*Sin(41*t));
            float fire=burst*tail;
            heat.transform.position=mouth+axis*.085f;
            heat.intensity=glow*(1.57f+fire*13);
            bounce.transform.position=mouth+axis*(.87f+2.22f*burst);
            bounce.intensity=fire*116+inhale*(1-burst)*5;
            if(Crossed(RearTouch)) particles.Impact((heelL.position+heelR.position)*.5f,RearTouch,1.3f,true);
            if(Crossed(ClawTouch))
            {
                particles.Impact(footL.position,ClawTouch,1.11f,true);
                particles.Impact(footR.position,ClawTouch,.97f,true);
            }
            if(t>2.35f)
            {
                Footprint(footL);
                Footprint(footR);
                Footprint(heelL);
                Footprint(heelR);
            }
            var groundTrack=Vector3.Lerp(back,World(0,0,.57f),Ease(2.77f,ClawTouch,t));
            particles.Downwash(groundTrack,basis,t-ClawTouch,1-Ease(4.44f,5.33f,t));
            particles.Glint(head,true,(.19f+.23f*Ease(2.39f,3.13f,t)+inhale*.5f)*(1-Ease(4.51f,4.79f,t)));
            Gather(mouth,axis,t,3.79f,ignite,.91f);
            particles.Air(t,World(0,0,4.7f),(.19f+glow*.51f+.72f*burst)*(1-Ease(5.17f,6.13f,t)),true);
            particles.Fire(mouth,axis,t,glow*(.23f+.77f*burst),fire,9.44f*Ease(ignite,4.86f,t)*tail);
            last=t;
        }
    }
}

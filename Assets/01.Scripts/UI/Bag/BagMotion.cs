using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal struct BagMotion
    {
        struct Spring
        {
            float value;
            internal float speed;
            // 감쇠 진동의 해를 사용해 프레임 간격에 따른 반동 차이 방지
            internal float Follow(float target,float hz,float decay,float dt)
            {
                float w=2*PI*hz, a=w*decay, b=w*Sqrt(1-decay*decay);
                float u=value-target,v=(speed+a*u)/b;
                float phase=b*dt,c=Cos(phase),s=Sin(phase),q=Exp(-a*dt);
                float offset=q*(u*c+v*s);
                speed=q*b*(v*c-u*s)-a*offset;
                return value=target+offset;
            }
        }

        Spring lead,breath,pull,tassel,key,star,focus;
        Vector2 velocity;

        internal void Follow(ref BagPose pose,BagPose goal,float dt,float smoothing)
        {
            float ease=1-Exp(-dt*8.5f);
            pose.gaze=Vector2.SmoothDamp(pose.gaze,goal.gaze,ref velocity,smoothing,19f,dt);
            pose.smile=Lerp(pose.smile,goal.smile,ease);
            pose.brow=Lerp(pose.brow,goal.brow,ease);
            pose.squint=Lerp(pose.squint,goal.squint,ease);
            pose.wide=Lerp(pose.wide,goal.wide,1-Exp(-dt*14));
            pose.magnify=Lerp(pose.magnify,goal.magnify,1-Exp(-dt*22));
            pose.pupil=Clamp(focus.Follow(goal.pupil,3.2f,.66f,dt),-.37f,.51f);
            pose.mouth=Lerp(pose.mouth,goal.mouth,1-Exp(-dt*38));
            // 보간 속도의 작은 변화가 매 프레임 눈꺼풀 그림을 바꾸지 않게 한다.
            pose.blink=Clamp01(Max(goal.blink,.31f*pose.squint));
            pose.lean=lead.Follow(goal.lean-.38f*pose.gaze.x,2.12f,.74f,dt);
            pose.rise=breath.Follow(goal.rise-.58f*pose.gaze.y+.46f*pose.mouth,2.9f,.7f,dt);

            float momentum=Clamp(.52f*lead.speed+.12f*breath.speed,-6,6);
            pose.zip=Clamp(pull.Follow(-.82f*momentum+2.1f*pose.smile+pose.mouth*5.5f,3.15f,.43f,dt),-5.5f,6.5f);
            pose.tassel=Clamp(tassel.Follow(-momentum*.96f,2.45f,.48f,dt),-4.6f,4.6f);
            pose.key=Clamp(key.Follow(-momentum*1.31f,2.06f,.44f,dt),-6,6);
            pose.star=Clamp(star.Follow(-.82f*momentum,1.85f,.51f,dt),-3.6f,3.6f);
        }
    }
}

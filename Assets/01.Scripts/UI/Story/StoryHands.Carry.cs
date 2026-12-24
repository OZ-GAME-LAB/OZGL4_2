using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal partial struct StoryHands
    {
        internal const float TouchFingers=.23f,CloseGrip=.438f,PullUp=1.39f;
        internal string RescueCel=>touchPressure<TouchFingers?"rescuer":touchPressure<CloseGrip?"inReach":"heldTight";
        internal void Carry(float hold,bool still)
        {
            touchPressure=still && hold>0?PullUp:hold;
            cel=RescueCel;
        }
    }

    public sealed partial class StoryForeground
    {
        // 청록색 소매가 먼저 나오고, 선택한 순간에야 왼손이 앞으로 나간다.
        // 무게가 실리는 순간의 세 자세는 엄지 덧댄 위치와 손목을 기준으로 맞춘다.
        void Rescue(VertexHelper v)
        {
            float t=hand.t;
            float since=hand.touchPressure;
            if(since<StoryHands.TouchFingers){
                const float split=802f/1672;
                float arrive=Ease(t,.025f,.65f),ready=Ease(t,.37f,.86f);
                float meet=Ease(since,0,.25f);
                float tilt=1-Ease(since,.1f,.27f);
                float w=2420-116*meet;
                float height=w*941/1672;
                var teal=new Rect(960-w*.5f-365*(1-arrive)+365*meet,
                    531-height*.5f-166*(1-arrive)+156*meet,w*split,height);
                var left=new Rect(960-w*(.5f-split)+447*(1-ready)-354*meet,
                    557-height*.5f+179*(1-ready)-165*meet,w*(1-split),height);
                Stamp(v,left,new Rect(split,0,1-split,1),new Color(.94f,.91f,.86f),-2*tilt,true);
                Stamp(v,teal,new Rect(0,0,split,1),new Color(.98f,.97f,.94f),-2.5f*tilt,true);
                return;
            }
            bool closed=since>=StoryHands.CloseGrip;
            float catchUp=Ease(since,.212f,.43f);
            float load=Pulse(since,.535f,.143f);
            float lift=Ease(since,.53f,1.19f);
            float settle=Pulse(since,1.17f,.133f);
            float angle=1.8f*load+3*(1-catchUp)-6.2f*lift+.43f*settle;
            float settleGrip=Ease(since,.434f,.88f);
            float centerX=(closed?Lerp(1148,936,settleGrip):1003)+load*16-lift*90;
            float centerY=(closed?491:457)+load*73-lift*92+9*settle;
            float width=(closed?Lerp(2378,2185,settleGrip):2215)+261*lift;
            var box=new Rect(0,0,width,width*941/1672);
            box.center=new Vector2(centerX,centerY);
            Stamp(v,box,new Rect(0,0,1,1),new Color(.96f,.94f,.92f),angle,true);
        }
    }
}

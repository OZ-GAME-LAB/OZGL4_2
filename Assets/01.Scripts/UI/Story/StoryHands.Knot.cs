using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal partial struct StoryHands
    {
        // 13층에서 만든 고리와 15층에서 풀어 내는 별이 같은 안감, 같은 바늘구멍을 쓴다.
        internal bool Binding=>key is "chooseStar" or "thumbWind";
        float TieTime=>key=="thumbWind"?t:0;
        float Threaded=>Ease(TieTime,.34f,.84f);
        float LoopPull=>Ease(TieTime,.79f,1.287f);
        float CheckKnot=>Ease(TieTime,1.43f,1.99f);
        float BounceKnot=>Beat(TieTime,1.34f,.066f);
        float ReleaseTail=>Ease(TieTime,1.28f,1.747f);

        // 검을 놓은 뒤에도 오른손 검지의 금실은 버클과 이어져 있다.
        internal void DropBlade()
        {
            float drop=Ease(t,.056f,.459f);
            float age=t-.426f;
            float fall=Clamp01(age/.519f);
            float skid=Ease(age,.51f,.869f);
            float pull=Ease(age,.159f,.884f);
            float rattle=Beat(t,.533f,.078f);
            var grip=new Vector2(1662-69*drop+303*pull,838+66*drop+508*pull-16*rattle);
            turn=-4+7*drop-14*pull+2*rattle;
            cel=age<0?"steadySword":"looseGrip";
            Pin(1547,1261,607,grip);
            if(age<0 || age>.895f)return;
            spin=3-11*fall+4*skid;
            var hilt=new Vector2(1491-89*fall-71*skid,801+281*fall*fall+308*skid-32*Sin(skid*PI));
            float width=1547-172*fall;
            blade=new Rect(0,0,width,width*941/1672);
            blade.center=hilt-Spin(new Vector2(310,39)*(width/1672),spin);
        }

        // 손가락이 펴지면 손등을 따라 올이 벌어진다. 두 고리의 양 끝은 장갑 실루엣에서
        // 돌아가고, 팔이 화면 아래로 내려가도 버클과 이어진 같은 금실이 남는다.
        StoryCord FingerBinding(int turnIndex)
        {
            // 장갑 원화 두 장에서 검지 첫 마디의 양 가장자리를 따른다.
            float d=turnIndex*15;
            if(cel=="steadySword")
                return new StoryCord(Hand(1034+d,418-7*turnIndex),Hand(1036+d,395-7*turnIndex),
                    Hand(1074+d,395-6*turnIndex),Hand(1094+d,425-4*turnIndex));
            return new StoryCord(Hand(879+d,359),Hand(856+d,372),
                Hand(857+d,401+4*turnIndex),Hand(880+d,418+8*turnIndex));
        }
        void HangingGold(VertexHelper v,Vector2 hand,float left,float opacity)
        {
            var start=eye+new Vector2(3,4);
            var near=start+new Vector2(32+59*left,241+85*left);
            var low=hand+new Vector2(-241,104+63*left);
            var gold=new StoryCord(start,near,low,hand);
            gold.Life(v,9.21f,false,1,opacity);
        }
        void Unhand(VertexHelper v)
        {
            float close=Ease(t,.489f,1.21f);
            HangingGold(v,FingerBinding(0).d,close,1);
            for(int i=0;i<2;i++)FingerBinding(i).Life(v,9.35f);
        }

        void PrepareLoop()
        {
            float a=Ease(TieTime,.031f,.77f);
            float l=LoopPull;
            float nudge=BounceKnot;
            float test=CheckKnot;
            float hover=key=="chooseStar"?Sin(3.72f*t):0;
            turn=-12+17*a-2*l-3.6f*test-2.2f*nudge;
            tip=new Vector2(343+187*a-8*l-59*test+2*hover+3*nudge,
                642-93*a-27*Sin(a*PI)+21*l+13*test+4*hover-7*nudge);
            frame=Fist(tip,new Vector2(551,235),turn,1.347f+.024f*a);
            cuff=new Vector2(1442-9*Sin(PI*a)-4*l,450+2*nudge+8*l);
            spin=-1.6f+.94f*a-.62f*l;
            blade=Fist(cuff,new Vector2(428,171),spin,1.374f);
        }
        Vector2 Thumb(float x,float y)=>
            frame.center+Spin(new Vector2(x-418,y-470.5f)*(frame.width/836),turn);
        Vector2 RingEnd(int i,bool lower)
        {
            var parked=lower?new Vector2(573+8*i,667-4*i):new Vector2(453+8*i,440-5*i);
            var onThumb=lower?Thumb(567+7*i,300-4*i):Thumb(511+7*i,218-4*i);
            float reach=.37f*Threaded+.63f*LoopPull;
            return Vector2.Lerp(parked,onThumb,reach);
        }
        StoryCord Ring(int i,bool front)
        {
            var a=RingEnd(i,false);
            var b=RingEnd(i,true);
            float pull=LoopPull;
            Vector2 left=front?new Vector2(145,-74):new Vector2(-176,44);
            Vector2 right=front?new Vector2(151,-95):new Vector2(-123,82);
            var first=front?Thumb(541+7*i,196-4*i):Thumb(471+7*i,235-4*i);
            var last=front?Thumb(603+7*i,265-4*i):Thumb(506+7*i,311-4*i);
            return new StoryCord(a,Vector2.Lerp(a+left,first,pull),Vector2.Lerp(b+right,last,pull),b);
        }
        internal Vector2 KnotSeat=>Ring(0,true).At(.565f);
        internal float KnotSag=>39+19*LoopPull-53*CheckKnot;

        Vector2 TagEye=>RingEnd(1,true)+new Vector2(93+106*LoopPull-139*ReleaseTail,
            66+87*LoopPull-66*ReleaseTail-23*BounceKnot+18*Sin(PI*ReleaseTail));

        void BackLoop(VertexHelper v)
        {
            for(int i=-1;i<=1;i++)Ring(i,false).Star(v,4,.73f);
            // 오른쪽 장갑 뒤로 넘어간 끈이 별실 꼬리를 당겼다가, 매듭이 앉은 다음 빠져나간다.
            float leave=Ease(TieTime,1.29f,2.11f);
            if(leave>=.999f)return;
            var head=TagEye+new Vector2(-13,-4);
            var tip=Vector2.Lerp(head,new Vector2(1293,1231),leave);
            tip.y-=42*Sin(leave*PI);
            var arc=new StoryCord(new Vector2(1285,1208),
                new Vector2(1049,933-125*LoopPull),tip+new Vector2(144,-41-33*leave),tip);
            arc.Strap(v,38,27,true,.96f);
        }
        void FrontLoop(VertexHelper v,Vector2 star)
        {
            var point=KnotSeat;
            for(int i=-1;i<=1;i++)Ring(i,true).Star(v,4.5f,1.26f);
            var main=StoryCord.Hang(point,star,KnotSag,8);
            main.Star(v,4.16f,1.19f);
            var end=TagEye;
            var under=RingEnd(1,true);
            float pull=LoopPull-ReleaseTail;
            var tail=StoryCord.Hang(under,end,24-21*pull,-33*(1-pull));
            tail.Star(v,3.96f,1.12f);
            StoryCord.Knot(v,end,new Vector2(.95f,.31f),7-2*ReleaseTail);
            var axis=(star-point).normalized;
            StoryCord.Knot(v,point,axis,7.4f+1.9f*LoopPull);
        }
    }
}

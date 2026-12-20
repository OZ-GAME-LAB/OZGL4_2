using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal partial struct StoryHands
    {
        // 13층에서 살짝 당겨 본 매듭은 흑룡이 쓰러지기 전부터 오른쪽 어깨끈에 걸려 있다.
        internal bool Poised=>key is "readyFall" or "catchFall";
        internal float Quiver=>key=="readyFall"?1-Ease(t,.27f,.92f):0;
        internal Vector2 WaitingEnd{
            get{
                var to=root+new Vector2(163+18*Quiver,54-71*Quiver);
                if(key=="readyFall")to+=new Vector2(6*Sin(5.41f*t),5*Sin(8.3f*t));
                return to;
            }
        }

        internal static float CatchClock(float age)
        {
            // 건너뛰기와 자동 진행이 같은 길이의 장면을 보도록, 입력과 사운드도 이 시간을 따른다.
            float ramp=Clamp(age-.18f,0,1.51f);
            return age-.5f*ramp;
        }

        StoryCord Flight()
        {
            var end=FreeEnd;
            float flight=Sin(PI*reach);
            var start=root;
            var high=Vector2.Lerp(start,end,.43f)+new Vector2(16,-96+74*reach+118*flight);
            var low=end+new Vector2(-4+34*reach,-79-105*flight);
            float cross=Ease(reach,.4f,1);
            float weight=(1-tension)*reach;
            high=Vector2.Lerp(high,Vector2.Lerp(start,end,.31f)+new Vector2(27,153*weight+89*flight)*zoom,cross);
            low=Vector2.Lerp(low,Vector2.Lerp(start,end,.69f)+new Vector2(-14,94*weight-144*flight)*zoom,cross);
            low=Vector2.Lerp(low,end+new Vector2(-112,-21),Ease(reach,.79f,1));
            return new StoryCord(start,high,low,end);
        }
        float SlipSeat=>Lerp(.823f,.945f,reach);
        internal Vector2 LooseStop{
            get{
                var path=Flight();
                // 매듭은 고정 좌표가 아니라 가죽 아래 봉제선을 따라간다.
                return path.At(SlipSeat)+path.Normal(SlipSeat)*21;
            }
        }
        Vector2 LastWrap=>Flight().At(SlipSeat);
        internal StoryCord FlyingThread=>StoryCord.Hang(lip,LooseStop,136*(1-reach)+24*reach,41);
        internal void BeforeCatch(VertexHelper v)
        {
            var path=Flight();
            float cross=Ease(reach,.4f,1);
            float size=Lerp(25,Width*zoom,cross);
            bool behind=wrap<=.006f;
            var center=path.At(SlipSeat);
            var normal=path.Normal(SlipSeat);
            var along=new Vector2(normal.y,-normal.x);
            var knot=LooseStop;
            var opposite=center-normal*(size*.91f);
            if(behind){
                FlyingThread.Star(v,5,1.13f);
                new StoryCord(knot,knot-along*12,opposite-along*13,opposite).Star(v,5,.76f);
            }
            path.Strap(v,Lerp(23,Width*zoom*.87f,cross),size,behind,1-cross*.17f);
            TurnOver(v,path.c,path.d,size);
            if(!behind)return;
            new StoryCord(knot,knot+along*9,opposite+along*12,opposite).Star(v,5.5f,1.17f);
            StoryCord.Knot(v,knot,along,10.9f);
        }

        // 왼쪽 끈으로 별실을 조금 빼 보려 한다. 반대쪽 매듭이 조여드는 걸 보고 손을 놓는다.
        // 왼쪽 끈이 별실 밑을 지나 한 바퀴 감았다가, 장갑이 찢어지는 소리에 놓는다.
        internal const float FirstSplit=.837f,LastSplit=1.35f,EaseKnot=1.421f;
        internal float Fish=>key=="bound"?Ease(t,.13f,1.019f):key=="fray"?1-Ease(t,1.596f,2.911f):0;
        float Coil=>key=="bound"?Ease(t,.852f,1.29f):key=="fray"?1-Ease(t,1.321f,1.596f):0;
        float RecoilTip=>key=="fray"?Beat(t,1.748f,.125f):0;
        Vector2 LeftStud=>eye+new Vector2(8,-15)*zoom;
        Vector2 RestTip=>eye+new Vector2(-93,187)*zoom;
        internal Vector2 SnagAt(Vector2 at)
        {
            // 13층의 고리에서 손을 끌어오는 쪽으로 힘의 방향을 꺾는다.
            return at+zoom*new Vector2(-96*pressure,104*pressure+19*Coil);
        }

        internal StoryCord LooseStar(Vector2 origin,Vector2 knot,float q)
        {
            return new StoryCord(origin,origin+new Vector2(124,41+156*(1-q))*zoom,
                knot+new Vector2(-149,93*(1-q)-64*q)*zoom,knot);
        }

        // 매듭과 왼쪽 끈 사이가 팽팽해지는 길을 빛도 따라간다.
        internal StoryCord StarUnderLoad(in StoryCord cord,bool toHand)
        {
            var at=cord.At(.48f);
            var snag=SnagAt(at);
            var r=toHand?cord.Portion(.48f,1):cord.Portion(0,.48f);
            var laid=toHand?new StoryCord(snag,r.b+(snag-at)*.73f,r.c,r.d)
                           :new StoryCord(r.a,r.b,r.c+(snag-at)*.78f,snag);
            float q=Ease(pressure,0,.92f);
            return new StoryCord(laid.a,Vector2.Lerp(laid.b,Vector2.Lerp(laid.a,laid.d,.31f),q),
                Vector2.Lerp(laid.c,Vector2.Lerp(laid.a,laid.d,.7f),q),laid.d);
        }

        void CatchSeam(VertexHelper v,StoryCord body,float opacity)
        {
            var to=StarUnderLoad(body,false);
            var from=StarUnderLoad(body,true);
            var snag=from.a;
            float q=Fish;
            float curl=Coil;
            var start=LeftStud;
            // 뒤쪽으로 오목하게 말렸다가 실을 홈 안에 얹는다. 끈 끝 앞뒤로 실을 따로 그린다.
            var tip=Vector2.Lerp(RestTip,snag+new Vector2(31,12)*zoom,q);
            tip+=zoom*new Vector2(-64*RecoilTip,-81*RecoilTip+91*Sin(q*PI));
            var p=Vector2.Lerp(start+new Vector2(-117,76)*zoom,
                start+new Vector2(-92,354-139*pressure)*zoom,q);
            var d=Vector2.Lerp(tip+new Vector2(-18,-42)*zoom,
                tip+new Vector2(-91+118*curl,164-64*pressure)*zoom,q);
            var band=new StoryCord(start,p,d,tip);
            band.Strap(v,21*zoom,21*zoom,false,.93f,1,true);
            to.Star(v,5*zoom,1.05f,opacity);
            from.Star(v,5*zoom,1.16f,opacity);
            // 0.4초 동안 가죽 끝이 별실 앞으로 돌아 나온다. 반대쪽은 안주머니에 고정된 채 남는다.
            var a=band.At(.995f);
            var dir=(tip-d).normalized;
            var b=a+dir*(27+11*curl)*zoom;
            var e=Vector2.Lerp(tip+dir*46*zoom,snag+new Vector2(-29,11)*zoom,curl);
            var c=Vector2.Lerp(e-dir*12*zoom,e+new Vector2(13,-64)*zoom,curl);
            new StoryCord(a,b,c,e).Strap(v,21*zoom,16*zoom,true,1);
        }
    }

    public sealed partial class StoryAir
    {
        // 하늘로 떠오르는 불씨가 입 앞에서만 역류한다. 대사와 터치 영역에는 파티클을 내지 않는다.
        void DrawnIn(VertexHelper v,float t)
        {
            var k=hand.key;
            float pull=k switch{
                "readyFall"=>Ease((t-1.01f)/1.6f)*.31f,
                "catchFall"=>.31f+.63f*Ease((t-.08f)/.83f),
                "snared" or "pinched" or "cinch"=>.92f,
                "ground" or "ratchet"=>.42f+.25f*hand.pinch,
                "ripcord"=>(1-Ease((t-StoryHands.SnapTime+.12f)/.17f))*.79f,
                _=>0
            };
            if(pull<.005f)return;
            var mouth=hand.lip;
            if(mouth.x<0 || mouth.x>1920 || mouth.y<0 || mouth.y>848)return;
            float hurry=.57f+pull*.88f;
            for(int i=0;i<27;i++){
                float f=Mathf.Repeat(t*hurry*(1+.27f*Seed(i+43))+Seed(21+i),1);
                float alpha=Min(1,f*4)*Min(1,(1-f)*9);
                float r=(.79f+Seed(14+i)*.38f)*(1-f*f);
                float a=i*2.39996f+1.36f*f;
                var p=mouth+new Vector2(372*Cos(a)*r,168*Sin(a)*r);
                float z=1.35f+Seed(17+i)*1.91f;
                float x=p.x-960,y=540-p.y;
                Glow(v,x,y,z*3,z*3,new Color(1,.51f,.13f,.19f*pull*alpha));
                Glow(v,x,y,z,z,new Color(1,.86f,.61f,.86f*pull*alpha));
            }
            if(k=="snared"){
                float hit=t-StoryHands.SnapShut;
                if(hit>=0)Scatter(v,mouth,hit,false);
            }
        }
    }
}

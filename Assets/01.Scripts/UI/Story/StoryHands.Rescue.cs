using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BagStoryView
    {
        void LiftScout(ref StoryHands h,bool still)
        {
            h.TakeWeight(still?0:contact,still);
            foundation.Perform(h,StoryForeground.Layer.GuyLine,stitching);
            loose.Perform(h,StoryForeground.Layer.Tongue,Glove("pinchHand"));
            foreground.Perform(h,StoryForeground.Layer.Scout,Glove("scoutHold"));
            if(air)air.Follow(h);
        }
    }

    internal partial struct StoryHands
    {
        internal int gloveCel;
        internal Vector2 braceAnchor;
        internal StoryCord trailing;
        internal float counter,load;
        internal const float GripTime=1.17f;
        internal const float WeightTime=.93f;

        // 끈이 닿은 마디를 기준으로 손가락을 접는다. 손이 닫힌 뒤 한 번 처졌다가 플레이어가 당기면 팽팽해진다.
        internal void TakeWeight(float lift,bool still)
        {
            float reach=Ease(t,.038f,.536f);
            float crest=Sin(PI*reach);
            float flex=Ease(t,.464f,.97f);
            float sag=Beat(t,.619f,.16f);
            float take=Ease(t,.828f,1.127f);
            float drink=still?0:Sin(t*3.16f)*take;
            float slack=Ease(lift,0,.217f);
            float heave=Ease(lift,.16f,.72f);
            float release=Ease(lift,.692f,WeightTime+.16f);
            float tremor=Beat(lift,.29f,.089f)*slack;
            float strain=still?0:take*(1-heave)*(1.52f*Sin(t*23)+.62f*Sin(t*39));
            load=lift;
            counter=heave;
            var from=new Vector2(-124,579+119*sag-85*slack+44*heave-78*release);
            var palm=new Vector2(1261+44*sag-23*take+strain+8*drink+17*tremor-417*heave-42*release,
                571+78*sag+35*take+5*drink+strain-28*slack-83*heave+12*tremor+26*release);
            touch=Vector2.Lerp(from-new Vector2(396,10),palm,reach);
            touch.y-=161*crest;
            float bow=96+97*sag-58*take-47*slack-67*tremor+29*release+6*drink;
            float length=touch.x-from.x;
            var a=Vector2.Lerp(from,touch,.28f);
            var b=Vector2.Lerp(from,touch,.72f);
            a.y+=bow+82*crest-81*tremor;
            b.y+=1.2f*bow-112*crest;
            loop=new StoryCord(from,a,b,touch);
            var end=touch+new Vector2(519-238*take+109*heave,-126*crest+83+175*take+148*heave);
            // 손에 가려지기 전에도 양쪽 가죽의 폭과 접선이 이어져야 한다.
            var dir=(touch-b).normalized;
            var tail=touch+Vector2.Lerp(dir*181,new Vector2(188,96),take);
            trailing=new StoryCord(touch-dir*2.8f,tail,end+new Vector2(-126,-127+172*sag),end);
            if(length<0)loop=new StoryCord(from,from,from,from);
            float hook=Clamp(.565f-.14f*slack,.05f,.95f);
            braceAnchor=loop.At(hook);
            var axis=loop.At(hook+.02f)-loop.At(hook-.02f);
            spin=Atan2(axis.y,axis.x)*Rad2Deg;
            gloveCel=t<.798f?0:t<.884f?1:t<.977f?2:3;
            var center=Vector2.Lerp(new Vector2(1543,-377),palm,flex);
            center.x+=Sin(PI*flex)*73;
            center.y-=Sin(PI*flex)*57;
            float angle=5-12*flex-7*heave+3*release+strain*.29f;
            float size=2.23f+.064f*take+.114f*heave+.132f*release;
            float y=gloveCel switch{0=>329,1=>326,2=>328,_=>333};
            var delta=new Vector2(418-361,235-y)*size;
            turn=angle;
            frame=new Rect(0,0,836*size,469*size);
            frame.center=center+Spin(delta,angle);
        }
    }

    public sealed partial class StoryForeground
    {
        void RescueStrap(VertexHelper v)
        {
            var h=hand;
            if(h.touch.x<-117)return;
            h.trailing.Strap(v,65,59,true,.82f);
            h.loop.Strap(v,146,65,false,.83f);
        }
        void RescueFrame(VertexHelper v)
        {
            if(hand.braceAnchor.x<-163)return;
            var uv=OnCloth(43,177,471,377);
            var pos=hand.braceAnchor;
            var size=new Vector2(219,289);
            PlacePiece(v,uv,pos+new Vector2(-3,13),size,new Color(.014f,.007f,.004f,.81f),hand.spin);
            PlacePiece(v,uv,pos,size,new Color(.88f,.773f,.655f),hand.spin);
            var tongue=OnCloth(111,648,354,125);
            var offset=StoryHands.Spin(new Vector2(-7,0),hand.spin);
            PlacePiece(v,tongue,pos+offset,new Vector2(192,57),new Color(.91f,.78f,.64f),hand.spin);
        }
        void RainGlove(VertexHelper v)
        {
            int pose=hand.gloveCel;
            var uv=OnCloth(pose%2==0?2:839,pose<2?1:473,830,465);
            var shadow=hand.frame;
            shadow.center+=new Vector2(-31+18*Ease(hand.t,.59f,1),74-42*Ease(hand.t,.56f,1));
            Stamp(v,shadow,uv,new Color(.018f,.031f,.039f,.48f),hand.turn);
            Stamp(v,hand.frame,uv,new Color(.926f,.92f,.9f),hand.turn);
        }
    }

    public sealed partial class StoryAir
    {
        void Spray(VertexHelper v,float t)
        {
            if(reduced)return;
            if(key=="scoutRoad"){
                float flicker=.72f+.12f*Sin(t*10.31f)+.16f*Sin(t*5.89f);
                Glow(v,590,11,112,128,new Color(.98f,.536f,.168f,.32f*flicker));
                Glow(v,603,-231,42,177,new Color(1,.49f,.18f,.15f*flicker));
                return;
            }
            if(key!="aidGrip")return;
            // 1차는 물에 젖은 끈이 떨어질 때, 2차는 버클을 끌어당길 때의 물방울.
            Glint(v,hand.braceAnchor,.47f*Exp(-Pow((t-.52f)/.079f,2)));
            for(int group=0;group<2;group++){
                float elapsed=group==0?t-.398f:hand.load-.091f;
                if(elapsed<0||elapsed>.752f)continue;
                for(int i=0;i<38;i++){
                    float q=Seed(5+i+83*group);
                    float d=elapsed-.14f*q;
                    float duration=.25f+.31f*Seed(i+92);
                    if(d<0||d>=duration)continue;
                    float sx=group==0?Lerp(418,1452,q):Lerp(202,1172,q);
                    float speed=(Seed(87+i)-.56f)*(group==0?776:1030);
                    float height=163+396*Seed(638+i);
                    float x=sx+speed*d;
                    float y=(group==0?668:600)+32*Sin(11*q)+1393*d*d-height*d;
                    float u=d/duration;
                    var ice=new Color(.78f,.89f,1,(1-u)*.71f);
                    float w=.67f+1.92f*q;
                    Dot(v,x-960,540-y,w,w*1.42f,ice);
                    Band(v,x-960,540-y,-speed*.018f,(2786*d-height)*.018f,w*.79f,ice,Color.clear);
                }
            }
        }
    }
}

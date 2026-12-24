using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BagStoryView
    {
        void Memento(ref StoryHands h)
        {
            h.PassSpool();
            bool gift=h.key=="threadHome";
            foreground.Perform(h,StoryForeground.Layer.Bearer,Glove(gift?"offerHand":"dressedHand"));
            if(jaws)jaws.Perform(h,StoryForeground.Layer.Parcel,Glove("blueSpool"));
            if(clasp)clasp.Perform(h,StoryForeground.Layer.Ranger,Glove("rescuer"));
            if(air)air.Follow(h);
        }
    }

    internal partial struct StoryHands
    {
        internal bool blue;
        internal static bool Memento(string k)=>k=="threadHome"||k=="threadSalve";

        internal void PassSpool()
        {
            blue=true;
            float pass=Ease(t,.09f,.79f),grip=Ease(t,.873f,1.47f);
            float raise=Ease(t,1.683f,2.616f);
            float recoil=Beat(t,1.486f,.143f);
            if(key=="threadHome"){
                // 먼저 뻗은 손을 멈춘다. 상대가 쥔 뒤에만 손바닥을 뺀다.
                float support=Ease(t,1.83f,2.93f);
                float w=2431-172*pass;
                Vector2 at=new Vector2(987+354*(1-pass),561+535*(1-pass)-62*Sin(pass*PI)+12*recoil);
                turn=-5-8*pass+9*support;
                Pin(w,888,514,at+new Vector2(385,519)*support);
                float width=602-pass*46;
                blade=new Rect(0,0,width,width*941/1672);
                blade.center=at+new Vector2(-11-317*raise,-75-168*raise-68*Sin(PI*raise));
                spin=13-pass*22+14*raise-3.5f*recoil;
                effort=1-raise;
                tip=Vector2.Lerp(new Vector2(374,123),blade.center+new Vector2(-40,-72),grip);
                draw=4-7*grip+9*raise;
                tension=grip;
                return;
            }
            // 붕대 위를 가로지르는 매듭 자리는 이후의 넓은 구도에서도 그대로 쓴다.
            float press=Beat(t,1.92f,.101f);
            float tighten=Ease(t,1.352f,1.96f);
            float fold=Ease(t,.46f,1.43f);
            float withdraw=Ease(t,2.23f,3.19f);
            turn=6-1.37f*press;
            Pin(2592,687,631,new Vector2(998,574-11*press));
            blade=new Rect(0,0,479,479*941/1672);
            blade.center=new Vector2(356-92*fold+27*tighten,717-14*fold+5*Sin(PI*tighten));
            spin=-4-18*fold+11*tighten;
            effort=1;
            tension=fold;
            draw=-10+13*fold-6*withdraw;
            tip=Vector2.Lerp(new Vector2(296,569),Hand(732,518),fold);
            tip.y-=168*Sin(PI*fold);
            tip+=new Vector2(-57,10)+new Vector2(-396,-473)*withdraw;
            tip+=new Vector2(63,-146)*tighten*(1-withdraw);
        }
    }

    public sealed partial class StoryForeground
    {
        void Bearing(VertexHelper v)
        {
            if(hand.key=="threadSalve"){
                var r=hand.frame;
                var shadow=r;
                shadow.y+=24;
                Stamp(v,shadow,new Rect(0,0,1,1),new Color(.015f,.012f,.023f,.93f),hand.turn);
                Stamp(v,r,new Rect(0,0,1,1),new Color(.9f,.85f,.89f),hand.turn);
                return;
            }
            var rect=hand.frame;
            rect.width*=.686f;
            rect.center=hand.Hand(1098.504f,470.5f);
            Stamp(v,rect,new Rect(.314f,0,.686f,1),Color.white,hand.turn);
        }

        void Borrower(VertexHelper v)
        {
            const float w=2943,part=.477f,h=w*941/1672;
            float angle=hand.draw*Deg2Rad;
            float dx=(.355f-part*.5f)*w;
            float dy=(.414f-.272f)*h;
            var rect=new Rect(0,0,w*part,h*.544f);
            rect.center=hand.tip-new Vector2(dx*Cos(angle)-dy*Sin(angle),dx*Sin(angle)+dy*Cos(angle));
            var shade=rect;
            shade.center+=new Vector2(-12,32);
            Stamp(v,shade,new Rect(0,.456f,part,.544f),new Color(.019f,.012f,.015f,.28f*hand.tension),hand.draw);
            Stamp(v,rect,new Rect(0,.456f,part,.544f),new Color(1,.992f,.957f),hand.draw);
        }
    }

    public sealed partial class StoryAir
    {
        // 흰색과 남색 두 올은 9층의 실타래와 같은 간격으로 비튼다.
        static void BraidLine(VertexHelper v,StoryCord line,float r,float alpha=1,bool tail=false)
        {
            if(alpha<=.01f || r<=.1f)return;
            float length=0;
            Vector2 prior=line.a;
            for(int i=1;i<=8;i++){
                var next=line.At(i/8f);
                length+=(next-prior).magnitude;
                prior=next;
            }
            if(length<=1)return;
            int steps=Clamp(CeilToInt(length/(r*.51f)),10,76);
            const int width=6;
            int start=v.currentVertCount;
            for(int i=0;i<=steps;i++){
                float q=(float)i/steps;
                Vector2 p=line.At(q),n=line.Normal(q);
                float size=r*(tail?1-.51f*Ease((q-.69f)*3.2f):1);
                for(int k=0;k<=width;k++){
                    float u=k*(2f/width)-1;
                    float turn=length*q/(r*2.45f)-.32f*u;
                    float thread=Cos(turn*PI);
                    float hue=SmoothStep(.023f,.97f,InverseLerp(.29f,.933f,thread));
                    float light=(.34f+.66f*Cos(.47f*PI*(u-.167f)))*(.84f+.16f*Sin(turn*2*PI));
                    Vector2 xy=p+n*(u*size*(1+.055f*thread));
                    Color c=Color.Lerp(new Color(.113f,.302f,.465f),new Color(.91f,.849f,.659f),hue)*light;
                    c.a=alpha;
                    int j=v.currentVertCount;
                    v.AddVert(new Vector3(xy.x-960,540-xy.y),c,Vector2.zero);
                    if(i==0||k==0)continue;
                    v.AddTriangle(j-width-2,j-1,j-width-1);v.AddTriangle(j-width-1,j-1,j);
                }
            }
        }

        void BlueTie(VertexHelper v)
        {
            bool tying=key=="threadSalve";
            float t=tying?hand.t:5;
            float f=tying?hand.tension:1;
            float tight=Ease((t-1.36f)/.567f);
            float off=Ease((t-2.03f)/.39f);
            float size=hand.frame.width/1672;
            float r=8.6f*size;
            Vector2 node=hand.Hand(719,520);
            Vector2 low=hand.Hand(655,778),top=hand.Hand(744,488);
            Vector2 slack=new Vector2(136,-32)*size*(1-tight);
            Vector2 here=node+new Vector2(7,0)*size;
            var loop=new StoryCord(low,hand.Hand(669,664)+slack,hand.Hand(652,545)+slack,top);
            float turn=Ease((f-.36f)/.64f);
            if(turn>.004f)BraidLine(v,loop.Portion(0,turn),r,turn>.13f?1:turn/.13f);
            if(tying && off<1){
                // 손끝이 실을 잡고, 묶은 뒤에는 남은 짧은 끝만 남는다.
                Vector2 tip=hand.tip+new Vector2(-12,21);
                Vector2 from=hand.blade.center+new Vector2(87,-42);
                var spool=new StoryCord(from,from+new Vector2(162,149),low-new Vector2(116,-27),low);
                float loose=Ease((f-.035f)*2.87f);
                if(loose>.002f)BraidLine(v,spool.Portion(0,loose),r*.715f,1-off);
                Vector2 pick=Vector2.Lerp(spool.At(loose),loop.At(turn),Ease(turn*6));
                BraidLine(v,StoryCord.Hang(pick,tip,49*(1-tight)),r*.855f,(1-off)*Ease((f+.04f)*6));
            }
            if(tight<=.007f)return;
            Vector2 end=hand.Hand(811+12*Sin(t*18)*tight*(1-off),591);
            var tag=new StoryCord(here,hand.Hand(749,501),hand.Hand(798,541),end);
            BraidLine(v,tag.Portion(0,Max(.003f,tight)),r*.843f,tight,true);
            BraidLine(v,new StoryCord(hand.Hand(700,498),hand.Hand(730,499),hand.Hand(749,519),hand.Hand(747,531)),r*1.08f,tight);
            if(tying&&!reduced)Glint(v,node,Exp(-Pow((t-1.964f)/.165f,2))*.44f);
        }
    }
}

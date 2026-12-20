using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal partial struct StoryHands
    {
        // 13층에는 왼쪽 버클에서 나온 한 올을 따라간다. 멈칫한 뒤 같은 자리를 다시 짚는다.
        internal static bool Buckle(string k)=>k is "lookGold" or "missGold" or "offerGold";
        internal static bool Promise(string k)=>k is "rightPalm" or "bindIndex" or "keepGold" or "letGold" or "holdGold" or "stillStar";
        internal Vector2 GoldStart=>new Vector2(584,529);
        internal float GoldReach=>key=="lookGold"?0:Ease(t,.02f,.48f);
        float CatchAgain=>key=="missGold"?Ease(t,1.08f,1.49f):1;
        float Slip=>key=="missGold"?Ease(t,.66f,.91f)*(1-CatchAgain):0;
        internal float TestGold=>key switch{
            "offerGold"=>Ease(t,.44f,1.09f),
            "missGold"=>Ease(t,.41f,.69f)*(1-Ease(t,.69f,.95f))*.68f+Ease(t,1.51f,1.95f)*.84f,
            _=>0
        };
        internal Vector2 Tassel{
            get{
                float jolt=key=="missGold"?Beat(t,.97f,.092f):0;
                float reach=TestGold;
                float shake=key=="missGold"?Sin(t*35)*Beat(t,2.26f,.473f):0;
                return new Vector2(1103+reach*136-41*jolt+shake*6,691-263*reach+28*jolt+shake*9);
            }
        }
        internal StoryCord ThickLine{
            get{
                var p=GoldStart;
                float taut=TestGold;
                return new StoryCord(p,p+new Vector2(77+99*taut,210-100*taut),
                    Tassel+new Vector2(-184,-143+216*taut),Tassel);
            }
        }

        static void Fringe(VertexHelper v,Vector2 at,Vector2 axis,float scale,float alpha=1)
        {
            Vector2 n=new Vector2(-axis.y,axis.x);
            float w=scale;
            for(int i=-4;i<=4;i++){
                float h=w*(76+17*Cos(i*9));
                Vector2 tip=at+axis*h+n*(i*10*w);
                new StoryCord(at,at+axis*(25*w),tip-axis*(28*w)+n*(4*w*Sin(i)),tip).Star(v,5.61f*w,.89f+.1f*Cos(3*i),alpha);
            }
            StoryCord.Knot(v,at,axis,w*24,alpha);
        }

        void Fumble(VertexHelper v)
        {
            var p=Tassel;
            var tail=new Vector2(1,.69f-.85f*TestGold).normalized;
            float fall=Slip;
            float f=GoldReach;
            var loop=p-tail*41;
            var reaching=new Vector2(466,-311)*(1-f)+new Vector2(351,-179)*fall;
            var turn=loop+reaching;
            Vector2 begin=new Vector2(2035,313);
            Vector2 b=turn+new Vector2(27,91-15*fall);
            if(f>.001f){
                var behind=new StoryCord(b,b+new Vector2(98,97),turn+new Vector2(173,35),turn+new Vector2(197,18));
                behind.Strap(v,41,36,true,.81f,f);
            }
            var cord=ThickLine;
            cord.Life(v,23);
            Fringe(v,p,tail,1);
            if(f<=.001f)return;
            var elbow=turn+new Vector2(-28,-16);
            float swing=Sin(f*PI);
            var leather=new StoryCord(begin,new Vector2(1527,380-397*swing+125*TestGold),
                turn+new Vector2(224,-336+216*TestGold),elbow);
            leather.Strap(v,54,43,false,1,f);
            new StoryCord(elbow,elbow+new Vector2(-68,48),b+new Vector2(-122,-11),b).Strap(v,43,40,false,.93f,f);
        }

        // 손목 버클을 기준으로 같은 손의 네 가지 자세를 이어서 쓴다.
        internal int grasp;
        internal Rect graspUV;
        Vector2 bucklePin;
        internal float Clench=>key switch{
            "rightPalm" or "stillStar"=>0,"holdGold"=>.37f+.63f*Ease(t,.083f,.61f),
            "bindIndex"=>Ease(t,.746f,1.155f),"keepGold"=>Ease(t,.68f,1.09f),_=>1-Ease(t,.53f,1.17f)
        };
        internal float Send=>key=="rightPalm"?Ease(t,.03f,.84f):1;
        internal float Depart=>key=="letGold"?Ease(t,1.29f,2.22f):0;

        internal void PromisePose()
        {
            float f=Clench;
            grasp=f<.15f?0:f<.48f?1:f<.83f?2:3;
            bucklePin=grasp switch{
                0=>new Vector2(688,358),1=>new Vector2(657,363),
                2=>new Vector2(627,349),_=>new Vector2(566,350)
            };
            float enter=1-Send;
            float breathe=key=="letGold"?Beat(t,.61f,.16f):key=="keepGold"?Beat(t,1.09f,.17f):0;
            turn=-1.3f-3.6f*f+enter*3-1.9f*breathe;
            float size=2.57f-.057f*enter+.039f*f;
            frame=new Rect(0,0,836*size,470.5f*size);
            var pin=new Vector2(1778-39*f+118*enter+11*breathe,961+186*enter-17*breathe+11*f);
            frame.center=pin-Spin((bucklePin-new Vector2(418,235.25f))*size,turn);
            if(key=="bindIndex"){
                float lower=Ease(t,1.25f,1.92f);
                frame.center+=new Vector2(223,1140)*lower;
            }
            graspUV=new Rect((grasp%2)*.5f,grasp<2?.5f:0,.5f,.5f);
        }
        internal Vector2 OnPalm(float x,float y)=>frame.center+Spin(new Vector2(x-418,y-235.25f)*(frame.width/836),turn);
        Vector2 LineSocket=>grasp switch{
            0=>OnPalm(304,288),
            1=>OnPalm(323,303),
            2=>OnPalm(274,310),
            _=>OnPalm(237,317)
        };
        internal Vector2 TipOfGold{
            get{
                var at=OnPalm(grasp==0?436:435,grasp==0?238:263);
                float fly=1-Send;
                return Vector2.Lerp(at,key=="letGold"?new Vector2(-183,927):new Vector2(-48,921),Max(fly,Depart))+
                    new Vector2(-54*fly-116*Depart,-251*Sin(PI*fly)+108*Sin(PI*Depart));
            }
        }
        // 같은 오각 자수를 입 안과 손바닥에 그린다. 손에 남은 별에는 빛과 박동이 없다.
        internal static void StarPatch(VertexHelper v,Vector2 center,float radius,float light)
        {
            Vector2 Corner(int n){
                float angle=-PI*.9f+n*PI/5;
                return center+new Vector2(Cos(angle),Sin(angle)*.92f)*(n%2==0?radius:.415f*radius);
            }
            for(int i=0;i<10;i++){
                var a=Corner(i);
                var b=Corner(i+1);
                var dir=(b-a).normalized;
                float w=radius*.109f;
                StoryCord.Hang(a-dir*w*.28f,b+dir*w*.28f,.52f).Star(v,w,light);
                if(radius<54)continue;
                var normal=new Vector2(-dir.y,dir.x);
                var p=(a+b)*.5f;
                StoryCord.Hang(p-normal*w*.57f,p+normal*w*.57f,.5f).Star(v,w*.23f,light*.59f);
            }
        }
        // 금실은 검지 한 곳에 감긴다. 주먹을 쥐면 매듭 아래쪽이 엄지 뒤로 숨는다.
        void IndexCord(VertexHelper v)
        {
            bool opening=key=="letGold";
            float slack=opening?Ease(t,.728f,1.245f):0;
            float tail=Depart;
            var (a,b,c,d)=grasp switch{
                3=>(OnPalm(312,96),OnPalm(320,75),OnPalm(351,68),OnPalm(367,86)),
                2=>(OnPalm(357,85),OnPalm(346,109),OnPalm(374,138),OnPalm(397,138)),
                1=>(OnPalm(404,124),OnPalm(385,123),OnPalm(365,148),OnPalm(363,173)),
                _=>(OnPalm(369,111),OnPalm(346,107),OnPalm(320,130),OnPalm(321,151))
            };
            var ring=new StoryCord(a,b,c,d);
            var crease=ring.Normal(.49f)*20;
            // 13층에서 묶은 검지의 두 고리가 15층에서 같은 순서로 느슨해진다.
            if(key=="bindIndex"){
                float lift=Ease(t,.056f,.573f);
                float alphaIn=1-Ease(t,1.366f,1.855f);
                if(alphaIn<=0)return;
                var anchor=Vector2.Lerp(new Vector2(-75,960),new Vector2(-125,852),lift);
                var lineTo=Vector2.Lerp(LineSocket,a,lift);
                var guide=Vector2.Lerp(LineSocket+new Vector2(-119,31),a+new Vector2(-254,144),lift);
                var first=new StoryCord(anchor,Vector2.Lerp(anchor+new Vector2(195,80),new Vector2(228,886),lift),guide,lineTo);
                first.Life(v,Lerp(19.9f,15f,lift),false,.96f,alphaIn);
                if(lift<1){
                    var freeEnd=Vector2.Lerp(TipOfGold,a,lift)+new Vector2(60,-57)*Sin(lift*PI);
                    var to=Vector2.Lerp(lineTo,freeEnd,.29f)+new Vector2(28,-98)*(1-lift);
                    var axis=new Vector2(1,-.4f).normalized;
                    var tailCord=new StoryCord(lineTo,to,freeEnd-axis*(93*(1-lift)),freeEnd);
                    tailCord.Life(v,20.1f,false,1,1-Ease(lift,.88f,1));
                    Fringe(v,freeEnd,axis,.8f,1-Ease(lift,.82f,1));
                }
                float once=Ease(t,.429f,.646f);
                float twice=Ease(t,.557f,.79f);
                if(once>.001f)ring.Portion(0,once).Life(v,15,false,1,alphaIn*once);
                if(twice>.001f){
                    new StoryCord(a+crease,b+crease,c+crease,d+crease).Portion(0,twice).Life(v,14,false,.91f,alphaIn*twice);
                    new StoryCord(a,a+new Vector2(-8,4),a+crease+new Vector2(-5,5),a+crease).Life(v,10,false,.61f,alphaIn*twice);
                }
                return;
            }
            if(grasp==0){
                for(int i=0;i<=23;i++){
                    float u=i/23f;
                    var at=ring.At(u);
                    var half=ring.Normal(u)*(12*Sin(PI*u));
                    Pair(v,at-half,at+half,new Color(.09f,.012f,.009f,.75f*slack),new Color(.91f,.48f,.22f,.62f*slack),i!=0);
                }
            }
            float alpha=1-Ease(tail,.94f,1);
            if(alpha<=0)return;
            var end=Vector2.Lerp(a,TipOfGold,Ease(slack,.98f,1)*Ease(t,1.21f,1.6f));
            var start=new Vector2(-125,852);
            var middle=end+new Vector2(-254,144+201*slack);
            new StoryCord(start,new Vector2(228,886),middle,end).Life(v,15,false,.96f,alpha);
            if(slack<1){
                ring.Portion(0,1-slack).Life(v,15,false,1,alpha);
                new StoryCord(a+crease,b+crease,c+crease,d+crease).Portion(0,1-slack).Life(v,14,false,.91f,alpha);
                new StoryCord(a,a+new Vector2(-8,4),a+crease+new Vector2(-5,5),a+crease).Life(v,10,false,.61f,alpha*(1-slack));
            }
            if(slack>.93f)Fringe(v,end,(end-middle).normalized,.69f,alpha*Ease(slack,.93f,1));
        }

        void Winding(VertexHelper v)
        {
            if(key is "bindIndex" or "holdGold" or "letGold"){IndexCord(v);return;}
            if(key=="stillStar")return;
            float knot=Clench;
            var from=new Vector2(-75,960);
            var end=TipOfGold;
            Vector2 axis=new Vector2(1,-.4f).normalized;
            float give=key=="keepGold"?Ease(t,.70f,1.28f):0;
            var p=LineSocket;
            float press=grasp<2?0:1;
            var lead=Vector2.Lerp(p,end,1-Send);
            var bend=lead+new Vector2(-61,54);
            const float alpha=1;
            var baseLine=new StoryCord(from,from+new Vector2(195,80-271*knot),
                bend+new Vector2(-58,-23),lead);
            baseLine.Life(v,19.9f,false,1,alpha);
            if(press<.5f){
                float hide=1-give;
                var close=new StoryCord(lead,Vector2.Lerp(lead,end,.29f)+new Vector2(28,-98*hide),end-axis*93,end);
                close.Life(v,20.1f,false,1,alpha);
                Fringe(v,end,axis,.8f,alpha);
            }
            if(give<=.001f || grasp<1)return;
            for(int j=0;j<2;j++){
                // 손바닥을 펴면 감은 순서의 반대로 풀린다. 새 고리는 손가락 옆에서 시작한다.
                float q=Ease(give,j*.47f,j*.47f+.53f);
                if(q<.01f)continue;
                Vector2 a,b;
                if(grasp==3){
                    a=j==0?OnPalm(217,226):OnPalm(241,148);
                    b=j==0?OnPalm(372,282):OnPalm(395,219);
                }else if(grasp==2){
                    a=j==0?OnPalm(220,218):OnPalm(256,153);
                    b=j==0?OnPalm(331,295):OnPalm(410,240);
                }else{
                    a=j==0?OnPalm(149,243):OnPalm(198,176);
                    b=j==0?OnPalm(302,301):OnPalm(373,241);
                }
                var strand=new StoryCord(a,a+new Vector2(19,-68),b+new Vector2(-115,23),b);
                Vector2 n=(b-a).normalized;
                float intensity=Ease(q,0,.23f);
                strand.Portion(0,q).Life(v,18.9f,false,1.1f,intensity);
                var lip=a+new Vector2(14,19);
                new StoryCord(a,a-n*15,lip-n*16,lip).Life(v,17.8f,false,.51f,intensity);
                var rim=strand.At(q);
                var under=Vector2.Lerp(a,b,.73f);
                if(q>.77f){
                    new StoryCord(rim,rim+n*27,under+new Vector2(69,-4),under+new Vector2(57,33))
                        .Life(v,15.7f,false,.53f,Ease(q,.77f,1));
                }else{
                    var tan=strand.Normal(q);
                    var axis2=new Vector2(tan.y,-tan.x);
                    Fringe(v,rim,axis2,.52f,intensity);
                }
            }
        }
    }

    public sealed partial class StoryForeground
    {
        void HoldGold(VertexHelper v)
        {
            var box=hand.frame;
            Color color=hand.key=="letGold"?new Color(.93f,.921f,.884f):Color.white;
            Stamp(v,box,hand.graspUV,color,hand.turn);
        }
    }


    public sealed partial class BagStoryView
    {
        bool HoldingBite=>shot=="feast" && !story.Hunt && story.Final=="bread";
    }
}

using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class StoryAir
    {
        StoryHands hand;
        internal void Follow(in StoryHands h)
        {
            hand=h;
            SetVerticesDirty();
        }

        static void Glint(VertexHelper v,Vector2 at,float f)
        {
            if(f<=.002f)return;
            float x=at.x-960,y=540-at.y;
            Glow(v,x,y,139,54,new Color(1,.54f,.13f,.64f*f));
            Glow(v,x,y,89,4,new Color(1,.78f,.47f,.8f*f));
            Glow(v,x,y,3,27,new Color(1,.9f,.74f,.86f*f));
            Glow(v,x,y,10,8,new Color(1,1,.96f,f));
        }

        static void Scatter(VertexHelper v,Vector2 origin,float t,bool split)
        {
            if(t<0 || t>1.58f)return;
            for(int i=0;i<53;i++){
                float a=t-Seed(i+53)*.155f;
                float q=Seed(78+i);
                float d=a/(.63f+q*.79f);
                if(d<0||d>1)continue;
                float angle=i*2.39996f;
                float u=(1-Pow(1-d,3))*(37+Seed(i+32)*397);
                var p=origin+new Vector2(Cos(angle)*u,(split?1.18f:.57f)*Sin(angle)*u-79*d+131*d*d);
                float power=Sin(PI*Sqrt(d));
                float px=p.x-960,py=540-p.y;
                Glow(v,px,py,13,9,new Color(1,.45f,.12f,.39f*power));
                Glow(v,px,py,1.8f+q*2,1.5f+q*2,new Color(1,.88f,.48f,power));
            }
        }

        // 끊어진 솔기는 다음 장면에서도 남긴다. 빛이 꺼지면 헤진 가장자리만 보인다.
        void Tear(VertexHelper v,float t)
        {
            float cut=hand.slack;
            if(cut<=.001f)return;
            float emerge=hand.Escape;
            float flash=hand.Venting?Ease(cut*3):0;
            var focus=hand.Opening(.53f,0);
            var atArm=hand.Shoulder;
            for(int i=0;i<=44;i++){
                float k=i/44f;
                float entry=hand.BreakAt(k);
                int start=v.currentVertCount;
                for(int j=0;j<7;j++){
                    float side=(j-3)/3f;
                    var at=hand.Opening(k,side);
                    float edge=Pow(Abs(side),2);
                    var dark=Color.Lerp(new Color(.031f,.009f,.021f),new Color(.16f,.035f,.018f),edge);
                    Color c=Color.Lerp(dark,new Color(1,1-.68f*edge,.63f-.52f*edge),flash);
                    c.a=entry*(1-emerge*(1-edge*edge*.79f));
                    if(side>0 && hand.Outside>0){
                        float window=1-Ease((Abs(at.y-atArm.y)-19*hand.zoom)/(33*hand.zoom));
                        c.a*=1-.92f*window*hand.Outside;
                    }
                    v.AddVert(new Vector3(at.x-960,540-at.y),c,Vector2.zero);
                    if(i==0||j==0)continue;
                    int p=start+j;v.AddTriangle(p-8,p-1,p);v.AddTriangle(p-8,p,p-7);
                }
            }
            if(flash>0){
                Glow(v,focus.x-960,540-focus.y,152,216,new Color(1,.49f,.08f,.47f*flash*(1-.968f*emerge)));
                Glow(v,focus.x-960,540-focus.y,36,129,new Color(1,.81f,.46f,.58f*flash*(1-emerge)));
                if(emerge>0)for(int i=0;i<9;i++){
                    var rim=hand.Opening((i+.5f)/9f,i%2==0?-1:1);
                    Glow(v,rim.x-960,540-rim.y,24,32,new Color(1,.61f,.13f,.33f*emerge));
                }
            }
        }

        void Aperture(VertexHelper v,float t)
        {
            if(hand.Binding){
                if(reduced)return;
                var thread=hand.StarCorner(0);
                var join=hand.KnotSeat;
                float u=key=="chooseStar"?Repeat(t/2.26f,1):Ease((1.75f-t)/.68f);
                var p=Vector2.Lerp(join,thread,u);
                p.y+=hand.KnotSag*Sin(PI*u)*.74f;
                Glint(v,p,.51f*Sin(PI*u));
                if(key=="thumbWind")Glint(v,join,.59f*Exp(-Pow((t-1.28f)/.092f,2)));
                return;
            }
            if(key=="twoThreads"){
                var p=hand.StitchCenter;
                Glow(v,p.x-960,540-p.y,139,124,new Color(1,.61f,.13f,reduced?.13f:.23f+.07f*Sin(t*3)));
                return;
            }
            float glow=hand.LiningLight;
            if(!reduced && hand.Unpick<10){
                float value=hand.Unpick;
                Glint(v,hand.NeedleTip,(.61f+.29f*Cos(PI*value*2))*Ease((t-.09f)/.3f));
            }
            if(glow<=.001f)return;
            if(!reduced)Scatter(v,new Vector2(887,538),t-StoryHands.LastStitch,false);
            for(int i=0;i<=22;i++){
                float f=i/22f;
                var p=hand.Fabric(.28f+.46f*f,1,-1);
                var q=hand.Fabric(.28f+.46f*f,0,1);
                float fade=Sin(PI*f)*glow;
                Glow(v,p.x-960,540-p.y,97,36,new Color(1,.52f,.08f,.47f*fade));
                Glow(v,q.x-960,540-q.y,121,53,new Color(1,.71f,.27f,.53f*fade));
                Glow(v,p.x-960,540-p.y,65,5,new Color(1,.91f,.72f,.62f*fade));
            }
            Glow(v,-50,16,623,271,new Color(1,.64f,.21f,.38f*glow));
        }

        void HandLight(VertexHelper v,float t)
        {
            if(hand.lookingDown){Scrape(v);return;}
            if(hand.key!=key)return;
            if(hand.blue && (key=="threadSalve"||StoryHands.Fading(key)))BlueTie(v);
            if(StoryHands.Memento(key))return;
            if(StoryHands.Sewing(key)){
                float heat=reduced?0:.024f*Sin(t*13)+.019f*Cos(t*4);
                Glow(v,587,364,373,311,new Color(1,.417f,.135f,.097f+heat));
                if(!reduced){
                    float p=key=="mend"?Exp(-Pow((t-.43f)/.11f,2))+Exp(-Pow((t-1.541f)/.17f,2)):Exp(-Pow((t-.91f)/.112f,2));
                    Glint(v,hand.Pick,.42f*p);
                }
                return;
            }
            if(StoryHands.Pocket(key)){Aperture(v,t);return;}
            if(StoryHands.Down(key)||StoryHands.Fading(key))Tear(v,t);
            if(reduced)return;
            DrawnIn(v,t);
            if(key=="readyFall"){
                float cue=Ease((t-.52f)/.82f);
                Glint(v,hand.FlyingThread.At(cue),.62f*Sin(PI*cue));
            }else if(key=="catchFall"){
                Glint(v,Vector2.Lerp(hand.LooseStop,hand.Stopper,hand.wrap),.54f*Exp(-Pow((hand.t-.806f)/.089f,2)));
            }
            if(StoryHands.Buckle(key)){
                float u=Ease((t-.09f)/.62f);
                Glint(v,hand.ThickLine.At(u),.62f*Sin(PI*u));
                if(key=="missGold")Glint(v,hand.Tassel,.5f*Exp(-Pow((t-.86f)/.081f,2)));
                return;
            }
            if(key=="rightPalm" || key=="letGold"){
                Glint(v,hand.TipOfGold,(key=="rightPalm"?.47f:.27f)*Sin(PI*Ease((t-(key=="rightPalm"?.27f:1.17f))/.96f)));
                return;
            }
            if(key=="seam"){
                for(int i=0;i<37;i++){
                    float age=(t-(i<19?.718f:1.607f)-Seed(i+31)*.09f)/(.36f+Seed(i+20)*.56f);
                    if(age<0||age>=1)continue;
                    float d=i<19?196:-313;
                    float x=d+200*(Seed(i+4)-.5f)*(1+age);
                    float y=(i<19?-66:-126)+4*age*(1-age)*Seed(i+13)*68;
                    Glow(v,x,y,1.7f+Seed(i)*3.8f,2.1f,new Color(1,.74f,.36f,Sin(PI*Sqrt(age))*.69f));
                }
                return;
            }
            if(key=="bladeLoop"){
                float q=Ease((t-.12f)/.76f);
                Glint(v,hand.tip+new Vector2(523,90)*(1-q)+new Vector2(90,19),Sin(PI*q));
            }else if(key is "answerTwice" or "tension"){
                Glint(v,hand.tip,hand.tension*.63f);
                Glint(v,hand.lip,hand.shock*.39f);
                if(key=="tension"){
                    Glow(v,395,-9,295,209,new Color(1,.56f,.13f,(.19f+.12f*Sin(17*t))*hand.InsideMouth));
                    float hit=hand.Latch;
                    Glow(v,-102,164,115,58,new Color(1,.79f,.48f,hit*.68f));
                    if(t>.91f)Scatter(v,new Vector2(846,364),t-.91f,false);
                }
            }else if(StoryHands.Lining(key)){
                float u=key=="slipLoop"?Ease((t-.52f)/.76f):Ease((t-.19f)/.42f);
                var at=hand.Noose.At(u);
                Glint(v,at,.73f*Sin(u*PI));
                Glint(v,new Vector2(470,577),.63f*hand.Trial);
            }else if(key=="snared"){
                Glint(v,hand.lip,.83f*Exp(-Pow((t-StoryHands.SnapShut)/.10f,2)));
            }else if(key=="ground"){
                Glint(v,hand.Screen(new Vector2(1315,454)),.53f*Sin(PI*Ease((t-.36f)/.9f)));
            }else if(key is "bound" or "fray"){
                var strand=hand.LooseStar(hand.lip-new Vector2(4,1)*hand.zoom,hand.Stopper,Clamp01(hand.tension));
                bool tug=key=="fray";
                float travel=tug?Ease((t-.453f)/.434f):Ease((t-.63f)/.64f);
                var load=hand.StarUnderLoad(strand,tug);
                Glint(v,load.At(travel),.45f*Sin(PI*travel));
                if(tug){
                    Glint(v,hand.Stopper,.59f*Exp(-Pow((t-.876f)/.105f,2)));
                    Glint(v,hand.Rent.At(1-hand.damage),.389f*Sin(PI*hand.damage));
                }else Glint(v,load.d,.4f*Exp(-Pow((t-1.21f)/.10f,2)));
            }else if(key is "cinch" or "ratchet"){
                float p=key=="ratchet"?.42f:.23f;
                Glint(v,hand.Stopper,.71f*Exp(-Pow((t-p)/.12f,2)));
            }else if(key=="unwind"){
                Glint(v,hand.Hook,.47f*Sin(hand.draw*PI));
            }else if(key=="ripcord"){
                float delta=t-StoryHands.SnapTime;
                if(delta>=0){
                    Glint(v,hand.Split,.43f*(1-Ease(delta/.15f)));
                    Scatter(v,Vector2.Lerp(hand.Split,hand.Seam,Ease(delta/.56f)),delta,true);
                }
            }
        }
    }
}

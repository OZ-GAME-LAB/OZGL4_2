using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class StoryForeground
    {
        // 턱의 상하부는 각각 지퍼를 축으로 움직인다. 틈 너머의 송곳니는 입술에 눌리지 않는다.
        static void Maw(StoryInk a,VowFrame f)
        {
            float amount=f.tear;
            float y=62*(1-amount);
            float dx=12*Sin(PI*amount);
            var c=Color.Lerp(new Color(.682f,.509f,.43f),Color.white,.24f+.76f*amount);
            a.Tile(new Vector2(-dx,y),new Vector2(1672+dx,y),new Vector2(1672+dx,941+y),new Vector2(-dx,941+y),c,c);
        }
        static float Hinge(float x)=>628+15*Pow((x-793)/664,2);
        static float Opening(float x,float load)
        {
            float m=Clamp01((x-191)/1187);
            return 182*load*Pow(Max(0,Sin(PI*m)),.757f);
        }
        static void StrainingLip(StoryInk a,VowFrame f)
        {
            float split=1-Ease(f.tear,.64f,.925f);
            for(int k=0;k<2;k++){
                bool top=k==0;
                int nx=114;
                const int ny=51;
                for(int j=0;j<=ny;j++){
                    float q=j/(float)ny;
                    for(int i=0;i<=nx;i++){
                        float x=1672*i/nx;
                        float join=Hinge(x);
                        float y=top?Lerp(0,join+.3f,q):Lerp(join,941,q);
                        float local=top?q:1-q;
                        float bend=local*local*(3-2*local);
                        float push=Opening(x,f.load)*bend;
                        float iris=top?Clamp01(Min(x-638,1119-x)/48)*Clamp01((y-188)/38):0;
                        var c=new Color(1,.984f,.983f,split);
                        float cast=.13f*local*local;
                        c.g-=cast*f.load;c.b-=cast*f.load;
                        float dy=push*(top?-1:1)+(top?-359:298)*f.tear;
                        a.Vertex(new Vector2(x,y+dy),c,(x-38*f.look*iris)/1672,y/941);
                        if(i>0&&j>0)a.Link(nx+1);
                    }
                }
            }
        }
        static void Band(StoryInk a,Vector2 p,Vector2 c1,Vector2 c2,Vector2 end,float w,float angle,float opacity=1)
        {
            if(opacity<.002f)return;
            Vector2 d=new Vector2(0,8);
            a.Curve(p+d,c1+d,c2+d,end+d,w*1.16f,new Color(.011f,.004f,.017f,.63f*opacity),35);
            const int n=37;
            for(int j=0;j<=n;j++){
                float u=j/(float)n;
                Vector2 pos=StoryInk.Arc(p,c1,c2,end,u);
                Vector2 dir=((c1-p)*(1-u)*(1-u)+2*(c2-c1)*u*(1-u)+(end-c2)*u*u).normalized;
                Vector2 cross=new(-dir.y,dir.x);
                float b=w*(.52f-.037f*Sin(PI*u));
                float bright=.7f+.26f*Sin(PI*u)+.19f*dir.x;
                for(int i=0;i<9;i++){
                    float z=i switch{0=>-1,1=>-.93f,2=>-.84f,3=>-.74f,4=>-.43f,5=>.61f,6=>.86f,7=>.94f,_=>1};
                    var tint=i switch{0 or 8=>new Color(.017f,.008f,.017f),1=>new Color(.835f,.385f,.147f),
                        2=>new Color(.294f,.19f,.17f),3=>new Color(.18f,.165f,.259f),4=>new Color(.078f,.084f,.154f),
                        5=>new Color(.046f,.044f,.086f),6=>new Color(.089f,.097f,.159f),_=>new Color(.219f,.129f,.098f)};
                    tint*=bright;tint.a=opacity;
                    a.Vertex(pos+cross*b*z,tint);
                    if(i>0 && j>0)a.Link(9);
                }
            }
            for(int i=2;i<29;i+=2){
                Vector2 m=StoryInk.Arc(p,c1,c2,end,i/30f);
                Vector2 m2=StoryInk.Arc(p,c1,c2,end,(i+.94f)/30f);
                var vec=(m2-m).normalized;
                var normal=new Vector2(vec.y,-vec.x)*w*.348f;
                a.Line(m+normal,m2+normal,Max(1,w*.024f),new Color(.846f,.58f,.348f,.8f*opacity));
            }
            var tail=new Color(.084f,.076f,.116f,opacity);
            a.Dot(end,w*.498f,w*.509f,tail,angle);
            a.Dot(end,w*.226f,w*.221f,new Color(.026f,.009f,.014f,opacity));
            a.Dot(end,w*.169f,w*.169f,new Color(.721f,.346f,.077f,opacity));
            a.Dot(end-new Vector2(2,3),w*.106f,w*.073f,new Color(1,.725f,.296f,opacity),-26);
        }
        static void Fray(StoryInk a,VowFrame f)
        {
            if(f.tear>=1)return;
            float alpha=1-f.tear;
            for(int i=0;i<7;i++){
                float x=318+154*i;
                float dy=Opening(x,f.load)+271*f.tear;
                float y=Hinge(x);
                var up=new Vector2(x+12,y-65-dy);
                var low=new Vector2(x-12,y+65+dy);
                PointHole(a,up,9,alpha);
                PointHole(a,low,9,alpha);
                float order=i switch{3=>.014f,4=>.12f,2=>.213f,5=>.343f,1=>.43f,6=>.537f,_=>.599f};
                float cut=Ease(f.draw,order,order+.215f);
                var middle=(up+low)*.5f;
                float dir=i%2==0?1:-1;
                var n=new Vector2(dir*(8*(1-f.load)+67*cut),0);
                float age=Clamp01(1-Abs(cut-.5f)*2);
                if(cut<.005f){
                    Silk(a,up,Vector2.Lerp(up,low,.35f)+n,Vector2.Lerp(up,low,.79f)+n,low,11-6*f.load,true,alpha);
                    continue;
                }
                Vector2 pl=Vector2.Lerp(middle,up+new Vector2(-dir*46,-37),cut);
                Vector2 pr=Vector2.Lerp(middle,low+new Vector2(dir*44,51),cut);
                Silk(a,up,up+new Vector2(2,44),pl-n,pl,7,true,alpha);
                Silk(a,low,low-Vector2.up*44,pr+n,pr,7,true,alpha);
                a.Wash(middle,64,129,new Color(1,.612f,.262f,.41f*age));
                for(int j=0;j<4;j++){
                    var q=middle+new Vector2(Sin(i*9+j)*134,108*Cos(6*i+j))*cut;
                    a.Line(q,q+(q-middle)*.17f,3,new Color(1,.819f,.584f,.79f*age),.33f);
                }
            }
            float clamp=f.reach;
            if(clamp<.01f)return;
            // 두 끈이 하나는 위에서, 하나는 아래에서 서로 반대로 입을 누른다.
            var left=new Vector2(197,379);
            var right=new Vector2(1580,298);
            var upper=new Vector2(582,573-Opening(582,f.load));
            var lower=new Vector2(1021,676+Opening(1051,f.load));
            Band(a,left,new Vector2(-45,583),new Vector2(297,788-363*clamp),Vector2.Lerp(new Vector2(169,946),upper,clamp),77,-6);
            Band(a,right,new Vector2(1670,601),new Vector2(1458,970),Vector2.Lerp(new Vector2(1721,832),lower,clamp),79,15);
        }

        static void StrikeDust(StoryInk a,VowFrame f)
        {
            float t=f.travel;
            var center=new Vector2(1002,482);
            for(int i=0;i<41;i++){
                float n=Repeat(t*.845f+.321f*i,1);
                float angle=i*9.72f;
                var dir=new Vector2(1.22f*Cos(angle),Sin(angle));
                var place=center+dir*(n*859+42)+new Vector2(0,239*n*n);
                float mass=1+i%5;
                float visibility=Clamp01(5*n)*Clamp01((1-n)*4);
                var c=new Color(.99f,.49f,.112f,.811f*visibility);
                if(i%3!=0)c=new Color(.092f,.041f,.086f,.96f*visibility);
                a.Line(place,place-dir*(19+mass*5),mass*1.7f,c,.04f);
            }
            a.Wash(center,519,416,new Color(1,.39f,.076f,.54f*f.load));
            a.Field(0,948,new Color(1,.73f,.44f,.172f*f.load),Color.clear);
        }

        static void Unravel(StoryInk a,VowFrame f)
        {
            float pull=f.load,bend=f.draw,lost=f.tear;
            Vector2 Meet(float x,float y)=>new(x-26*pull*Pulse(y,657,118)*Pulse(x,614,191),y+7*pull);
            var first=Meet(601,638);var second=Meet(643,642);
            var third=Meet(590,714);var fourth=Meet(635,719);
            var tip=Vector2.Lerp(new Vector2(173,921),new Vector2(621,679),bend);
            tip+=new Vector2(-73*f.press-359*pull,-6*f.press+126*pull);
            float stress=Clamp01((f.press+.26f*pull)*.931f);
            float snap=Ease(pull,.815f,.987f);
            float bright=Clamp01(f.spark*(1-lost));
            var core=Meet(623,680);
            a.Wash(core,271,236,new Color(1,.408f,.079f,.24f*stress+.37f*bright));
            // 옆구리 쪽 금실은 두 땀. 끈 끝의 징이 고리를 걸어 당긴다.
            var basePoint=new Vector2(465,343);
            var knot=Vector2.Lerp(new Vector2(567,692),tip+new Vector2(-27,15),Ease(bend,.66f,1));
            float opening=Ease(f.spark,.01f,.666f);
            if(opening>.001f){
                for(int k=0;k<19;k++){
                    float u=k/18f;
                    float y=580+u*360;
                    float x=634-46*u;
                    float w=opening*(1+4*u)*(2+17*f.tear);
                    float heat=Ease(f.spark,Abs(.25f-u),1);
                    a.Wash(new Vector2(x,y),w*2+60,62,new Color(1,.247f,.019f,.52f*heat));
                    a.Dot(new Vector2(x,y),w,21,new Color(1,.895f,.492f,heat));
                }
            }
            PointHole(a,first,9,1);PointHole(a,second,9,1);PointHole(a,third,9,1);PointHole(a,fourth,9,1);
            var cutA=Vector2.Lerp(first,knot+new Vector2(163,-54),snap);
            var cutB=Vector2.Lerp(fourth,knot+new Vector2(132,73),snap);
            var mid=Vector2.Lerp(new Vector2(620,697),knot,stress);
            if(f.press<.17f)Silk(a,first,first+new Vector2(-89,13),third+new Vector2(-3,-23),knot,8,false,1-f.press*5.88f);
            Silk(a,second,second+new Vector2(-17,3),first+new Vector2(22,5),first,9,false,1-snap);
            Silk(a,third,third+new Vector2(23,5),fourth+new Vector2(-11,5),fourth,9,false,1-snap);
            if(bend>.001f){
                float front=Ease(bend,.36f,1);
                Silk(a,cutA,cutA+new Vector2(-22,9),mid+new Vector2(25,-4-58*snap),knot,7,false,front);
                Silk(a,cutB,cutB+new Vector2(-18,-3),mid+new Vector2(14,58+47*snap),knot,7,false,front);
            }
            Band(a,basePoint,new Vector2(128,207),tip+new Vector2(-232,160-256*stress),tip,75,8);
            a.Dot(basePoint,36,40,new Color(.11f,.062f,.041f));
            a.Dot(basePoint,31,36,new Color(.742f,.367f,.109f));
            a.Dot(basePoint,22,27,new Color(.056f,.042f,.088f));
            a.Wash(basePoint,72,48,new Color(1,.424f,.08f,.283f));
            if(bend>.84f)Silk(a,tip+new Vector2(-26,28),tip+new Vector2(-42,-4),tip+new Vector2(19,-33),tip+new Vector2(27,-6),7,false,Ease(bend,.84f,1));
            if(bright>.01f){
                for(int i=0;i<33;i++){
                    float q=Repeat(i*.27f+lost,1);
                    var d=new Vector2(Cos(i*1.349f),Sin(i*1.349f));
                    var pos=core+d*(21+q*530);
                    a.Line(pos,pos+d*(6+21*q),3,new Color(1,.781f,.265f,bright*Sin(PI*q)),.32f);
                }
            }
            a.Wash(core,460,375,new Color(1,.645f,.192f,bright*.59f));
        }
        // 한 줄의 솔기에서 빛이 먼저 새고, 늘어진 실밥 뒤로 출구가 열린다.
        static void OpenEyelet(StoryInk a,VowFrame f)
        {
            float age=f.tear;
            if(age<=.008f)return;
            const int n=68;
            var root=new Vector2(620,671);
            var c=new Color(1,1,1,Ease(age,0,.22f));
            float width=2+78*age+560*Pow(age,5);
            for(int j=0;j<=n;j++){
                float v=j/(float)n;
                float y=Lerp(-31-58*Ease(age,0,.38f)-392*Pow(age,6),127+411*age,v);
                float wave=Pow(Max(0,Sin(v*PI)),.76f);
                float ripple=.46f*Sin(25*v)+.225f*Sin(v*139);
                for(int i=0;i<=8;i++){
                    float h=(i-4)*.25f;
                    float x=h*(width*wave+(2+7*wave)*ripple)-.085f*y;
                    float u=Clamp01(.489f+x*.00043f);
                    float dy=Clamp01(.46f+y*.00068f);
                    a.Vertex(root+new Vector2(x,y),c,u,dy);
                    if(i>0&&j>0)a.Link(9);
                }
            }
        }

        static void FiberLight(StoryInk a,VowFrame f)
        {
            float age=f.tear;
            float glow=Ease(age,0,.17f)*(1-Ease(age,.75f,1));
            if(glow<=0)return;
            float width=2+78*age+560*Pow(age,5);
            for(int side=-1;side<=1;side+=2){
                Vector2 prev=Vector2.zero;
                for(int j=0;j<=68;j++){
                    float v=j/68f;
                    float y=Lerp(-31-58*Ease(age,0,.38f)-392*Pow(age,6),127+411*age,v);
                    float wave=Pow(Max(0,Sin(v*PI)),.76f);
                    float ripple=.46f*Sin(25*v)+.225f*Sin(v*139);
                    var p=new Vector2(620+side*(width*wave+(2+7*wave)*ripple)-.085f*y,671+y);
                    float power=glow*wave;
                    if(j>0){
                        a.Line(prev,p,6.5f,new Color(1,.357f,.016f,power*.65f));
                        a.Line(prev,p,2.42f,new Color(1,.983f,.657f,power));
                    }
                    if(j%3==2){
                        a.Wash(p,57+age*33,42,new Color(1,.57f,.12f,power*.38f));
                        var d=new Vector2(-side*(8+12*wave),15*Sin(j*37.3f+age*6));
                        a.Curve(p,p+d*.52f,p+d*.92f+new Vector2(0,9),p+d,2.31f,
                            new Color(1,.967f,.728f,power),6,.23f);
                    }
                    prev=p;
                }
            }
        }
    }
}

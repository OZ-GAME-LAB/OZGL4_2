using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class StoryForeground
    {
        // 원화 좌표계의 피사체와 카메라를 분리한다. 눈꺼풀은 홍채와 분리된 가죽 면이다.
        static void Cinematic(VertexHelper v,VowFrame f,VowPlane plane)
        {
            var a=new StoryInk(v,f.field);
            bool body=plane==VowPlane.Panel,action=plane==VowPlane.Action;
            bool n=plane==VowPlane.Under,prop=plane==VowPlane.Touch;
            switch(f.key){
                case "vowSew":case "vowKnot":
                    if(body)CloseEye(a,f,0);
                    if(action || prop)BindMouth(a,f,prop);
                    break;
                case "vowCatch":case "vowTear":
                    if(body)CloseEye(a,f,1);
                    if(prop)OpenEyelet(a,f);
                    if(action)Unravel(a,f);
                    break;
                case "vowNest":case "vowSorry":case "vowRest":case "vowFound":
                    if(body)CloseEye(a,f,2);
                    if(action)LastBreath(a,f);
                    break;
                case "vowStrain":case "vowWarn":case "vowHold":case "vowBurst":case "vowRush":
                    if(n)Maw(a,f);
                    if(body)StrainingLip(a,f);
                    if(action)Fray(a,f);
                    break;
                case "vowShove":case "vowTurn":
                    if(body)Print(a,Color.white);
                    if(action && f.key=="vowShove")StrikeDust(a,f);
                    else if(action)a.Wash(new Vector2(876,403),251,78,new Color(1,.396f,.086f,.39f*Pulse(f.t,.574f,.163f)),-29);
                    break;
                case "vowHome":case "vowStill":case "vowStar":case "vowDrag":case "vowSlip":case "vowNear":
                    AlongStone(a,f,plane);
                    break;
            }
            if(plane==VowPlane.Finish && f.key=="vowTear" && f.spark>0)FiberLight(a,f);
            if(plane==VowPlane.Finish && f.key!="vowHome"){
                float fade=f.key=="vowFound"?0:1-f.dim;
                if(fade>0){
                    float wind=f.still?0:f.t;
                    float w=(.123f+.015f*Sin(wind*3)+.011f*Sin(wind*7.82f))*fade;
                    a.Wash(new Vector2(86,120),754,716,new Color(1,.383f,.063f,w));
                }
                var top=new Color(.004f,.007f,.036f,.135f+.28f*f.dim);
                a.Field(0,161,top,Clear(top));
                a.Field(728,950,Clear(top),top);
            }
        }
        static Color Clear(Color color){color.a=0;return color;}
        static void Print(StoryInk a,Color c)
        {
            a.Tile(Vector2.zero,new Vector2(1672,0),new Vector2(1672,941),new Vector2(0,941),c,c);
        }
        static readonly float[][] CoverTop={
            new float[]{325,339,345,347,347,345,337,326,316,304,291,279,267,256,246,241,237,236,236,238,241},
            new float[]{280,289,296,298,298,296,293,288,282,275,267,258,250,241,233,226,221,216,211,207,205},
            new float[]{449,450,450,449,448,446,443,439,435,430,424,417,410,402,395,387,380,374,367,361,356},
            new float[]{364,289,255,223,201,183,165,151,139,130,124,123,124,129,138,149,163,188,217,255,313}
        };
        static readonly float[][] CoverBottom={
            new float[]{325,366,391,411,427,441,452,459,463,466,466,463,458,450,438,424,402,377,344,303,241},
            new float[]{280,316,331,346,357,364,370,374,375,374,371,366,359,351,340,327,311,292,270,244,205},
            new float[]{449,471,476,481,486,489,490,491,490,488,485,481,475,468,461,451,440,426,410,386,356},
            new float[]{364,381,385,393,398,405,411,417,421,425,425,424,422,417,408,398,384,367,352,332,313}
        };
        static void CloseEye(StoryInk a,VowFrame f,int id)
        {
            float x0=id switch{0=>585,1=>1006,2=>583,_=>601};
            float range=id switch{0=>777,1=>531,2=>421,_=>576};
            var baseTone=Color.Lerp(Color.white,new Color(.295f,.441f,.714f),f.dim);
            float open=f.lid;
            // 기운 장갑은 제자리에 둔 채 가죽이 팔 위에 얹히고 지퍼가 마지막 숨을 내쉰다.
            const int nx=100,ny=64;
            for(int j=0;j<=ny;j++){
                float y=941f*j/ny;
                for(int i=0;i<=nx;i++){
                    float x=1672f*i/nx;
                    var p=new Vector2(x,y);
                    float u=(x-x0)/range;
                    float q=20*Clamp01(u);
                    float h1=Lid(CoverTop[id],q),h2=Lid(CoverBottom[id],q);
                    float iris=Clamp01((Min(y-h1,h2-y)-2)/22)*Clamp01(Min(u,1-u)*6);
                    float fall=id==2?f.load*SmoothStep(1,0,(y-381)/270):0;
                    if(id==2){
                        float voice=Clamp01(1-Abs(y-551)/53)*Clamp01(1-Abs(x-691)/158);
                        p.y+=voice*voice*Sign(y-547)*3.3f*f.press;
                    }
                    float tighten=id==0?f.load*Pulse(y,608,117)*Pulse(x,1147,149):0;
                    float tug=id==1?f.load*Pulse(y,657,118)*Pulse(x,614,191):0;
                    p.x+=6*tighten-26*tug;
                    p.y+=3*tighten+7*tug-15*fall;
                    var c=baseTone;
                    c.r*=1-.23f*iris*f.dim;
                    a.Vertex(p,c,(x-32*f.look*iris)/1672,y/941);
                    if(i>0&&j>0)a.Link(nx+1);
                }
            }
            if(open<.001f)return;
            for(int j=0;j<=16;j++){
                float v=j/16f;
                for(int i=0;i<=100;i++){
                    float q=.2f*i;
                    float x=x0+range*i/100;
                    float edge=Clamp01(Min(i,100-i)*.415f);
                    float h=Lid(CoverTop[id],q);
                    float end=Lid(CoverBottom[id],q);
                    float y=h-3-(id==0?113:75)*(1-v);
                    float travel=(end-h+5)*open*SmoothStep(0,1,v);
                    var c=baseTone;
                    float relief=1-.206f*open*Sin(v*PI);
                    c.r*=relief;c.g*=relief;c.b*=relief;c.a=edge;
                    float drop=id==2?f.load*SmoothStep(1,0,(y-381)/270)*15:0;
                    a.Vertex(new Vector2(x,y+travel-drop),c,x/1672,y/941);
                    if(i>0&&j>0)a.Link(101);
                }
            }
        }

        static void LastBreath(StoryInk a,VowFrame f)
        {
            float dim=Clamp01(f.dim/.62f);
            var ambient=new Color(.006f,.012f,.042f,.315f*dim);
            a.Field(0,941,ambient,ambient);
            // 6층의 기움에만 낮은 볕이 남는다.
            a.Wash(new Vector2(228,760),344,171,new Color(1,.496f,.135f,.096f+.097f*dim),-22);
            float alive=Clamp01(1-f.lid*1.7f);
            if(alive<=0)return;
            var p=new Vector2(737+26*f.look,458-12*f.load);
            a.Wash(p,71,38,new Color(1,.566f,.236f,.33f*alive),-12);
            // 소매의 작은 땀이 눈에 맺히는 반사
            for(int i=0;i<5;i++){
                float t=i*.38f-2.34f;
                Vector2 point=p+new Vector2(29*Cos(t),16*Sin(t)+19);
                a.Line(point,point+new Vector2(2,4),1.8f,new Color(1,.763f,.317f,.73f*alive));
            }
        }

        static void Silk(StoryInk a,Vector2 from,Vector2 c1,Vector2 c2,Vector2 to,float w,bool white,float show=1)
        {
            if(show<=0)return;
            Vector2 v=new(0,6);
            a.Curve(from+v,c1+v,c2+v,to+v,w+4,new Color(.04f,.014f,.028f,.48f*show));
            a.Curve(from,c1,c2,to,w+2.8f,new Color(.083f,.019f,.006f,.94f*show));
            a.Curve(from,c1,c2,to,w,white?new Color(.95f,.79f,.576f,show):new Color(1,.515f,.04f,show));
            v=new Vector2(.65f,-1.17f);
            a.Curve(from+v,c1+v,c2+v,to+v,w*.39f,new Color(1,.933f,white?.807f:.427f,show));
        }
        static void PointHole(StoryInk a,Vector2 p,float size,float alpha)
        {
            a.Wash(p,size*3,size*2,new Color(.878f,.301f,.038f,.46f*alpha));
            a.Dot(p+new Vector2(0,1.5f),size,size*.875f,new Color(.836f,.429f,.147f,alpha));
            a.Dot(p,size,size*.882f,new Color(.047f,.009f,.009f,alpha));
        }

        static void BindMouth(StoryInk a,VowFrame f,bool handOnly)
        {
            bool knot=f.key=="vowKnot";
            float n=f.draw;
            int index=Min(6,FloorToInt(n));
            float cycle=knot?Clamp01(f.t/.68f):n-index;
            float through=Ease(cycle,.16f,.65f);
            float free=Ease(cycle,.64f,1);
            float wait=knot?Ease(f.t,.49f,.915f):0;
            float ease=1-Ease(cycle,.016f,.2f)+free;
            int last=Min(6,index+1);
            Vector2 Top(int i)=>new(462+i*117,551+3*Sin(i));
            Vector2 Low(int i)=>new(445+i*117,664+4*Cos(i));
            float opacity=knot?1-Ease(f.t,.88f,1.01f):Ease(f.reach,.19f,.6f);
            Vector2 point=Vector2.Lerp(Vector2.Lerp(Top(index),Low(index),through),Top(last),free);
            Vector2 tip=point+new Vector2(68*ease+173*wait+827*(1-f.reach),-25*ease-58*wait+116*(1-f.reach));
            float angle=-16+33*through*(1-free)+8*ease+wait*8;
            Vector2 axis=StoryInk.Turn(Vector2.right,angle);
            var grip=tip+axis*126;
            var end=grip+axis*56;
            if(handOnly){
                if(f.reach<=0)return;
                float factor=.755f+.06f*ease;
                Vector2 Pin(float x,float y)=>grip+StoryInk.Turn((new Vector2(x,y)-new Vector2(141,378))*factor,angle*.332f+5);
                var one=Pin(0,0);var two=Pin(1672,0);var three=Pin(1672,941);var four=Pin(0,941);
                var shade=new Color(.013f,.007f,.028f,.456f);
                var offset=new Vector2(-17,24);
                a.Tile(one+offset,two+offset,three+offset,four+offset,shade,shade);
                a.Tile(one,two,three,four,new Color(1,.96f,.935f),new Color(.797f,.77f,.85f));
                return;
            }
            for(int i=0;i<7;i++){
                var p=Top(i);var q=Low(i);
                float pass=Clamp01(n-i);
                if(i==6 && knot)pass=cycle;
                if(i>index)break;
                float pierced=Ease(pass,0,.17f);
                float catchLow=Ease(pass,.49f,.69f);
                PointHole(a,p,9,pierced);PointHole(a,q,9,catchLow);
                float progress=Ease(pass,.145f,.623f);
                float loose=Sin(PI*Ease(pass,.13f,.97f));
                float taut=knot&&i==6?1-wait:0;
                float arc=(48*loose+22*taut)*progress;
                var dest=Vector2.Lerp(p,q,progress);
                if(progress>.006f)
                    Silk(a,p,p+new Vector2(3+arc,33*progress),dest+new Vector2(arc,-34*progress),dest,9,true);
            }
            if(opacity<=0)return;
            var anchor=index==0&&cycle<.22f?tip:Vector2.Lerp(Top(index),Low(index),Ease(cycle,.485f,.697f));
            if(!knot)anchor=Vector2.Lerp(anchor,Top(last),free);
            float slack=119*(1-wait)+14*Sin(cycle*PI);
            var eye=end-axis*11;
            Silk(a,anchor,anchor+new Vector2(24,slack),eye+new Vector2(-37,slack+23),eye,5,true,opacity);
            a.Line(tip+Vector2.up*5,end+Vector2.up*5,1.1f,new Color(.034f,.014f,.016f,.71f*opacity),13);
            a.Line(tip,end,1.1f,new Color(.383f,.263f,.221f,opacity),9);
            a.Line(tip,end-Vector2.up*2,1,new Color(1,.921f,.76f,opacity),4.2f);
            a.Dot(eye,7,3.61f,new Color(.168f,.048f,.017f,opacity),angle);
            a.Wash(tip,28,15,new Color(1,.82f,.491f,.26f*opacity));
        }
    }
}

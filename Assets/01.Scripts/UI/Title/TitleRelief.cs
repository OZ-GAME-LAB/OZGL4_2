using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 금실, 황동 세공, 빛이 지나가는 면을 한 개의 UI 메시로 표현
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TitleRelief : MaskableGraphic
    {
        public enum Shape { Dial, Thread, Weave, Start, Line, Star, Lock, Autumn, Motes,
            Twilight, Crossroads, Valley, Tower, Night, Shine, Gleam, Hoop, Chevron, Trait }
        public Shape shape;
        public Image logo;
        Texture2D portraitLight;
        public override Texture mainTexture => portraitLight ? portraitLight :
            logo && logo.sprite ? logo.sprite.texture : base.mainTexture;

        internal void SetPortraitLight(Texture2D texture)
        {
            portraitLight=texture;
            SetMaterialDirty();
            SetVerticesDirty();
        }

        float clock;
        internal void Tick(float t)
        {
            if(clock==t)return;
            clock=t;
            SetVerticesDirty();
        }

        static Color Ink(uint v,float a=1) =>
            new(((v>>16)&255)/255f, ((v>>8)&255)/255f, (v&255)/255f, a);
        static Vector2 Polar(float rad) => new(Mathf.Cos(rad),Mathf.Sin(rad));
        static float Seed(int i) => Mathf.Repeat(Mathf.Sin(i*111.18f+34.56f)*17431f,1);
        static readonly Color sun=Ink(0xffd994),hot=Ink(0xfff1c1),bronze=Ink(0xb36832);
        static Color Fade(Color c,float a){c.a*=Mathf.Clamp01(a);return c;}
        static void Tri(VertexHelper h,int start)
        {
            h.AddTriangle(start,start+1,start+2);
            h.AddTriangle(start,start+2,start+3);
        }

        protected override void OnPopulateMesh(VertexHelper h)
        {
            h.Clear();
            var rect=rectTransform.rect;
            if(portraitLight){
                PortraitLight.Draw(h,rect,clock);
                return;
            }
            var mid=rect.center;
            float w=rect.width*.5f,b=rect.height*.5f;
            if(w<=0 || b<=0)return;
            void V(Vector2 p,Color c) => h.AddVert(mid+p,c*color,Vector2.zero);
            void Bar(Vector2 p,Vector2 q,float width,Color a,Color end)
            {
                Vector2 s=Vector2.Perpendicular((q-p).normalized)*(width*.5f);
                int k=h.currentVertCount;
                V(p-s,a);V(p+s,a);V(q+s,end);V(q-s,end);Tri(h,k);
            }
            // Fade across the last display pixel of the title filigree even at fractional canvas scales.
            void Filament(Vector2 p,Vector2 q,float width,Color a,Color end)
            {
                float feather=.84f/Mathf.Max(canvas ? canvas.scaleFactor : 1,.3f);
                Vector2 normal=Vector2.Perpendicular((q-p).normalized);
                Vector2 core=normal*Mathf.Max(.035f,width*.5f-feather*.39f);
                Vector2 fringe=core+normal*feather;
                int k=h.currentVertCount;
                V(p-core,a);V(p+core,a);V(q+core,end);V(q-core,end);Tri(h,k);
                V(p-fringe,Fade(a,0));V(p+fringe,Fade(a,0));
                V(q+fringe,Fade(end,0));V(q-fringe,Fade(end,0));
                h.AddTriangle(k+4,k,k+3);h.AddTriangle(k+4,k+3,k+7);
                h.AddTriangle(k+1,k+5,k+6);h.AddTriangle(k+1,k+6,k+2);
            }
            void Dot(Vector2 p,float radius,Color c)
            {
                int k=h.currentVertCount;
                V(p+Vector2.up*radius,c);V(p+Vector2.right*radius,c);
                V(p-Vector2.up*radius,c);V(p-Vector2.right*radius,c);Tri(h,k);
            }
            void Star(Vector2 p,float size,Color c)
            {
                int first=h.currentVertCount;
                V(p,c);
                for(int j=0;j<=32;j++){
                    Vector2 v=Polar(Mathf.PI*j/16);
                    V(p+size*new Vector2(v.x*v.x*v.x,v.y*v.y*v.y),c);
                    if(j>0)h.AddTriangle(first,first+j,first+j+1);
                }
            }
            void Shine(Vector2 p,float r,Color c)
            {
                if(c.a<.01f)return;
                int k=h.currentVertCount;
                V(p,c);
                for(int j=0;j<=8;j++){
                    V(p+Polar(Mathf.PI*j*.25f)*r,Fade(c,0));
                    if(j>0)h.AddTriangle(k,k+j,k+j+1);
                }
                Dot(p,r*.21f,hot*c);
            }
            void Gradient(float start,float end,uint ink,float a,float next,bool y=false)
            {
                int k=h.currentVertCount;
                Vector2 axis=y?Vector2.down*b:Vector2.right*w;
                Vector2 side=y?Vector2.right*w:Vector2.up*b;
                Vector2 from=axis*(2*start-1),to=axis*(2*end-1);
                V(from-side,Ink(ink,a));V(from+side,Ink(ink,a));
                V(to+side,Ink(ink,next));V(to-side,Ink(ink,next));Tri(h,k);
            }
            switch(shape)
            {
                case Shape.Trait:
                    for (int sign=-1; sign<=1; sign+=2)
                    {
                        Vector2 side=Vector2.right*sign;
                        Bar(side*39, side*w, 1.15f, Fade(sun,.92f), Fade(sun,0));
                        Dot(side*38, 2.4f, sun);
                    }
                    break;
                case Shape.Twilight:
                    Gradient(0,.19f,0x08091b,.21f,.56f);
                    Gradient(.19f,.32f,0x08091b,.56f,.44f);
                    Gradient(.32f,.52f,0x08091b,.44f,0);
                    Gradient(.84f,1,0x060712,0,.4f,true);
                    break;
                case Shape.Crossroads:
                    Gradient(0,.24f,0x070610,.66f,0,true);
                    Gradient(.5f,.73f,0x080612,0,.62f,true);
                    Gradient(.73f,1,0x080612,.62f,.98f,true);
                    break;
                case Shape.Tower:
                    Gradient(.49f,.78f,0x050b1b,0,.53f);
                    Gradient(.78f,1,0x050b1b,.53f,.65f);
                    break;
                case Shape.Valley:
                    Gradient(0,.45f,0x17111f,.42f,.27f);
                    Gradient(.45f,.67f,0x161020,.27f,.96f);
                    Gradient(.67f,1,0x100d1a,.96f,.94f);
                    Gradient(0,.49f,0x100e16,.7f,0,true);
                    Gradient(.49f,1,0x080612,0,.86f,true);
                    break;
                case Shape.Night:
                    Gradient(.28f,.49f,0x080919,0,.79f);
                    Gradient(.49f,.88f,0x080919,.79f,.86f);
                    Gradient(.88f,1,0x080919,.86f,.4f);
                    Gradient(0,.27f,0x08091a,.63f,0,true);
                    Gradient(.7f,1,0x120918,0,.54f,true);
                    break;
                case Shape.Dial:
                    for(int sign=-1;sign<=1;sign+=2){
                        var v=Vector2.right*sign;
                        Filament(v*48,v*w,1.28f,Fade(sun,.7f),Fade(sun,0));
                        Dot(v*102,3,Fade(sun,.75f));
                        for(int i=0;i<32;i++){
                            Vector2 Point(float t)=>new(144*t-72,sign*9*t*(4-4*t));
                            Filament(Point(i/32f),Point((i+1)/32f),1.12f,Fade(sun,.6f),Fade(sun,.6f));
                        }
                    }
                    break;
                case Shape.Star:
                    Star(Vector2.zero,b,sun);
                    Star(Vector2.zero,b*.62f,hot);
                    break;
                case Shape.Line:
                    for(int sign=-1;sign<=1;sign+=2){
                        Vector2 side=Vector2.right*sign;
                        Bar(side*28,side*w,1.15f,sun,Fade(sun,0));
                        Bar(side*28+Vector2.down*3,side*w*.8f+Vector2.down*3,.8f,Fade(sun,.65f),Fade(sun,0));
                    }
                    Star(Vector2.zero,Mathf.Min(14,b),sun);
                    break;
                case Shape.Chevron:
                    Shine(Vector2.zero,32,Ink(0x0e0604,.94f));
                    for(int side=-1;side<=1;side+=2){
                        var from=new Vector2(-7,side*18);
                        var tip=new Vector2(9,0);
                        Bar(from,tip,7,Ink(0x281305,.85f),Ink(0x150a04));
                        Bar(from,tip,4.2f,bronze,sun);
                        Bar(from,tip,1.55f,sun,hot);
                        Bar(new Vector2(9,side*5),new Vector2(9,side*31),1,bronze,Fade(sun,0));
                    }
                    Dot(new Vector2(9,0),4,hot);
                    break;
                case Shape.Lock:
                    for(int i=0;i<24;i++) {
                        Vector2 Arc(float x)=>Polar(Mathf.PI*x/24)*10+Vector2.up*7;
                        Bar(Arc(i),Arc(i+1),4.2f,sun,hot);
                    }
                    for(int s=-1;s<=1;s+=2)
                        Bar(new Vector2(10*s,9),new Vector2(10*s,0),4,sun,bronze);
                    Bar(Vector2.up*3,Vector2.down*18,32,sun,bronze);
                    Bar(Vector2.up*1,Vector2.down*16,28,Ink(0x584027),Ink(0x291a14));
                    Dot(Vector2.down*6,4,hot);
                    Bar(Vector2.down*6,Vector2.down*12,3,hot,sun);
                    break;
                case Shape.Start:
                    void Cut(float pad,Color left,Color center,Color bottom){
                        float x=w-pad,y=b-pad,c=11-pad*.6f;
                        int k=h.currentVertCount;
                        V(Vector2.zero,center);
                        for(int j=0;j<=8;j++){
                            int n=j%8;
                            var v=new Vector2(n<2||n>=6?-1:1,n<4?1:-1);
                            bool edge=n%4==0||n%4==3;
                            V(v*new Vector2(x-(edge?0:c),y-(edge?c:0)),v.y<0?bottom:left);
                            if(j>0) h.AddTriangle(k,k+j,k+j+1);
                        }
                    }
                    Cut(0,Ink(0xc88a49),sun,Ink(0x965329));
                    Cut(2,Ink(0x5c321c),bronze,Ink(0x2a120a));
                    Cut(5,Ink(0xd99854),hot,Ink(0x985924));
                    Cut(6,Ink(0x874319),Ink(0x9c5021),Ink(0x4b250e));
                    // 게임 시작은 글자 양쪽의 선만 살리고 테두리 안쪽의 겹선은 생략한다.
                    // Bar(new(-w+23,b-8),new(w-23,b-8),2,Fade(sun,.25f),Fade(sun,.25f));
                    for(int s=-1;s<=1;s+=2)
                        Bar(new(115*s,0),new(181*s,0),1.2f,Fade(sun,.76f),Fade(sun,0));
                    break;
                case Shape.Gleam:
                    if(clock<=0 || clock>=1)break;
                    float x0=Mathf.Lerp(-w-b*2,w+b*2,clock);
                    for(int sign=-1;sign<=1;sign+=2){
                        int k=h.currentVertCount;
                        var c=Fade(hot,Mathf.Sin(clock*Mathf.PI)*.26f);
                        var hi=new Vector2(x0+13,b-6);var lo=new Vector2(x0-13,-b+6);
                        Vector2 Clip(Vector2 point)=>new(Mathf.Clamp(point.x,16-w,w-16),point.y);
                        V(Clip(hi),c);V(Clip(lo),c);V(Clip(lo+Vector2.right*(63*sign)),Fade(c,0));V(Clip(hi+Vector2.right*(63*sign)),Fade(c,0));Tri(h,k);
                    }
                    break;
                case Shape.Shine:
                    float pass=Mathf.Repeat(clock,12)-.64f;
                    if(!logo || pass<0 || pass>=1.54f)break;
                    float u=pass/1.54f;
                    for(int j=0;j<32;j++){
                        float v=j/31f;
                        float px=1.55f*u-.28f+(v-.5f)*.34f;
                        var shine=Fade(hot,Mathf.Pow(Mathf.Sin(Mathf.PI*v),3)*.7f);
                        int k=h.currentVertCount;
                        foreach(int s in sides){
                            float l=Mathf.Clamp01(px+s*.067f);
                            h.AddVert(mid+new Vector2((l*2-1)*w,s*b),shine,new Vector2(l,(s+1)*.5f));
                        }
                        if(j>0){h.AddTriangle(k-2,k-1,k+1);h.AddTriangle(k-2,k+1,k);}
                    }
                    break;
                case Shape.Thread: case Shape.Weave:
                    bool longLine=shape==Shape.Weave;
                    Vector2 Wave(float t,float y)=>new((t*2-1)*w,Mathf.Sin((t-.5f)*(longLine?Mathf.PI*7.1f:Mathf.PI*5f))*Mathf.Sin(t*Mathf.PI)*(longLine?11:6)*y);
                    for(int j=0;j<200;j++){
                        float p=j/200f,n=(j+1)/200f;
                        var c=Fade(Color.Lerp(bronze,sun,Mathf.Sin(p*Mathf.PI)),Mathf.Sin(p*Mathf.PI)*1.5f);
                        if(longLine){
                            Bar(Wave(p,1),Wave(n,1),1.3f,c,c);
                            if(j%2==0)Bar(Wave(p,-1),Wave(n,-1),1,c,c);
                        }
                        else{
                            Filament(Wave(p,1),Wave(n,1),1.45f,c,c);
                            var fine=Fade(c,.49f);
                            Filament(Wave(p,-1),Wave(n,-1),1.08f,fine,fine);
                        }
                    }
                    if(!longLine){
                        Star(Vector2.zero,16,sun);
                        Dot(Wave(.3f,1),3,sun);Dot(Wave(.7f,1),3,sun);
                    }
                    float pos=Mathf.Repeat(clock*.18f,1);
                    if(longLine)Shine(Wave(pos,1),11,Fade(sun,Mathf.Sin(Mathf.PI*pos)));
                    else{
                        float level=Mathf.Sin(Mathf.PI*pos);
                        Shine(Wave(pos,1),12,Fade(sun,.43f*level));
                        Star(Wave(pos,1),5.4f,Fade(hot,.93f*level));
                    }
                    break;
                case Shape.Hoop:
                    for(int i=0;i<8;i++){
                        Vector2 p=Polar(i*2.398f+clock*.14f)*(w*(.63f+.26f*Seed(i)));
                        float g=Mathf.Pow(Mathf.Max(0,Mathf.Sin(2*clock+i*2.1f)),4);
                        Shine(p,11*g,Fade(sun,g*.54f));
                        if(g>.1f)Star(p,6*g,Fade(hot,g));
                    }
                    break;
                case Shape.Autumn: case Shape.Motes:
                    bool autumn=shape==Shape.Autumn;
                    for(int i=0;i<43;i++){
                        float p=Mathf.Repeat(Seed(i)+clock*(.052f+Seed(i+30)*.07f),1);
                        float x=(autumn?-395:-w)+Seed(i+40)*(autumn?1340:w*2)+Mathf.Sin(p*3+i)*37;
                        float y=(autumn?-536:-b)+Seed(i+101)*(autumn?480:b*2)+p*160+Mathf.Sin(p*7+i)*13;
                        float a=Mathf.Sin(Mathf.PI*p)*(.49f+.37f*Mathf.Sin(i+clock*2.6f));
                        Shine(new(x,y),2.3f+Seed(i+20)*6,Fade(sun,a));
                    }
                    if(!autumn)break;
                    for(int i=0;i<7;i++){
                        float p=Mathf.Repeat(i*3f/7+clock*(.025f+Seed(i+23)*.037f),1);
                        Vector2 center=new(815+Seed(i)*272-711*p+62*Mathf.Sin(7*p+i),612-1252*p);
                        float angle=i+clock*.64f+p*5,flap=Mathf.Cos(clock*1.74f+i);
                        var rot=Polar(angle);
                        float s=.43f+.78f*Seed(i+5);
                        Color amber=Color.Lerp(Ink(0xa73610),Ink(0xfaa147),Seed(i+7));
                        int k=h.currentVertCount;
                        V(center,amber);
                        for(int n=0;n<=leaf.Length;n++){
                            var xy=leaf[n%leaf.Length];
                            V(center+(rot*(xy.x*flap)+Vector2.Perpendicular(rot)*xy.y)*s,Color.Lerp(amber,bronze,Seed(i+n)));
                            if(n>0)h.AddTriangle(k,k+n,k+n+1);
                        }
                    }
                    break;
            }
        }
        static readonly int[] sides={-1,1};
        static readonly Vector2[] leaf={new(0,16),new(3,5),new(10,10),new(10,5),new(16,8),new(10,0),
            new(13,-1),new(6,-3),new(11,-7),new(3,-6),new(0,-9),new(-7,-6),new(-11,-7),
            new(-6,-3),new(-15,5),new(-11,5),new(-12,10),new(-4,5)};
    }
}

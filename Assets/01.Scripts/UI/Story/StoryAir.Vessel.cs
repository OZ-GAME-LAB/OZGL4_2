using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // 13층에 멎은 물이 두 결말에서 처음으로 땅에 닿는다.
    public sealed partial class StoryAir
    {
        internal const float WaterHit=.604f, CupHit=.731f, Rebound=.244f, Rock=.147f;
        internal static float MemoryZoom(string shot,float t)=>shot=="lastOrder"?
            .082f*Ease(t/8.3f):.135f*Ease(t/4.91f);

        void Remnant(VertexHelper v,float t)
        {
            if(reduced)return;
            float size=1/(1-MemoryZoom(key,t));
            Vector2 Frame(float x,float y)=>new Vector2((x-960)*size+960,(y-540)*size+540);
            if(key=="inTheFold"){
                // 물에는 빛만 닿는다. 안쪽에 있는 동안 점 하나도 아래로 움직이지 않는다.
                Vector2 where=Frame(1072,398);
                float b=Exp(-Pow((t-1.33f)/.35f,2));
                Glow(v,where.x-960,540-where.y,45,50,new Color(.53f,.77f,1,.39f*b));
                Glint(v,where,.88f*b);
                Glint(v,Frame(1412,593),.72f*Exp(-Pow((t-2.79f)/.48f,2)));
            }else{
                Vector2 flame=Frame(101,692);
                float pulse=.19f+.033f*Sin(t*17.15f)+.04f*Sin(t*5.52f)+.024f*Cos(t*8.7f);
                Glow(v,flame.x-960,540-flame.y,316,360,new Color(1,.39f,.096f,pulse));
                Glow(v,flame.x-960,546-flame.y,52,121,new Color(1,.79f,.42f,pulse+.09f));
                float u=Ease((t-.923f)/1.843f);
                Glint(v,Frame(1267+719*u,589+12*u),.86f*Sin(PI*Sqrt(u)));
                Vector2 seal=Frame(863,338);
                Glow(v,seal.x-960,540-seal.y,181,79,new Color(1,.54f,.145f,.14f*Ease(t/.73f)));
            }
        }

        // 여관 청동잔의 단면 비례를 따른다. 화면 속에서 앞·뒷면이 바뀌는 얇은 테두리와
        // 안쪽을 각각 투영한다. 캔버스와 같은 좌표, y는 아래, z는 안쪽이 양수다.
        struct Tumbler
        {
            const int Cuts=40;
            const float Tau=2*PI;
            readonly VertexHelper v;
            readonly Vector3 up,side,depth;
            readonly float scale,phase,show;
            readonly Vector2 anchor;

            internal Tumbler(VertexHelper dst,Vector2 center,float size,float yaw,float angle,float spin,float visible)
            {
                v=dst;scale=size;phase=spin;show=visible;anchor=center;
                up=new Vector3(-Cos(angle)*Cos(yaw),Sin(angle),-Cos(angle)*Sin(yaw));
                side=new Vector3(Sin(yaw),0,-Cos(yaw));
                depth=Vector3.Cross(up,side);
            }
            internal float Foot=>scale*(Abs(up.y)*.99f+Sqrt(1-up.y*up.y)*.918f);
            Vector3 Dir(float a)=>side*Cos(a)+depth*Sin(a);
            internal Vector2 Pin(float s,float r,float a)
            {
                Vector3 d=up*s+Dir(a)*r;
                float p=scale/(1+d.z*scale*.00041f);
                return anchor+new Vector2(d.x,d.y)*p;
            }
            Color Paint(Vector3 n,float h,float a,float polish)
            {
                float l=Max(0,Vector3.Dot(n,new Vector3(.36f,-.83f,.424f)));
                float k=Clamp01(-n.z);
                float sheen=Pow(Max(0,Vector3.Dot(n,new Vector3(.415f,-.765f,-.49f))),33);
                float azure=Pow(Max(0,Vector3.Dot(n,new Vector3(-.91f,-.246f,-.331f))),9);
                float mottling=.055f*Cos(32*(a-phase)+2*h)+.029f*Sin(67*(a-phase)-3*h);
                var warm=Color.Lerp(new Color(.159f,.079f,.049f),new Color(.86f,.485f,.15f),Clamp01(.108f+.08f*h+l+mottling));
                warm+=new Color(.63f,.58f,.41f)*sheen+new Color(.08f,.17f,.221f)*azure;
                warm+=new Color(.9f,.72f,.29f)*((.23f+l)*Pow(1-k,4));
                warm*=polish;
                warm.a=show;
                return warm;
            }
            void Push(Vector2 p,Color c)=>v.AddVert(new Vector3(p.x-960,540-p.y),c,Vector2.zero);
            void Strip(float y0,float r0,float y1,float r1,float brightness,bool inside=false)
            {
                for(int i=0;i<Cuts;i++){
                    float a=i*(Tau/Cuts),b=a+Tau/Cuts;
                    Vector3 n0=(Dir(a)*(y1-y0)+up*(r0-r1)).normalized;
                    Vector3 n1=(Dir(b)*(y1-y0)+up*(r0-r1)).normalized;
                    if(inside){n0=-n0;n1=-n1;}
                    if(n0.z+n1.z>.01f)continue;
                    int j=v.currentVertCount;
                    Push(Pin(y0,r0,a),Paint(n0,y0,a,brightness));
                    Push(Pin(y0,r0,b),Paint(n1,y0,b,brightness));
                    Push(Pin(y1,r1,b),Paint(n1,y1,b,brightness));
                    Push(Pin(y1,r1,a),Paint(n0,y1,a,brightness));
                    v.AddTriangle(j,j+1,j+2);v.AddTriangle(j,j+2,j+3);
                }
            }
            void Cap(float y,float r,float brightness)
            {
                Color c=Paint(y==-1?-up:up,y,0,brightness);
                int j=v.currentVertCount;
                Push(Pin(y,0,0),c);
                for(int i=0;i<=Cuts;i++){
                    float a=i*(Tau/Cuts);
                    Push(Pin(y,r,a),c);
                    if(i>0)v.AddTriangle(j,j+i,j+i+1);
                }
            }
            // 한쪽 옆면의 여덟 갈래 나침반.
            void Emboss(float x,float y,float radius,float bend,float light)
            {
                int j=v.currentVertCount;
                var n=Dir(x);
                if(n.z>-.31f)return;
                var center=Pin(y,.919f,x);
                var col=Paint(n,y,x,light);
                Push(center,col);
                for(int i=0;i<=16;i++){
                    float a=i*(Tau/16)+bend;
                    float r=(i%2==0?(i%4==0?1:.72f):.302f)*radius;
                    float h=y+r*Cos(a);
                    Push(Pin(h,.916f,x+r*Sin(a)),Paint(n,h,x,light*(i%4==1?.6f:1.07f)));
                    if(i>0)v.AddTriangle(j,j+i,j+i+1);
                }
            }
            internal void Draw()
            {
                if(up.z<0){
                    Cap(-.742f,.77f,.21f);
                    Strip(-.75f,.77f,.973f,.806f,.33f,true);
                }
                Strip(-1,.922f,-.959f,.94f,1.27f);
                Strip(-.959f,.94f,-.876f,.939f,.52f);
                Strip(-.876f,.939f,-.856f,.913f,1.29f);
                Strip(-.856f,.913f,.864f,.851f,.81f);
                Strip(-.814f,.918f,-.783f,.918f,1.56f);
                Strip(.721f,.859f,.759f,.859f,1.48f);
                Strip(.798f,.86f,.862f,.864f,.45f);
                Strip(.857f,.86f,.892f,.896f,1.3f);
                Strip(.892f,.896f,.977f,.895f,.99f);
                Strip(.977f,.895f,1,.88f,1.75f);
                Emboss(phase,.01f,.591f,0,.39f);
                Emboss(phase,.04f,.53f,0,1.69f);
                if(up.z<0){
                    Strip(.969f,.803f,1,.806f,.62f,true);
                    Strip(1,.882f,1,.805f,1.68f);
                }else{
                    Cap(-1,.928f,.6f);
                    Strip(-1,.777f,-1,.927f,1.32f);
                }
            }
        }

        static void Bead(VertexHelper v,Vector2 p,float w,float h,float d)
        {
            float x=p.x-960,y=540-p.y;
            Glow(v,x,y,w*1.37f,h*1.12f,new Color(.05f,.095f,.131f,d));
            Glow(v,x,y,w,h,new Color(.492f,.733f,.865f,d*.86f));
            Glow(v,x+w*.26f,y+h*.36f,w*.54f,h*.39f,new Color(.997f,.952f,.784f,d));
        }

        void SpillWater(VertexHelper v,Vector2 p,float t)
        {
            if(t<0)return;
            float q=Ease(t/.324f);
            float lowY=540-p.y;
            Glow(v,p.x-960,lowY,140*q,11*q,new Color(.047f,.031f,.036f,.92f));
            Glow(v,p.x-951,lowY+2,137*q,15*q,new Color(.408f,.536f,.551f,.58f));
            for(int j=0;j<12;j++){
                float x=(2*Seed(j+336)-1)*q;
                float y=(2*Seed(j+911)-1)*q;
                Glow(v,p.x-953+x*97,lowY+7*y,(16+31*Abs(y))*q,2.46f*q,new Color(.945f,.794f,.63f,.39f));
            }
            if(reduced || t>1.83f)return;
            for(int j=0;j<18;j++){
                float m=Seed(415+j);
                float a=(t-j*.0061f)/(.239f+.342f*m);
                if(a<0||a>=1)continue;
                float x=18+Seed(515+j)*152;
                float dx=(j%3==2?x:-x)*a;
                float dy=(Seed(781+j)-.5f)*51*a-(19+86*m)*(4*a*(1-a));
                var place=p+new Vector2(dx,dy);
                float r=(2+m*4)*(1-.76f*a);
                Bead(v,place,r,r*(1+.89f*Abs(2*a-1)),1-Ease((a-.74f)/.26f));
            }
            Glint(v,p+new Vector2(-47*q,-3),.39f*Exp(-Pow((t-.44f)/.14f,2)));
        }

        void Vessel(VertexHelper v,float t)
        {
            bool left=key=="passage";
            if(reduced)t=3;
            float age=t-CupHit;
            float leap=Clamp01((t-.073f)/(CupHit-.073f));
            float flight=leap*leap;
            float first=Clamp01(age/Rebound);
            float second=Clamp01((age-Rebound)/Rock);
            float after=Clamp01(age-Rebound-Rock);
            float roll=1-Pow(1-after,3);
            Vector2 mark=left?new Vector2(266,894):new Vector2(482,779);
            var lip=mark+new Vector2(left?-151:-199,12);
            float wave=(t-.062f)/(WaterHit-.062f);
            if(wave>0 && wave<1.39f){
                // 가장 먼저 빠져나온 물은 한 줄로 이어지다가 끝이 가는 방울로 갈라진다.
                int j=0;
                Vector2 last=Vector2.zero;
                float pale=Ease(wave/.21f);
                for(int i=0;i<=40;i++){
                    float g=i/40f;
                    float k=wave-.362f*g;
                    if(k<=0 || k>=1){j=0;continue;}
                    float broad=(left?1.06f:1.24f)*(1+.21f*Sin(g*21));
                    float w=(7-4*g)*broad;
                    Vector2 p=lip+new Vector2(left?214:453,-(left?411:362))*(1-k);
                    p.y-=102*Sin(PI*k);
                    p.x+=Sin(9*g)*17*Sin(PI*k);
                    if(i%9==0 || i==2){
                        var bead=p+new Vector2(i==0?0:22*Cos(i*5),Sin(i*2)*11);
                        Bead(v,bead,1.4f*w,2.26f*w,pale);
                    }
                    if(g>.4f && Sin(g*34)>1.1f-.82f*wave){j=0;continue;}
                    var axis=j>0?p-last:new Vector2(.67f,-1);
                    var across=new Vector2(-axis.y,axis.x).normalized;
                    int start=v.currentVertCount;
                    for(int edge=-1;edge<=1;edge++){
                        Vector2 point=p+across*(edge*w);
                        Color c=edge<0?new Color(.164f,.316f,.368f,.76f):edge>0?new Color(.71f,.829f,.84f,.81f):new Color(1,.878f,.694f,.91f);
                        c.a*=pale;
                        v.AddVert(new Vector3(point.x-960,540-point.y),c,Vector2.zero);
                    }
                    if(j>0)for(int edge=0;edge<2;edge++){
                        int n=start+edge;
                        v.AddTriangle(n-3,n-2,n);v.AddTriangle(n-2,n+1,n);
                    }
                    last=p;j++;
                }
            }
            SpillWater(v,lip,t-WaterHit);
            if(t<.073f)return;
            float amp=Sin(first*PI)+.32f*Sin(second*PI);
            float descent=1-flight;
            float x=mark.x+(left?63:369)*(1-leap)-37*first-18*second-14*roll;
            float s=(left?71:83)*(.29f+.71f*leap);
            float yaw=left?.711f:.526f;
            yaw+=1.74f*descent-.112f*first-.19f*second+.152f*roll;
            float a=-1.55f*descent+.091f+.24f*Sin(first*PI)-.16f*first+.07f*Sin(second*PI)+.046f*second+.044f*Sin(28*after)*Exp(-6*after);
            float spin=-5.3f*(1-leap)+.81f*first+.29f*second+.283f*roll-.871f;
            float y=mark.y-17*(1-leap)+4*Sin(PI*first);
            float alpha=Ease(leap*4.3f);
            var volume=new Tumbler(v,Vector2.zero,s,yaw,a,spin,alpha);
            float dist=(left?287:316)*descent+75*amp;
            float shadow=.98f/(1+dist*.0138f);
            Glow(v,x-956,538-y,2.067f*s,24+dist*.053f,new Color(.01f,.003f,.008f,shadow));
            Glow(v,x-963,541-y,1.55f*s,11+dist*.021f,new Color(.026f,.012f,.009f,shadow));
            Glow(v,x-953,543-y,1.94f*s,22,new Color(.023f,.007f,.002f,.96f*shadow));
            var at=new Vector2(x,y-volume.Foot-dist+4.8f);
            var cup=new Tumbler(v,at,s,yaw,a,spin,alpha);
            cup.Draw();
            if(reduced)return;
            var rim=cup.Pin(1,.86f,.947f);
            Glint(v,rim,.68f*Exp(-Pow((age-.127f)/.081f,2)));
        }
    }
}

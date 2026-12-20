using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class StoryForeground
    {
        // 가시 앞쪽과 뒤쪽은 다음 컷 손잡이에 박힌 원화의 같은 두 면을 쓴다.
        static readonly Vector3[] VowBark={
            new(297,267,268),new(329,245,249),new(368,217,232),new(416,186,208),
            new(455,161,195),new(477,154,189),new(492,150,180),new(544,115,138),
            new(575,93,148),new(602,73,155),new(635,53,136),new(664,40,126),
            new(688,34,119),new(724,15,43),new(738,8,19),new(744,4,5)
        };
        static void ThornPass(VertexHelper v,in VowFrame f)
        {
            if(f.t<.1f || f.t>.54f)return;
            for(int j=4;j>=0;j--){
                float progress=Clamp01((f.t-.103f-j*.0065f)/.388f);
                float u=.28f*progress+.72f*progress*progress;
                float x=462+u*2590;
                float y=768-697*u-153*Sin(PI*u);
                float size=.061f+u*3.23f;
                float rot=(126+u*76)*Deg2Rad;
                var along=new Vector2(Cos(rot),Sin(rot))*size;
                var face=new Vector2(-Sin(rot),Cos(rot))*size*(.77f+.31f*progress);
                float a=Ease(progress,0,.26f)*(1-Ease(progress,.78f,.99f))*(j==0?1:.126f);
                var c=new Color(.974f,.891f,.762f,a);
                for(int k=0;k<VowBark.Length;k++){
                    var p=VowBark[k];
                    // 가시 중심을 뚫고 있던 손잡이 자리에는 이어지는 나뭇결만 남긴다.
                    float hi=k==7?121:p.y;
                    float lo=k==6?193:k==7?181:p.z;
                    int n=v.currentVertCount;
                    var pos=new Vector2(x,y)+along*(p.x-480);
                    v.AddVert(VowPoint(pos+face*(hi-164)),c,new Vector2(p.x/960,1-p.y/540));
                    v.AddVert(VowPoint(pos+face*(lo-164)),c,new Vector2(p.x/960,1-p.z/540));
                    if(k==0)continue;
                    v.AddTriangle(n-2,n-1,n);v.AddTriangle(n,n-1,n+1);
                }
            }
        }

        // 너비가 다른 동심 띠로 반사광을 부드럽게 감쇠시킨다. 전체 화면에 흰색을 덮지 않는다.
        static void BloomAt(VertexHelper v,Vector2 p,float rx,float ry,Color tint,float tilt=0)
        {
            if(tint.a<.002f || rx<=0 || ry<=0)return;
            const int count=34;
            float c=Cos(tilt),s=Sin(tilt);
            int i=v.currentVertCount;
            v.AddVert(VowPoint(p),tint,Vector2.zero);
            for(int band=1;band<=7;band++){
                float d=band/7f;
                float r=d*(.41f+.59f*d);
                var color=tint;color.a*=Clamp01(Exp(-5.68f*r*r)*(1-d*d));
                for(int k=0;k<count;k++){
                    float a=k*2*PI/count;
                    float x=Cos(a)*rx*r,y=Sin(a)*ry*r;
                    var q=p+new Vector2(x*c-y*s,x*s+y*c);
                    v.AddVert(VowPoint(q),color,Vector2.zero);
                    int l=i+1+(band-1)*count+k,m=i+1+(band-1)*count+(k+1)%count;
                    if(band==1)v.AddTriangle(i,l,m);
                    else{
                        v.AddTriangle(l-count,l,m);
                        v.AddTriangle(l-count,m,m-count);
                    }
                }
            }
        }

        static void ScreenTint(VertexHelper v,Color c)
        {
            if(c.a<.001f)return;
            int n=v.currentVertCount;
            v.AddVert(new Vector3(-961,541),c,Vector2.zero);
            v.AddVert(new Vector3(-961,-541),c,Vector2.zero);
            v.AddVert(new Vector3(961,-541),c,Vector2.zero);
            v.AddVert(new Vector3(961,541),c,Vector2.zero);
            v.AddTriangle(n,n+1,n+2);v.AddTriangle(n,n+2,n+3);
        }

        // 마지막 두 땀이 빠진 구멍에서 안감이 들린다. 그 틈 속 장면이 다음 컷의 첫 프레임이다.
        static void LipLine(in VowFrame f,float u,out Vector2 foot,out Vector2 side,out float radius)
        {
            float split=f.spark;
            float near=Ease(f.light,.02f,.98f);
            float rise=Ease(split,0,.62f);
            float strain=Clamp01(Sin((u+1)*PI*.5f));
            float wave=Sin(u*5.61f+1.06f)+.235f*Sin(18.76f*u+2.99f)+.29f*Sin(u*27.6f);
            float theta=.283f+.13f*(1-f.draw)-.321f*near;
            var along=new Vector2(-Sin(theta),Cos(theta));
            side=new Vector2(along.y,-along.x);
            float height=(9+rise*31)*f.size+near*1050;
            float lean=(wave*2.28f+1.39f*u+u*u*5.77f)*f.size;
            var center=Vector2.Lerp(f.Side+new Vector2(-1,3+27*rise)*f.size,new Vector2(888,463),near);
            foot=center+along*(height*u)+side*lean;
            radius=Pow(strain,.66f)*((.55f+6.74f*rise*rise)*f.size+near*near*1578);
        }

        static void BeyondSeam(VertexHelper v,in VowFrame f)
        {
            const int bands=54;
            float seen=Ease(f.spark,0,.059f);
            float fade=1-Ease(f.light,.37f,.93f);
            for(int j=0;j<=bands;j++){
                float u=2f*j/bands-1;
                LipLine(f,u,out Vector2 p,out Vector2 side,out float radius);
                // 구멍의 가장자리는 접힌 남색 가죽의 그늘, 금빛 반사, 풀린 보풀 순이다.
                float rag=f.size*(1.19f+.33f*Sin(j*.94f)+.16f*Cos(j*4.3f))*fade;
                for(int k=0;k<8;k++){
                    int i=Min(k,7-k);
                    int d=k<4?-1:1;
                    float soften=Ease(Abs(u),1,.85f);
                    float lift=i==0?rag*2.25f:i==1?rag*1.07f:i==2?rag*.47f:0;
                    var q=p+side*d*(radius+lift*soften);
                    var screen=new Vector2(q.x/1920,1-q.y/1080);
                    // 바로 뒤의 openedWay가 같은 시야각을 쓴다.
                    var uv=(screen-Vector2.one*.5f)*.48f+new Vector2(.467f,.588f);
                    var c=i switch{
                        0=>new Color(.07f,.031f,.012f,0),
                        1=>new Color(.129f,.064f,.072f,.74f*fade),
                        2=>new Color(1,.528f,.183f,.981f*fade),
                        _=>Color.white
                    };
                    if(i<3)uv=new Vector2(.471f,.763f);
                    c.a*=seen*soften;
                    int z=v.currentVertCount;
                    v.AddVert(VowPoint(q),c,uv);
                    if(j==0 || k==0)continue;
                    v.AddTriangle(z-9,z-8,z-1);
                    v.AddTriangle(z-1,z-8,z);
                }
            }
        }

        static void SoftRay(VertexHelper v,Vector2 a,Vector2 b,float width,Color color)
        {
            var span=b-a;
            var cross=new Vector2(-span.y,span.x).normalized*width;
            for(int i=0;i<=6;i++){
                float u=i/6f;
                var p=Vector2.Lerp(a,b,u);
                var half=cross*(.11f+.89f*u);
                var c=color;c.a*=(1-u)*(1-u);
                int j=v.currentVertCount;
                var haze=c;haze.a=0;
                v.AddVert(VowPoint(p-half),haze,Vector2.zero);
                v.AddVert(VowPoint(p),c,Vector2.zero);
                v.AddVert(VowPoint(p+half),haze,Vector2.zero);
                if(i==0)continue;
                for(int k=j;k<j+2;k++){
                    v.AddTriangle(k-3,k-2,k);v.AddTriangle(k,k-2,k+1);
                }
            }
        }

        static void VowWash(VertexHelper v,in VowFrame f)
        {
            float t=f.t;
            if(f.key=="vowDuck" && !f.still){
                float fly=Pulse(t,.345f,.109f);
                ScreenTint(v,new Color(.046f,.017f,.026f,.35f*fly));
                BloomAt(v,new Vector2(314,262),864,495,new Color(1,.398f,.09f,.13f*fly));
            }else if(f.key=="vowStar" || f.key=="vowNear" || f.key=="vowSlip" || f.key=="vowDrag"){
                float heat=f.key=="vowStar"?.67f*Pulse(t,.51f,.169f)+.415f*Pulse(t,1.08f,.173f):.089f;
                var glow=f.Jaw(84,48);
                BloomAt(v,glow,257*f.size,164*f.size,new Color(1,.196f,.013f,heat*.46f));
                BloomAt(v,f.shadow,333*f.size,51*f.size,new Color(.89f,.183f,.021f,heat*.24f));
            }else if(f.key=="vowTear" || f.key=="vowOpen"){
                if(f.spark>0){
                    float q=f.spark;
                    float live=1-Ease(f.light,.44f,.97f);
                    LipLine(f,0,out Vector2 p,out Vector2 dir,out float width);
                    var gold=new Color(1,.507f,.116f,.606f*live*q);
                    BloomAt(v,p,116+q*720,181+q*547,gold,.31f);
                    float edgeLight=live*Ease(q,.02f,.31f);
                    for(int j=0;j<16;j++){
                        float w=(j-7.5f)/9;
                        LipLine(f,w,out Vector2 where,out Vector2 side,out float r);
                        float strength=(1-w*w)*edgeLight*(.67f+.33f*Sin(2.36f*j-.16f*t));
                        var core=where+side*(r*(j%2==0?-1:1));
                        BloomAt(v,core,49+q*86,18+67*q,new Color(1,.704f,.241f,.42f*strength),-.501f);
                        BloomAt(v,where,16+q*31,24+69*q,new Color(1,.943f,.664f,.721f*strength),.394f);
                        float phi=j%3==0?.13f-w*.77f:2.658f-.51f*w;
                        var beam=new Vector2(Cos(phi),Sin(phi));
                        var end=core+beam*q*(562+473*Sin(j*8.4f)+64*j);
                        SoftRay(v,core,end,74+57*Sin(j*5.1f),new Color(1,.796f,.323f,.245f*strength));
                    }
                    for(int j=0;j<31;j++){
                        float s=Clamp01((t-.596f-.0063f*j)/.621f);
                        float phi=j*2.39996f;
                        float motes=Sin(PI*s);
                        var origin=p+new Vector2(1.32f*Cos(phi),Sin(phi))*(49+s*(135+j*17))+
                            new Vector2(-47*s,138*s*s);
                        BloomAt(v,origin,4+j%6,6+j%9,new Color(1,.873f,.469f,.87f*motes*live),phi);
                    }
                }
                // 이어지는 안감의 밝은 부분에서만 밝기가 남게 한다.
                float surge=Clamp01(f.light);
                BloomAt(v,new Vector2(861,354),1323,973,new Color(1,.706f,.259f,.587f*surge),.14f);
                BloomAt(v,new Vector2(823,362),656,615,new Color(1,.956f,.859f,.83f*surge));
                ScreenTint(v,new Color(1,.762f,.436f,.14f*surge));
            }else if(f.key=="vowFirst" || f.key=="vowMany"){
                bool first=f.key=="vowFirst";
                var source=first?new Vector2(263,418):new Vector2(893,224);
                float arrive=Ease(t,.09f,1.21f);
                BloomAt(v,source,667,581,new Color(1,.49f,.153f,.265f*arrive));
                for(int j=0;j<14;j++){
                    float phase=Repeat(t*.24f+j*.6379f,1);
                    float bright=Sin(phase*PI);
                    Vector2 place=source+new Vector2(448*Sin(5.3f*j)+62*phase,317-j%4*48-332*phase);
                    BloomAt(v,place,3+j%5,5+j%6,new Color(1,.841f,.514f,.68f*bright*arrive));
                }
                if(!first){
                    // 문에서 쏟아진 그림자가 천의 주름을 넘어온다. 발소리와 같은 순간에 앞쪽이 잠긴다.
                    for(int j=0;j<3;j++){
                        float slide=Ease(t,.06f+.372f*j,1.32f+.372f*j);
                        var start=new Vector2(763+134*j,369+24*j);
                        var end=new Vector2(829+(j-1)*1021,716+714*slide);
                        float shade=.48f*Sin(PI*slide);
                        SoftRay(v,start,end,272+slide*174,new Color(.044f,.013f,.086f,shade));
                        BloomAt(v,Vector2.Lerp(start,end,.66f),423+163*slide,113,new Color(.075f,.031f,.04f,.436f*shade),
                            Atan2(end.y-start.y,end.x-start.x));
                    }
                }
            }else if(f.key=="vowFound"){
                float arrive=Ease(t,.07f,1.04f);
                BloomAt(v,new Vector2(-528+1174*arrive,741+171*arrive),1423,481,
                    new Color(.012f,.02f,.054f,.52f*arrive),.574f);
            }else if(f.key=="loafAlone"){
                // 먼 빵집 창으로 드는 빛. 죽은 가방과 동전에는 반응을 붙이지 않는다.
                float age=f.still?0:t;
                for(int i=0;i<13;i++){
                    float s=i*2.39996f;
                    var dot=new Vector2(1372+363*Sin(s*3.4f)+15*Cos(age*.51f+s),
                        362+226*Cos(s)+18*Sin(age*.46f+s*.6f));
                    float dim=.085f+.064f*Sin(s+age*1.18f);
                    BloomAt(v,dot,1.9f+i%4,2.4f+i%4,new Color(1,.768f,.41f,dim));
                }
            }else if(f.key=="vowCarry"){
                float inset=.04f*(1-Ease(t,0,2.97f));
                Vector2 p=new(960+(687-960)/(1-inset),540+(711-540)/(1-inset));
                float breath=.85f+.086f*Sin(6*t)+.048f*Sin(12.7f*t+.97f)+.019f*Cos(19*t);
                BloomAt(v,p,102,108,new Color(1,.401f,.096f,.38f*breath));
                BloomAt(v,p,37,47,new Color(1,.67f,.22f,.54f*breath));
                BloomAt(v,p+new Vector2(0,55),139,18,new Color(1,.435f,.137f,.234f*breath),-.176f);
                BloomAt(v,p+new Vector2(-24,69),109,7,new Color(1,.612f,.29f,.153f*breath),-.19f);
            }
            if(f.ink<.999f)ScreenTint(v,new Color(.007f,.006f,.011f,1-f.ink));
        }
    }
}

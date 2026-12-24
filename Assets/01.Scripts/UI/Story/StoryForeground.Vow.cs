using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal enum VowPlane { Brace,Thread,Needle,Sword,Wrist,Teeth,Brake,Resist,Gold,Return,Sleeve,Inner,Through,Thorn,Bed,Bench,Wash,Footprint,Panel,Under,Action,Touch,Finish }

    public sealed partial class StoryForeground
    {
        VowFrame vow;
        VowPlane view;
        static readonly Rect WholeVow=new(0,0,1,1);

        internal void Vow(in VowFrame f,VowPlane plane,Texture2D texture)
        {
            if(layer!=Layer.Vow || sheet!=texture)SetMaterialDirty();
            layer=Layer.Vow;view=plane;vow=f;
            shot=f.key;sheet=texture;time=f.t;reduced=f.still;
            SetVerticesDirty();
        }

        void VowLayer(VertexHelper v)
        {
            ref var f=ref vow;
            float t=f.t;
            if(view==VowPlane.Footprint){UnderStep(new StoryInk(v,f.field),f);return;}
            if(view>=VowPlane.Panel){Cinematic(v,f,view);return;}
            switch(view){
                case VowPlane.Brace:{
                    // 왼손 기운 엄지는 버클을 받친다. 관절과 소매가 화면 아래까지 하나로 이어진다.
                    float w=481+60*f.draw;
                    var p=f.brace+new Vector2(-594*(1-f.reach),232*(1-f.reach)+8*f.load);
                    PinStamp(v,p,new Vector2(.873f,.17f),w,w*1.5f,-3.2f+2*f.load,
                        new Color(.84f,.78f,.78f));
                    break;
                }
                case VowPlane.Needle:{
                    float alpha=Ease(f.reach,0,.079f);
                    float width=1324+f.draw*64;
                    PinStamp(v,f.tail,new Vector2(.037f,.517f),width,width*.5625f,3.4f*f.draw+3.8f*f.load,
                        new Color(.943f,.917f,.901f,alpha));
                    break;
                }
                case VowPlane.Thread:NeedleWork(v,f);break;
                case VowPlane.Sword:{
                    float lift=Ease(t,.046f,.53f);
                    float over=Ease(t,.21f,1.06f);
                    float lower=Ease(t,1.11f,2.97f);
                    var p=new Vector2(1520-149*over+123*lower,1179-439*lift+121*lower+9*Sin(t*2.22f));
                    PinStamp(v,p,new Vector2(.697f,.51f),1341,754,14-14*lift+4*over-7*lower,
                        new Color(.939f,.887f,.86f));
                    break;
                }
                case VowPlane.Wrist:{
                    float k=Ease(.874f,.46f,.92f);
                    float clear=f.reach;
                    Stamp(v,new Rect(-58-137*k+659*clear,135-238*k+1194*clear,2160,1215),WholeVow,
                        new Color(.81f,.68f,.61f,1),-3+15*clear);
                    break;
                }
                case VowPlane.Teeth:{
                    float gap=326-397*Ease(.874f,.81f,.951f)+407*f.draw;
                    float shift=1084*f.draw;
                    Color edge=new(.97f,.96f,.955f,1-Ease(f.draw,.123f,.538f));
                    Stamp(v,new Rect(-248-shift,-122-gap,2416,682),new Rect(0,.5f,1,.5f),edge,-11*f.draw);
                    Stamp(v,new Rect(-248-shift,535+gap,2416,682),new Rect(0,0,1,.5f),edge,-15*f.draw);
                    break;
                }
                case VowPlane.Bed:case VowPlane.Bench:RestingEnds(v,f,view==VowPlane.Bed);break;
                case VowPlane.Resist:ResistTheStar(v,f);break;
                case VowPlane.Brake:CatchTheJaw(v,f);break;
                case VowPlane.Gold:DrawLife(v,f);break;
                case VowPlane.Return:FindSleeve(v,f);break;
                case VowPlane.Sleeve:OverSleeve(v,f);break;
                case VowPlane.Inner:{
                    float recess=Ease(f.draw,0,.6f);
                    Stamp(v,new Rect(-609-277*recess,-467,3150,2008),WholeVow,
                            new Color(.079f+.36f*recess,.072f+.29f*recess,.052f+.33f*recess,1),-9*f.draw);
                    break;
                }
                case VowPlane.Through:BeyondSeam(v,f);break;
                case VowPlane.Thorn:ThornPass(v,f);break;
                case VowPlane.Wash:VowWash(v,f);break;
            }
        }

        // 손의 고정점이 앞쪽에 있어 회전을 해도 바늘에서 손이 떨어지지 않는다.
        static void PinStamp(VertexHelper v,Vector2 at,Vector2 pin,float w,float h,float angle,Color tint)
        {
            var half=new Vector2(w,h)*.5f;
            var delta=half-Vector2.Scale(pin,new Vector2(w,h));
            float c=Cos(angle*Deg2Rad),s=Sin(angle*Deg2Rad);
            var corner=at+new Vector2(delta.x*c-delta.y*s,delta.x*s+delta.y*c)-half;
            Stamp(v,new Rect(corner.x,corner.y,w,h),WholeVow,tint,angle);
        }
        static Vector3 VowPoint(Vector2 p)=>new(p.x-960,540-p.y);

        // 둥근 바늘의 길이 방향으로만 하이라이트가 남는다.
        static void NeedleWork(VertexHelper v,in VowFrame f)
        {
            if(f.thread<=.001f)return;
            float amount=Ease(f.reach,.071f,.34f)*f.thread;
            if(amount<.001f)return;
            float wave=(.6f+.4f*f.draw)*(1-f.load);
            var axis=(f.tail-f.needle).normalized;
            var end=f.tail+axis*11;
            var socket=f.tail-axis*12;
            var needle=new StoryCord(f.needle,Vector2.Lerp(f.needle,end,.3f),Vector2.Lerp(f.needle,end,.7f),end);
            var loop=new StoryCord(f.spool,f.spool+new Vector2(11,121*wave),socket+new Vector2(-36,156*wave),socket);
            var off=new Vector2(0,6+4*wave);
            Filament(v,new StoryCord(loop.a+off,loop.b+off,loop.c+off,loop.d+off),3.4f,
                new Color(.016f,.009f,.015f,.48f*amount),false);
            Filament(v,loop,2.5f,new Color(1,.827f,.536f,amount),false);
            Filament(v,new StoryCord(needle.a+off,needle.b+off,needle.c+off,needle.d+off),3.7f,
                new Color(.01f,.014f,.028f,.64f*amount),true);
            Filament(v,needle,3.45f,new Color(.89f,.92f,.988f,amount),true);
        }

        static void Filament(VertexHelper v,StoryCord c,float width,Color col,bool steel)
        {
            const int count=27;
            for(int i=0;i<=count;i++){
                float u=(float)i/count;
                var pin=c.At(u);
                var n=c.Normal(u)*width*(steel?.083f+.917f*Ease(u,0,.25f):1);
                float reflect=steel?.87f+.13f*Cos(u*10):.91f+.09f*Sin(39*u);
                int row=v.currentVertCount;
                for(int j=0;j<5;j++){
                    float l=j switch{0=>.44f,1=>reflect,2=>reflect*1.22f,3=>reflect*.71f,_=>.27f};
                    var color=new Color(col.r*l,col.g*l,col.b*l,col.a);
                    v.AddVert(VowPoint(pin+n*(j*.5f-1)),color,Vector2.zero);
                    if(i==0 || j==0)continue;
                    int k=row+j;
                    v.AddTriangle(k-6,k-5,k);v.AddTriangle(k-6,k,k-1);
                }
            }
        }
    }
}

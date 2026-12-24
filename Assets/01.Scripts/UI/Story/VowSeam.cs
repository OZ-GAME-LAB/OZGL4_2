using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // 봉합은 따로 떠다니지 않게 지퍼의 자식으로 둔다. 2단계 원화의 지퍼 좌표(170 × 56).
    [DisallowMultipleComponent]
    internal sealed class VowSeam : MaskableGraphic
    {
        internal const int Count=7;
        float sewn=-1,tension,broken,life,gap;
        bool unfinished;

        static readonly Vector2[] Top={
            new(36,8.3f),new(53,12.4f),new(66,14.8f),new(86,17.1f),
            new(98,18.3f),new(113,18.2f),new(129,16.6f)
        };
        static readonly Vector2[] Bottom={
            new(32,25.2f),new(49,29.4f),new(62,33.4f),new(77,34.6f),
            new(95,36.3f),new(111,36.9f),new(126,35.2f)
        };
        static readonly int[] Order={5,3,1,0,2,4,6};
        static readonly Color Hole=new Color32(19,10,15,255),Down=new Color32(44,21,15,185),
            Ridge=new Color32(178,108,64,255),Linen=new Color32(233,195,130,255),White=new Color32(255,242,202,255),
            Gold=new Color32(246,158,47,255),Rim=new Color32(255,222,116,255);

        internal static Vector2 Point(int i,bool bottom) => bottom?Bottom[i]:Top[i];
        internal void Set(float count,float strain,float cut,float live,bool needle=false)
        {
            if(Abs(sewn-count)<.001f && Abs(tension-strain)<.008f && Abs(broken-cut)<.0005f &&
                Abs(life-live)<.001f && unfinished==needle)return;
            sewn=count;tension=strain;broken=cut;life=live;unfinished=needle;
            SetVerticesDirty();
        }

        Vector2 offset;
        Vector3 Pin(Vector2 p)=>new Vector3(offset.x+p.x,offset.y-p.y,0);
        void Dot(VertexHelper mesh,Vector2 p,float r,Color c)
        {
            int first=mesh.currentVertCount;
            mesh.AddVert(Pin(p),c,Vector2.zero);
            for(int j=0;j<=12;j++){
                float a=j*PI/6;
                mesh.AddVert(Pin(p+new Vector2(Cos(a),Sin(a)*.82f)*r),c,Vector2.zero);
                if(j>0)mesh.AddTriangle(first,first+j,first+j+1);
            }
        }
        void HoleAt(VertexHelper v,Vector2 p,float r)
        {
            Dot(v,p+new Vector2(.23f,.85f),r*1.12f,Ridge);
            Dot(v,p,r,Hole);
        }

        // 실의 그늘과 꼬인 가닥의 반사를 같은 곡선에 놓는다. 팽팽해지면 휨을 줄인다.
        void Thread(VertexHelper v,StoryCord curve,float width,Color strand,Color rim,int samples=16)
        {
            for(int j=0;j<=samples;j++){
                float u=(float)j/samples;
                var p=curve.At(u);var n=curve.Normal(u);
                float twist=Sin((u*4.7f+.35f)*2*PI);
                float radius=width*(.94f+.06f*twist);
                int index=v.currentVertCount;
                var mid=Color.Lerp(strand,rim,.15f+.15f*twist);
                var deep=Color.Lerp(strand,Down,.48f);
                v.AddVert(Pin(p-n*(radius+.92f)+Vector2.up*.73f),Down,Vector2.zero);
                v.AddVert(Pin(p-n*radius),deep,Vector2.zero);
                v.AddVert(Pin(p-n*radius*.31f),mid,Vector2.zero);
                v.AddVert(Pin(p+n*radius*(.33f+.19f*twist)),rim,Vector2.zero);
                v.AddVert(Pin(p+n*radius),deep,Vector2.zero);
                if(j==0)continue;
                for(int k=0;k<4;k++){
                    int t=index+k;
                    v.AddTriangle(t-5,t-4,t);
                    v.AddTriangle(t,t-4,t+1);
                }
            }
        }
        internal void SetGap(float value)
        {
            var next=Clamp01(value);
            if(Abs(gap-next)<.00075f)return;
            gap=next;
            SetVerticesDirty();
        }

        // VowPull의 입 가장자리를 추적한다. 터진 한 땀도 남은 구멍에 매달려야 한다.
        float Margin(float px,float normal)
        {
            float wide=SmoothStep(0,1,InverseLerp(.13f,.99f,gap));
            float x=(px-84)/(61+60*wide);
            float edge=Pow(Clamp01(1-x*x),.64f);
            return 26+4*x-7*x*x+32*wide+normal*((2.1f+8*gap+32*wide)*edge+1.65f);
        }

        void Loose(VertexHelper v,Vector2 p,float side,float slip,int i)
        {
            float angle=Sin(i*9.4157f+(side<0?2:0)+.317f*i);
            float ease=SmoothStep(0,1,slip);
            float tug=(1-ease)*9;
            float stub=1.7f+(1+angle)*1.24f;
            var end=p+new Vector2((1+angle*4.6f)*ease,tug*side+stub*ease*(.89f-.56f*side));
            var bend=new Vector2(-side*(1.17f+angle),side*(3.35f+2.64f*(1-slip)));
            var curl=new StoryCord(p,p+bend,end+new Vector2(-side*1.7f,-1.65f*ease),end);
            Thread(v,curl,.74f,Linen,White,8);
            if(slip>.66f)Thread(v,StoryCord.Hang(end,end+new Vector2(1.75f*angle,1.3f),.32f),.263f,Linen,White,4);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            offset=new Vector2(rectTransform.rect.xMin,rectTransform.rect.yMax);
            for(int i=0;i<Count;i++){
                float done=Clamp01(sewn-i);
                if(done<.01f)continue;
                float snap=Clamp01(broken*8-Order[i]);
                float lift=tension*(1-Abs(i-3)/4f);
                var a=Top[i]+new Vector2(0,-lift*5.3f);
                var b=Bottom[i]+new Vector2(0,lift*6.2f);
                if(gap>.045f){
                    float travel=SmoothStep(0,1,InverseLerp(.045f,.21f,gap));
                    a.y=Lerp(a.y,Min(a.y,Margin(a.x,-1)),travel);
                    b.y=Lerp(b.y,Max(b.y,Margin(b.x, 1)),travel);
                }
                HoleAt(mesh,a,2.16f+lift*.52f-.65f*snap);
                if(done>.87f)HoleAt(mesh,b,2.18f+lift*.46f-.65f*snap);
                if(snap>0){
                    Loose(mesh,a,1,snap,i);Loose(mesh,b,-1,snap,i);
                }else{
                    float bow=(1-tension)*(i==3?1.9f:1);
                    var curve=StoryCord.Hang(a,b,.6f,bow);
                    if(done<1)curve=curve.Portion(0,done);
                    Thread(mesh,curve,1.45f+lift*.23f,Linen,White);
                }
                if(i==Count-1 && done>.99f && !unfinished && snap==0){
                    var tail=b+new Vector2(7.7f,4.3f);
                    Thread(mesh,StoryCord.Hang(b,tail,1.1f),.78f,Linen,White,7);
                    Thread(mesh,StoryCord.Hang(b-Vector2.right*2.4f,b+new Vector2(3.1f,-.83f),-1.3f),1.49f,Linen,White,7);
                }
            }
            // 생명줄은 지퍼의 밝은 면사와 다른, 왼쪽 버클 아래의 금빛 두 땀.
            for(int i=0;i<2;i++){
                float kept=Clamp01(life*2-(1-i));
                var p=new Vector2(-58-i*4.8f,28+i*12.6f);
                var q=p+new Vector2(-5.2f,12.2f);
                HoleAt(mesh,p,2.42f);
                if(i==1)HoleAt(mesh,q,2.36f);
                if(kept>.003f)
                    Thread(mesh,StoryCord.Hang(q,p,-.8f,1.2f).Portion(0,kept),1.79f,Gold,Rim,13);
                else if(i==1)
                    Thread(mesh,StoryCord.Hang(q,q+new Vector2(-8,9.5f),1.82f,3),.66f,Gold,Rim,8);
            }
        }
    }
}

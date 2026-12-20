using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // 손과 물건만 담은 투명 원화. 선택 버튼과 자막은 이 레이어보다 앞에 있다.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed partial class StoryForeground : MaskableGraphic
    {
        Texture sheet;
        string shot;
        float time,tug;
        internal float clearHands;
        bool reduced;
        public override Texture mainTexture => sheet ? sheet : Texture2D.whiteTexture;

        internal static void PrepareBite()
        {
            // 도약 전에 불러와서 충돌 프레임에서는 디스크를 읽지 않는다.
            Resources.Load<Texture2D>("GameLab/Story/fangs");
            Resources.Load<Texture2D>("GameLab/Story/puncture");
            Resources.Load<Texture2D>("GameLab/Story/trace");
        }

        internal void Show(string next,float t,bool still,float lineTime=0)
        {
            if(layer!=Layer.None){layer=Layer.None;shot=null;sheet=null;SetMaterialDirty();SetVerticesDirty();}
            if(next=="wrist")next=still || t>=1.164f?"predClench":t>=.711f?"predOne":t>=.549f?"predTwo":t>=.411f?"predThree":"predWrist";
            if(next=="predFeast")next=still || t>=.94f?"puncture":t>=.45f?"caught":null;
            if(next=="predPinky" && !still)next=HuntShot.Uncurl(t);
            if(next=="feast")next=still || t>=1.77f?"trace":t>=.94f?"puncture":t>=.45f?"caught":null;
            if(shot!=next){
                shot=next;
                string image=next switch{
                    "rain" or "outpost"=>"sword",
                    "grove" or "arch" or "gate" or "pool" or "cart" or "roster"=>"props",
                    "dawn"=>"companions","door"=>"returning","caught"=>"wrist",
                    "signature" or "nameList"=>"ledger",
                    "nameFinger"=>"predFinger",
                    "holdApart" or "snapShut"=>"fangs",
                    "fangs" or "puncture" or "trace"=>next,
                    "reachLeft"=>"reach",
                    "ring" or "reach" or "ledger"=>next,
                    _=>HuntImage(next)
                };
                sheet=next is "predSeal" or "predSkid" or "predTether" or "predWaterLoop" or "predWipe"?Texture2D.whiteTexture:image==null?null:Resources.Load<Texture2D>("GameLab/Story/"+image);
                SetMaterialDirty();
            }else if(!sheet || (still==reduced && t==time && (!HuntShot.Is(next) || lineTime==tug)))return;
            tug=lineTime;time=t;
            reduced=still;
            SetVerticesDirty();
        }

        protected override void OnDisable()
        {
            sheet=null;
            shot=null;
            layer=Layer.None;
            base.OnDisable();
        }

        static float Ease(float v,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,v));
        static float Pulse(float t,float a,float width){float dt=(t-a)/width;return Exp(-dt*dt);}

        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();
            if(!sheet)return;
            float t=reduced?3:time;
            float breath=reduced?0:Sin(1.8f*t);
            Color white=Color.white;
            var full=new Rect(0,0,1,1);
            if(layer!=Layer.None){PaintHand(v);return;}
            if(HuntShot.Is(shot)){HuntMesh(v,reduced?4:t,full);return;}
            switch(shot){
                case "holdApart":{
                    float entry=Ease(t,.3f,.48f);
                    float close=Ease(t,.53f,.731f);
                    float brace=Ease(t,.84f,1.18f);
                    float leave=Ease(t,1.17f,1.57f);
                    float rattling=Sin(t*81)*Pulse(t,.82f,.16f)*6;
                    float space=679-358*entry-244*close+227*brace+678*leave+rattling;
                    float skew=2.72f*Sin(PI*brace);
                    Color c=new Color(.88f,.82f,.77f);
                    Stamp(v,new Rect(-248,-122-space,2416,682),new Rect(0,.5f,1,.5f),c,skew);
                    Stamp(v,new Rect(-248,535+space,2416,682),new Rect(0,0,1,.5f),c,-skew);
                    break;
                }
                case "caught":
                    float fall=Ease(t,.46f,.92f);
                    Stamp(v,new Rect(-58-137*fall,135-238*fall,2160,1215),full,new Color(.81f,.68f,.61f),-3);
                    break;
                case "fangs":
                    float shut=Ease(t,.81f,.951f);
                    float gap=236+90*Ease(t,.45f,.68f)-397*shut;
                    var upper=new Rect(-248,-122-gap,2416,682);
                    var lower=new Rect(-248,535+gap,2416,682);
                    Stamp(v,upper,new Rect(0,.5f,1,.5f),white);
                    Stamp(v,lower,new Rect(0,0,1,.5f),white);
                    break;
                case "puncture":
                    float hit=Max(0,t-.94f);
                    float tear=Ease(hit,.31f,.72f);
                    float recoil=Sin(56*hit)*Exp(-9.5f*hit);
                    float width=2120+tear*352+24*recoil;
                    var bite=new Rect(960-width*.5f-93*tear+recoil*41,540-width*.28125f-59*tear+24*recoil,width,width*.5625f);
                    Stamp(v,bite,full,new Color(1,.94f,.89f),-1.21f*recoil-4*tear);
                    break;
                case "trace":
                    float settle=Ease(t,2.07f,4.3f);
                    Stamp(v,new Rect(560+37*settle,716-27*settle,702-55*settle,198-15*settle),full,white);
                    break;
                case "door":
                    float near=Ease(t,0,3.5f);
                    float stride=1708+near*75;
                    var group=new Rect(960-stride*.5f,157-near*55,stride,stride*.563f);
                    Stamp(v,group,full,new Color(.97f,.92f,.86f));
                    break;
                case "dawn":
                    float sky=Ease(t,0,4.2f);
                    float widthOut=1520-82*sky;
                    var stairs=new Rect(960-widthOut*.5f,1082-widthOut*.5625f,widthOut,widthOut*.5625f);
                    Depart(v,stairs);
                    break;
                case "grove":case "arch":case "gate":case "pool":case "cart":case "roster":
                    // 원화 한 장에서 유리등과 지도, 장부를 따로 집는다.
                    float height=shot=="cart"?778:shot is "arch" or "gate"?742:731;
                    Stamp(v,new Rect(-3,height-354,164,403),Crop(12,72,345,899),white);
                    if(shot is "grove" or "arch" or "cart" or "roster"){
                        bool map=shot is "grove" or "arch";
                        float y=826+4*breath+75*(1-Ease(t,.03f,.62f))+290*clearHands;
                        var uv=map?Crop(351,10,1524,469):Crop(349,476,1524,1004);
                        Stamp(v,new Rect(128,y,933,map?365:413),uv,new Color(.56f,.54f,.57f),-4);
                    }
                    break;
                case "signature":
                    Stamp(v,new Rect(-510,-1370,4900,2756),full,new Color(.96f,.92f,.85f));
                    break;
                case "nameList":
                case "nameFinger":
                    TraceLedger(v,t,full);
                    break;
                case "ledger":
                    float turn=Ease(t,0,.52f);
                    Stamp(v,new Rect(-35,11+(1-turn)*330+breath*3,1990,1120),full,
                        new Color(.95f,.93f,.9f),2-2*turn);
                    break;
                case "ring":
                    float lift=Ease(t,0,.72f);
                    float inspect=reduced?0:Ease(t,.94f,1.43f)*.125f;
                    Stamp(v,new Rect(150-827*inspect,84+(1-lift)*387+breath*5-488*inspect,1830*(1+inspect),1030*(1+inspect)),full,
                        new Color(.99f,.97f,.92f),-8*(1-lift));
                    break;
                case "reachLeft":case "reach":
                    // 손끝은 약 1.65초에 닿는다. 가장자리의 소매는 화면 밖으로 뻗게 둔다.
                    // 우정에선 오른손으로 금실을 쥐고 있으므로 두 손의 입장 방향도 뒤집는다.
                    bool mirrored=shot=="reachLeft";
                    float left=Ease(t,.17f,1.14f);
                    float right=Ease(t,.52f,1.69f);
                    float touch=Ease(t,1.5f,1.8f);
                    float part=802f/1672f;
                    float w=2110;
                    float pivot=-95;
                    Stamp(v,new Rect(pivot+part*w-48*right+335*(1-right),-45+182*(1-right)-22*right+breath*4,w*(1-part),1188),
                        new Rect(part,0,1-part,1),white,mirror:mirrored);
                    Stamp(v,new Rect(pivot+64*left-405*(1-left),-45-128*(1-left)+23*left+breath*4-6*touch,w*part,1188),
                        new Rect(0,0,part,1),white,mirror:mirrored);
                    break;
                case "rain":case "outpost":
                    float drop=Ease(t,.03f,.27f);
                    float pull=reduced?0:Pulse(tug,.59f,.082f)+Pulse(tug,1.04f,.075f);
                    var r=new Rect(-85+10*pull,118*drop+20-4*pull,1815,1021);
                    var shadow=r;shadow.position+=new Vector2(2,12);
                    Stamp(v,shadow,full,new Color(.01f,.01f,.04f,.65f));
                    Stamp(v,r,full,new Color(.69f,.78f,.91f),2*(1-drop));
                    break;
            }
        }

        // 왼쪽 명단과 같은 좌표계에서 검지 끝을 움직인다. 장부를 받치던 오른손은 화면 밖에 둔다.
        void TraceLedger(VertexHelper v,float t,Rect uv)
        {
            float settle=Ease(t,0,.56f);
            float breathe=reduced?0:Sin(t*1.49f)*2;
            var page=new Rect(-66,-99+(1-settle)*463+breathe,2672,1503);
            if(shot=="nameList"){
                Stamp(v,page,uv,new Color(.93f,.91f,.88f));
                return;
            }
            float enter=Ease(t,.28f,.88f);
            if(enter==0)return;
            float next=Ease(t,.99f,1.29f),last=Ease(t,1.54f,1.97f);
            float lift=Sin(PI*next)+Sin(PI*last);
            float x=page.x+page.width*(.307f-.012f*next+.015f*last)+1180*(1-enter)+34*lift;
            float y=page.y+page.height*(.327f+.09f*next+.09f*last)+382*(1-enter)-17*lift;
            float a=27.5f-5.6f*next-3.2f*last-6*(1-enter);
            float w=1584+71*lift+149*(1-enter);
            float h=w*.5625f;
            float u=-.385f*w,d=.183f*h,cs=Cos(a*Deg2Rad),sn=Sin(a*Deg2Rad);
            var hand=new Rect(x-cs*u+sn*d-w*.5f,y-sn*u-cs*d-h*.5f,w,h);
            var shadow=hand;
            shadow.position+=new Vector2(4+lift*6,10+lift*10);
            Stamp(v,shadow,uv,new Color(.09f,.032f,.018f,.42f-.18f*lift),a);
            Stamp(v,hand,uv,new Color(.94f,.89f,.83f),a);
        }

        static Rect Crop(float l,float top,float r,float bottom)=>
            Rect.MinMaxRect(l/1536f,1-bottom/1024f,r/1536f,1-top/1024f);

        // 발 아래 남은 돌계단의 양 끝을 길의 그림자에 묻는다. 인물은 불투명하게 유지한다.
        static void Depart(VertexHelper vh,Rect r)
        {
            int first=vh.currentVertCount;
            const int cols=32,rows=14;
            for(int j=0;j<=rows;j++)for(int i=0;i<=cols;i++){
                float u=(float)i/cols,w=(float)j/rows;
                float x=r.x+u*r.width,y=r.y+w*r.height;
                float fade=Ease(w,.74f,.88f);
                float side=Ease(Min(u,1-u),0,.13f);
                float a=Lerp(1,side,fade)*(1-Ease(w,.89f,1));
                float d=1-.81f*Ease(y,646,1090);
                vh.AddVert(new Vector3(x-960,540-y),new Color(.95f*d,.86f*d,.83f*d,a),new Vector2(u,1-w));
                if(i==0 || j==0)continue;
                int k=first+j*(cols+1)+i;
                vh.AddTriangle(k-cols-2,k-1,k);vh.AddTriangle(k-cols-2,k,k-cols-1);
            }
        }

        static void Stamp(VertexHelper vh,Rect r,Rect uv,Color tint,float degrees=0,bool mirror=false)
        {
            int start=vh.currentVertCount;
            if(mirror){
                r.x=1920-r.xMax;
                uv=new Rect(uv.xMax,uv.y,-uv.width,uv.height);
            }
            float a=degrees*Deg2Rad,cs=Cos(a),sn=Sin(a);
            for(int i=0;i<4;i++){
                float x=i<2?-.5f:.5f,y=i==0||i==3?-.5f:.5f;
                float u=x*r.width,b=y*r.height;
                float px=r.center.x+cs*u-sn*b,py=r.center.y+sn*u+cs*b;
                var c=tint;
                float dim=1-.54f*Ease(py,660,1130);
                c.r*=dim;c.g*=dim;c.b*=dim;
                vh.AddVert(new Vector3(px-960,540-py),c,new Vector2(uv.center.x+x*uv.width,uv.center.y-y*uv.height));
            }
            vh.AddTriangle(start,start+1,start+2);vh.AddTriangle(start,start+2,start+3);
        }
    }
}

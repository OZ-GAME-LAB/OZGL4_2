using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BagStoryView
    {
        bool SeeThePoint(ref StoryHands h,bool still)
        {
            if(still || !jaws || !clasp || !StoryHands.Footing(h.key,shotTime,out float at))return false;
            bool practice=h.key=="letFall";
            if(strap)strap.enabled=false;
            if(foundation)foundation.Show(null,0,false);
            if(loose)loose.Show(null,0,false);
            h.PlaceStep(at,practice);
            foreground.Perform(h,StoryForeground.Layer.Sill,Glove(practice?"Backdrops/gateFoot":"Backdrops/towerFoot"));
            jaws.Perform(h,StoryForeground.Layer.Heel,Glove("narrowMiss"));
            clasp.Perform(h,StoryForeground.Layer.Slip,fallingBlade);
            if(air)air.Follow(h);
            return true;
        }
    }

    internal partial struct StoryHands
    {
        // 두 번 모두 같은 문턱 높이에서 본다. 연습에서는 발부터 빼고, 실전에서는 발을 떼지 못한다.
        internal const float NearFoot=.615f,StrikeStone=.876f,PracticeCut=1.391f,FailedStep=.735f;
        internal bool lookingDown;
        internal static bool Footing(string key,float age,out float elapsed)
        {
            elapsed=age-(key=="letFall"?NearFoot:0);
            return elapsed>=0 && (key=="letFall" && elapsed<PracticeCut || key=="catchFall" && elapsed<FailedStep);
        }
        internal static float SwordTime(string key,float age)
        {
            if(key=="catchFall")return CatchClock(Max(0,age-FailedStep));
            if(key!="letFall" || age<=NearFoot)return age;
            float start=age-NearFoot;
            if(start<StrikeStone)return Lerp(NearFoot,FloorHit,start/StrikeStone);
            return FloorHit+start-StrikeStone;
        }

        internal void PlaceStep(float elapsed,bool clear)
        {
            lookingDown=true;
            t=elapsed;
            float jolt=clear?Beat(t,StrikeStone+.019f,.026f)-.68f*Beat(t,StrikeStone+.083f,.048f):0;
            var dolly=new Vector2(-28*Ease(t,0,.98f)-6*jolt,8*jolt);
            // 앞꿈치를 축으로 뒤꿈치부터 들었다가 발이 땅을 떠난 뒤 무게를 뒤쪽으로 넘긴다.
            float dodge=clear?Ease(t,.397f,.928f):.026f*Ease(t,.51f,.734f);
            float lift=clear?Sin(PI*dodge):0;
            float land=clear?Beat(t,.954f,.05f):0;
            draw=dodge;
            reach=lift;
            turn=clear?4.47f*lift+1.9f*land:0;
            wrap=clear && t>.368f && t<.862f?1:0;
            cuff=dolly+new Vector2(782+495*dodge,798-135*lift-28*dodge);
            root=dolly;
            // 검끝이 발등에 닿기 직전까지는 두 장면의 낙하 곡선이 같다.
            float v=Clamp01(t/StrikeStone);
            float delta=Max(0,t-StrikeStone);
            float ricochet=delta<.208f?4*delta*(.208f-delta)/(.208f*.208f):
                delta<.318f?1.05f*(delta-.208f)*(.318f-delta)/(.11f*.11f):0;
            tip=dolly+new Vector2(796+132*v-187*Ease(delta,0,.48f),-51+213*v+634*v*v-46*ricochet);
            spin=-35-14*v+36*Ease(delta,0,.574f)+1.8f*ricochet;
        }
    }

    public sealed partial class StoryForeground
    {
        // 발밑을 비출 때 시야 전체가 작은 무대다. 따로 만든 무기 그림자와 신발 밑 접촉면은 바닥에 남긴다.
        void DoorStone(VertexHelper v)
        {
            var plate=hand.root;
            var view=new Rect(plate.x-57,plate.y-20,2034,1121);
            Stamp(v,view,new Rect(0,0,1,1),Color.white);
            var foot=hand.cuff+Vector2.up*(135*hand.reach);
            var ground=foot+new Vector2(316,-4);
            Shade(v,ground,480-38*hand.draw,43,.77f*(1-.72f*hand.reach));
            Shade(v,ground+new Vector2(84,2),382,22,.86f*(1-hand.reach));
            Shade(v,foot+new Vector2(131,-3),194,13,.95f*(1-hand.reach));
            float clearance=hand.tip.y-(plate.y+796);
            float fall=1/(1+Abs(clearance)*.009f);
            var shadow=new Vector2(hand.tip.x-clearance*.47f+38,plate.y+798);
            Shade(v,shadow,53+(1-fall)*184,9+17*(1-fall),.78f*fall);
            Shade(v,shadow+new Vector2(239,2),248,11,.53f*fall);
        }

        static void Shade(VertexHelper v,Vector2 center,float rx,float ry,float alpha)
        {
            var uv=new Vector2(.18f,.046f);
            var c=new Color(.016f,.016f,.029f,alpha);
            int at=v.currentVertCount;
            v.AddVert(new Vector3(center.x-960,540-center.y),c,uv);
            c.a=0;
            for(int i=0;i<=24;i++){
                float angle=PI*i/12;
                v.AddVert(new Vector3(center.x-960+rx*Cos(angle),540-center.y+ry*Sin(angle)),c,uv);
                if(i>0)v.AddTriangle(at,at+i+1,at+i);
            }
        }

        void Heel(VertexHelper v)
        {
            bool up=hand.wrap>.5f;
            float size=1.047f-.043f*hand.draw;
            var patch=OnCloth(up?836:0,0,836,941);
            float a=hand.turn*Deg2Rad;
            var lever=new Vector2(418-(up?141:131),470.5f-824)*size;
            var center=hand.cuff+new Vector2(Cos(a)*lever.x-Sin(a)*lever.y,
                Sin(a)*lever.x+Cos(a)*lever.y);
            var bounds=new Vector2(836,941)*size;
            PlacePiece(v,patch,center+new Vector2(12,8)*(1+hand.reach),bounds,new Color(.01f,.01f,.024f,.154f),hand.turn);
            PlacePiece(v,patch,center,bounds,Color.white,hand.turn);
        }

        void Skid(VertexHelper v)
        {
            // 실제 검 그림의 끝과 풀러를 기준으로, 원근 투영한 능선과 양날에 서로 다른 반사광을 올린다.
            float a=hand.spin*Deg2Rad;
            var axis=new Vector2(Cos(a),Sin(a));
            var normal=Vector2.Perpendicular(axis);
            float u=Clamp01(hand.t/StoryHands.StrikeStone);
            float angle=(21-53*u+116*StoryHands.Ease(hand.t,.877f,1.464f))*Deg2Rad;
            float roll=Cos(angle);
            float shine=Exp(-Pow((hand.t-.653f)/.102f,2));
            const int steps=21;
            var ends=new Vector2(897,218).normalized;
            var tan=Vector2.Perpendicular(ends);
            for(int i=0;i<=steps;i++){
                float s=i/(float)steps;
                float width=4+58*s+14*Sin(s*PI);
                float along=911*s;
                Vector2 p=hand.tip+axis*(along*1.94f);
                Vector2 tex=new Vector2(22,255)+ends*along;
                for(int j=0;j<5;j++){
                    float f=.5f*j-1;
                    var uv=tex+tan*(f*width);
                    uv=new Vector2(uv.x/1672,1-uv.y/941);
                    float height=11*Max(0,1-Abs(f)*2)*Min(1,s*6);
                    float z=width*f*Sin(angle)+height*roll+along*.34f;
                    var xy=hand.tip+(p-hand.tip+normal*((width*f*roll-height*Sin(angle))*2.13f))*(1/(1+z/2420));
                    var intensity=Clamp01(.97f+.24f*Sin(angle)*f+.36f*shine-.071f*s);
                    var tint=new Color(intensity,intensity,intensity*(1-.08f*shine));
                    int k=v.currentVertCount;
                    v.AddVert(new Vector3(xy.x-960,540-xy.y),tint,uv);
                    if(i==0||j==0)continue;
                    v.AddTriangle(k-6,k-1,k);
                    v.AddTriangle(k-6,k,k-5);
                }
            }
        }
    }

    public sealed partial class StoryAir
    {
        void Scrape(VertexHelper v)
        {
            float t=hand.t-StoryHands.StrikeStone;
            var p=hand.root+new Vector2(928-960,540-796);
            if(t<0){
                if(t>-.52f)Glint(v,hand.tip+new Vector2(136,-159),.32f*Exp(-Pow((t+.224f)/.091f,2)));
                return;
            }
            float flash=Exp(-18*t);
            Glow(v,p.x,p.y,213,48,new Color(1,.616f,.308f,.61f*flash));
            Dot(v,p.x,p.y,74,27,new Color(1,.96f,.71f,.96f*flash));
            for(int i=0;i<23;i++){
                float age=t-.047f*Seed(i+2);
                if(age<0)continue;
                float tail=Max(0,age-.014f);
                float rate=(i%4==1?1:-1)*(167+664*Seed(i+75));
                float up=104+732*Seed(i+116);
                var start=p+new Vector2(rate,up-1464*tail)*tail;
                var end=p+new Vector2(rate,up-1464*age)*age;
                if(end.y<p.y)continue;
                float opacity=1-Ease(age/(.19f+.284f*Seed(i+3)));
                Band(v,start.x,start.y,end.x-start.x,end.y-start.y,1.27f+Seed(i)*1.7f,
                    new Color(.91f,.332f,.051f,.46f*opacity),new Color(1,.881f,.56f,opacity));
            }
        }
    }
}

using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // 화면 좌표와 원화 좌표를 한 번만 맞춘다. 왼손, 바늘, 눈꺼풀은 같은 카메라를 쓴다.
    internal readonly struct StoryInk
    {
        readonly VertexHelper v;
        readonly Vector2 offset;
        readonly float scale;
        internal StoryInk(VertexHelper vertices,Rect frame)
        {
            v=vertices;
            scale=frame.width>0?frame.width/1672f:1;
            offset=frame.position;
        }

        internal static Vector2 Turn(Vector2 p,float degrees)
        {
            float a=degrees*Deg2Rad;
            return new Vector2(p.x*Cos(a)-p.y*Sin(a),p.y*Cos(a)+p.x*Sin(a));
        }

        internal void Vertex(Vector2 p,Color c,float u=0,float y=0)
        {
            p=p*scale+offset;
            v.AddVert(new Vector3(p.x-960,540-p.y),c,new Vector2(u,1-y));
        }
        internal void Link(int span)
        {
            int i=v.currentVertCount-1;
            v.AddTriangle(i-span-1,i-span,i);
            v.AddTriangle(i,i-1,i-span-1);
        }
        internal void Tile(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color top,Color bottom)
        {
            Vertex(a,top,0,0);Vertex(b,top,1,0);
            Vertex(d,bottom,0,1);Vertex(c,bottom,1,1);
            Link(2);
        }
        internal void Field(float y,float end,Color a,Color b)
        {
            Tile(new Vector2(0,y),new Vector2(1920,y),new Vector2(1920,end),new Vector2(0,end),a,b);
        }

        internal void Line(Vector2 a,Vector2 b,float width,Color c,float end=-1)
        {
            if(c.a<.002f || width<.001f)return;
            Vector2 tangent=(b-a).normalized;
            Vector2 n=new Vector2(-tangent.y,tangent.x)*.5f;
            if(end<0)end=width;
            Tile(a-n*width,b-n*end,b+n*end,a+n*width,c,c);
        }

        // 금실에 번지는 잔광과 가죽 위에 드리우는 손 그림자를 따로 그린다.
        internal void Pool(Vector2 p,float rx,float ry,Color middle,Color edge,float angle=0,int count=32)
        {
            if(Max(middle.a,edge.a)<.002f || rx<.01f || ry<.01f)return;
            int basis=v.currentVertCount;
            Vertex(p,middle);
            Vector2 x=Turn(Vector2.right,angle),y=new Vector2(-x.y,x.x);
            for(int i=0;i<count;i++){
                float a=i*(2*PI/count);
                Vertex(p+x*(rx*Cos(a))+y*(ry*Sin(a)),edge);
                v.AddTriangle(basis,basis+1+i,basis+1+((i+1)%count));
            }
        }
        internal void Wash(Vector2 p,float rx,float ry,Color c,float angle=0)
        {
            var end=c;end.a=0;
            Pool(p,rx,ry,c,end,angle);
        }
        internal void Dot(Vector2 p,float rx,float ry,Color c,float angle=0)
        {
            Pool(p,rx,ry,c,c,angle,20);
        }
        internal static Vector2 Arc(Vector2 a,Vector2 b,Vector2 c,Vector2 d,float t)
        {
            float s=1-t;
            return s*s*(s*a+3*t*b)+t*t*(t*d+3*s*c);
        }
        internal void Curve(Vector2 a,Vector2 b,Vector2 c,Vector2 d,float width,Color color,int count=24,float end=-1)
        {
            if(color.a<.002f)return;
            if(end<0)end=width;
            for(int i=0;i<=count;i++){
                float t=(float)i/count,s=1-t;
                var f=Arc(a,b,c,d,t);
                var dir=((b-a)*s*s+(c-b)*2*s*t+(d-c)*t*t).normalized;
                var n=new Vector2(-dir.y,dir.x)*(.5f*Lerp(width,end,t));
                Vertex(f-n,color);Vertex(f+n,color);
                if(i>0)Link(2);
            }
        }
    }

    public sealed partial class BagStoryView
    {
        void PaintPledge(StoryForeground plane,StoryHands h,string id,string texture=null)
        {
            if(!plane)return;
            h.cel=id;
            plane.Perform(h,StoryForeground.Layer.Pledge,texture==null?Texture2D.whiteTexture:Glove(texture));
        }
    }

    public sealed partial class StoryForeground
    {
        void PledgeLayer(VertexHelper v)
        {
            var h=hand;
            var ink=new StoryInk(v,StoryHands.Unsewing(h.key) && h.cel!="afterLight"?h.frame:default);
            switch(h.cel){
                case "hide":LeatherGrain(ink,h);break;
                case "lid":LastLook(ink,h);break;
                case "silk":TwoStitches(ink,h);break;
                case "finger":ThreadHand(ink,h);break;
                case "afterLight":AfterLight(ink,h);break;
                case "sky":Daylight(ink,h);break;
                case "velvet":InnerFold(ink,h);break;
                case "star":ClothStar(ink,h);break;
                case "rightGlove":ReachInside(ink,h);break;
                case "teeth":BraceJaw(ink,h);break;
                case "palm":PocketStar(ink,h);break;
                case "shoulder":OverShoulder(ink,h);break;
                case "turnPage":case "hoodShadow":TurnPage(ink,h);break;
            }
        }
    }
}

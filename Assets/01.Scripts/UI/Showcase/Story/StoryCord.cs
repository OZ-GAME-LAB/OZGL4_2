using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // 가방의 뒤, 장갑의 앞, 매듭에 같은 곡선을 나누어 쓴다. 좌표는 스토리 무대 좌상단 기준.
    internal readonly struct StoryCord
    {
        internal readonly Vector2 a,b,c,d;

        internal StoryCord(Vector2 start,Vector2 first,Vector2 second,Vector2 end)
        {
            a=start;b=first;c=second;d=end;
        }

        internal static StoryCord Hang(Vector2 start,Vector2 end,float sag,float sway=0)
        {
            return new StoryCord(start,Vector2.Lerp(start,end,.31f)+new Vector2(sway,sag*.83f),
                Vector2.Lerp(start,end,.72f)+new Vector2(-sway*.52f,sag*1.17f),end);
        }
        internal Vector2 At(float t)
        {
            float u=1-t;
            return a*(u*u*u)+3*b*(u*u*t)+3*c*(u*t*t)+d*(t*t*t);
        }
        Vector2 Tangent(float t)
        {
            float u=1-t;
            return (b-a)*(u*u)+(c-b)*(2*u*t)+(d-c)*(t*t);
        }
        internal Vector2 Normal(float t)
        {
            var dir=Tangent(t).normalized;
            return new Vector2(-dir.y,dir.x);
        }
        internal StoryCord Portion(float start,float end)
        {
            var p=At(start);var q=At(end);
            return new StoryCord(p,p+Tangent(start)*(end-start),q-Tangent(end)*(end-start),q);
        }

        // stitching.png에는 위에서부터 가죽, 굵은 금실, 가는 별실이 있다.
        enum Row { Leather, Life, Star }
        internal void Strap(VertexHelper mesh,float startWidth,float endWidth,bool stud=false,float light=1,float opacity=1,bool pinned=false)=>
            Trace(mesh,Row.Leather,startWidth,endWidth,stud,light,opacity,pinned);
        internal void Life(VertexHelper mesh,float width,bool loose=false,float intensity=1,float opacity=1)=>
            Trace(mesh,Row.Life,width,width,loose,intensity,opacity);
        internal void Star(VertexHelper mesh,float width,float intensity=1,float opacity=1)=>
            Trace(mesh,Row.Star,width,width,false,intensity,opacity);

        void Trace(VertexHelper v,Row row,float first,float last,bool end,float light,float opacity,bool pinned=false)
        {
            float length=0;
            var prev=a;
            for(int i=1;i<=10;i++){
                var q=At(.1f*i);
                length+=(q-prev).magnitude;
                prev=q;
            }
            if(length<1 || opacity<.003f || first+last<.5f)return;
            bool leather=row==Row.Leather,star=row==Row.Star;
            float y=leather?208.5f:star?773:514;
            float half=leather?71:star?11:40;
            float edge=end?1636:leather?1440:1510;
            float span=Min(edge-49,2*half*length/Max(2,first+last));
            int steps=Clamp(CeilToInt(length/13f),8,68);
            for(int layer=0;layer<2;layer++){
                bool shade=layer==0;
                prev=a;
                float arc=0;
                for(int i=0;i<=steps;i++){
                    float t=(float)i/steps;
                    var p=At(t);
                    arc+=(p-prev).magnitude;
                    prev=p;
                    var normal=Normal(t);
                    float r=Lerp(first,last,t);
                    float width=r+(shade?(leather?2.6f:1.68f):0);
                    float u=(edge-span*(1-Clamp01(arc/length)))/1672f;
                    // 양 끝에 징이 박힌 끈은 같은 원화의 둥근 끝을 버클 쪽에도 쓴다.
                    if(pinned && leather){
                        float along=Clamp01(arc/length);
                        float run=Min(1548,half*length/Max(2,first+last));
                        if(!end || length<7.5f*first)
                            u=(1635-Min(1584,run*2)*along)/1672f;
                        else u=(1635-run*(1-Abs(2*along-1)))/1672f;
                    }
                    if(shade)p.y+=leather?5.6f:star?1.9f:3.3f;
                    float rim=Clamp01(.5f-.5f*normal.x);
                    float ambient=leather?.82f+.14f*Sin(PI*t)+.09f*rim:.92f+.1f*rim;
                    float l=light*ambient;
                    Color tint=shade?new Color(.021f,.007f,.012f,.75f*opacity):
                        leather?new Color(l,l,l,opacity):star?new Color(l,l,.97f*l,opacity):new Color(l,l*.92f,l*.84f,opacity);
                    int j=v.currentVertCount;
                    for(int k=-1;k<=1;k+=2){
                        var q=p+normal*(width*k);
                        v.AddVert(new Vector3(q.x-960,540-q.y),tint,new Vector2(u,1-(y+half*k)/941));
                    }
                    if(i==0)continue;
                    v.AddTriangle(j-2,j-1,j);v.AddTriangle(j,j-1,j+1);
                }
            }
        }

        // 별실을 세 번 감은 자리가 화면을 바꿔도 같은 방향으로 움직인다.
        internal static void Knot(VertexHelper v,Vector2 center,Vector2 axis,float r,float alpha=1)
        {
            var n=new Vector2(-axis.y,axis.x);
            for(int i=-1;i<=1;i++){
                var p=center+axis*(i*r*.71f);
                var bend=axis*r*.43f;
                new StoryCord(p-n*r,p-n*r-bend,p+n*r-bend,p+n*r).Star(v,r*.43f,1.1f,alpha);
            }
        }
    }
}

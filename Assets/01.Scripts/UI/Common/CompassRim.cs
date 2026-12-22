using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 지도 나침반과 시설 표식에 쓰는 금속 눈금
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CompassRim : MaskableGraphic
    {
        [Range(12,120)] public int ticks = 96;
        [Range(0,1)] public float fadeFoot;
        [Range(.65f,2f)] public float line = 1;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var r = rectTransform.rect;
            float radius = Mathf.Min(r.width,r.height) * .5f;
            if(radius<=0)return;
            float unit = radius / 165;
            const float turn = Mathf.PI*2;
            int segments = Mathf.Max(96,ticks*2);
            var previous = Vector2.right;
            for (int i=1;i<=segments;i++)
            {
                float angle = turn*i/segments;
                var v = new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                Band(previous,v,radius-12*unit,.94f);
                Band(previous,v,radius-6*unit,.4f);
                previous = v;
            }
            for (int i=0;i<ticks;i++)
            {
                float angle = i*turn/ticks;
                var v = new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                float length = (i%4==0?8:4)*unit;
                var side = new Vector2(v.y,-v.x)*.63f*line;
                var p = v*radius;
                Quad(p-side,p+side,p+side-v*length,p-side-v*length,i%4==0?.92f:.59f);
            }

            // 상인 초상이 접혀도 1px 미만의 고리가 끊겨 보이지 않도록 양쪽 경계에 감쇠
            void Band(Vector2 a,Vector2 b,float d,float opacity)
            {
                int n=mesh.currentVertCount;
                float half=Mathf.Max(.1f,(line-1)*.5f);
                Row(d+half+1.1f,0);
                Row(d+half,opacity);
                Row(d-half,opacity);
                Row(d-half-1.1f,0);
                for(int i=n;i<n+6;i+=2)
                {
                    mesh.AddTriangle(i,i+2,i+1);
                    mesh.AddTriangle(i+1,i+2,i+3);
                }
                void Row(float r,float alpha)
                {
                    Add(a*r,alpha);Add(b*r,alpha);
                }
            }
            void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,float opacity)
            {
                int k=mesh.currentVertCount;
                Add(a,opacity);Add(b,opacity);Add(c,opacity);Add(d,opacity);
                mesh.AddTriangle(k,k+2,k+1);mesh.AddTriangle(k,k+3,k+2);
            }
            void Add(Vector2 p,float opacity)
            {
                var tint=color;
                float at=(p.y/radius+1)*.5f;
                tint.a*=opacity*(fadeFoot>0?Mathf.SmoothStep(0,1,at/fadeFoot):1);
                mesh.AddVert(r.center+p,tint,Vector2.zero);
            }
        }
    }
}

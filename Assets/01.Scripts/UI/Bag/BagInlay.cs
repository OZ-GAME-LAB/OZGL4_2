using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 접힌 덮개의 황동 상감. 가죽에 그려진 테두리 안쪽만 사용한다.
    [DisallowMultipleComponent]
    public sealed class BagInlay : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var center=rectTransform.rect.center;
            var shade=new Color32(33,14,8,218);
            var dark=new Color32(77,40,18,255);
            var brass=new Color32(176,113,52,255);
            var light=new Color32(241,184,96,255);
            var edge=new Color32(255,217,145,255);

            void Vertex(float x,float y,Color32 tint)=>mesh.AddVert(center+new Vector2(x,y),tint,Vector2.zero);
            void Line(float y,float h,float w,Color32 tint)
            {
                int i=mesh.currentVertCount;
                Vertex(-w,y,tint);Vertex(0,y+h,tint);Vertex(w,y,tint);Vertex(0,y-h,tint);
                mesh.AddTriangle(i,i+1,i+2);mesh.AddTriangle(i,i+2,i+3);
            }
            void Stud(float x,float y,float w,float h,Color32 a,Color32 b,Color32 c,Color32 d)
            {
                int i=mesh.currentVertCount;
                Vertex(x-w,y,a);Vertex(x,y+h,b);Vertex(x+w,y,c);Vertex(x,y-h,d);
                mesh.AddTriangle(i,i+1,i+2);mesh.AddTriangle(i,i+2,i+3);
            }
            void Rivet(float x,float w,float h)
            {
                Stud(x,-.8f,w+1,h+.9f,shade,shade,shade,shade);
                Stud(x,0,w,h,brass,edge,brass,dark);
                Stud(x,0,w*.72f,h*.69f,light,dark,brass,light);
            }
            Line(-.9f,2.2f,125,shade);
            Line(.15f,1.45f,122,brass);
            Line(.78f,.65f,110,light);
            for(int sign=-1;sign<=1;sign+=2){
                Rivet(sign*40,7,3.5f);
                Rivet(sign*26,8.4f,4.6f);
                Rivet(sign*13,8,5.6f);
            }
            Rivet(0,12.8f,8.8f);
            Stud(0,0,6.4f,4.5f,dark,shade,dark,brass);
            Stud(0,0,4.3f,2.9f,light,edge,brass,dark);
        }
    }
}

using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MemoryStitch : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r=GetPixelAdjustedRect();
            var box=new Vector2(r.width,r.height);
            if(box.x<8||box.y<8)return;
            void Quad(Vector2 a,Vector2 b,Vector2 step,Color c){
                int k=vh.currentVertCount;
                vh.AddVert(a,c,Vector2.zero);vh.AddVert(a+step,c,Vector2.zero);
                vh.AddVert(b+step,c,Vector2.zero);vh.AddVert(b,c,Vector2.zero);
                vh.AddTriangle(k,k+1,k+2);vh.AddTriangle(k,k+2,k+3);
            }
            var c=color;
            if(c.a<.2f){
                Quad(r.min,r.min+Vector2.up*r.height,Vector2.right*r.width,c);return;
            }
            var glow=c;glow.a=.09f;
            Quad(r.min,r.min+Vector2.up*r.height,Vector2.right*r.width,glow);
            void Seam(Vector2 origin,Vector2 axis,Vector2 normal,float length){
                int count=Mathf.Max(3,Mathf.RoundToInt(length/10));
                float step=length/count;
                for(int i=0;i<count;i++){
                    Vector2 a=origin+axis*(step*i+1.3f);
                    Vector2 b=a+axis*(step-2.6f);
                    Quad(a-normal,b-normal,normal*4,new Color(.07f,.02f,.01f,.92f));
                    Quad(a,b,normal*2,c);
                }
            }
            Seam(r.min,Vector2.right,Vector2.up,r.width);
            Seam(r.min,Vector2.up,Vector2.right,r.height);
            Seam(r.max,Vector2.left,Vector2.down,r.width);
            Seam(r.max,Vector2.down,Vector2.left,r.height);
        }
    }
}

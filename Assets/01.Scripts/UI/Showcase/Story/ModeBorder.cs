using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    public sealed class ModeBorder : MaskableGraphic
    {
        public bool locked;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            var r=GetPixelAdjustedRect();
            vh.Clear();
            void Strip(float left,float right,float bottom,float top,float cut,Color c0,Color c1){
                int n=vh.currentVertCount;
                void Pt(float x,float y,Color c)=>vh.AddVert(new Vector3(x,y),c,Vector2.zero);
                Pt(left+cut,bottom,c0);Pt(left,bottom+cut,c0);
                Pt(left,top-cut,c0);Pt(left+cut,top,c0);
                Pt(right-cut,top,c1);Pt(right,top-cut,c1);
                Pt(right,bottom+cut,c1);Pt(right-cut,bottom,c1);
                for(int i=1;i<7;i++)vh.AddTriangle(n,n+i,n+i+1);
            }
            void Layer(float pad,Color a,Color b){
                Strip(r.xMin+pad,r.xMax-pad,r.yMin+pad,r.yMax-pad,Mathf.Max(0,11-pad),a*color,b*color);
            }
            Color metal=locked?new Color32(120,121,134,255):new Color32(235,189,115,255);
            Color lip=locked?new Color32(64,68,87,255):new Color32(146,102,56,255);
            Color ink=new Color32(11,13,25,255);
            Layer(0,metal,lip);
            Layer(2,ink,ink);
            Layer(5,lip,lip);
            Layer(6,locked?new Color32(26,30,46,255):new Color32(66,37,28,255),ink);
        }
    }
}

using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    [DisallowMultipleComponent]
    public sealed class BattleRibbon : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var box=rectTransform.rect;
            void Point(float x,float y,Color32 color)=>vh.AddVert(new Vector3(box.xMin+x,box.yMax-y),color,Vector2.zero);
            void Strip(float y,float height,Color32 color)
            {
                void End(float x,float opacity)
                {
                    var c=color;
                    c.a=(byte)(color.a*opacity);
                    Point(x,y,c);
                    Point(x,y+height,c);
                }
                int start=vh.currentVertCount;
                End(0,0);End(43,.51f);End(92,1);End(box.width-155,1);End(box.width-74,.48f);End(box.width,0);
                for (int i=start;i<start+10;i+=2)
                {
                    vh.AddTriangle(i,i+2,i+1);
                    vh.AddTriangle(i+1,i+2,i+3);
                }
            }
            var brass=new Color32(221,176,103,126);
            Strip(0,box.height,new Color32(20,15,21,205));
            Strip(0,1,brass);
            Strip(box.height-1,1,brass);
        }
    }
}

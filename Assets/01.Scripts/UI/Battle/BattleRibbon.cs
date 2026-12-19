using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    [DisallowMultipleComponent]
    public sealed class BattleRibbon : MaskableGraphic
    {
        internal static BattleRibbon Attach(UiWidget hero,UiWidget card)
        {
            var band=new GameObject("Battle status",typeof(RectTransform),typeof(CanvasRenderer),typeof(BattleRibbon))
                .GetComponent<BattleRibbon>();
            band.raycastTarget=false;
            var r=band.rectTransform;
            r.SetParent(hero.anchor.parent,false);
            r.SetSiblingIndex(Mathf.Min(hero.anchor.GetSiblingIndex(),card.anchor.GetSiblingIndex()));
            r.anchorMin=r.anchorMax=hero.anchor.anchorMin;
            r.sizeDelta=new Vector2(1040,132);
            r.anchoredPosition=hero.anchor.anchoredPosition+new Vector2(327,-3);
            return band;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var box=rectTransform.rect;
            void Point(float x,float y,Color32 color)=>vh.AddVert(new Vector3(box.xMin+x,box.yMax-y),color,Vector2.zero);
            void Quad(int i)
            {
                vh.AddTriangle(i,i+1,i+2);
                vh.AddTriangle(i+2,i+3,i);
            }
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
            const float mid=474.5f;
            Point(mid-.5f,23,brass);Point(mid+.5f,23,brass);
            Point(mid+.5f,109,brass);Point(mid-.5f,109,brass);
            Quad(vh.currentVertCount-4);
            void Diamond(float radius,Color32 c)
            {
                Point(mid,66-radius,c);Point(mid+radius,66,c);
                Point(mid,66+radius,c);Point(mid-radius,66,c);
                Quad(vh.currentVertCount-4);
            }
            Diamond(6.3f,new Color32(173,126,61,255));
            Diamond(4.9f,new Color32(54,32,19,255));
            Diamond(2,new Color32(238,195,122,255));
        }
    }
}

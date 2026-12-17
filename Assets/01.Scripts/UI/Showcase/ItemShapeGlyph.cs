using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ItemShapeGlyph : MaskableGraphic
    {
#if UNITY_EDITOR
        [SerializeField, HideInInspector] ItemData sampleItem;
#endif
        ItemRecord shape;
        const float Step=12.96f, Gap=12f;
        public void Display(ItemRecord value,TMP_Text number)
        {
            shape=value;
            float w=value.width*Step;
            number.margin=Vector4.zero;
            float labelWidth=number.GetPreferredValues(number.text).x;
            number.margin=new Vector4(w+Gap,0,0,0);
            rectTransform.sizeDelta=new Vector2(w,value.height*Step);
            rectTransform.anchoredPosition=Vector2.left*((labelWidth+Gap)*.5f);
            SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
#if UNITY_EDITOR
            if(!Application.isPlaying && sampleItem)shape=sampleItem.Data;
#endif
            var r=rectTransform.rect;
            for(int y=0;y<shape.height;y++)
            for(int x=0;x<shape.width;x++){
                float px=r.xMin+x*Step, py=r.yMax-(y+1)*Step;
                bool on=shape.IsOccupied(x,y);
                Square(px,py,1.02f,on?new Color32(153,99,59,255):new Color32(145,92,53,68));
                Square(px,py,2.04f,on?new Color32(237,194,123,255):new Color32(19,14,16,189));
            }
            void Square(float x,float y,float m,Color32 tint)
            {
                int k=vh.currentVertCount;
                vh.AddVert(new Vector3(x+m,y+m,0),tint,Vector2.zero);
                vh.AddVert(new Vector3(x+m,y+Step-m,0),tint,Vector2.zero);
                vh.AddVert(new Vector3(x+Step-m,y+Step-m,0),tint,Vector2.zero);
                vh.AddVert(new Vector3(x+Step-m,y+m,0),tint,Vector2.zero);
                vh.AddTriangle(k,k+1,k+2);vh.AddTriangle(k,k+2,k+3);
            }
        }
    }
}

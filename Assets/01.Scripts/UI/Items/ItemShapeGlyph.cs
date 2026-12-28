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
        bool range;
        const float Step=12.96f, Gap=12f;

        internal void ShowRange(ItemRecord value,TMP_Text label)
        {
            shape=value;
            range=true;
            label.text=value.id switch{
                13015=>"대각선", 13016=>"가로·세로", 13019=>"세로 전체",
                13020=>"맞은편", 13021=>"화살 경로", _=>"상하좌우"
            };
            label.margin=Vector4.zero;
            float width=label.GetPreferredValues(label.text).x;
            label.margin=new Vector4(50,0,0,0);
            rectTransform.sizeDelta=new Vector2(36,36);
            rectTransform.anchoredPosition=Vector2.left*((width+14)*.5f);
            SetVerticesDirty();
        }

        void DrawRange(VertexHelper vh)
        {
            var gold=new Color32(249,203,133,255);
            var amber=new Color32(163,110,65,255);
            void Quad(Vector2 p,Vector2 a,Vector2 b,Color32 col){
                int k=vh.currentVertCount;
                vh.AddVert(p-a-b,col,Vector2.zero);
                vh.AddVert(p-a+b,col,Vector2.zero);
                vh.AddVert(p+a+b,col,Vector2.zero);
                vh.AddVert(p+a-b,col,Vector2.zero);
                vh.AddTriangle(k,k+1,k+2);
                vh.AddTriangle(k,k+2,k+3);
            }
            void Arrow(Vector2 direction,bool inward){
                Vector2 at=direction*(inward?11:19);
                Vector2 side=Vector2.Perpendicular(direction);
                if(inward)direction=-direction;
                for(int sign=-1;sign<=1;sign+=2)
                    Quad(at+side*sign*1.5f,(direction-side*sign)*1.86f,(side+direction*sign)*.72f,gold);
            }
            for(int y=-1;y<=1;y++)
            for(int x=-1;x<=1;x++){
                var delta=new Vector2Int(x,y);
                var p=(Vector2)delta*11;
                if(delta==Vector2Int.zero){
                    Quad(p,new Vector2(3,3),new Vector2(-3,3),new Color32(130,220,222,255));
                    Quad(p+Vector2.up,new Vector2(1.6f,1.6f),new Vector2(-1.6f,1.6f),new Color32(231,255,248,255));
                    continue;
                }
                if(shape.id==13021 && x*y==0){Arrow(delta,true);continue;}
                bool lit=ItemLinks.GemRange(shape.id,delta);
                Quad(p,Vector2.right*4,Vector2.up*4,lit?amber:new Color32(128,87,60,140));
                Quad(p,Vector2.right*3,Vector2.up*3,lit?gold:new Color32(25,17,14,225));
                if(lit && shape.id is 13016 or 13019)Arrow(delta,false);
            }
        }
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
            if(range){DrawRange(vh);return;}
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

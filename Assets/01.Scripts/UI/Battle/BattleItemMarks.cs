using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 글자와 같은 좌표계에서 칸 모양, 구분선과 표의 선택 영역을 그린다.
    public sealed class BattleItemMarks : UnityEngine.UI.MaskableGraphic
    {
        [SerializeField] TMP_Text kind, range;
        readonly List<(Rect rect,Color32 color)> parts=new(48);
        static readonly Color32 Edge=new(182,132,84,107), Gold=new(241,202,131,255);

        internal void Begin(BagItem item,float x,float top,float width,bool medal)
        {
            parts.Clear();
            var d=item.Record;
            float size=medal && width<150?14:15.5f;
            string separator=medal?"·":"  ·  ";
            var label=d.category==ItemCategory.Armor?"방어구":ItemText.Category(d);
            if(ItemText.ShowTier(d))
            {
                string tone=(int)d.tier switch { 1=>"#A6CDDD", 2=>"#DBB0E8", _=>"#E3C6A3" };
                label+=$"{separator}<color={tone}>{ItemText.Tier(d)}</color>";
            }
            bool narrow=medal && width<120;
            float pitch=Mathf.Min(narrow?6f:7f,22f/Mathf.Max(d.width,d.height));
            float length=d.width*pitch;
            float cell=d.width==1 && d.height==1?7:pitch*.78f;
            int count=0;
            foreach(var p in item.OccupiedCells())count++;
            Label(kind,label,x,top,width,size);
            float left=x+Mathf.Ceil(kind.GetPreferredValues(label).x)+(narrow?4:medal?5:9);
            for(int row=0;row<d.height;row++)
            for(int col=0;col<d.width;col++)
            {
                if(!d.IsOccupied(col,row))continue;
                float cx=left+(col+.5f)*pitch,cy=top+11+(row-(d.height-1)*.5f)*pitch;
                Fill(cx-cell*.5f,cy-cell*.5f,cell,cell,Gold);
            }
            bool single=d.category==ItemCategory.Consumable;
            Label(range,count+"칸"+(single?separator+"1회용":""),left+length+(medal?4:5),top,single?95:46,size);
        }

        // 칸 수 옆의 점유 모양과 분리해, 마나를 쓰지 않는 보석의 오른쪽에만 범위를 그린다.
        internal void Reach(ItemRecord item,float cx,float cy)
        {
            bool row=item.Effect==EffectKey.RowBlockBonus || item.id==13016;
            bool column=item.Effect==EffectKey.ColumnAttackBonus || item.id is 13016 or 13019;
            for(int dy=-1;dy<=1;dy++)
            for(int dx=-1;dx<=1;dx++)
            {
                float x=cx+dx*10,y=cy+dy*10;
                if(dx==0 && dy==0)
                {
                    for(int i=-4;i<=4;i++)
                    {
                        float half=4.8f-Mathf.Abs(i);
                        Fill(x-half,y+i-.5f,half*2,1,new Color32(136,221,203,255));
                    }
                    continue;
                }
                bool lit=item.id switch {
                    13015 or 13016 or 13017 or 13019 or 13020 or 13024=>ItemLinks.GemRange(item.id,new Vector2Int(dx,dy)),
                    _=>row?dy==0:column?dx==0:dx*dy==0
                };
                Fill(x-3.5f,y-3.5f,7,7,lit?Gold:new Color32(175,136,91,106));
                if(!lit)Fill(x-2.5f,y-2.5f,5,5,new Color32(36,23,19,225));
                else if(row && dy==0 || column && dx==0)
                    Fill(x+dx*6-(dx==0?1:2),y+dy*6-(dy==0?1:2),dx==0?2:4,dy==0?2:4,Gold);
            }
        }

        static void Label(TMP_Text t,string text,float left,float top,float width,float size)
        {
            t.enabled=true;
            t.text=text;
            t.enableAutoSizing=false;
            t.fontSize=size;
            t.color=new Color32(220,196,167,255);
            t.margin=Vector4.zero;
            t.alignment=TextAlignmentOptions.MidlineLeft;
            t.textWrappingMode=TextWrappingModes.NoWrap;
            t.overflowMode=TextOverflowModes.Overflow;
            t.raycastTarget=false;
            UiWidget.Place(t.rectTransform,new Rect(left,top,width,22));
        }

        internal void Fill(float x,float y,float w,float h,Color32 color) =>
            parts.Add((new Rect(x,y,w,h),color));

        internal void Line(float x,float y,float w,bool subtle=false) =>
            Fill(x,y,w,1,subtle?new Color32(171,125,83,51):Edge);

        internal void Bar(float x,float y,float h) => Fill(x,y,1,h,Edge);

        internal void Border(float x,float y,float w,float h,bool selected=false)
        {
            Color32 edge=selected?new Color32(233,187,103,205):Edge;
            Fill(x+2,y,w-4,1,edge);Fill(x+2,y+h-1,w-4,1,edge);
            Fill(x,y+2,1,h-4,edge);Fill(x+w-1,y+2,1,h-4,edge);
            Fill(x+1,y+1,1,1,edge);Fill(x+w-2,y+1,1,1,edge);
            Fill(x+1,y+h-2,1,1,edge);Fill(x+w-2,y+h-2,1,1,edge);
        }

        internal void Fit(float width,float height)
        {
            UiWidget.Place(rectTransform,new Rect(0,0,width,height));
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear();
            var r=rectTransform.rect;
            foreach(var (b,tint) in parts)
            {
                int n=mesh.currentVertCount;
                void Corner(float x,float y)=>mesh.AddVert(new Vector3(r.xMin+x,r.yMax-y),tint,Vector2.zero);
                Corner(b.x,b.y);Corner(b.x,b.yMax);Corner(b.xMax,b.yMax);Corner(b.xMax,b.y);
                mesh.AddTriangle(n,n+1,n+2);mesh.AddTriangle(n,n+2,n+3);
            }
        }
    }
}

using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 선택 윤곽은 아이콘을 덮지 않고, 실제로 사용 중인 셀의 바깥쪽 변만 따라간다.
    public sealed class InventorySelection : BaseMeshEffect
    {
        public BagItemView view;
        bool preview,valid;
        Vector2 previewPitch;
        ItemRecord shape;
        public void Preview(ItemRecord record,Vector2 pitch,bool allowed)
        {
            if(preview && valid==allowed && previewPitch==pitch && shape.width==record.width &&
                shape.height==record.height && shape.shape==record.shape)return;
            preview=true;valid=allowed;shape=record;previewPitch=pitch;
            graphic.SetVerticesDirty();
        }
        public override void ModifyMesh(VertexHelper mesh)
        {
            if(!IsActive() || !preview && (!view || view.entry?.appearance==null))return;
            var box=((RectTransform)transform).rect;
            var cells=preview?null:view.entry.cells;
            var pitch=preview?previewPitch:view.owner.CellStep;
            mesh.Clear();
            var rim=preview?(valid?new Color32(124,228,201,234):new Color32(247,128,103,236)):
                view.Linked?new Color32(99,206,194,194):view.Hovering?new Color32(246,211,151,154):new Color32(255,220,147,235);
            var wash=preview?(valid?new Color32(96,194,165,12):new Color32(224,76,48,14)):new Color32(0,0,0,0);
            float length=preview?14.4f:view.Hovering?8.4f:12f;
            void Quad(float x,float y,float w,float h,Color32 color){
                int i=mesh.currentVertCount;
                mesh.AddVert(new Vector3(x,y),color,Vector2.zero);
                mesh.AddVert(new Vector3(x,y+h),color,Vector2.zero);
                mesh.AddVert(new Vector3(x+w,y+h),color,Vector2.zero);
                mesh.AddVert(new Vector3(x+w,y),color,Vector2.zero);
                mesh.AddTriangle(i,i+1,i+2);
                mesh.AddTriangle(i,i+2,i+3);
            }
            bool Has(Vector2Int pos)=>preview?shape.IsOccupied(pos.x,pos.y):
                cells!=null && System.Array.IndexOf(cells,pos)>=0;
            void Draw(float x,float y,float w,float h,Vector2Int pos){
                if(preview)Quad(x,y,w,h,wash);
                bool left=!Has(pos+Vector2Int.left),right=!Has(pos+Vector2Int.right);
                bool top=!Has(pos+Vector2Int.down),bottom=!Has(pos+Vector2Int.up);
                void Corner(float cx,float cy,float dx,float dy,bool inset=false){
                    // Short tapered brass inlays leave the original slot border visible.
                    float d=Mathf.Min(length,Mathf.Min(w,h)*.35f);
                    float side=inset?-1:1;
                    float line=side*(preview?1.86f:1.5f);
                    int index=mesh.currentVertCount;
                    Color32 fade=rim;fade.a=0;
                    void Point(float a,float b,Color32 c)=>mesh.AddVert(new Vector3(cx+dx*a,cy+dy*b),c,Vector2.zero);
                    Point(0,0,rim);Point(d,0,fade);Point(line,line,rim);Point(0,d,fade);
                    mesh.AddTriangle(index,index+1,index+2);mesh.AddTriangle(index,index+2,index+3);
                    Quad(cx+dx*side*3f-1.08f,cy+dy*side*3f-1.08f,2.16f,2.16f,rim);
                }
                const float pad=BagGrid.CellInset;
                if(left && bottom)Corner(x+pad,y+pad,1,1);
                if(right && bottom)Corner(x+w-pad,y+pad,-1,1);
                if(left && top)Corner(x+pad,y+h-pad,1,-1);
                if(right && top)Corner(x+w-pad,y+h-pad,-1,-1);
                // At a re-entrant corner the dot belongs on the occupied side of the joint.
                if(!left && !bottom && !Has(pos+new Vector2Int(-1,1)))Corner(x+3.6f,y+3.6f,-1,-1,true);
                if(!right && !bottom && !Has(pos+new Vector2Int(1,1)))Corner(x+w-3.6f,y+3.6f,1,-1,true);
                if(!left && !top && !Has(pos+new Vector2Int(-1,-1)))Corner(x+3.6f,y+h-3.6f,-1,1,true);
                if(!right && !top && !Has(pos+new Vector2Int(1,-1)))Corner(x+w-3.6f,y+h-3.6f,1,1,true);
            }
            if(preview){
                for(int y=0;y<shape.height;y++)
                for(int x=0;x<shape.width;x++)
                    if(shape.IsOccupied(x,y))Cell(new Vector2Int(x,y));
            }else if(cells==null)Draw(box.xMin,box.yMin,box.width,box.height,Vector2Int.zero);
            else foreach(var p in cells)Cell(p);
            void Cell(Vector2Int p){
                float left=Has(p+Vector2Int.left)?BagGrid.ItemInset:0;
                float right=Has(p+Vector2Int.right)?BagGrid.ItemInset:0;
                float bottom=Has(p+Vector2Int.up)?BagGrid.ItemInset:0;
                float top=Has(p+Vector2Int.down)?BagGrid.ItemInset:0;
                Draw(box.xMin+p.x*pitch.x-left,box.yMax-(p.y+1)*pitch.y+BagGrid.ItemGap-bottom,
                    pitch.x-BagGrid.ItemGap+left+right,pitch.y-BagGrid.ItemGap+top+bottom,p);
            }
        }
    }
}

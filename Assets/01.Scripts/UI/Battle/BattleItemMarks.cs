using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 왼쪽 명찰은 현재 점유 모양, 오른쪽 격자는 보석의 기본 범위
    public sealed class BattleItemMarks : MaskableGraphic
    {
        [SerializeField] TMP_Text kind, range;
        ItemRecord item;
        bool isGem, row, column;

        internal void Show(ItemRecord data)
        {
            item=data;
            kind.text=data.category switch {
                ItemCategory.Weapon=>"무기",ItemCategory.Armor=>"방어구",ItemCategory.Gem=>"보석",
                ItemCategory.Consumable=>"소모품",ItemCategory.Support=>"보조",ItemCategory.Event=>"이벤트",
                _=>"아이템"
            };
            isGem=data.category==ItemCategory.Gem && data.id!=Gauntlet.FadedShard;
            row=data.Effect==EffectKey.RowBlockBonus || data.id==13016;
            column=data.Effect==EffectKey.ColumnAttackBonus || data.id is 13016 or 13019;
            range.enabled=isGem;
            range.text=!isGem?"":data.id switch{
                13015=>"대각선",13016=>"가로·세로",13020=>"맞은편",13021=>"화살 경로",
                _=>row?"가로 전체":column?"세로 전체":"상하좌우"
            };
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if(item.width<=0 || item.height<=0)return;
            var r=rectTransform.rect;
            void Corner(float x,float y,Color32 c)=>mesh.AddVert(new Vector3(r.xMin+x,r.yMax-y),c,Vector2.zero);
            void Quad(float x,float y,float w,float h,Color32 top,Color32 bottom)
            {
                int n=mesh.currentVertCount;
                Corner(x,y,top);Corner(x,y+h,bottom);Corner(x+w,y+h,bottom);Corner(x+w,y,top);
                mesh.AddTriangle(n,n+1,n+2);mesh.AddTriangle(n,n+2,n+3);
            }
            void Fill(float x,float y,float w,float h,Color32 color)=>Quad(x,y,w,h,color,color);
            Fill(93,111,1,17,new Color32(158,115,63,200));
            int size=Mathf.Max(item.width,item.height);
            float pitch=Mathf.Min(8f,24f/size);
            float cell=size==1?8:pitch*.75f;
            for(int y=0;y<item.height;y++)
            for(int x=0;x<item.width;x++)
            {
                if(!item.IsOccupied(x,y))continue;
                float u=108+(x-(item.width-1)*.5f)*pitch;
                float v=119+(y-(item.height-1)*.5f)*pitch;
                Quad(u-cell/2,v-cell/2,cell,cell,new Color32(255,226,160,255),new Color32(200,142,67,255));
            }
            if(!isGem)return;
            const int cx=401,cy=38;
            Color32 brass=new(255,212,144,255);
            for(int a=-1;a<=1;a++)
            for(int b=-1;b<=1;b++)
            {
                if(a==0 && b==0)continue;
                bool lit=item.id switch{
                    13015=>a*b!=0,13016=>a*b==0,13021=>a*b==0,
                    _=>row?b==0:column?a==0:a*b==0
                };
                int x=cx+a*11,y=cy+b*11;
                var rim=lit?brass:new Color32(120,93,78,255);
                Fill(x-4,y-3,9,7,rim);
                Fill(x-3,y-4,7,9,rim);
                if(lit)Quad(x-3,y-3,7,7,new Color32(253,233,196,255),new Color32(205,151,72,255));
                else Fill(x-3,y-3,7,7,new Color32(24,13,10,255));
            }
            int index=mesh.currentVertCount;
            Corner(cx,cy-5.5f,Color.white);
            Corner(cx-5.5f,cy,new Color32(202,242,237,255));
            Corner(cx,cy+5.5f,new Color32(134,218,209,255));
            Corner(cx+5.5f,cy,new Color32(202,242,237,255));
            mesh.AddTriangle(index,index+1,index+2);mesh.AddTriangle(index,index+2,index+3);
            if(!row && !column)return;
            for(int sign=-1;sign<=1;sign+=2)
            for(int i=-3;i<=3;i++)
            {
                int d=(22-Mathf.Abs(i))*sign-(sign>0?1:0);
                if(row)Fill(cx+d,cy+i,2,1,brass);
                if(column)Fill(cx+i,cy+d,1,2,brass);
            }
        }
    }
}

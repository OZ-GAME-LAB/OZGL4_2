using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class StitchLine : MaskableGraphic
    {
        readonly List<Vector2Int> cells=new();
        BagGrid grid;
#if UNITY_EDITOR
        [SerializeField, HideInInspector] int sampleCount;
#endif
        int total;
        float phase=1;
        public void Display(BagGrid owner,BagInventory model,bool minimal)
        {
            grid=owner;
            total=model.SelectionTarget;
            phase=minimal || cells.Count>=model.ExpansionSelection.Count?1:0;
            cells.Clear();
            cells.AddRange(model.ExpansionSelection);
            SetVerticesDirty();
        }
        protected override void OnDisable(){cells.Clear();grid=null;total=0;base.OnDisable();}
        void Update(){Advance(Time.unscaledDeltaTime);}
        public void Advance(float dt){
            if(phase>=1)return;
            phase=Mathf.Min(1,phase+dt/.34f);
            SetVerticesDirty();
        }
        static readonly Color32 Thread=new(245,193,112,248),Dim=new(180,134,86,144);
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            float t=1-(1-phase)*(1-phase);
            if(grid){
                var size=grid.CellStep;
                for(int k=0;k<cells.Count;k++){
                    var cell=cells[k];
                    Vector2 c=rectTransform.InverseTransformPoint(grid.CellCenter(cell));
                    for(int side=0;side<4;side++){
                        Vector2Int edge=side switch{0=>Vector2Int.down,1=>Vector2Int.right,2=>Vector2Int.up,_=>Vector2Int.left};
                        if(cells.Contains(cell+edge))continue;
                        var along=new Vector2Int(-edge.y,edge.x);
                        float length=edge.x==0?size.x:size.y;
                        float half=length*.5f;
                        float normal=(edge.x==0?size.y:size.x)*.5f;
                        int steps=Mathf.Max(3,Mathf.RoundToInt(length/7.8f));
                        float start=-half+(cells.Contains(cell-along)?0:4.8f);
                        float end=half-(cells.Contains(cell+along)?0:4.8f);
                        float step=(end-start)/steps;
                        for(int i=0;i<steps;i++){
                            float u=(side+(i+.5f)/steps)*.25f;
                            if(k==cells.Count-1 && u>t)continue;
                            Vector2 a=c+new Vector2(edge.x,-edge.y)*(normal-4.8f)+new Vector2(along.x,-along.y)*(start+(i+.5f)*step);
                            var tint=k==cells.Count-1&&phase<1&&t-u<.14f?new Color32(255,239,187,255):Thread;
                            Box(vh,a,side%2==0?step*.69f:1.38f,side%2==0?1.38f:step*.69f,tint);
                        }
                    }
                }
                return;
            }
            int count=total;
#if UNITY_EDITOR
            if(!Application.isPlaying && sampleCount>0)count=sampleCount;
#endif
            for(int i=0;i<count;i++){
                var c=Vector2.right*((i-(count-1)*.5f)*112f);
                if(i>0)for(int k=0;k<8;k++){
                    bool lit=i<cells.Count && (i+1<cells.Count || k<t*8);
                    Box(vh,c-Vector2.right*(91.2f-k*10.08f),6.24f,1.5f,lit?Thread:Dim);
                }
                Diamond(vh,c,14.04f,new Color32(167,111,57,245));
                Diamond(vh,c,11.64f,new Color32(43,23,13,255));
                if(i>=cells.Count)continue;
                float amount=i==cells.Count-1?t:1;
                Diamond(vh,c,8.88f*amount,new Color32(232,159,65,255));
                Diamond(vh,c,4.2f*amount,new Color32(255,239,189,255));
            }
        }
        static void Box(VertexHelper v,Vector2 c,float w,float h,Color32 col){
            Vector2 a=Vector2.right*(w*.5f),b=Vector2.up*(h*.5f);
            Quad(v,c-a-b,c-a+b,c+a+b,c+a-b,col);
        }
        static void Diamond(VertexHelper v,Vector2 c,float r,Color32 col)=>
            Quad(v,c+Vector2.left*r,c+Vector2.up*r,c+Vector2.right*r,c+Vector2.down*r,col);
        static void Quad(VertexHelper v,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color32 col){
            int k=v.currentVertCount;
            v.AddVert(a,col,Vector2.zero);v.AddVert(b,col,Vector2.zero);
            v.AddVert(c,col,Vector2.zero);v.AddVert(d,col,Vector2.zero);
            v.AddTriangle(k,k+1,k+2);v.AddTriangle(k,k+2,k+3);
        }
    }
}

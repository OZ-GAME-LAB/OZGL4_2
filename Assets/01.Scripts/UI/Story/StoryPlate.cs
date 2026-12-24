using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class StoryPlate : MaskableGraphic
    {
        public bool shadow;
        bool planted;
        public void Ground(bool value)
        {
            if(planted==value)return;
            planted=value;
            SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r=rectTransform.rect;
            if(shadow){
                if(planted){
                    // 밑면의 짧은 접촉 그림자와 광원 반대쪽으로 퍼지는 그림자를 분리한다.
                    var basePoint=r.center+Vector2.up*13;
                    var cast=new Rect(0,0,r.width*1.04f,r.height*.94f);
                    cast.center=basePoint+new Vector2(-r.width*.057f,-9);
                    Ellipse(vh,cast,new Color(.044f,.015f,.009f,.58f),Color.clear);
                    var foot=new Rect(0,0,r.width*.87f,47);
                    foot.center=basePoint;
                    Ellipse(vh,foot,new Color(.025f,.011f,.004f,.92f),Color.clear);
                    foot.width=r.width*.702f;
                    foot.height=22;
                    foot.center=basePoint+Vector2.up*3;
                    Ellipse(vh,foot,new Color(.015f,.007f,.003f,.96f),Color.clear,true);
                    return;
                }
                Ellipse(vh,r,new Color(.018f,.008f,.004f,.86f),Color.clear);
                var tight=new Rect(0,0,r.width*.9f,r.height*.38f);
                tight.center=r.center+new Vector2(0,6);
                Ellipse(vh,tight,new Color(.019f,.009f,.004f,.94f),Color.clear);
                return;
            }
            Ellipse(vh,r,color*new Color32(226,197,152,153),color*new Color32(226,197,152,153));
            r.xMin+=1.6f;r.yMin+=1.6f;r.xMax-=1.6f;r.yMax-=1.6f;
            Ellipse(vh,r,color*new Color32(39,32,33,248),color*new Color32(24,21,26,246));
        }

        void Ellipse(VertexHelper vh,Rect r,Color a,Color b,bool flat=false)
        {
            int start=vh.currentVertCount;
            vh.AddVert(r.center,a,Vector2.zero);
            float ry=r.height*.5f,rx=flat?r.width*.18f:shadow?r.width*.5f:ry;
            float offset=r.width*.5f-rx;
            for(int i=0;i<=42;i++){
                int half=i%42;
                float rad=(half%21)*Mathf.PI/20+(half<21?-.5f:.5f)*Mathf.PI;
                var p=r.center+new Vector2(Mathf.Cos(rad)*rx+(half<21?offset:-offset),Mathf.Sin(rad)*ry);
                vh.AddVert(p,b,Vector2.zero);
                if(i!=0)vh.AddTriangle(start,start+i+1,start+i);
            }
        }
    }
}

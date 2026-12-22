using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 이야기의 마지막 그림을 결과 화면 오른쪽에 이어 붙인다. 그림 비율을 유지하고 글 뒤만 어둡게 한다.
    public sealed class EndingStill : MaskableGraphic
    {
        Texture2D scene;
        float left;
        public override Texture mainTexture => scene ? scene : Texture2D.whiteTexture;

        internal void Show(string ending)
        {
            var (art, start)=ending switch {
                "bread"=>("bothEnds", .135f),
                "release"=>("vowRepaired", .16f),
                "survivor"=>("predSign", .015f),
                _=>(null, 0f)
            };
            scene=art==null ? null : Resources.Load<Texture2D>("GameLab/Story/Backdrops/"+art);
            left=start;
            transform.parent.gameObject.SetActive(scene);
            SetAllDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (!scene) return;
            var rect=rectTransform.rect;
            float width=Mathf.Max(rect.width*(1-left),rect.height*scene.width/scene.height);
            float v=.5f*rect.height*scene.width/(width*scene.height);
            void Column(float at, float brightness)
            {
                float x=rect.xMin+rect.width*at;
                float u=Mathf.Max(0,at-left)*rect.width/width;
                Color32 col=new Color(1,1,1,brightness);
                int i=vh.currentVertCount;
                vh.AddVert(new Vector3(x,rect.yMin),col,new Vector2(u,.5f-v));
                vh.AddVert(new Vector3(x,rect.yMax),col,new Vector2(u,.5f+v));
                if(i==0)return;
                vh.AddTriangle(i-2,i-1,i+1);
                vh.AddTriangle(i+1,i,i-2);
            }
            Column(0,0);Column(.27f,0);Column(.36f,.04f);Column(.43f,.22f);
            Column(.51f,.80f);Column(.58f,1);Column(1,1);
        }

    }
}

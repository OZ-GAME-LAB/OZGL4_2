using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 왼쪽은 글자 뒤로 사라지고 오른쪽은 원화의 초점을 유지한다.
    public sealed class ModePanorama : RawImage
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            var r=GetPixelAdjustedRect();
            vh.Clear();
            void Edge(float t,float opacity){
                int n=vh.currentVertCount;
                float u=uvRect.xMin+uvRect.width*t;
                Color tint=color;
                tint.a*=opacity;
                float x=r.xMin+r.width*t;
                vh.AddVert(new Vector3(x,r.yMin),tint,new Vector2(u,uvRect.yMin));
                vh.AddVert(new Vector3(x,r.yMax),tint,new Vector2(u,uvRect.yMax));
                if(n==0)return;
                vh.AddTriangle(n-2,n-1,n+1);
                vh.AddTriangle(n-2,n+1,n);
            }
            Edge(0,0);Edge(.28f,.1f);Edge(.52f,.65f);Edge(.78f,1);Edge(1,1);
        }
    }
}

using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace GameLab.UI
{
    // harness_turn(1440×150) 원본에서 바느질과 장식 없는 안쪽 가죽만 사용
    [DisallowMultipleComponent, RequireComponent(typeof(Image))]
    public sealed class BattleReadoutLeather : BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || graphic is not Image image || !image.overrideSprite) return;
            var uv = DataUtility.GetOuterUV(image.overrideSprite);
            var bounds = image.GetPixelAdjustedRect();
            float w = bounds.width, h = bounds.height;
            if (h <= 0 || w <= h) return;
            var tint = (Color32)image.color;
            var clear = tint;
            clear.a = 0;
            float edge = h*.5f, rail = h*14/150, cap = h*42/150;

            void Vertex(float x,float y,float u,float v,Color32 color)
            {
                vh.AddVert(new Vector3(bounds.xMin+x,bounds.yMax-y,0),color,
                    new Vector2(Mathf.Lerp(uv.x,uv.z,u/1440),Mathf.Lerp(uv.w,uv.y,v/150)));
            }
            void Quad(float x,float y,float width,float height,float u,float v,float du,float dv,
                bool fadeTop=false,bool fadeBottom=false)
            {
                int n = vh.currentVertCount;
                Vertex(x,y,u,v,fadeTop ? clear : tint);
                Vertex(x+width,y,u+du,v,fadeTop ? clear : tint);
                Vertex(x+width,y+height,u+du,v+dv,fadeBottom ? clear : tint);
                Vertex(x,y+height,u,v+dv,fadeBottom ? clear : tint);
                vh.AddTriangle(n,n+1,n+2);
                vh.AddTriangle(n+2,n+3,n);
            }

            vh.Clear();
            for (int i=0; i<2; i++)
            {
                float y = i==0 ? 0 : h-cap;
                float v = i==0 ? 0 : 108;
                Quad(0,y,edge,cap,0,v,75,42);
                Quad(edge,y,w-2*edge,cap,75,v,1290,42);
                Quad(w-edge,y,edge,cap,1365,v,75,42);
            }
            Quad(0,cap,rail,h-2*cap,0,42,14,66);
            Quad(w-rail,cap,rail,h-2*cap,1426,42,14,66);
            Quad(rail,cap,w-2*rail,h-2*cap,46,42,1348,66);
            // 모서리와 중앙 가죽의 결 연결
            Quad(rail,cap*.5f,w-2*rail,cap*.5f,46,21,1348,21,fadeTop:true);
            Quad(rail,h-cap,w-2*rail,cap*.5f,46,108,1348,21,fadeBottom:true);
        }
    }
}

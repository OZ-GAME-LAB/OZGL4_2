using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // Leave the stitched leather on the pocket visible. The Button tints only the inset.
    [RequireComponent(typeof(Image)), DisallowMultipleComponent]
    public sealed class BagClasp : BaseMeshEffect
    {
        const int Steps=8;
        public override void ModifyMesh(VertexHelper mesh)
        {
            if(!IsActive())return;
            mesh.Clear();
            var rect=graphic.rectTransform.rect;
            Vector2 half=rect.size*.5f;
            float radius=Mathf.Min(half.x,half.y)*.78f;
            if(radius<2)return;
            var tint=graphic.color;
            void Vertex(Vector2 p,float opacity){
                var c=tint;
                c.a*=opacity;
                mesh.AddVert(rect.center+p,c,Vector2.zero);
            }
            Vertex(Vector2.zero,.13f);
            const int segments=4*(Steps+1);
            for(int i=0;i<segments;i++){
                int corner=i/(Steps+1);
                float a=(corner+(i%(Steps+1))/(float)Steps)*Mathf.PI*.5f;
                Vector2 dir=new(Mathf.Cos(a),Mathf.Sin(a));
                Vector2 arc=new(corner==0||corner==3?1:-1,corner<2?1:-1);
                var edge=Vector2.Scale(half-Vector2.one*radius,arc)+dir*radius;
                Vertex(edge-dir*2.4f,.16f);
                Vertex(edge-dir,.51f);
                Vertex(edge,0);
            }
            for(int i=0;i<segments;i++){
                int a=1+i*3,b=1+((i+1)%segments)*3;
                mesh.AddTriangle(0,b,a);
                for(int j=0;j<2;j++,a++,b++){
                    mesh.AddTriangle(a,b,b+1);
                    mesh.AddTriangle(a,b+1,a+1);
                }
            }
        }
    }
}

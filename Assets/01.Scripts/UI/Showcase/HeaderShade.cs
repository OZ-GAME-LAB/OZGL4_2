using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // A soft scrim behind the title keeps the compass legible on bright scenery.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class HeaderShade : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var box=rectTransform.rect;
            // In the scene gallery the neighbouring pages share the same canvas.
            bool gallery=canvas && canvas.rootCanvas.renderMode==RenderMode.WorldSpace;
            const int columns=24,rows=14;
            for(int y=0;y<=rows;y++){
                float v=Mathf.Lerp(gallery?-.30f:-1,1,(float)y/rows);
                for(int x=0;x<=columns;x++){
                    float u=Mathf.Lerp(gallery?-.22f:-1,1,(float)x/columns);
                    float distance=Mathf.Sqrt(u*u+v*v);
                    var tint=color;
                    tint.a*=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.22f,1,distance));
                    var pos=box.center+new Vector2(u*box.width,-v*box.height)*.5f;
                    int n=mesh.currentVertCount;
                    mesh.AddVert(pos,tint,Vector2.zero);
                    if(x==0 || y==0)continue;
                    mesh.AddTriangle(n-columns-2,n-columns-1,n);
                    mesh.AddTriangle(n-columns-2,n,n-1);
                }
            }
        }
    }
}

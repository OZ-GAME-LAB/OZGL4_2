using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // Only the artwork extends past the centered design area. The hit boxes, text,
    // tooltip clamps and camera-projected nameplates all stay in the same space.
    [DisallowMultipleComponent]
    public sealed class UiBackdrop : BaseMeshEffect, IMaterialModifier
    {
        [Tooltip("지도나 상인 초상처럼 다른 UI와 위치가 맞아야 하는 그림에 사용합니다.")]
        public Material edgeFade;

        Vector2 renderedSize;

        protected override void OnEnable()
        {
            base.OnEnable();
            Canvas.preWillRenderCanvases+=CheckViewport;
        }

        protected override void OnDisable()
        {
            Canvas.preWillRenderCanvases-=CheckViewport;
            base.OnDisable();
        }

        // A centered fixed-size child need not receive a resize message when
        // its root switches aspect ratios without changing the scale factor.
        void CheckViewport()
        {
            if(!graphic || !graphic.isActiveAndEnabled || !graphic.canvas)return;
            var root=graphic.canvas.rootCanvas;
            if(root.renderMode!=RenderMode.WorldSpace && renderedSize!=((RectTransform)root.transform).rect.size){
                graphic.SetVerticesDirty();
                if(edgeFade)graphic.SetMaterialDirty();
            }
        }


        public Material GetModifiedMaterial(Material original)
        {
            if(!IsActive() || !edgeFade || !graphic.canvas)return original;
            var root=graphic.canvas.rootCanvas;
            if(root.renderMode==RenderMode.WorldSpace)return original;
            var delta=((RectTransform)root.transform).rect.size-graphic.rectTransform.rect.size;
            return delta.x>.1f || delta.y>.1f ? edgeFade : original;
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if(!IsActive() || mesh.currentVertCount!=4 || !graphic.canvas)return;
            var root=graphic.canvas.rootCanvas;
            if(root.renderMode==RenderMode.WorldSpace)return;
            var rect=graphic.rectTransform.rect;
            if(rect.width<=0 || rect.height<=0)return;
            renderedSize=((RectTransform)root.transform).rect.size;
            if(renderedSize.x<=0 || renderedSize.y<=0 || renderedSize==rect.size)return;
            var ratio=renderedSize/rect.size;
            // Keep the quad on the viewport. Crop scenery uniformly in UV space.
            // Registered maps and portraits use the edge shader to extend only their margins.
            Vector2 window=edgeFade ? ratio : ratio/Mathf.Max(ratio.x,ratio.y);
            UIVertex v=default;
            mesh.PopulateUIVertex(ref v,0);
            Vector2 first=v.uv0;
            mesh.PopulateUIVertex(ref v,2);
            Vector2 center=(first+(Vector2)v.uv0)*.5f;
            for(int i=0;i<4;i++){
                mesh.PopulateUIVertex(ref v,i);
                v.position=rect.center+((Vector2)v.position-rect.center)*ratio;
                var uv=v.uv0;
                uv.x=center.x+(uv.x-center.x)*window.x;
                uv.y=center.y+(uv.y-center.y)*window.y;
                if(edgeFade){
                    uv.z=ratio.x>ratio.y?1:0;
                    uv.w=1-uv.z;
                }
                v.uv0=uv;
                mesh.SetUIVertex(v,i);
            }
        }
    }
}

using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // One non-interactive mesh for the moving thread and the motes around the 3D model.
    public sealed class CodexReveal : MaskableGraphic
    {
        Material ink;
        Image icon,portrait;
        InventoryMeshView model;
        float elapsed;

        internal void Play(Image tile,InventoryMeshView viewer,Image fallback,Material source)
        {
            if(!ink)ink=new Material(source);
            elapsed=0;
            icon=tile;model=viewer;portrait=fallback;
            ink.SetFloat("_Restore",0);
            icon.material=portrait.material=ink;
            model.SetEffect(ink);
            enabled=true;
            SetVerticesDirty();
        }
        internal void Stop()
        {
            if(icon)icon.material=null;
            if(portrait)portrait.material=null;
            if(model)model.SetEffect(null);
            icon=portrait=null;
            model=null;
            enabled=false;
        }
        protected override void OnDestroy()
        {
            if(ink)Destroy(ink);
            base.OnDestroy();
        }
        void Update()
        {
            if(!model)return;
            elapsed+=Time.unscaledDeltaTime;
            if(elapsed>=1.46f){Stop();return;}
            ink.SetFloat("_Restore",Mathf.SmoothStep(0,1,elapsed*1.875f));
            SetVerticesDirty();
        }
        static Vector2 Point(float t)
        {
            float a=t*2.32f*Mathf.PI-1.1f;
            return new Vector2(Mathf.Cos(a),Mathf.Sin(a))*(145+Mathf.Sin(t*Mathf.PI*3)*6);
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if(!model)return;
            void Strip(Vector2 p,Vector2 x,Vector2 y,Color tint){
                int n=mesh.currentVertCount;
                mesh.AddVert(p-x-y,tint,Vector2.zero);
                mesh.AddVert(p-x+y,tint,Vector2.zero);
                mesh.AddVert(p+x+y,tint,Vector2.zero);
                mesh.AddVert(p+x-y,tint,Vector2.zero);
                mesh.AddTriangle(n,n+1,n+2);mesh.AddTriangle(n,n+2,n+3);
            }
            float frame=elapsed*30;
            for(int i=0;i<38;i++){
                float t=frame/23-i*.0064f;
                if(t<0 || t>1)continue;
                Vector2 p=Point(t),dir=(Point(t+.003f)-p).normalized;
                Strip(p,dir*4.1f,new Vector2(-dir.y,dir.x)*(1.65f*(1-i/40f)),
                    Color.Lerp(new Color32(255,245,198,255),new Color32(206,108,42,0),i/38f));
            }
            for(int i=0;i<27;i++){
                float t=(frame-i%7-(i%3==0?0:7))/25;
                if(t<=0 || t>=1)continue;
                float a=i*2.4f;
                Vector2 p=new Vector2(Mathf.Cos(a),-Mathf.Sin(a))*(87+83*t+24*Mathf.Sin(9*i))+Vector2.up*(4+18*t);
                float size=Mathf.Sin(Mathf.PI*t)*(.28f+(i%5)*.165f);
                var tint=new Color32(255,219,141,222);
                Strip(p,Vector2.right*size*6,Vector2.up*size,tint);
                Strip(p,Vector2.right*size,Vector2.up*size*8,tint);
            }
        }
    }
}

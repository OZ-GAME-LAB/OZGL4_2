using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // The light is part of the icon prefab, so rotation, masking and drag visibility stay in sync.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class InventoryRadiance : MaskableGraphic
    {
        static readonly Vector2[] directions=Circle();
        static Vector2[] Circle()
        {
            var points=new Vector2[12];
            for(int i=0;i<points.Length;i++){
                float a=i*(2*Mathf.PI/points.Length);
                points[i]=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
            }
            return points;
        }

        Image source;
        int rank;
        float time,burst;
        bool visible;

        public static void Apply(Image icon,Material effect)
        {
            icon.material=effect;
            var light=icon.GetComponentInChildren<InventoryRadiance>(true);
            if(!light)return;
            if(!effect)light.burst=0;
            light.source=icon;
            light.rank=effect?Mathf.RoundToInt(effect.GetFloat("_Rank")):0;
            light.gameObject.SetActive(light.rank>0);
            light.Refresh();
        }

        public void Ignite()
        {
            burst=1;
            Refresh();
        }

        protected override void OnDisable()
        {
            burst=0;
            base.OnDisable();
        }

        void LateUpdate()=>Advance(Time.unscaledDeltaTime);
        public void Advance(float dt)
        {
            time+=dt;
            burst=Mathf.Max(0,burst-dt/.7f);
            Refresh();
        }

        void Refresh()
        {
            bool show=rank>0 && source && source.isActiveAndEnabled && source.canvasRenderer.GetAlpha()>.9f;
            if(show || visible!=show)SetVerticesDirty();
            visible=show;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if(!visible || !source || !source.enabled || !source.sprite)return;
            var box=rectTransform.rect;
            float aspect=source.sprite.rect.width/source.sprite.rect.height;
            var size=Vector2.Min(box.size,new Vector2(box.height*aspect,box.width/aspect));
            float scale=Mathf.Clamp(Mathf.Max(size.x,size.y)/138f,.42f,1.16f);
            Color glow=rank==1?new Color(.94f,.67f,.38f):rank==2?new Color(.5f,.77f,.96f):new Color(1,.65f,.19f);
            Color core=rank==2?new Color(.89f,.98f,1):new Color(1,.95f,.74f);
            Vector2 At(float x,float y)=>box.center+Vector2.Scale(size,new Vector2(x,y));
            void Soft(Vector2 at,Vector2 radius,Color tint,float opacity)
            {
                if(opacity<.002f)return;
                int v=mesh.currentVertCount;
                tint.a=Mathf.Clamp01(opacity);
                mesh.AddVert(at,tint,Vector2.zero);
                // Use a soft, non-linear falloff for reflected light. A linear fade reads as a disc.
                int rings=Mathf.Min(radius.x,radius.y)>2?3:1;
                int count=directions.Length;
                for(int k=1;k<=rings;k++){
                    int first=mesh.currentVertCount;
                    tint.a=k==rings?0:opacity*(k==1?.4f:.055f);
                    Vector2 extent=radius*((float)k/rings);
                    for(int i=0;i<count;i++){
                        mesh.AddVert(at+Vector2.Scale(directions[i],extent),tint,Vector2.zero);
                        int p=first+i,q=first+(i+1)%count;
                        if(k==1)mesh.AddTriangle(v,q,p);
                        else{
                            mesh.AddTriangle(p-count,q-count,q);
                            mesh.AddTriangle(p-count,q,p);
                        }
                    }
                }
            }
            void Glint(Vector2 at,float energy)
            {
                if(energy<.01f)return;
                float r=(4.8f+energy*10.8f)*scale;
                Soft(at,Vector2.one*r*1.75f,glow,energy*.095f);
                Soft(at,Vector2.one*r*.8f,glow,energy*.27f);
                Soft(at,new Vector2(r*1.18f,1.26f),core,energy*.82f);
                Soft(at,new Vector2(1.02f,r*.54f),core,energy*.72f);
                Soft(at,Vector2.one*(1.98f*scale),Color.white,energy);
            }
            // A short, single travelling highlight on upgrade. Idle reflections use a slower cadence.
            float hit=Mathf.Sin(burst*Mathf.PI);
            float width=Mathf.Min(size.x*.42f+7.2f*scale,box.width*.44f);
            Soft(At(.04f,.04f),new Vector2(width,size.y*.49f),glow,.005f*rank+hit*.016f);
            if(burst>0){
                float travel=.42f-burst*.84f;
                Glint(At(.11f,travel),hit*(.31f+rank*.23f));
                if(rank>1)Soft(At(-.1f,travel-.13f),Vector2.one*(8.4f*scale),core,hit*.14f);
                if(rank==3){
                    for(int j=0;j<8;j++){
                        float a=j*2.4f,radial=(1-burst*burst)*scale*(14.4f+j*2.1f);
                        var at=box.center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radial;
                        Soft(at,Vector2.one*3.84f,glow,hit*.18f);
                        Soft(at,Vector2.one*(.84f+scale*.456f),core,hit*.86f);
                    }
                }
            }
            float phase=Mathf.Repeat(time*(.19f+rank*.038f),1);
            float sparkle=Mathf.Clamp01(1-Mathf.Abs(phase-.38f)*7);
            if(burst==0)Glint(At(-.14f,.23f),sparkle*sparkle*(.27f+rank*.14f));
            int count=rank==1?0:rank==2?3:6;
            for(int i=0;i<count;i++){
                float age=Mathf.Repeat(time*(.31f+.06f*(i%3))+i*.618f,1);
                float fade=Mathf.Sin(age*Mathf.PI);
                float side=(i%2==0?1:-1)*(.26f+.1f*Mathf.Sin(time*1.5f+i*4));
                var at=At(side,(age-.5f)*.84f);
                float radius=scale*(.96f+.66f*Mathf.Cos(i*5+time));
                Soft(at,Vector2.one*radius*4.8f,glow,fade*.125f);
                Soft(at,new Vector2(radius,radius*1.45f),core,fade*.92f);
            }
            if(rank==3 && burst==0){
                float flicker=Mathf.Clamp01(1-Mathf.Abs(phase-.78f)*8);
                Glint(At(.12f,-.24f),flicker*flicker*.68f);
            }
        }
    }
}

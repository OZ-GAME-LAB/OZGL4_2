using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // Transient, non-interactive light under the caption. One mesh and no per-button material.
    public sealed class ButtonGlint : MaskableGraphic
    {
        static ButtonGlint template;
        bool gold,red;
        float glow,scan,burst,hit;

        internal static ButtonGlint Create(RectTransform plate)
        {
            if(!template)template=Resources.Load<ButtonGlint>("GameLab/ButtonGlint");
            var effect=Instantiate(template,plate,false);
            effect.transform.SetAsFirstSibling();
            return effect;
        }

        internal void Paint(bool primary,bool danger,float brightness,float sweep,float release,float at,Vector2 scale,float lift)
        {
            gold=primary;red=danger;glow=brightness;scan=sweep;burst=release;hit=at;
            rectTransform.anchoredPosition=Vector2.up*lift;
            rectTransform.localScale=new Vector3(scale.x,scale.y,1);
            if(!gameObject.activeSelf)gameObject.SetActive(true);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r=rectTransform.rect;
            float w=r.width*.5f,h=r.height*.5f;
            if(w<12 || h<9)return;
            Color bright=red?new Color32(255,189,146,255):new Color32(255,232,170,255);
            Color warm=red?new Color32(229,113,75,255):new Color32(255,182,84,255);
            float inset=h*.11f,top=h-inset,edge=w-inset-4;
            void V(float x,float y,Color c,float a){
                c.a=Mathf.Clamp01(a);vh.AddVert(new Vector3(x,y),c,Vector2.zero);
            }
            void Quad(){
                int i=vh.currentVertCount-4;vh.AddTriangle(i,i+1,i+2);vh.AddTriangle(i+2,i+3,i);
            }
            void Band(float x,float y,float width,float height,Color c,float alpha){
                V(x,y,c,alpha);V(x,y+height,c,alpha);V(x+width,y+height,c,alpha);V(x+width,y,c,alpha);Quad();
            }
            void Flash(float x,float y,float width,float height,float strength,Color c){
                int first=vh.currentVertCount;
                V(x,y,c,strength);
                for(int i=0;i<=16;i++){
                    float t=i*Mathf.PI/8;
                    V(x+Mathf.Cos(t)*width,y+Mathf.Sin(t)*height,c,0);
                    if(i>0)vh.AddTriangle(first,first+i,first+i+1);
                }
            }
            void Star(float x,float y,float s,float a){
                Flash(x,y,s*1.5f,s*1.5f,a*.42f,warm);
                Flash(x,y,s*.28f,s,a,Color.white);
                Flash(x,y,s,s*.28f,a,Color.white);
            }

            float pulse=Mathf.Sin(Mathf.PI*Mathf.Pow(burst,.65f))*(1-burst);
            Band(-edge,-top,2*edge,2*top,warm,.067f*glow);
            float rim=.41f*glow+.36f*pulse;
            Band(-edge,top-1.25f,edge*2,1.25f,bright,rim);
            Band(-edge,-top,edge*2,1.15f,warm,rim*.71f);
            for(int side=-1;side<=1;side+=2)Band(side*(w-inset)-.5f,4-top,1,2*top-8,bright,rim*.66f);
            if(scan<1 && glow>.001f){
                float x=Mathf.Lerp(-1.56f*w,1.56f*w,scan);
                float opacity=Mathf.Pow(Mathf.Sin(scan*Mathf.PI),.65f)*glow;
                // A narrow polished centre with the soft shoulder of the RVFX Shine_02 mask.
                float span=w*.36f;
                float alpha=opacity*(gold?.22f:h<33?.11f:.15f);
                float shade=0,prev=-1;
                void Stop(float pos,float value){
                    float a=x+prev*span,b=x+pos*span,skew=top*.56f;
                    float Clip(float px)=>Mathf.Clamp(px,-edge,edge);
                    V(Clip(a-skew),-top,bright,shade*alpha);V(Clip(a+skew),top,bright,shade*alpha);
                    V(Clip(b+skew),top,bright,value*alpha);V(Clip(b-skew),-top,bright,value*alpha);Quad();
                    prev=pos;shade=value;
                }
                Stop(-.35f,.15f);Stop(-.23f,.88f);Stop(-.16f,1);Stop(.16f,1);
                Stop(.23f,.88f);Stop(.35f,.15f);Stop(1,0);
                float point=x+top*.56f;
                if(Mathf.Abs(point)<edge){
                    Flash(point,top-1,Mathf.Min(65,edge-Mathf.Abs(point)),2.7f,.95f*opacity,bright);
                    if(gold || h>=33)Star(point,top-1,8,opacity);
                }
            }
            if(burst>=1)return;
            float u=1-Mathf.Pow(1-burst,3);
            float origin=hit*2*edge;
            Flash(origin,-3,Mathf.Min(edge-Mathf.Abs(origin),w*(.15f+1.2f*u)),top*.94f,pulse*.51f,bright);
            for(int side=-1;side<=1;side+=2){
                float x=Mathf.Lerp(origin,side*(edge-8),u);
                Flash(x,1-top,Mathf.Min(67,edge-Mathf.Abs(x)),3,pulse,bright);
                if(!gold)continue;
                Star(side*(w-18+11*burst),top+38*u,6,pulse*1.2f);
                Star(side*(w-28+14*burst),top+24*u,3,pulse);
            }
        }
    }
}

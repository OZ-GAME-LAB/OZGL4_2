using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // A short wash of light and a few grains of dust at the first ground contact.
    public sealed class InventoryLanding : MaskableGraphic
    {
        struct Impact {public Vector2 position;public float age,radius;}
        readonly Impact[] impacts=new Impact[InventoryDropStage.MaxVisible];
        public AudioClip[] weapons,armor,gems,consumables;
        public UiRoot Root {get;set;}
        public int SoundCount {get;private set;}
        public AudioClip LastSound {get;private set;}
        float nextCue;
        public void Contact(ItemCategory category,bool returned=false)
        {
            if(!Root || !Root.style || !Root.style.sounds || Root.muted || !Root.voice || Root.volume<=0)return;
            if(!returned && Time.unscaledTime<nextCue)return;
            var sounds=Root.style.sounds;
            var clips=category switch {
                ItemCategory.Weapon=>weapons,
                ItemCategory.Armor=>armor,
                ItemCategory.Gem=>gems,
                _=>consumables
            };
            var fallback=category switch {
                ItemCategory.Weapon=>sounds.hit,
                ItemCategory.Armor=>sounds.select,
                ItemCategory.Gem=>sounds.jingle,
                _=>sounds.expand
            };
            var clip=clips!=null && clips.Length>0?clips[SoundCount%clips.Length]:null;
            if(!clip)clip=fallback;
            if(!clip)return;
            nextCue=Time.unscaledTime+.06f;
            LastSound=clip;
            SoundCount++;
            // A deliberate return must still be audible immediately after a selection click.
            Root.voice.PlayOneShot(clip,sounds.volume*Mathf.Clamp01(Root.volume));
        }
        int count;
        public void Set(int i,Vector2 origin,float age,Vector2 size)
        {
            impacts[i]=new Impact{position=origin,age=age,radius=Mathf.Clamp(size.magnitude*.42f,38.4f,112.8f)};
        }
        public void Refresh(int visible){count=visible;SetVerticesDirty();}
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            void Spot(Vector2 p,float w,float h,Color c,int sides){
                int n=mesh.currentVertCount;
                mesh.AddVert(p,c,Vector2.zero);
                c.a=0;
                for(int k=0;k<sides;k++){
                    float a=k*2*Mathf.PI/sides;
                    mesh.AddVert(p+new Vector2(w*Mathf.Cos(a),h*Mathf.Sin(a)),c,Vector2.zero);
                    mesh.AddTriangle(n,n+1+(k+1)%sides,n+1+k);
                }
            }
            for(int i=0;i<count;i++){
                var impact=impacts[i];
                float t=impact.age/.78f;
                if(t<=0 || t>=1)continue;
                var center=impact.position+new Vector2(rectTransform.rect.xMin,rectTransform.rect.yMax);
                var fade=Mathf.Min(1,t*14)*(1-t);
                var r=impact.radius*(.88f+.56f*t);
                Spot(center,r*1.45f,r*.86f,new Color(1,.65f,.24f,.23f*fade*fade),24);
                for(int j=0;j<9;j++){
                    float a=j*2.4f+i*4.1f;
                    float f=.55f+.45f*Mathf.Abs(Mathf.Sin(19*a));
                    Vector2 p=center+new Vector2(Mathf.Cos(a)*r*f,Mathf.Sin(a)*r*.54f*f+31.2f*t*f);
                    Spot(p,4.8f,4.8f,new Color(1,.59f,.12f,.31f*fade),8);
                    Spot(p,1.92f,3f,new Color(1,.87f,.57f,.95f*fade),5);
                }
            }
        }
    }
}

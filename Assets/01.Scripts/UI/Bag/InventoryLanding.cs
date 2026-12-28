using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // A short wash of light and a few grains of dust at the first ground contact.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class InventoryLanding : MaskableGraphic
    {
        struct Impact {public Vector2 position;public float age,radius;}
        readonly Impact[] impacts=new Impact[InventoryDropStage.MaxVisible];
        public AudioClip[] weapons,armor,gems,consumables;
        public UiRoot Root {get;set;}
        public int SoundCount {get;private set;}
        public AudioClip LastSound {get;private set;}
        readonly float[] nextCue=new float[4];
        readonly int[] variation=new int[4];

        internal void Bind(UiRoot root,InventorySoundSet sounds)
        {
            Root=root;
            if(!sounds)return;
            if(weapons is not {Length:>0})weapons=sounds.floorWeapons;
            if(armor is not {Length:>0})armor=sounds.floorArmor;
            if(gems is not {Length:>0})gems=sounds.floorGems;
            if(consumables is not {Length:>0})consumables=sounds.floorConsumables;
        }

        public void Contact(ItemCategory category,bool returned=false)
        {
            if(!Root || !Root.style || !Root.style.sounds || Root.muted || !Root.voice || Root.volume<=0)return;
            var sounds=Root.style.sounds;
            if(sounds.volume<=0)return;
            var (channel,clips,fallback)=category switch {
                ItemCategory.Weapon=>(0,weapons,sounds.hit),
                ItemCategory.Armor=>(1,armor,sounds.select),
                ItemCategory.Gem=>(2,gems,sounds.jingle),
                _=>(3,consumables,sounds.expand)
            };
            // 같은 재질의 동시 착지만 묶기
            if(!returned && Time.unscaledTime<nextCue[channel])return;
            var clip=clips is {Length:>0}?clips[variation[channel]%clips.Length]:null;
            if(!clip)clip=fallback;
            if(!clip)return;
            variation[channel]++;
            nextCue[channel]=Time.unscaledTime+.06f;
            LastSound=clip;
            SoundCount++;
            // 바닥에 닿을 때만 두 금속음의 크기를 맞춘다. 가방 안에 놓을 때는 별도 음원을 쓴다.
            float gain = 1f;
            if (category == ItemCategory.Weapon && clips is { Length: 2 } && clip != fallback)
                gain = clip == clips[0] ? .48f : .72f;
            Root.PlayAccent(clip,gain);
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

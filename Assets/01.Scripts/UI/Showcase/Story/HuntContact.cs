using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // 충격을 받는 표면만 바꾼다. 이야기 화면과 공격 판정, 카메라는 원래의 시간을 따른다.
    internal sealed class HuntContact : MonoBehaviour
    {
        static readonly int Hit=Shader.PropertyToID("_Hit");
        static readonly int Zone=Shader.PropertyToID("_Zone");
        static readonly int Region=Shader.PropertyToID("_Region");
        const float Tap=.497f;

        static float Push(float time,float peak,float before,float after)
            => SmoothStep(1,0,(time-peak)/(time<peak?-before:after));

        internal static float Finger(float t)=>Push(t,Tap,.132f,.079f);

        internal static Vector4 Eye(string shot,float t,bool still)
        {
            if(still || HuntShot.Lifeless(shot,t))return default;
            if(shot=="predDriveEye"){
                float first=Push(t,HuntShot.Stab+.013f,.055f,.166f);
                float last=Push(t,HuntShot.Strokes[4]+.030f,.071f,.297f);
                float yield=Push(t,HuntShot.Strokes[4]+.318f,.082f,.151f);
                return new Vector4(.61f,.454f,-.122f*first-.209f*last+.039f*yield,.015f*first+.023f*last);
            }
            if(shot!="predFinishEye")return default;
            float lean=SmoothStep(0,1,(t-.205f)/.274f);
            float down=Push(t,HuntShot.Thrust,.243f,.187f);
            return new Vector4(.612f+.031f*lean,.453f+.036f*lean,-.258f*down,.027f*down);
        }

        // x,y는 위쪽이 원점인 화면 좌표, z는 압력, w는 줌의 길이.
        static Vector4 Envelope(string shot,float t,out Vector4 zone)
        {
            zone=default;
            if(shot=="predRegrasp" && t<1.13f){
                zone=new Vector4(5,0,0,0);
                return new Vector4(0,0,1,t);
            }
            if(shot=="predFallingBead"){
                zone=new Vector4(6,0,0,0);
                return new Vector4(0,0,1,Min(1.1f,t));
            }
            if(shot=="feast"){
                if(t<.45f){
                    zone=new Vector4(1,.5f,.09f,.435f);
                    return new Vector4(.499f,.348f,0,.076f*Push(t,.357f,.18f,.082f));
                }
                float bite=Push(t,.966f,.080f,.234f),release=Push(t,1.157f,.074f,.136f);
                zone=new Vector4(2,.445f,.205f,.60f);
                return new Vector4(.538f,.493f,-.124f*bite+.033f*release,.018f*bite);
            }
            if(shot=="predChop"){
                bool split=t<2.14f;
                float since=t-(split?HuntShot.RootOpens:HuntShot.LastBlow);
                float power=split?.90f:1.17f;
                float dent=-.12f*Push(since,.018f,.053f,.151f)+.028f*Push(since,.182f,.061f,.130f);
                zone=new Vector4(3,.351f,.093f,.314f);
                return new Vector4(split?.343f:.419f,split?.674f:.741f,power*dent,power*.039f*Push(since,.028f,.085f,.125f));
            }
            if(shot=="predRap" && t>Tap-.132f && t<Tap+.608f){
                zone=new Vector4(4,0,0,0);
                return new Vector4(1094,600,Finger(t),t-Tap);
            }
            return default;
        }

        sealed class Surface
        {
            internal Graphic target;
            internal Material original,instance;
            internal Sprite atlas;
        }

        Shader shader;
        readonly List<Surface> pool=new(8);
        readonly List<Image> panels=new(24);
        int used,mode;

        internal void Prepare()
        {
            if(shader)return;
            shader=Resources.Load<Shader>("StoryTools/HuntSurfaceURP");
            if(!shader || !shader.isSupported)shader=Resources.Load<Shader>("GameLab/Story/HuntSurface");
        }

        void Attach(Graphic target)
        {
            if(!target)return;
            if(used==pool.Count)pool.Add(new Surface{
                instance=new Material(shader){hideFlags=HideFlags.HideAndDontSave,name="Hunt contact"}
            });
            var layer=pool[used++];
            layer.original=target.material==target.defaultMaterial?null:target.material;
            layer.target=target;
            target.material=layer.instance;
        }

        internal void Render(string shot,float t,bool still,TalkingBag bag,Graphic trunk,Graphic wrist,Graphic stone)
        {
            if(still || !shader || !shader.isSupported){Restore();return;}
            Vector4 hit=Envelope(shot,t,out var zone);
            int next=Abs(hit.z)+Abs(hit.w)>.00001f?(int)zone.x:0;
            if(mode!=next){
                Restore();
                mode=next;
                switch(next){
                    case 1:
                        // 같은 시트의 가죽과 버클만 흘린다. 눈동자의 재질과 마스크는 그대로 둔다.
                        bag.rig.GetComponentsInChildren(true,panels);
                        foreach(var im in panels){
                            if(im && im.enabled && im.sprite && im.material==im.defaultMaterial &&
                                im.sprite.name.StartsWith("hunger",System.StringComparison.Ordinal))Attach(im);
                        }
                        panels.Clear();
                        break;
                    case 2: Attach(wrist);break;
                    case 3: Attach(trunk);break;
                    case 4: case 5: case 6: Attach(stone);break;
                }
            }
            for(int i=0;i<used;i++){
                var layer=pool[i];
                var mat=layer.instance;
                mat.SetVector(Hit,hit);
                mat.SetVector(Zone,zone);
                if(mode==1 && layer.target is Image image && image.sprite!=layer.atlas){
                    layer.atlas=image.sprite;
                    mat.SetVector(Region,layer.atlas?UnityEngine.Sprites.DataUtility.GetOuterUV(layer.atlas):new Vector4(0,0,1,1));
                }
            }
        }

        internal void Restore()
        {
            for(int i=0;i<used;i++){
                var layer=pool[i];
                if(layer.target && layer.target.material==layer.instance)layer.target.material=layer.original;
                layer.target=null;
                layer.original=null;
                layer.atlas=null;
            }
            mode=used=0;
        }

        void OnDisable()
        {
            Restore();
            foreach(var layer in pool)if(layer.instance)Destroy(layer.instance);
            pool.Clear();
        }
    }
}

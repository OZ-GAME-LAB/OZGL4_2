using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 드래그 연출 전용. 소유권, 수량, 능력치 유지
    [System.Serializable]
    internal sealed class BagFeeding
    {
        public Shader shader;
        public InventoryMeshView morsel;
        public RawImage crumbs;
        public AudioSource[] voices;
        public AudioClip zipper, crunch, gnaw, chewSound, bite, gulpSound, liquid, flask, gem, metal, leather;

        Material lipMat, gripMat, crumbMat, original;
        InventoryDesk desk;
        TalkingBag buddy;
        BagItemView source;
        BagItem item;
        ItemAppearance meal;
        float eager, startSwallow, opening, watch, priorT, originalSize;
        Vector2 led, origin;
        Quaternion startTilt;
        bool zipped, swallowing, watching, weapon, drink;
        int voice;

        static readonly int Flight = Shader.PropertyToID("_Flight");
        static readonly int Gate = Shader.PropertyToID("_GateSpec");
        static readonly int Pulse = Shader.PropertyToID("_PulseSpec");
        float Tempo => weapon ? 1.22f : drink ? .963f : 1;
        RectTransform Layer => desk.Show.root.dragLayer;
        Vector2 Center(Component c)
        {
            var t=(RectTransform)c.transform;
            return Layer.InverseTransformPoint(t.TransformPoint(t.rect.center));
        }

        static float Smooth(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        static float Bump(float t,float at,float spread)
        {
            float x=(t-at)/spread;
            return Mathf.Exp(-x*x);
        }
        static float Swing(float time,float speed,float fall)=>time<0?0:Mathf.Sin(time*speed)*Mathf.Exp(-time*fall);

        bool Allowed => desk && desk.Show && buddy && !buddy.Stitched && buddy.isActiveAndEnabled &&
            desk.Show.Current=="bag" && !desk.Sorting && !desk.Expanding &&
            !desk.Show.root.HasModal && !desk.Show.root.reduceMotion;

        internal void Begin(InventoryDesk owner,BagItemView view,ItemAppearance art)
        {
            Cancel();
            if(!shader || !morsel || !crumbs || art==null || !art.model || !art.modelMaterial ||
                !owner.Lifted || !owner.Lifted.isActiveAndEnabled || !owner.Lifted.model.Visible)return;
            desk=owner;
            buddy=owner.Show.Bag;
            if(!Allowed || !buddy.face || !buddy.face.jaw || view.entry?.source==null){
                buddy=null;
                desk=null;
                return;
            }
            if(!lipMat){
                lipMat=new Material(shader);
                gripMat=new Material(shader);
                crumbMat=new Material(shader);
                morsel.SetEffect(gripMat);
                crumbs.material=crumbMat;
            }
            original=buddy.face.jaw.material;
            buddy.face.jaw.material=lipMat;
            meal=art;
            source=view;
            item=view.entry.source;
            weapon=item.Record.category==ItemCategory.Weapon;
            drink=item.Record.category==ItemCategory.Consumable;
            watching=true;
        }

        internal bool Offer(BagItemView view,PointerEventData e)
        {
            if(!watching || view!=source || !Allowed || eager<.28f || view.entry?.source!=item ||
                !desk.Lifted || !desk.Lifted.model.Visible)return false;
            var jaw=buddy.face.jaw.rectTransform;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(jaw,e.position,e.pressEventCamera,out var point))return false;
            var q=point-jaw.rect.center;
            if(q.x*q.x/(jaw.rect.width*jaw.rect.width*.36f)+q.y*q.y/(jaw.rect.height*jaw.rect.height*.58f)>1)return false;
            origin=Center(desk.Lifted)-Center(jaw);
            originalSize=desk.Lifted.Length;
            startTilt=desk.Lifted.Rotation;
            swallowing=true;
            watching=false;
            priorT=-1;
            startSwallow=Time.unscaledTime;
            morsel.transform.SetParent(Layer,false);
            crumbs.transform.SetParent(Layer,false);
            morsel.gameObject.SetActive(true);
            return true;
        }

        internal void End(BagItemView view)
        {
            watching=false;
            if(swallowing && source==view)source.SetCarried(true);
        }

        internal void Cancel()
        {
            if(swallowing && source && source.entry?.source==item)source.SetCarried(false);
            if(buddy && buddy.face && buddy.face.jaw && buddy.face.jaw.material==lipMat)
            buddy.face.jaw.material=original;
            if(swallowing){
                if(morsel){morsel.gameObject.SetActive(false);morsel.transform.SetParent(desk.transform,false);}
                if(crumbs){crumbs.gameObject.SetActive(false);crumbs.transform.SetParent(desk.transform,false);}
            }
            if(lipMat)lipMat.SetVector(Flight,Vector4.zero);
            watching=swallowing=zipped=false;
            watch=eager=opening=0;
            led=Vector2.zero;
            source=null;
            item=null;
            meal=null;
            buddy=null;
            desk=null;
        }

        internal void Release()
        {
            if(lipMat)Object.Destroy(lipMat);
            if(gripMat)Object.Destroy(gripMat);
            if(crumbMat)Object.Destroy(crumbMat);
        }

        void Play(AudioClip clip,float gain,float pitch)
        {
            var root=desk.Show.root;
            if(!clip || root.muted || root.volume<=0 || voices==null || voices.Length==0)return;
            var channel=voices[voice++ % voices.Length];
            channel.pitch=pitch;
            channel.PlayOneShot(clip,gain*Mathf.Clamp01(root.volume));
        }

        internal void Tick(float delta)
        {
            if(ReferenceEquals(desk,null))return;
            if(!Allowed || !source || !source.isActiveAndEnabled || source.entry?.source!=item || (!watching && !swallowing && watch<.001f)){
                Cancel();
                return;
            }
            delta=Mathf.Clamp(delta,0,.055f);
            float now=Time.unscaledTime;
            var jaw=buddy.face.jaw;
            var p0=Center(jaw);
            bool dragging=watching && buddy.grid.IsDragging && desk.Lifted && desk.Lifted.isActiveAndEnabled;
            float t=swallowing?(now-startSwallow)/Tempo:-1;
            float normal=swallowing?1-Smooth(1.23f,1.64f,t):1;
            var icon2=dragging?Center(desk.Lifted):p0;
            Vector2 offset=Vector2.Lerp(icon2,buddy.grid.PointerCenter,.80f)-p0;
            float reach=dragging?1-Smooth(36,131,new Vector2(offset.x,offset.y*1.10f).magnitude):0;
            if(!swallowing){
                eager=Mathf.Lerp(eager,reach,1-Mathf.Exp(-delta*17.5f));
                watch=Mathf.Lerp(watch,dragging?1:0,1-Mathf.Exp(-delta*13));
            }else{eager=normal;watch=normal;}
            var aim=dragging?new Vector2(Mathf.Clamp((offset.x+eager*(weapon?40:21))/155,-1,1),Mathf.Clamp((46-offset.y)/104,-.25f,1)):new Vector2(.02f,.65f);
            led=Vector2.Lerp(led,aim,1-Mathf.Exp(-delta*15));
            if(!zipped&&eager>.32f){Play(zipper,.052f,drink?.8f:weapon?.62f:.7f);zipped=true;}
            if(zipped&&eager<.15f&&!swallowing){zipped=false;Play(zipper,.031f,.78f);}
            float chomp=Bump(t,.382f,.061f), chew=Bump(t,.68f,.082f),gulp=Bump(t,.963f,.116f);
            float swell=Bump(t,.188f,.117f), follow=Bump(t,.495f,.095f), pride=Bump(t,1.164f,.185f);
            float opening0=eager*.67f+ .034f*eager*Mathf.Sin(now*9);
            float thrill=Bump(t,.10f,.09f);
            if(weapon){chew*=1.36f;follow*=1.25f;}if(drink){chew*=.52f;gulp*=1.24f;}
            if(swallowing){
                opening0=(.67f+.35f*Smooth(0,.128f,t))*(1-Smooth(.248f,.377f,t))
                    +(weapon?.65f:drink?.22f:.45f)*Bump(t,.53f,.092f)+(drink?.36f:.19f)*Bump(t,.795f,.057f);
                if(t>=.18f&&priorT<.18f)Play(leather,.04f,1.12f);
                if(t>=.296f&&priorT<.296f){
                    Play(weapon?crunch:bite,drink?.089f:.148f,weapon?.94f:drink?1.06f:.89f);
                    Play(weapon?metal:drink?flask:gem,drink?.048f:.08f,weapon?.78f:1.13f);
                }
                if(t>=.608f&&priorT<.608f)Play(weapon?gnaw:drink?liquid:chewSound,drink?.083f:.071f,drink?.87f:.86f);
                if(t>=.865f&&priorT<.865f){Play(gulpSound,.094f,drink?.87f:.69f);Play(liquid,.046f,drink?1.04f:.82f);}
                if(t>=1.008f&&priorT<1.008f)Play(leather,.033f,.86f);
                priorT=t;
            }
            opening=Mathf.Clamp01(opening0);
            var pose=buddy.face.Pose;
            float shake=Swing(t-.32f,24,5.4f)+.62f*Swing(t-.62f,26,6.1f)+.88f*Swing(t-.94f,17,5);
            float blink=Mathf.Max(Smooth(.285f,.35f,t)*(1-Smooth(.427f,.52f,t)),.84f*chew);
            blink=Mathf.Max(blink,Smooth(.82f,.921f,t)*(1-Smooth(1.14f,1.302f,t)));
            float demand=swallowing?1-Smooth(.26f,.43f,t):eager;
            if(weapon&&swallowing)led.x+=.026f*Bump(t,.43f,.155f);
            float height=6.9f*demand+5.35f*thrill-12*chomp+3.3f*follow-5.5f*chew+7.1f*gulp-5.8f*Bump(t,1.071f,.06f)+1.3f*pride;
            float tilt=-.9f*led.x-2.65f*demand-1.9f*swell+3.4f*chomp-2.67f*follow+2.15f*chew+2.5f*pride-1.3f*shake;
            float lag=Swing(t-.36f,16,3.7f)+.54f*Swing(t-.667f,16.5f,4)+.79f*Swing(t-.978f,17.2f,4);
            float shift=Swing(t-.402f,15.65f,4)+.5f*Swing(t-.69f,15.8f,4)+.5f*Swing(t-1,16.2f,4);
            float smile=.77f*demand-.52f*chomp+.54f*follow-.3f*chew+1.05f*pride-.4f*gulp;
            var look=Vector2.Lerp(led,new Vector2(.04f,-.55f),Smooth(.52f,1,t));
            look=Vector2.Lerp(look,new Vector2(.22f,.25f),Smooth(1.02f,1.43f,t));
            pose.gaze=Vector2.Lerp(pose.gaze,look,watch);
            pose.mouth=Mathf.Lerp(pose.mouth,opening*.73f,watch);
            pose.smile=Mathf.Lerp(pose.smile,smile,watch);
            pose.blink=Mathf.Lerp(pose.blink,blink,watch);
            pose.wide=Mathf.Lerp(pose.wide,.23f+.86f*demand+.32f*swell-.58f*chew-.42f*gulp-.8f*pride,watch);
            pose.brow=Mathf.Lerp(pose.brow,.47f*demand-.41f*follow+.32f*pride,watch);
            pose.squint=Mathf.Lerp(pose.squint,.38f*follow+.68f*pride+.61f*chew,watch);
            pose.pupil=Mathf.Lerp(pose.pupil,.16f+.36f*demand-.22f*follow+.22f*pride,watch);
            pose.rise=Mathf.Lerp(pose.rise,height,watch);
            pose.lean=Mathf.Lerp(pose.lean,tilt,watch);
            pose.zip=Mathf.Lerp(pose.zip,-.94f*tilt-9.1f*opening+16.9f*shake,watch);
            pose.key=Mathf.Lerp(pose.key,17*lag-2.3f*demand,watch);
            pose.tassel=Mathf.Lerp(pose.tassel,19.7f*shift+1.8f*demand,watch);
            pose.star=Mathf.Lerp(pose.star,-14.6f*lag+2*tilt,watch);

            buddy.face.ShowMeal(pose,opening);
            lipMat.SetVector(Flight,new Vector4(0,Smooth(.17f,.97f,opening),swell+follow*.44f,Mathf.Lerp(-.32f,.32f,Smooth(.02f,.30f,t))));
            buddy.ApplyPose(false);
            var newPos=Center(jaw);

            if(dragging && eager>.001f){
                var lift=desk.Lifted;
                float near=eager;
                float len=Mathf.Lerp(lift.Length,weapon?122:drink?57:53,near);
                var bounds=meal.model.bounds.size;
                Vector2 dim=new Vector2(bounds.x,bounds.y)*len/Mathf.Max(bounds.x,bounds.y);
                float lean=(weapon?-79:drink?32:-15)*near;
                var tilting=Quaternion.Slerp(lift.Rotation,Quaternion.Euler(14*near,-21*near,lean),near);
                var box0=(RectTransform)lift.transform;
                box0.sizeDelta=dim;
                Vector2 align=newPos+new Vector2(weapon?66:48, -14+2.4f*Mathf.Sin(7*now));
                box0.localPosition=Vector2.Lerp(icon2,align,near*.965f);
                lift.Pose(tilting,6,dim,meal,Mathf.Lerp(70,17,near));
            }
            if(swallowing)Bite(t,newPos);
        }

        void Bite(float t,Vector2 newPos)
        {
            var food=(RectTransform)morsel.transform;
            if(t<(weapon?.731f:.392f)){
                float faceTo=Smooth(0,.147f,t), biteDown=Smooth(.126f,.357f,t);
                Vector2 atLip=new Vector2(weapon?28:14,weapon?8:6f);
                var spot0=Vector2.Lerp(origin,atLip,faceTo)+Vector2.up*(weapon?6.5f:2.2f)*Mathf.Sin(Mathf.PI*faceTo);
                spot0=Vector2.Lerp(spot0,new Vector2(-3,-22),biteDown);
                float secondPull=Smooth(.428f,.651f,t);
                if(weapon){
                    Vector2 edge=new Vector2(43,4);
                    spot0=Vector2.Lerp(origin,edge,faceTo)+Vector2.up*2.8f*Mathf.Sin(Mathf.PI*faceTo);
                    spot0=Vector2.Lerp(spot0,new Vector2(-5,-2.7f),biteDown);
                    spot0+=new Vector2(5,1.5f)*Bump(t,.438f,.053f);
                    spot0=Vector2.Lerp(spot0,new Vector2(-39,-11),secondPull);
                }
                float len=Mathf.Lerp(originalSize,weapon?97:42,faceTo);
                len=Mathf.Lerp(len,weapon?82:16,biteDown);if(weapon)len-=secondPull*26;
                Quaternion direction=Quaternion.Euler(Mathf.Lerp(11,32,biteDown),Mathf.Lerp(-21,39,biteDown),weapon?-80-4*biteDown+9*Bump(t,.52f,.095f):drink?23+54*biteDown:-22+62*biteDown);
                morsel.Show(meal,Quaternion.Slerp(startTilt,direction,faceTo),len,false,Color.white);
                food.localPosition=newPos+spot0;
                float width=food.rect.width;
                gripMat.SetVector(Gate,new Vector4(spot0.x,spot0.y,width,width));
                gripMat.SetVector(Flight,new Vector4(1,Smooth(.035f,.148f,t),26*(1-Smooth(.032f,.142f,t)),biteDown));
                gripMat.SetVector(Pulse,new Vector4(weapon?1:0,opening,faceTo,secondPull));
                if(t>=(weapon?.689f:.362f))food.gameObject.SetActive(false);
            }else if(food.gameObject.activeSelf)food.gameObject.SetActive(false);
            float a=t-.342f;if(weapon&&t>=.65f)a=t-.65f;
            crumbs.gameObject.SetActive(a>0&&a<.696f);
            if(crumbs.gameObject.activeSelf){
                crumbs.rectTransform.localPosition=newPos;
                crumbMat.SetVector(Flight,new Vector4(2,a+.011f,drink?.62f:weapon&&t<.65f?.48f:.86f,0));
            }
            if(t>=1.65f)Cancel();
        }
    }
}

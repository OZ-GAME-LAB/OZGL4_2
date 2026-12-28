using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 지퍼에 놓은 물건만 드래그 종료 시점에 버린다. 이후에는 외형과 대사만 쓴다.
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
        string line;
        float eager, startSwallow, opening, watch, priorT, originalSize;
        Vector2 led, origin;
        Quaternion startTilt;
        bool zipped, swallowing, watching, offered, weapon, drink;
        int voice;

        static readonly int Flight = Shader.PropertyToID("_Flight");
        static readonly int Gate = Shader.PropertyToID("_GateSpec");
        static readonly int Pulse = Shader.PropertyToID("_PulseSpec");
        const float OpenThreshold=.28f;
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

        bool Allowed => desk && desk.isActiveAndEnabled && desk.Show && desk.CanFeed &&
            buddy && buddy.isActiveAndEnabled && buddy==desk.Show.Bag && !buddy.Stitched && !buddy.Folded &&
            !buddy.Arriving && !(buddy.Direction && buddy.Direction.Busy) &&
            !desk.Show.root.HasModal && !desk.Show.root.IsBlocked;
        bool HasSource => source && source.isActiveAndEnabled && item!=null && source.entry?.source==item;
        bool Edible => item.CanRemove && item.Record.category!=ItemCategory.Event;

        internal void Begin(InventoryDesk owner,BagItemView view,ItemAppearance art)
        {
            Cancel();
            if(!shader || !morsel || !crumbs || art==null || !art.model || !art.modelMaterial ||
                !owner.Lifted || !owner.Lifted.isActiveAndEnabled || !owner.Lifted.model.Visible)return;
            desk=owner;
            buddy=owner.Show.Bag;
            if(!Allowed || !buddy.face || !buddy.face.jaw || view.entry?.source==null ||
                owner.Model.Find(view.entry.source.Uid)!=view.entry.source){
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
            if(!watching || view!=source || !Allowed || !HasSource ||
                !desk.Lifted || !desk.Lifted.model.Visible || buddy.face.HitsEye(e.position) ||
                (Edible && eager<OpenThreshold))return false;
            var jaw=buddy.face.jaw.rectTransform;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(jaw,e.position,e.pressEventCamera,out var point))return false;
            var q=point-jaw.rect.center;
            if(q.x*q.x/(jaw.rect.width*jaw.rect.width*.36f)+q.y*q.y/(jaw.rect.height*jaw.rect.height*.58f)>1)return false;
            origin=Center(desk.Lifted)-Center(jaw);
            originalSize=desk.Lifted.Length;
            startTilt=desk.Lifted.Rotation;
            offered=true;
            return true;
        }

        internal void End(BagItemView view,bool valid)
        {
            watching=false;
            if(!offered)return;
            offered=false;
            if(!valid || !Allowed || desk.Show.root.CapturesGameInput || view!=source ||
                !HasSource || desk.Model.Find(item.Uid)!=item){
                Cancel();
                return;
            }
            line=MealLine(item);
            if(!Edible){
                FinishMeal();
                return;
            }

            // Remove가 Changed를 알리면 Refresh가 같은 프레임에 원래 뷰를 다른 물건에 재사용한다.
            var inventory=desk.Model;
            var target=item;
            source=null;
            item=null;
            if(!inventory.Remove(target) || !Allowed){
                Cancel();
                return;
            }
            Debug.Assert(inventory.Find(target.Uid)==null);
            if(desk.Show.root.reduceMotion){
                FinishMeal();
                return;
            }
            swallowing=true;
            priorT=-1;
            startSwallow=Time.unscaledTime;
            morsel.transform.SetParent(Layer,false);
            crumbs.transform.SetParent(Layer,false);
            morsel.gameObject.SetActive(true);
        }

        void FinishMeal()
        {
            var speaker=buddy;
            var text=line;
            Cancel();
            if(speaker && !string.IsNullOrEmpty(text))speaker.MealComment(text);
        }

        internal void Cancel()
        {
            if(buddy && buddy.face && buddy.face.jaw && buddy.face.jaw.material==lipMat)
                buddy.face.jaw.material=original;
            if(swallowing){
                if(morsel){morsel.gameObject.SetActive(false);morsel.transform.SetParent(desk.transform,false);}
                if(crumbs){crumbs.gameObject.SetActive(false);crumbs.transform.SetParent(desk.transform,false);}
            }
            if(lipMat)lipMat.SetVector(Flight,Vector4.zero);
            watching=swallowing=offered=zipped=false;
            watch=eager=opening=0;
            led=Vector2.zero;
            source=null;
            item=null;
            meal=null;
            line=null;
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
            if(!Allowed || !swallowing && (!HasSource || !watching && watch<.001f)){
                Cancel();
                return;
            }
            if(!swallowing && !Edible)return;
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
            if(desk.Show.root.reduceMotion){
                if(swallowing){FinishMeal();return;}
                eager=reach;
                opening=eager>=OpenThreshold?.67f:0;
                buddy.face.ShowMeal(buddy.face.Pose,opening);
                lipMat.SetVector(Flight,new Vector4(0,opening,0,0));
                return;
            }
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
            if(t>=1.65f)FinishMeal();
        }

        internal static string MealLine(BagItem item) => item.Record.FamilyId switch
        {
            11001 => "네 엄지 닿던 데만 반질반질하네.",
            11002 => "나 입 다물면 안에서 비 와.",
            11003 => "어디 갔지? …아, 넘어갔다.",
            11004 => "쟤도 나 쳐다봤어. 아, 나구나.",
            11005 => "불 끄는 법부터 읽을걸.",
            11006 => "나 이제 웃으면 무섭겠다.",
            11007 => "얘 또 살아나면 네가 꺼내.",
            11008 => "눈 감아도 달이 떠.",
            11009 => "지퍼까지 딸려 들어갈 뻔했잖아.",
            11010 => "나 입 벌리고 있었잖아.",
            11011 => "띵. 이거 내 입술 소리야.",
            11012 => "방금 딸깍한 거 너지?",
            11013 => "다 넘어갔… 아야!",
            11014 => "재는 좀 털고 주지. 콜록.",
            11015 => "턱 좀 잡아 줘. 아직 울려.",
            11016 => "내 금니는 캐지 마.",
            Gauntlet.Id when item.Awakened => "손가락 좀 빌려 줘. 딱 한 번만.",
            Gauntlet.Id when item.Kills>=Gauntlet.MaxKills => "나랑도 하나 해. 무리 안 하겠다고.",
            Gauntlet.Id when item.Kills>=Gauntlet.IronKills => "이걸 끼고 내 등을 두드린 거야?",
            Gauntlet.Id => "너 엄지 또 쓸렸지. 손 줘 봐.",

            12001 => "가시 꼈어. 웃으면 보여?",
            12002 => "우는 거 아냐. 짜서 그래.",
            12003 => "너 방금 웃었지. 다 비쳤어.",
            12004 => "눈 두 개로 하나 이기니까 좋냐?",
            12005 => "아깝다. 이 위에 빵 구울걸.",
            12006 => "어흥. …웃지 좀 마.",
            12007 => "나 웃으면 딱 이 모양이지?",

            13001 => "안 매워. 물 좀 줘.",
            13002 => "요만한 게 맵긴 또 맵네.",
            13003 => "아으. 이 시려.",
            13004 => "어? 끝에 가니까 달다.",
            13005 => "이건 좀 녹여 먹을래.",
            13006 => "풀 냄새가 네 등에서 나는 줄 알았어.",
            13007 => "……물.",
            13008 => "지퍼 좀 녹여 줘. 혀 붙었어.",
            13009 => "왕은 맨날 이런 거 먹어?",
            13010 => "줬어? 언제?",
            13011 => "하나는 네 거였어? …어쩌지.",
            13012 => "나 한 번만 씹었는데. …는데.",
            13013 => "입이 안 닫혀. 잠깐… 됐다.",
            13014 => "너도 봤어? 안에 색이 세 개야.",

            14001 => "병은 다음부터 네가 먹어.",
            14002 => "왜 네가 입맛을 다시는데?",
            14003 => "업혀. 오늘은 내가 너 멜게.",
            14004 => "……너 글자 읽을 줄 알지?",
            14005 => "잠깐만. 앞머리 좀 치워 봐. 후우.",

            15001 => "콩닥. …난 또 내가 설렌 줄 알았네.",
            15002 => "나 입 다물고 휘파람 분다. 들어 봐.",
            15003 => "딸꾹질이 옆으로 나와.",
            15004 => "왼쪽으로 삼켰는데 오른쪽으로 올라와.",
            // 15005 => "반대쪽 주머니로 나올 줄 알았어.",
            15101 => "반대쪽 주머니로 나올 줄 알았어.",
            // 15006 => "꺼졌나 보려고 살짝 불었거든. 근데…",
            15102 => "꺼졌나 보려고 살짝 불었거든. 근데…",
            // 15007 => "네가 잠들면 끌게.",
            15103 => "네가 잠들면 끌게.",
            // 15008 when item.Bottles>0 => "약은 네가 먹어. 난 주머니 먹을게.",
            15104 when item.Bottles>0 => "약은 네가 먹어. 난 주머니 먹을게.",
            // 15008 => "나도 저만할 땐 주머니였어.",
            15104 => "나도 저만할 땐 주머니였어.",
            // 15009 => "여섯 나왔어. …넌 못 봤잖아.",
            15105 => "여섯 나왔어. …넌 못 봤잖아.",
            // 15010 => "혀를 어디다 둬야 되지?",
            15106 => "혀를 어디다 둬야 되지?",

            16001 => "이거 내가 씹으면 내가 갚아?",
            16002 => "그건 상인한테 내밀어야지.",
            _ => null
        };
    }
}

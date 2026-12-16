using UnityEngine;
using TMPro;
using UnityEngine.UI;
namespace GameLab.UI
{
    public enum BagReaction {Open,Close,Attack,Hurt,Guard,Death}
    public sealed class TalkingBag : MonoBehaviour
    {
        public UiStyle style;
        public BagFace face;
        public ManaStrip mana;
        public BagGrid grid;
        public RectTransform rig,body,contentClip,footer,actionSlot,speechAnchor,zip;
        public RectTransform[] joints;
        public UiControl action;
        public Button fold,ask;
        public TMP_Text speech;
        public Image keycap;
        public TMP_Text arrow;
        public RectTransform star;
        public bool Folded{get;private set;}
        public float Speed=1;
        public event System.Action<string> Requested;
        public event System.Action<float> FoldOffset;
        public const float OpenWidth=480f;
        public const float FoldTravel=339.6f;
        public bool Moving=>motionTime<1.15f;
        float time,motionTime=10,strength,folded,previous=-1;
        Vector2 rest;
        UiRoot root;
        BagReaction reaction;
        public Shader polish;
        public Image[] hardware;
        Material reflection;
        float settleTime=1,weight;
        static readonly int Strike=Shader.PropertyToID("_Strike");

        // Let the eye and suspended ornaments register a placement without shifting the hit area.
        public void Attend(Vector3 world,float impulse,bool catchLight=false){
            if(root && root.reduceMotion)return;
            var viewport=grid.scroll.viewport;
            Vector2 offset=(Vector2)viewport.InverseTransformPoint(world)-viewport.rect.center;
            float side=Mathf.Clamp(1.75f*offset.x/viewport.rect.width,-.8f,.8f);
            face.Look(new Vector2(side,.74f-.38f*offset.y/viewport.rect.height),catchLight?.48f:.24f);
            if(impulse<=0)return;
            settleTime=0;
            weight=(side<0?-1:1)*impulse;
            if(!catchLight || !polish || !polish.isSupported)return;
            if(!reflection)reflection=new Material(polish){hideFlags=HideFlags.HideAndDontSave};
            reflection.SetVector(Strike,new Vector4(0,.64f,-1,0));
            foreach(var fitting in hardware)fitting.material=reflection;
            reflecting=true;
        }
        bool reflecting;
        void EndReflection(){
            if(!reflecting)return;
            foreach(var fitting in hardware)if(fitting && fitting.material==reflection)fitting.material=null;
            reflecting=false;
        }
        void OnDestroy(){if(reflection)Destroy(reflection);}
        void Awake(){
            rest=rig.anchoredPosition;
            fold.onClick.AddListener(()=>SetFolded(!Folded,true));
            ask.onClick.AddListener(()=>Requested?.Invoke("talk"));
            action.Clicked+=b=>Requested?.Invoke("action");
        }
        void OnEnable(){root=GetComponentInParent<UiRoot>();}
        void OnDisable(){
            EndReflection();settleTime=1;
            motionTime=10;strength=0;time=0;
            if(rig)rig.anchoredPosition=rest;
            foreach(var r in joints)if(r)r.localRotation=Quaternion.identity;
            face.target=null;
        }
        public void Configure(bool closed,Rect bubble,string words,string button,string key,bool instant){
            face.ResetPose();motionTime=10;time=0;strength=0;
            SetFolded(closed,false);
            UiWidget.Place(speechAnchor,bubble);
            Say(words,instant);
            SetAction(button,key);
        }
        public void SetAction(string text,string shortcut){
            action.gameObject.SetActive(!string.IsNullOrEmpty(text));
            action.label.text=text;action.label.fontSize=text!=null&&text.Length>7?19.2f:22.8f;
            action.shortcut.text=shortcut;
            bool cancel=shortcut=="Esc";
            var slot=actionSlot.rect.size;
            float keyWidth=cancel?31.2f:45.6f;
            var keyRect=new Rect(slot.x-36f-keyWidth*.5f,(slot.y-21.6f)*.5f,keyWidth,21.6f);
            UiWidget.Place(arrow.rectTransform,new Rect(21.6f,(slot.y-28.8f)*.5f,28.8f,28.8f));
            UiWidget.Place(action.shortcut.rectTransform,keyRect);UiWidget.Place(keycap.rectTransform,keyRect);
            keycap.gameObject.SetActive(!string.IsNullOrEmpty(shortcut));
            arrow.gameObject.SetActive(!string.IsNullOrEmpty(shortcut));arrow.text=cancel?"×":"→";
        }
        public void Say(string line,bool instant=false){
            speechAnchor.gameObject.SetActive(!string.IsNullOrEmpty(line));
            speech.textWrappingMode=speechAnchor.sizeDelta.y<72f?TMPro.TextWrappingModes.NoWrap:TMPro.TextWrappingModes.Normal;
            speech.enableAutoSizing=true;speech.fontSizeMin=16.8f;speech.fontSizeMax=20.4f;
            face.Say(line,speech,instant||root&&root.reduceMotion);
        }
        public void SetFolded(bool state,bool animate){
            Folded=state;
            if(!animate||root&&root.reduceMotion){folded=state?1:0;FoldPose();return;}
            React(state?BagReaction.Close:BagReaction.Open);
        }
        void FoldPose(){
            previous=folded;star.gameObject.SetActive(folded<.3f);
            float shift=FoldTravel*style.motion.ease.Evaluate(folded);
            body.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,FoldTravel-shift);
            contentClip.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,FoldTravel-shift);
            body.gameObject.SetActive(shift<FoldTravel-.01f);contentClip.gameObject.SetActive(shift<FoldTravel-.01f);
            footer.anchoredPosition=new Vector2(240f,-638.4f+shift);
            // The centre of the stitched inset sits above the footer's leather edge.
            actionSlot.anchoredPosition=new Vector2(238.2f,-630f+shift);
            FoldOffset?.Invoke(shift);
        }
        public void React(BagReaction kind){
            reaction=kind;motionTime=0;
            var m=style.bag;
            strength=kind switch {BagReaction.Close=>-.82f,BagReaction.Open=>.98f,BagReaction.Attack=>m.lunge/6,
                BagReaction.Guard=>-m.guard/6,BagReaction.Death=>-1.5f,_=>-m.hurt/6};
            if(kind==BagReaction.Hurt||kind==BagReaction.Death)face.Hit();
            if(root)root.Play(kind==BagReaction.Hurt?style.sounds.hit:style.sounds.jingle);
        }
        public void Animate(float dt,bool reduce){
            time+=dt;motionTime+=dt;
            if(settleTime<1)settleTime=reduce?1:settleTime+dt;
            if(reflecting){
                if(settleTime>=.64f)EndReflection();
                else reflection.SetVector(Strike,new Vector4(settleTime,.64f,-1,0));
            }
            folded=Mathf.MoveTowards(folded,Folded?1:0,reduce?1:dt/style.bag.foldSeconds);
            if(previous!=folded)FoldPose();
            face.Tick(dt,reduce);mana.Tick(time,dt,reduce);
            float spring=reduce?0:style.motion.swing.Evaluate(Mathf.Clamp01(motionTime/style.motion.recoil))*strength;
            float breath=reduce?0:Mathf.Sin(time*1.65f)*.54f;
            rig.anchoredPosition=rest+new Vector2(spring*7.2f,spring*2.4f+breath);
            for(int i=0;i<joints.Length;i++){
                var track=style.bag.tracks[i];var joint=joints[i];
                float phase=(motionTime-track.delay)/track.seconds;
                float weight=reduce||phase<0||phase>=1?0:Mathf.Sin(phase*Mathf.PI*3.35f)*Mathf.Pow(1-phase,2)*strength;
                float angle=track.degrees*weight;
                if(settleTime<.8f && !track.vertical && Mathf.Abs(track.degrees)>6){
                    float t=Mathf.Max(0,settleTime-track.delay);
                    angle+=track.degrees*weight*Mathf.Exp(-7.5f*t)*Mathf.Sin(t*19);
                }
                if(joint==zip)angle-=face.aperture*7;
                if(track.vertical)joint.anchoredPosition=new Vector2(238.2f,-61.8f+angle);
                else joint.localRotation=Quaternion.Euler(0,0,angle);
            }
        }
        void Update()=>Animate(Time.unscaledDeltaTime*Speed,root&&root.reduceMotion);
    }
}

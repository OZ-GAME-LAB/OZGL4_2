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
        public bool Moving=>motionTime<1.15f;
        float time,motionTime=10,strength,folded,previous=-1;
        Vector2 rest;
        UiRoot root;
        BagReaction reaction;
        void Awake(){
            rest=rig.anchoredPosition;
            fold.onClick.AddListener(()=>SetFolded(!Folded,true));
            ask.onClick.AddListener(()=>Requested?.Invoke("talk"));
            action.Clicked+=b=>Requested?.Invoke("action");
        }
        void OnEnable(){root=GetComponentInParent<UiRoot>();}
        void OnDisable(){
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
            action.label.text=text;action.label.fontSize=text!=null&&text.Length>7?16:19;
            action.shortcut.text=shortcut;
            bool cancel=shortcut=="Esc";
            var keyRect=cancel?new Rect(153.109f,10,25.766f,18):new Rect(146,10,38,18);
            UiWidget.Place(action.shortcut.rectTransform,keyRect);UiWidget.Place(keycap.rectTransform,keyRect);
            keycap.gameObject.SetActive(!string.IsNullOrEmpty(shortcut));
            arrow.gameObject.SetActive(!string.IsNullOrEmpty(shortcut));arrow.text=cancel?"×":"→";
        }
        public void Say(string line,bool instant=false){
            speechAnchor.gameObject.SetActive(!string.IsNullOrEmpty(line));
            speech.textWrappingMode=speechAnchor.sizeDelta.y<60?TMPro.TextWrappingModes.NoWrap:TMPro.TextWrappingModes.Normal;
            speech.enableAutoSizing=true;speech.fontSizeMin=14;speech.fontSizeMax=17;
            face.Say(line,speech,instant||root&&root.reduceMotion);
        }
        public void SetFolded(bool state,bool animate){
            Folded=state;
            if(!animate||root&&root.reduceMotion){folded=state?1:0;FoldPose();return;}
            React(state?BagReaction.Close:BagReaction.Open);
        }
        void FoldPose(){
            previous=folded;star.gameObject.SetActive(folded<.3f);
            float shift=283*style.motion.ease.Evaluate(folded);
            body.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,283-shift);
            contentClip.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,283-shift);
            body.gameObject.SetActive(shift<282.99f);contentClip.gameObject.SetActive(shift<282.99f);
            footer.anchoredPosition=new Vector2(200,-532+shift);
            actionSlot.anchoredPosition=new Vector2(200,-528+shift);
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
            folded=Mathf.MoveTowards(folded,Folded?1:0,reduce?1:dt/style.bag.foldSeconds);
            if(previous!=folded)FoldPose();
            face.Tick(dt,reduce);mana.Tick(time,dt,reduce);
            float spring=reduce?0:style.motion.swing.Evaluate(Mathf.Clamp01(motionTime/style.motion.recoil))*strength;
            float breath=reduce?0:Mathf.Sin(time*1.65f)*.45f;
            rig.anchoredPosition=rest+new Vector2(spring*6,spring*2+breath);
            for(int i=0;i<joints.Length;i++){
                var track=style.bag.tracks[i];var joint=joints[i];
                float phase=(motionTime-track.delay)/track.seconds;
                float weight=reduce||phase<0||phase>=1?0:Mathf.Sin(phase*Mathf.PI*3.35f)*Mathf.Pow(1-phase,2)*strength;
                float angle=track.degrees*weight;
                if(joint==zip)angle-=face.aperture*7;
                if(track.vertical)joint.anchoredPosition=new Vector2(198.5f,-51.5f+angle);
                else joint.localRotation=Quaternion.Euler(0,0,angle);
            }
        }
        void Update()=>Animate(Time.unscaledDeltaTime*Speed,root&&root.reduceMotion);
    }
}

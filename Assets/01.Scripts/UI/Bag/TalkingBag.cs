using UnityEngine;
using TMPro;
using UnityEngine.UI;
namespace GameLab.UI
{
    public enum BagReaction {Open,Close,Attack,Hurt,Guard,Death}
    public sealed partial class TalkingBag : MonoBehaviour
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
        internal bool DrivenByTransition { get; set; }
        BagDeformation leather;
        public Shader polish;
        public Image[] hardware;
        Material reflection;
        float settleTime=1,placementImpulse;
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
            placementImpulse=(side<0?-1:1)*impulse;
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
            leather=new BagDeformation(this);
            fold.onClick.AddListener(()=>SetFolded(!Folded,true));
            ask.onClick.AddListener(TouchFace);
            action.Clicked+=b=>Requested?.Invoke("action");
        }
        void OnEnable(){root=GetComponentInParent<UiRoot>();}
        void OnDisable(){
            DrivenByTransition=false;
            FinishArrival();
            landing=1;
            EndReflection();settleTime=1;
            motionTime=10;strength=0;time=0;
            if(rig)rig.anchoredPosition=rest;
            leather?.Reset();
            ResetPerformance();
        }
        public void Configure(bool closed,Rect bubble,string words,string button,string key,bool instant){
            EndArrival();
            landing=1;
            EndReflection();settleTime=1;
            ResetPerformance();motionTime=10;time=0;strength=0;
            SetFolded(closed,false);
            UiWidget.Place(speechAnchor,bubble);
            Say(words,instant);
            SetAction(button,key);
        }
        internal void SetStatus(string text)
        {
            SetAction(text,"");
            action.button.interactable=false;
            action.Refresh();
            action.label.fontSize=19.2f;
            action.label.color=new Color32(227,201,158,255);
            action.frame.raycastTarget=false;
        }
        public void SetAction(string text,string shortcut){
            action.frame.raycastTarget=true;
            action.gameObject.SetActive(!string.IsNullOrEmpty(text));
            action.label.text=text;action.label.fontSize=text!=null&&text.Length>7?19.2f:22.8f;
            action.shortcut.text=shortcut;
            bool cancel=shortcut=="Esc";
            var slot=actionSlot.rect.size;
            action.shortcut.fontSize=15.6f;
            float keyWidth=cancel?36f:54f;
            float side=18f+keyWidth;
            var keyRect=new Rect(slot.x-side,(slot.y-24)*.5f,keyWidth,24);
            UiWidget.Place(arrow.rectTransform,new Rect(side-25.2f,(slot.y-28.8f)*.5f,28.8f,28.8f));
            UiWidget.Place(action.shortcut.rectTransform,keyRect);UiWidget.Place(keycap.rectTransform,keyRect);
            keycap.gameObject.SetActive(!string.IsNullOrEmpty(shortcut));
            arrow.gameObject.SetActive(!string.IsNullOrEmpty(shortcut));arrow.text=cancel?"×":"→";
        }
        public void Say(string line,bool instant=false){
            if(aside || Poked && !spoken)EndExpression();
            // battleSpeech=Owner && Owner.Run && Owner.Run.battlePanel.bag==this && !string.IsNullOrEmpty(line)?1.35f:0;
            // speechAnchor.gameObject.SetActive(!string.IsNullOrEmpty(line));
            // speech.textWrappingMode=speechAnchor.sizeDelta.y<72f?TMPro.TextWrappingModes.NoWrap:TMPro.TextWrappingModes.Normal;
            // speech.enableAutoSizing=true;speech.fontSizeMin=16.8f;speech.fontSizeMax=20.4f;
            bool visible=!string.IsNullOrWhiteSpace(line);
            speechAnchor.gameObject.SetActive(visible);
            speech.enableAutoSizing=false;
            speech.textWrappingMode=TextWrappingModes.Normal;
            battleSpeech=0;
            if(!visible){
                face.Say("",speech,true);
                return;
            }
            line=FitSpeech(line);
            face.Say(line,speech,instant||root&&root.reduceMotion);
            if(Owner && Owner.Run && Owner.Run.battlePanel.bag==this)
                battleSpeech=Mathf.Clamp(line.Length*.06f,1.35f,3.6f);
        }

        // 첫 글자 전에 전체 문장 실측. 말풍선 꼬리 쪽 기준점 유지
        string FitSpeech(string line){
            var topLeft=speechAnchor.anchoredPosition+new Vector2(speechAnchor.rect.xMin,speechAnchor.rect.yMax);
            float inset=speech.margin.x+speech.margin.z;
            float limit=topLeft.y>0?264f:352f;
            float natural=speech.GetPreferredValues(line).x;
            if(natural>limit-4){
                var paragraphs=line.Split('\n');
                for(int i=0;i<paragraphs.Length;i++)
                    paragraphs[i]=WrapWords(paragraphs[i],limit-4,inset);
                line=string.Join("\n",paragraphs);
                natural=speech.GetPreferredValues(line).x;
            }
            float width=Mathf.Clamp(Mathf.Ceil(natural)+4f,116f,limit);
            float height=speech.GetPreferredValues(line,width-inset,float.PositiveInfinity).y;
            UiWidget.Place(speechAnchor,new Rect(topLeft.x,-topLeft.y,width,Mathf.Max(56f,Mathf.Ceil(height+26))));
            return line;
        }

        // 공백만 줄바꿈으로 교체해 입 모양과 글자 표시 시점 유지
        string WrapWords(string text,float limit,float inset){
            int start=0;
            while(start<text.Length){
                float full=speech.GetPreferredValues(text.Substring(start)).x;
                if(full<=limit)break;
                float goal=(full-inset)/Mathf.Ceil((full-inset)/(limit-inset));
                int split=-1;
                float best=float.MaxValue;
                for(int i=text.IndexOf(' ',start+1);i>=0;i=text.IndexOf(' ',i+1)){
                    float width=speech.GetPreferredValues(text.Substring(start,i-start)).x;
                    if(width>limit)break;
                    float error=Mathf.Abs(width-inset-goal);
                    if(error>best)break;
                    split=i;
                    best=error;
                }
                if(split<0)break;
                text=text.Substring(0,split)+"\n"+text.Substring(split+1);
                start=split+1;
            }
            return text;
        }
        public void SetFolded(bool state,bool animate)=>SetFolded(state,animate,true);
        internal void SetFolded(bool state,bool animate,bool sound){
            Folded=state;
            bool reduce=root&&root.reduceMotion;
            if(!animate || reduce)landing=1;
            if(animate&&!reduce){
                React(state?BagReaction.Close:BagReaction.Open,sound);
                return;
            }
            folded=state?1:0;
            FoldPose();
            if(leather!=null)ApplyPose(reduce);
        }
        void FoldPose(){
            previous=folded;star.gameObject.SetActive(folded<.3f);
            float shift=FoldTravel*style.motion.ease.Evaluate(folded);
            body.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,FoldTravel-shift);
            contentClip.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,FoldTravel-shift);
            body.gameObject.SetActive(shift<FoldTravel-.01f);contentClip.gameObject.SetActive(shift<FoldTravel-.01f);
            footer.anchoredPosition=new Vector2(240f,-638.4f+shift);
            // The centre of the stitched inset sits above the footer's leather edge.
            leather?.SetFold(shift);
            FoldOffset?.Invoke(shift);
        }
        public void React(BagReaction kind)=>React(kind,true);
        internal void React(BagReaction kind,bool sound){
            motionTime=0;
            var m=style.bag;
            strength=kind switch {BagReaction.Close=>-.82f,BagReaction.Open=>.98f,BagReaction.Attack=>m.lunge/6,
                BagReaction.Guard=>-m.guard/6,BagReaction.Death=>-1.5f,_=>-m.hurt/6};
            if(kind==BagReaction.Hurt||kind==BagReaction.Death)face.Hit();
            if(sound && root)root.Play(kind==BagReaction.Hurt?style.sounds.hit:style.sounds.jingle);
        }
        public void Animate(float dt,bool reduce){
            if(Arriving)AdvanceArrival(dt,reduce);
            time+=dt;motionTime+=dt;
            if(settleTime<1)settleTime=reduce?1:settleTime+dt;
            if(reflecting){
                if(settleTime>=.64f)EndReflection();
                else reflection.SetVector(Strike,new Vector4(settleTime,.64f,-1,0));
            }
            folded=Mathf.MoveTowards(folded,Folded?1:0,reduce?1:dt/style.bag.foldSeconds);
            if(!reduce && previous>0 && folded==0)landing=0;
            else if(landing<1)landing=reduce?1:Mathf.Min(1,landing+dt);
            if(previous!=folded)FoldPose();
            Perform(dt,reduce);mana.Tick(time,dt,reduce);
            if(battleSpeech>0 && !aside && !face.Speaking){
                battleSpeech-=dt;
                if(battleSpeech<=0)speechAnchor.gameObject.SetActive(false);
            }
            ApplyPose(reduce);
        }
        internal void ApplyPose(bool reduce){
            float spring=reduce?0:style.motion.swing.Evaluate(Mathf.Clamp01(motionTime/style.motion.recoil))*strength;
            var recoil=new Vector2(spring*7.2f,spring*2.4f);
            rig.anchoredPosition=rest+recoil;
            leather.Sample(time,recoil,reduce,motionTime,strength,settleTime,placementImpulse,face.aperture,landing,face.Pose);
            actionSlot.anchoredPosition=new Vector2(238.2f,-630f+leather.Fold-leather.HemOffset);
        }
        void Update(){
            if(!DrivenByTransition)Animate(Time.unscaledDeltaTime*Speed,root&&root.reduceMotion);
        }
    }
}

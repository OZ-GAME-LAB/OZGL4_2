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
        [SerializeField] BagInlay inlay;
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
        void OnEnable(){
            root=GetComponentInParent<UiRoot>();
            if(!Owner || !Owner.Run)return;
            if(Owner.Run.EndlessOutfit is { } outfit)WearEndless(outfit);
            else Wear(Owner.Run.Outfit);
        }
        void OnDisable(){
            DrivenByTransition=false;
            FinishArrival();
            landing=1;
            EndReflection();settleTime=1;
            motionTime=10;strength=0;time=0;
            if(rig)rig.anchoredPosition=rest;
            if(runGear)runGear.Unmount();
            leather?.Reset();
            ResetPerformance();
        }
        bool usesMana;
        public void Configure(bool closed,Rect bubble,string words,string button,string key,bool instant,bool showMana=false){
            usesMana=showMana;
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
        internal void GuideLine(string line){
            Say(line);
            battleSpeech=0;
        }
        public void Say(string line,bool instant=false){
            if(aside || Poked && !spoken)EndExpression();
            bool visible=!Stitched && !string.IsNullOrWhiteSpace(line);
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
            float limit=Direction?410f:topLeft.y>0?264f:352f;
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

        // 한 줄에 들어가는 문장은 그대로 둔다. 공백 하나만 바꿔 글자와 음성 인덱스를 유지한다.
        string WrapWords(string text,float limit,float inset){
            int start=0;
            while(start<text.Length){
                float full=speech.GetPreferredValues(text.Substring(start)).x-inset;
                float room=limit-inset;
                if(full<=room)break;
                int rows=Mathf.CeilToInt(full/room);
                float goal=full/rows;
                int split=-1;
                float best=float.MaxValue;
                for(int i=text.IndexOf(' ',start+1);i>=0;i=text.IndexOf(' ',i+1)){
                    float width=speech.GetPreferredValues(text.Substring(start,i-start)).x-inset;
                    if(width>room)break;
                    if(char.IsWhiteSpace(text[i-1]) || i+1>=text.Length || char.IsWhiteSpace(text[i+1]))continue;
                    float rest=full-width;
                    float cost=Mathf.Abs(width-goal);
                    // 문장 끝, 이어지는 절, 길이 균형 순. 다음 줄이 넘치거나 한두 글자만 남으면 피한다.
                    char end=text[i-1];
                    if(end is '.' or '?' or '!' or '…' or '。')cost-=room*.47f;
                    else if(end is ',' or '면' or '땐' or '에')cost-=room*.17f;
                    if(width<speech.fontSize*2.5f || rest<speech.fontSize*3)cost+=room;
                    if(rest>room*(rows-1) && speech.GetPreferredValues(text.Substring(i+1)).x-inset>room*(rows-1))
                        cost+=room*2;
                    if(cost>=best)continue;
                    split=i;
                    best=cost;
                }
                if(split<0)break;
                text=text.Substring(0,split)+"\n"+text.Substring(split+1);
                start=split+1;
            }
            return text;
        }
        internal void ShowMana(bool show){
            usesMana=show;
            bool visible=show && !Folded;
            mana.gameObject.SetActive(visible);
            if(inlay)inlay.gameObject.SetActive(!visible);
        }
        public void SetFolded(bool state,bool animate)=>SetFolded(state,animate,true);
        internal void SetFolded(bool state,bool animate,bool sound){
            sound &= animate && Folded!=state;
            if(sound && runGear && runGear.look!=null && runGear.Sound(state?BagAcoustics.Cue.Close:BagAcoustics.Cue.Open)){
                if(root)root.SuppressClick();
                sound=false;
            }
            if(sound && root && root.Sounds){
                // 가방 전용음이 없을 때만 기본 걸쇠와 기존 열기음을 같은 크기로 맞춘다.
                var clip=state ? root.Sounds.bagClasp : root.reduceMotion ? null : root.Sounds.jingle;
                if(clip){
                    root.PlayContact(clip,state?1.28f:.60f,.075f);
                    sound=false;
                }
            }
            Folded=state;
            ShowMana(usesMana);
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
            lastReaction=kind;
            motionTime=0;
            var m=style.bag;
            strength=kind switch {BagReaction.Close=>-.82f,BagReaction.Open=>.98f,BagReaction.Attack=>m.lunge/6,
                BagReaction.Guard=>-m.guard/6,BagReaction.Death=>-1.5f,_=>-m.hurt/6};
            if(kind==BagReaction.Hurt||kind==BagReaction.Death)face.Hit();
            if (!sound || !root) return;
            if (kind == BagReaction.Hurt) root.PlayBagHit(style.sounds.hit);
            else root.Play(style.sounds.jingle);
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
            Perform(dt,reduce);
            if(usesMana && !Folded)mana.Tick(time,dt,reduce);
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

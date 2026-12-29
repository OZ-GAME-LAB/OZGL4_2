using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameLab.UI
{
    public sealed partial class BagStoryView : MonoBehaviour
    {
        public UiPanel dialogue;
        public StoryBackdrop background;
        public RectTransform shade;
        public TMP_Text location,chapter,progress,speaker,caption,detail,advance,autoLabel,history;
        public Button tap,skip,automatic,log,hide,older,newer,returnButton;
        public Button[] choices;
        public TMP_Text[] replies;
        public GameObject controls,book;
        public TMP_InputField nameEntry;
        public TMP_Text signature;
        public RectMask2D inkMask;
        public RectTransform quill;
        RunSession session;
        UiRoot root;
        BagStory story;
        BagStory.Beat beat;
        TalkingBag Bag=>dialogue.bag;
        IEnumerator<BagStory.Beat> reader;
        Action done;
        int floor,pressed=-1,page;
        string plate;
        float age;
        bool auto,hidden,advanceQueued;
        readonly List<string> journal=new();
        internal bool Busy=>reader!=null;
        bool Choosing=>beat.options.Length!=0;

        void Awake()
        {
            Bag.Direction=this;
            if(strap)strap.belt=Glove("wrist");
            PrepareVoice();
            tap.onClick.AddListener(()=>InputStep(false));
            skip.onClick.AddListener(()=>InputStep(true));
            automatic.onClick.AddListener(()=>{auto=!auto;autoLabel.text=auto?"자동 중":"자동";});
            hide.onClick.AddListener(()=>Toggle(true));
            log.onClick.AddListener(()=>History(true));
            returnButton.onClick.AddListener(()=>History(false));
            older.onClick.AddListener(()=>{page-=6;RefreshLog();});
            newer.onClick.AddListener(()=>{page+=6;RefreshLog();});
            for(int i=0;i<choices.Length;i++){int index=i;choices[i].onClick.AddListener(()=>Answer(index));}
        }

        internal void Begin(RunSession owner,BagStory run,int number,Action complete)
        {
            ResetHuntInk();
            session=owner;root=owner.ui.root;floor=number;done=complete;
            reader=run.Chapter(number).GetEnumerator();
            if(run!=story)journal.Clear();
            story=run;
            auto=hidden=false;pressed=Time.frameCount;
            nameEntry.SetTextWithoutNotify("");
            nameEntry.gameObject.SetActive(false);
            root.OpenModal(gameObject,null);
            autoLabel.text="자동";
            book.SetActive(false);controls.SetActive(true);
            var (art,place,title,x,y,scale)=number switch{
                1=>("grove","숲길의 짐마차","수레바퀴 아래",137,232,1.39f),
                5=>("grove","숲길의 짐마차","내 이름을 부르던 밤",137,232,1.39f),
                10=>("pool","비에 잠긴 폐가",run.Hunt?"금방 갈게요":"돌 두드리는 소리",135,240,1.37f),
                6=>("camp","단풍나무 쉼터","내일 아침",144,242,1.39f),
                3=>("arch","무너진 돌문","지름길",172,237,1.435f),
                7 when !run.Hunt=>("gateFoot","돌다리 초입","등은 괜찮아?",160,226,1.52f),
                7=>("bridge","돌다리","여기만 펴 줄게",214,179,1.33f),
                8=>("bridge","돌다리 건너편",run.Hunt?"내가 대답했어?":"그냥 불러 봤어",214,179,1.33f),
                9=>("pool","비에 잠긴 폐가",run.Hunt?"나는 알지":"거긴 안 새",135,240,1.37f),
                11 when !run.Hunt=>("lampBridge","돌다리 갈림길","흰 천",120,236,1.41f),
                11=>("rainRoad","내려가는 길","한 걸음",153,244,1.36f),
                12=>("cart","판자로 덧댄 돌다리",run.Hunt?"유품만 도착":"지나간 사람들",158,254,1.36f),
                13=>("arch","관측소로 가는 길",run.Hunt?"네 손?":"관측소 돌문",172,237,1.435f),
                14=>("arch","관측소 아래 숲길",run.Hunt?"쉿":"어깨끈",172,237,1.435f),
                15 when !run.Hunt=>("lastLight","별의 관측소",run.Ending,173,193,1.58f),
                15 when run.Hunt=>("huntArena","별의 관측소","두 손 다 비워야지",188,216,1.51f),
                _=>("stars",number==-7?"돌다리":"별의 관측소",number<0?"대답 없는 소매":run.Ending,151,242,1.43f)};
            changing=changed=false;
            plate=art;shot=null;
            askedAgain=drawn=false;
            location.text=$"제{Math.Abs(number)}층   /   {owner.map.Data.FloorCount}층    ·    {place}";
            chapter.text=number==15 && story.Final=="bread"?"두 번의 신호":title;
            var slot=dialogue.bagSlot;
            slot.gameObject.SetActive(true);
            slot.pivot=Vector2.up;slot.anchorMin=slot.anchorMax=Vector2.up;
            slot.anchoredPosition=new Vector2(x,-y)*1.2f;
            slot.localScale=Vector3.one*scale;
            UiWidget.Place(shade,new Rect(x*1.2f-32,y*1.2f+scale*320,480*scale+64,98));
            home=slot.anchoredPosition;homeScale=scale;
            Bag.Owner=owner.ui;
            Bag.Wear(owner.Outfit);
            Bag.Configure(true,new Rect(487,98,302,74),"","","",true);
            Bag.mana.Display(owner.player.CurrentMp,owner.player.MaxMp);
            Bag.ask.interactable=Bag.fold.interactable=false;
            Next(false);
        }

        void History(bool show)
        {
            auto=false;autoLabel.text="자동";
            book.SetActive(show);
            if(show){if(pen)pen.Stop();keyGrip=false;grip=0;if(touch)touch.gameObject.SetActive(false);}
            if(!show)return;
            page=(journal.Count-1)/6*6;
            RefreshLog();
        }
        void RefreshLog()
        {
            history.text=string.Join("\n\n",journal.GetRange(page,Math.Min(6,journal.Count-page)));
            older.interactable=page>0;newer.interactable=page+6<journal.Count;
        }
        void Toggle(bool clean)
        {
            hidden=clean;
            if(clean){if(pen)pen.Stop();keyGrip=false;grip=0;if(touch)touch.gameObject.SetActive(false);}
            controls.SetActive(!clean);
            Bag.speechAnchor.gameObject.SetActive(!clean && !Bag.Stitched && hesitation<=0 && beat.art==null && beat.who=="가방");
        }
        // 자막을 끝까지 본 뒤의 한 번은 동작이 끝나면 받는다. 대사가 바뀌면 지운다.
        // 원화가 처음 올라오는 프레임이 길어져도 동작과 손을 떼는 시간을 건너뛰지 않는다.
#if UNITY_EDITOR
        internal bool RecordByFrame { get; set; }
#endif
        float PageDelta
        {
            get
            {
#if UNITY_EDITOR
                // 녹화에서만 카메라와 조작을 녹음 프레임에 맞춘다. 재생 중의 입력 시간은 유지한다.
                if(RecordByFrame && Time.captureDeltaTime>0)return Time.captureDeltaTime;
#endif
                return story!=null && !story.Hunt?Mathf.Min(Time.unscaledDeltaTime,.08333334f):Time.unscaledDeltaTime;
            }
        }

        bool PlayingAction=>VowPause || !root.reduceMotion && (
            shotTime<StoryHands.Lock(shot) || spokenTime<GestureLength ||
            shot=="goldWake" && beat.who=="가방" && spokenTime<1.86f ||
            beat.gesture==BagStory.Gesture.LiftStitch && spokenTime<2.08f ||
            beat.gesture==BagStory.Gesture.SetStitch && spokenTime<3.18f ||
            Fitting && spokenTime<1.85f ||
            beat.gesture==BagStory.Gesture.OfferSleeve && spokenTime<1.92f ||
            beat.gesture==BagStory.Gesture.Buckle && spokenTime<2.26f || WaitingInSilence && spokenTime<(story.Gripped?4.18f:3.46f) || beat.gesture==BagStory.Gesture.Pay && spokenTime<(story.Hunt?.8f:1.78f) ||
            beat.gesture==BagStory.Gesture.Coin && spokenTime<1.61f ||
            beat.gesture==BagStory.Gesture.Tug && spokenTime<(shot=="last"?1.79f:1.34f) ||
            shot=="predLights" && beat.gesture==BagStory.Gesture.HandClose && spokenTime<1f ||
            shot=="predGap" && beat.gesture==BagStory.Gesture.LastTap && spokenTime<1.19f ||
            story.Hunt && beat.art==null && (beat.gesture==BagStory.Gesture.DrawSword && spokenTime<1.52f ||
                beat.gesture==BagStory.Gesture.Brake && spokenTime<1.13f ||
                beat.gesture==BagStory.Gesture.Uncurl && spokenTime<.93f));

        void InputStep(bool fast)
        {
            if(!Busy || book.activeSelf || pressed==Time.frameCount)return;
            pressed=Time.frameCount;
            if(hidden){Toggle(false);return;}
            if(changing){
                if(!fast)return;
                EndChange();
            }
            if(writing && (!fast || Choosing)){if(pen)pen.Stop();FinishLine(fast);return;}
            if(!fast && Waiting){touch.Flash();return;}
            if(!fast && !Choosing && PlayingAction){
                advanceQueued=true;
                return;
            }
            if(!fast && !root.reduceMotion && (shot=="feast" && shotTime<(HoldingBite?1.57f:2.58f) || shot=="reach" && shotTime<.69f))return;
            if(!Choosing)Next(fast);
        }
        void Answer(int index)
        {
            if(!Busy || writing || hidden || contact>0 || book.activeSelf || pressed==Time.frameCount || index>=beat.options.Length || !choices[index].IsInteractable())return;
            pressed=Time.frameCount;
            story.Answer=index;
            journal.Add("<color=#A9E3D4>나</color>    "+beat.options[index]);
            if(!Foley("Choose",.59f))root.PlayButton();
            Next(false);
        }

        void Next(bool fast)
        {
            if(shot=="goldWake")FadeWakeControls(0);
            if(pen)pen.Stop();
            if(nameEntry.gameObject.activeSelf){
                story.Sign(nameEntry.text);
                nameEntry.gameObject.SetActive(false);
            }
            advanceQueued=false;
            ResetInteraction();
            do{
                if(!reader.MoveNext()){
                    story.Finish(floor);
                    reader.Dispose();reader=null;
                    EndVow();
                    var finish=done;done=null;
                    root.CloseModal();
                    finish?.Invoke();
                    return;
                }
                beat=reader.Current;
                if(!string.IsNullOrEmpty(beat.text))journal.Add(string.IsNullOrEmpty(beat.who)?beat.text:"<color=#EAC691>"+beat.who+"</color>    "+beat.text);
                if(beat.change){
                    changing=!fast && !root.reduceMotion && !story.MouthSewn;
                    if(!changing)session.DressBag();
                }
            }while(fast && !Choosing && !beat.change);

            if(beat.register && !fast){
                auto=false;
                autoLabel.text="자동";
                nameEntry.gameObject.SetActive(true);
            }
            bool cut=beat.art!=null,bubble=!cut && beat.who=="가방";
            if(fast)drawn=false;
            FrameShot(cut);
            bool bite=beat.art=="feast" || beat.change && story.Dress.StartsWith("hunger");
            string plateKey=VowCut.Plate(shot)??(HoldingBite?"lastLight":story.Hunt?HuntShot.EntrancePlate(shot,shotTime,story.Gripped,root.reduceMotion):StoryHands.Plate(shot));
            background.Show(plateKey,cut,Choosing,shot=="predPin"?BagStory.Cue.None:beat.cue,root.reduceMotion);
            hesitation=!bubble?0:changing?ChangeLength:!fast && !root.reduceMotion?beat.hesitation:0;
            Bag.Say(bubble && hesitation<=0?beat.text:"",fast || root.reduceMotion);
            if(hesitation>0)Bag.face.Look(new Vector2(.79f,.58f),hesitation);
            if(!cut){
                if(beat.change && !changing || beat.gesture==BagStory.Gesture.Tug){
                    Bag.React(bite?BagReaction.Hurt:BagReaction.Open);
                    Bag.face.Look(new Vector2(.46f,.78f),1.1f);
                }else if(beat.who=="나")Bag.face.Look(new Vector2(.64f,.09f),.65f);
                else if(beat.cue==BagStory.Cue.Echo)Bag.face.Hit();
            }
            // 신뢰는 앞선 행동으로 기억하고 화면에는 숫자를 표시하지 않는다.
            progress.enabled=false;
            speaker.text=bubble?"":beat.who;
            caption.text=bubble?"":beat.text;
            UiWidget.Place(speaker.rectTransform,Choosing?new Rect(925,445,875,58):new Rect(185,829,1550,60));
            UiWidget.Place(caption.rectTransform,shot=="goldWake" && beat.who=="" && !root.reduceMotion?new Rect(180,482,1560,116):
                shot=="predNib"?new Rect(98,853,759,127):Choosing?new Rect(925,506,875,110):
                beat.action==BagStory.Interaction.Book?new Rect(913,826,922,174):new Rect(180,891,1560,116));
            detail.text=beat.detail??"";
            UiWidget.Place(detail.rectTransform,Choosing?new Rect(846,583,987,71):new Rect(120,850,1680,120));
            detail.color=beat.confirm?new Color32(255,168,136,255):new Color32(255,231,191,255);
            advance.enabled=false;
            for(int i=0;i<choices.Length;i++){
                bool show=i<beat.options.Length;
                choices[i].gameObject.SetActive(false);
                if(!show)continue;
                UiWidget.Place((RectTransform)choices[i].transform,new Rect(ReplyLeft,962-100*(beat.options.Length-i),795,84));
                replies[i].text=beat.options[i];
            }
            if(EventSystem.current)EventSystem.current.SetSelectedGameObject(null);
            if(shot=="letterInk")PrepareCard();
            StartLine(fast);
            if(QuietCut)advance.enabled=false;
            if(story.Hunt)StartHuntLine();
        }

        void Update()
        {
            if(!Busy || root.IsBlocked || pressed==Time.frameCount)return;
            if(root.reduceMotion)background.StopEffect();
            if(beat.register && nameEntry.isFocused)return;
            if(shot=="bothEnds" && beat.closing){
                if(book.activeSelf)return;
                controls.SetActive(false);
                if(shotTime>=StoryHands.AfterCrust){
                    controls.SetActive(true);
                    Next(false);
                }
                return;
            }
            var k=Keyboard.current;
            if(book.activeSelf){
                if(k!=null && (k.escapeKey.wasPressedThisFrame || k.lKey.wasPressedThisFrame))History(false);
                return;
            }
            if(k!=null){
                if(k.escapeKey.wasPressedThisFrame || k.hKey.wasPressedThisFrame){Toggle(!hidden);return;}
                if(k.lKey.wasPressedThisFrame && !hidden){History(true);return;}
                if(k.sKey.wasPressedThisFrame){InputStep(true);return;}
                if(Choosing && !writing && !hidden && !nameEntry.gameObject.activeSelf){
                    int choice=k.digit1Key.wasPressedThisFrame||k.numpad1Key.wasPressedThisFrame?0:
                        k.digit2Key.wasPressedThisFrame||k.numpad2Key.wasPressedThisFrame?1:
                        k.digit3Key.wasPressedThisFrame||k.numpad3Key.wasPressedThisFrame?2:-1;
                    if(choice>=0 && choice<beat.options.Length && choice<choices.Length &&
                       choices[choice].isActiveAndEnabled && choices[choice].IsInteractable()){
                        Answer(choice);
                        return;
                    }
                }
                if(k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame){
                    if(!hidden && !writing && (Waiting || SignalChoice))TouchKey();
                    else InputStep(false);
                    return;
                }
            }
            if(QuietCut){
                if(!VowPause && !hidden)Next(false);
                return;
            }
            if(advanceQueued && !hidden && !PlayingAction){
                InputStep(false);
                return;
            }
            TickInteraction();
            if(!hidden && !writing && !Choosing && !Waiting){
                age+=PageDelta;
                advance.alpha=root.reduceMotion?1:.69f+.31f*Mathf.Sin(age*4);
                if(auto && !beat.register && age>Mathf.Clamp(.94f+(beat.text.Length+detail.text.Length)*.033f,1.33f,3.4f))InputStep(false);
            }
        }
    }
}

using UnityEngine;
#if UNITY_EDITOR
using PlayerPrefs = OZGL4.Save.EditorGamePrefs;
#endif
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace GameLab.UI
{
    [DisallowMultipleComponent]
    public sealed class UiRoot : MonoBehaviour
    {
        public UiStyle style;
        public RectTransform screens, popupLayer, tooltipLayer, dragLayer, transitions;
        public CanvasGroup transition;
        public Image inputBlocker;
        [SerializeField] UiPanel loading;
        UiPanel loadingView;
        public AudioSource voice;
        [SerializeField] AudioSource buttonVoice;
        // 전체 동작을 멈추는 검수 도구용 플래그. 사용자 설정은 해당 전환에서만 적용한다.
        public bool reduceMotion, muted;
        internal int TransitionPercent { get; private set; } = 100;
        internal int BattlePercent { get; private set; } = 100;
        internal bool ScreenShake { get; private set; } = true;
        internal bool SkipTransition => reduceMotion || TransitionPercent == MotionSettings.Skip;
        internal float TransitionRate => SkipTransition ? 1f : TransitionPercent * .01f;
        internal float AttackSpeed => BattlePercent * .01f;
        public float volume=1;
        public bool IsBlocked => inputBlocker && inputBlocker.gameObject.activeSelf;
        public bool HasModal => stack.Count!=0;
        public bool Dragging => dragCancel!=null;
        internal Transform NavigationScope => IsBlocked || Dragging || targetingCancel != null ? null :
            HasModal ? stack.Peek().root.transform : screens;
        public bool CapturesGameInput => IsBlocked || HasModal || Dragging || targetingCancel!=null;
        readonly Stack<(GameObject root,GameObject focus,CanvasGroup group,bool enabled,Action back)> stack=new();
        readonly Dictionary<AudioClip,float> cooldowns=new();
        Action dragCancel,targetingCancel;
        float lastSound=-1;
        internal float VoiceLevel { get; private set; }
        float buttonLevel, mixedVolume = -1;
        internal UISoundProfile Sounds => style ? style.sounds : null;
        Coroutine fade;
        internal InventorySoundSet.Feedback Feedback { get; private set; }

        const string CostPreference="GameLab.UI.Battle.ManaCost";
        const string LegacyMotion="GameLab.UI.ReduceMotion";
        const string TransitionPreference="GameLab.UI.TransitionPercent";
        const string BattlePreference="GameLab.Battle.AnimationSpeedPercent";
        const string ShakePreference="GameLab.UI.ScreenShake";
        const string TipStylePreference="GameLab.UI.ItemTipStyle";
        const string PointerTipPreference="GameLab.UI.TooltipAtPointer";
        const string TipPreference="GameLab.UI.Battle.ItemTips";
        const string VolumePreference="GameLab.UI.VolumePercent";
        const string MutePreference="GameLab.UI.Muted";
        (bool muted, float volume) savedSound;
        internal void RestoreSound() => (muted, volume) = savedSound;

        internal bool ShowManaCosts {get;private set;}
        internal bool BattleItemTips {get;private set;}
        internal bool TooltipAtPointer { get; set; }
        bool savedPointer;
        internal ItemTipStyle ItemStyle {get;set;} = ItemTipStyle.C;
        ItemTipStyle savedItemStyle = ItemTipStyle.C;
        internal void CommitOptions(bool costs, bool tips, bool shake, int transitionPercent, int battlePercent, bool remember)
        {
            transitionPercent=MotionSettings.Valid(MotionSettings.Transitions,transitionPercent);
            battlePercent=MotionSettings.Valid(MotionSettings.Combat,battlePercent);
            if(ShowManaCosts==costs && BattleItemTips==tips && ScreenShake==shake &&
                TransitionPercent==transitionPercent && BattlePercent==battlePercent &&
                (!remember || savedSound == (muted, volume) && savedItemStyle==ItemStyle && savedPointer==TooltipAtPointer)) return;
            ShowManaCosts=costs;
            BattleItemTips=tips;
            ScreenShake=shake;
            TransitionPercent=transitionPercent;
            BattlePercent=battlePercent;
            if(!remember) return;
            PlayerPrefs.SetInt(CostPreference,costs?1:0);
            PlayerPrefs.SetInt(TipPreference,tips?1:0);
            PlayerPrefs.SetInt(TipStylePreference,(int)ItemStyle);
            savedItemStyle=ItemStyle;
            PlayerPrefs.SetInt(PointerTipPreference,TooltipAtPointer?1:0);
            savedPointer=TooltipAtPointer;
            PlayerPrefs.SetInt(ShakePreference,shake?1:0);
            PlayerPrefs.SetInt(TransitionPreference,transitionPercent);
            PlayerPrefs.SetInt(BattlePreference,battlePercent);
            PlayerPrefs.SetInt(VolumePreference,Mathf.Clamp(Mathf.RoundToInt(volume * 100), 0, 100));
            PlayerPrefs.SetInt(MutePreference,muted?1:0);
            PlayerPrefs.Save();
            savedSound = (muted, volume);
        }

        void Awake()
        {
            volume = Mathf.Clamp(PlayerPrefs.GetInt(VolumePreference, Mathf.RoundToInt(volume * 100)), 0, 100) * .01f;
            muted = PlayerPrefs.GetInt(MutePreference, muted ? 1 : 0) == 1;
            savedSound = (muted, volume);
            bool legacy=PlayerPrefs.GetInt(LegacyMotion,0)==1;
            TransitionPercent=MotionSettings.Valid(MotionSettings.Transitions,
                PlayerPrefs.GetInt(TransitionPreference,legacy ? MotionSettings.Skip : 100));
            BattlePercent=MotionSettings.Valid(MotionSettings.Combat,PlayerPrefs.GetInt(BattlePreference,100));
            ScreenShake=PlayerPrefs.GetInt(ShakePreference,legacy ? 0 : 1)!=0;
            ShowManaCosts=PlayerPrefs.GetInt(CostPreference,0)==1;
            BattleItemTips=PlayerPrefs.GetInt(TipPreference,1)==1;
            savedPointer=TooltipAtPointer=PlayerPrefs.GetInt(PointerTipPreference,0)==1;
            int choice=PlayerPrefs.GetInt(TipStylePreference,(int)ItemTipStyle.C);
            savedItemStyle=ItemStyle=choice is >=0 and <=3 ? (ItemTipStyle)choice : ItemTipStyle.C;
            var sounds=Resources.Load<InventorySoundSet>(InventorySoundSet.ResourcePath);
            if(sounds)Feedback=sounds.feedback;
            VoiceLevel=voice ? voice.volume : 1;
            buttonLevel=buttonVoice ? buttonVoice.volume : 1;
            MixVolume();
        }

        // 같은 입력으로 전용 효과음이 난 경우 공용 클릭 생략
        int clickFrame=-1,contactFrame=-1,dismissFrame=-1;

        // 사용 중인 두 채널에서 음량을 한 번만 적용해 이미 시작한 소리도 설정을 따른다.
        void MixVolume()
        {
            float level=muted ? 0 : Mathf.Clamp01(volume);
            if(mixedVolume==level)return;
            mixedVolume=level;
            if(voice)voice.volume=VoiceLevel*level;
            if(buttonVoice)buttonVoice.volume=buttonLevel*level;
            if(level>0)return;
            if(voice)voice.Stop();
            if(buttonVoice)buttonVoice.Stop();
        }
        internal void DismissSound()=>dismissFrame=Time.frameCount;
        internal void SuppressClick()=>contactFrame=Time.frameCount;
        internal void PlayBagHit(AudioClip hit) => Play(hit, voice, .56f);
        internal void FocusSound()
        {
            if(clickFrame!=Time.frameCount && contactFrame!=Time.frameCount && dismissFrame!=Time.frameCount)
                Play(Sounds?.focus,buttonVoice,.36f);
        }
        public void PlayButton(AudioClip custom=null)
        {
            if(custom){SuppressClick();Play(custom,buttonVoice);}
            else clickFrame=Time.frameCount;
        }
        void LateUpdate()
        {
            MixVolume();
            if(contactFrame==Time.frameCount || !Sounds)return;
            if(dismissFrame==Time.frameCount && Sounds.dismiss)
                Play(Sounds.dismiss,buttonVoice,.83f);
            else if(clickFrame==Time.frameCount)
                Play(Feedback.button ? Feedback.button : Sounds.ButtonClick,buttonVoice,.88f);
        }
        internal bool PlayContact(AudioClip clip,float gain=1f,float interval=0f)
        {
            if(!clip)return false;
            SuppressClick();
            float now=Time.unscaledTime;
            if(interval>0 && cooldowns.TryGetValue(clip,out var until) && until>now)return false;
            if(!PlayAccent(clip,gain))return false;
            if(interval>0)cooldowns[clip]=now+interval;
            return true;
        }
        internal bool PlayAccent(AudioClip clip,float gain)
        {
            if(!clip || !voice || muted || !style || !style.sounds || volume<=0 || style.sounds.volume<=0)return false;
            MixVolume();
            voice.PlayOneShot(clip,style.sounds.volume*gain);
            return true;
        }
        public void Play(AudioClip clip)
        {
            if(clip && Feedback.choose && style && style.sounds && clip==style.sounds.select)
                clip=Feedback.choose;
            Play(clip,voice);
        }
        void Play(AudioClip clip,AudioSource channel,float gain=1f)
        {
            if (!clip || !channel || muted || volume<=0 || !Sounds || Sounds.volume<=0) return;
            float now=Time.unscaledTime;
            if(now-lastSound<.045f || cooldowns.TryGetValue(clip,out var until) && until>now)return;
            lastSound=now;
            cooldowns[clip]=now+style.sounds.cooldown;
            MixVolume();
            channel.PlayOneShot(clip,Sounds.volume*gain);
        }
        public void SetDrag(Action cancel) => dragCancel=cancel;
        public void SetTarget(Action cancel) => targetingCancel=cancel;
        public void OpenModal(GameObject panel, GameObject first) => OpenModal(panel, first, null);

        // 편집 중인 창의 Esc와 뒤로 가기 통일
        internal void OpenModal(GameObject panel, GameObject first, Action back)
        {
            if (!panel || IsBlocked) return;
            foreach(var item in stack)if(item.root==panel)return;
            var es=EventSystem.current;
            var group=stack.Count==0?screens.GetComponent<CanvasGroup>():stack.Peek().root.GetComponent<CanvasGroup>();
            stack.Push((panel,es?es.currentSelectedGameObject:null,group,group&&group.interactable,back));
            if(group)group.interactable=false;
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
            if(es)es.SetSelectedGameObject(first);
        }
        public void CloseModal()
        {
            if(stack.Count==0)return;
            var prev=stack.Pop();
            if(prev.root)prev.root.SetActive(false);
            if(prev.group)prev.group.interactable=prev.enabled;
            if(EventSystem.current)EventSystem.current.SetSelectedGameObject(prev.focus && prev.focus.activeInHierarchy?prev.focus:null);
        }
        internal void DismissModal()
        {
            if(!HasModal)return;
            CloseModal();
            DismissSound();
        }
        public bool Cancel()
        {
            if(IsBlocked)return true;
            if(HasModal){
                var back=stack.Peek().back;
                if(back!=null)back();
                else DismissModal();
                return true;
            }
            if(Dragging){var reset=dragCancel;dragCancel=null;reset();return true;}
            if(targetingCancel!=null){var reset=targetingCancel;targetingCancel=null;reset();return true;}
            return false;
        }
        // 다음 화면의 프리팹을 읽는 동안 달샘을 띄운다. 전환 생략은 즉시 출발한다.
        internal void PrepareAdventure(bool story, Action enter)
        {
            if (IsBlocked) return;
            if (!loading || !transition || !inputBlocker || !isActiveAndEnabled || SkipTransition)
            {
                enter();
                return;
            }
            fade = StartCoroutine(Passage(story, enter));
        }

        IEnumerator Passage(bool story, Action enter)
        {
            var next = Resources.LoadAsync<GameObject>(story ? "GameLab/Story/StoryStage" : "GameLab/JourneyHud");
            var panel = loadingView = Instantiate(loading, transitions, false);
            var page = (RectTransform)panel.transform;
            page.anchorMin = page.anchorMax = page.pivot = Vector2.one * .5f;
            page.anchoredPosition = Vector2.zero;
            foreach (var widget in panel.widgets)
                widget.anchor.gameObject.SetActive(widget.key is "room_journey_0" or "panel_j-loading_0");

            // 관리 씬 예시의 고정 진행률과 나침반이 한 장에 들어 있다. 위쪽 나침반만 사용한다.
            var caption = panel.Find("panel_j-loading_0");
            caption.graphic.type = Image.Type.Filled;
            caption.graphic.fillMethod = Image.FillMethod.Vertical;
            caption.graphic.fillOrigin = (int)Image.OriginVertical.Top;
            caption.graphic.fillAmount = .4f;
            for (int i = 2; i < caption.texts.Length; i++) caption.texts[i].gameObject.SetActive(false);

            inputBlocker.gameObject.SetActive(true);
            for (float t = 0; t < 1.1f || !next.isDone; t += Mathf.Min(.08f, Time.unscaledDeltaTime) * TransitionRate)
            {
                transition.alpha = Mathf.SmoothStep(0, 1, t / .2f);
                yield return null;
            }

            // 캐릭터 확정과 첫 대화는 입력 잠금이 풀려야 열린다. 화면 교체 중에는 삽화를 유지한다.
            loadingView = null;
            Release();
            try { enter(); }
            finally
            {
                if (isActiveAndEnabled && !IsBlocked)
                {
                    loadingView = panel;
                    ShowTransition(true);
                }
                else if (panel) Destroy(panel.gameObject);
            }
        }

        public void ShowTransition() => ShowTransition(false);
        internal void ShowTransition(bool timed)
        {
            if(!isActiveAndEnabled || !transition || !inputBlocker)return;
            if(fade!=null)StopCoroutine(fade);
            if(reduceMotion || timed && SkipTransition){Release();return;}
            fade=StartCoroutine(Fade(timed ? TransitionRate : 1f));
        }
        IEnumerator Fade(float rate){
            inputBlocker.gameObject.SetActive(true);
            var duration=Mathf.Max(.01f,style.motion.enter / rate);
            // 지도를 처음 그리는 데 걸린 시간이 로딩 화면의 페이드를 건너뛰지 않게 한다.
            float stepLimit = loadingView ? .04f : duration;
            for(float t=0;t<duration;t+=Mathf.Min(stepLimit,Time.unscaledDeltaTime)){
                transition.alpha=1-style.motion.ease.Evaluate(t/duration);
                yield return null;
            }
            Release();
        }
        void Release(){
            if(loadingView){
                loadingView.gameObject.SetActive(false);
                Destroy(loadingView.gameObject);
                loadingView = null;
            }
            if(transition)transition.alpha=0;
            if(inputBlocker)inputBlocker.gameObject.SetActive(false);
            fade=null;
        }

        public void ResetView() => ResetForPanel(false);

        internal void ResetForPanel(bool keepSound){
            while(HasModal)CloseModal();
            SetDrag(null);SetTarget(null);
            if(!keepSound && voice)voice.Stop();
            if(fade!=null)StopCoroutine(fade);
            Release();
        }
        void OnDisable(){
            ResetView();
            if(buttonVoice)buttonVoice.Stop();
        }
    }
}

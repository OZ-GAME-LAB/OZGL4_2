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
        public AudioSource voice;
        [SerializeField] AudioSource buttonVoice;
        public bool reduceMotion, muted;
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
        Coroutine fade;
        internal InventorySoundSet.Feedback Feedback { get; private set; }

        const string CostPreference="GameLab.UI.Battle.ManaCost";
        const string MotionPreference="GameLab.UI.ReduceMotion";
        const string TipPreference="GameLab.UI.Battle.ItemTips";
        const string VolumePreference="GameLab.UI.VolumePercent";
        const string MutePreference="GameLab.UI.Muted";
        (bool muted, float volume) savedSound;
        internal void RestoreSound() => (muted, volume) = savedSound;

        internal bool ShowManaCosts {get;private set;}
        internal bool BattleItemTips {get;private set;}
        internal void CommitOptions(bool costs, bool tips, bool reduce, bool remember)
        {
            if(ShowManaCosts==costs && BattleItemTips==tips && reduceMotion==reduce &&
                (!remember || savedSound == (muted, volume))) return;
            ShowManaCosts=costs;
            BattleItemTips=tips;
            reduceMotion=reduce;
            if(!remember) return;
            PlayerPrefs.SetInt(CostPreference,costs?1:0);
            PlayerPrefs.SetInt(TipPreference,tips?1:0);
            PlayerPrefs.SetInt(MotionPreference,reduce?1:0);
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
            reduceMotion=PlayerPrefs.GetInt(MotionPreference,reduceMotion?1:0)==1;
            ShowManaCosts=PlayerPrefs.GetInt(CostPreference,0)==1;
            BattleItemTips=PlayerPrefs.GetInt(TipPreference,1)==1;
            var sounds=Resources.Load<InventorySoundSet>(InventorySoundSet.ResourcePath);
            if(sounds)Feedback=sounds.feedback;
        }

        // 같은 입력으로 전용 효과음이 난 경우 공용 클릭 생략
        int clickFrame=-1,contactFrame=-1;
        public void PlayButton(AudioClip custom=null)
        {
            if(custom)Play(custom,buttonVoice);
            else clickFrame=Time.frameCount;
        }
        void LateUpdate()
        {
            if(clickFrame==Time.frameCount && clickFrame!=contactFrame && style && style.sounds)
                Play(Feedback.button ? Feedback.button : style.sounds.ButtonClick,buttonVoice);
        }
        internal bool PlayContact(AudioClip clip)
        {
            if(!PlayAccent(clip,1f))return false;
            contactFrame=Time.frameCount;
            return true;
        }
        internal bool PlayAccent(AudioClip clip,float gain)
        {
            if(!clip || !voice || muted || !style || !style.sounds || volume<=0 || style.sounds.volume<=0)return false;
            voice.PlayOneShot(clip,style.sounds.volume*Mathf.Clamp01(volume)*gain);
            return true;
        }
        public void Play(AudioClip clip)
        {
            if(clip && Feedback.choose && style && style.sounds && clip==style.sounds.select)
                clip=Feedback.choose;
            Play(clip,voice);
        }
        void Play(AudioClip clip,AudioSource channel)
        {
            if (!clip || !channel || muted || !style || !style.sounds) return;
            float now=Time.unscaledTime;
            if(now-lastSound<.045f || cooldowns.TryGetValue(clip,out var until) && until>now)return;
            lastSound=now;
            cooldowns[clip]=now+style.sounds.cooldown;
            channel.PlayOneShot(clip,style.sounds.volume*Mathf.Clamp01(volume));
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
        public bool Cancel()
        {
            if(IsBlocked)return true;
            if(HasModal){
                var back=stack.Peek().back;
                if(back!=null)back();
                else CloseModal();
                return true;
            }
            if(Dragging){var reset=dragCancel;dragCancel=null;reset();return true;}
            if(targetingCancel!=null){var reset=targetingCancel;targetingCancel=null;reset();return true;}
            return false;
        }
        public void ShowTransition()
        {
            if(!isActiveAndEnabled || !transition || !inputBlocker)return;
            if(fade!=null)StopCoroutine(fade);
            if(reduceMotion){Release();return;}
            fade=StartCoroutine(Fade());
        }
        IEnumerator Fade(){
            inputBlocker.gameObject.SetActive(true);
            var duration=Mathf.Max(.01f,style.motion.enter);
            for(float t=0;t<duration;t+=Time.unscaledDeltaTime){
                transition.alpha=1-style.motion.ease.Evaluate(t/duration);
                yield return null;
            }
            Release();
        }
        void Release(){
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

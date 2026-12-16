using UnityEngine;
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
        readonly Stack<(GameObject root,GameObject focus,CanvasGroup group,bool enabled)> stack=new();
        readonly Dictionary<AudioClip,float> cooldowns=new();
        Action dragCancel,targetingCancel;
        float lastSound=-1;
        Coroutine fade;
        // A screen change stops its own effects while the button that opened it finishes.
        public void PlayButton(AudioClip clip) => Play(clip,buttonVoice);
        public void Play(AudioClip clip) => Play(clip,voice);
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
        public void OpenModal(GameObject panel, GameObject first)
        {
            if (!panel || IsBlocked) return;
            foreach(var item in stack)if(item.root==panel)return;
            var es=EventSystem.current;
            var group=stack.Count==0?screens.GetComponent<CanvasGroup>():stack.Peek().root.GetComponent<CanvasGroup>();
            stack.Push((panel,es?es.currentSelectedGameObject:null,group,group&&group.interactable));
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
            if(HasModal){CloseModal();return true;}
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
        public void ResetView(){
            while(HasModal)CloseModal();
            SetDrag(null);SetTarget(null);
            if(voice)voice.Stop();
            if(fade!=null)StopCoroutine(fade);
            Release();
        }
        void OnDisable(){
            ResetView();
            if(buttonVoice)buttonVoice.Stop();
        }
    }
}

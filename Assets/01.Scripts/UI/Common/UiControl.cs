using UnityEngine;
using TMPro;
using UnityEngine.UI;
using UnityEngine.EventSystems;
namespace GameLab.UI
{
    [RequireComponent(typeof(Button))]
    public sealed class UiControl : MonoBehaviour,IPointerEnterHandler,IPointerExitHandler,IPointerDownHandler,IPointerUpHandler,ISelectHandler,IDeselectHandler
    {
        public Button button;
        public RectTransform visual;
        public Image frame;
        public TMP_Text label, shortcut;
        public AudioClip ClickSound { get; set; }
        public string command;
        public UiStyle style;
        public bool selected;
        public Color normal=Color.white;
        bool hovered,focused,pressed;
        internal System.Func<bool> CanPress;
        float scale=1;
        UiRoot root;
        ButtonFinish finish;
        TMP_Text[] captions;
        public event System.Action<UiControl> Clicked,Pointed;
        void Awake(){
            root=GetComponentInParent<UiRoot>();
            TryGetComponent(out finish);
            button.onClick.AddListener(Click);
            captions=GetComponentsInChildren<TMP_Text>(true);
        }
        void Click(){
            if((root && root.IsBlocked) || CanPress?.Invoke()==false)return;
            if(root)root.PlayButton(ClickSound);
            Clicked?.Invoke(this);
        }
        public void OnPointerEnter(PointerEventData d){hovered=true;Refresh();Pointed?.Invoke(this);}
        public void OnPointerExit(PointerEventData d){hovered=pressed=false;Refresh();}
        public void OnPointerDown(PointerEventData d){
            if(d.button!=PointerEventData.InputButton.Left)return;
            if(CanPress?.Invoke()==false){d.eligibleForClick=false;return;}
            pressed=true;
            Refresh();
        }
        public void OnPointerUp(PointerEventData d){pressed=false;Refresh();}
        public void OnSelect(BaseEventData d){focused=d is not PointerEventData;Refresh();}
        public void OnDeselect(BaseEventData d){focused=pressed=false;Refresh();}
        void OnEnable(){root=GetComponentInParent<UiRoot>();Refresh();}
        void OnDisable(){
            pressed=hovered=focused=false;scale=1;
            SetScale(Vector3.one);
            if(frame && frame.sprite && button && button.transition==Selectable.Transition.None)frame.canvasRenderer.SetColor(Color.white);
        }
        public void Refresh(){
            if(!button||!visual||!style)return;
            bool active=button.IsInteractable();
            if(finish)finish.UpdateAvailability(active);
            if(!active)pressed=false;
            bool highlight=active&&(hovered||focused||selected);
            // The bag has a transparent hit overlay. Its Selectable owns the alpha and tint.
            if(frame && frame.sprite && button.transition==Selectable.Transition.None && Application.isPlaying && isActiveAndEnabled){
                bool light=highlight && !pressed;
                frame.CrossFadeColor(light?new Color(1.27f,1.19f,1.09f):Color.white,
                    !active || root&&root.reduceMotion?0:pressed?.055f:.14f,true,true);
            }
            scale=!active||root&&root.reduceMotion?1:pressed?style.feedback.pressScale:highlight?style.feedback.focusScale:1;
            if(frame)frame.color=normal*(!active?new Color(.62f,.58f,.58f,.85f):pressed?new Color(.78f,.7f,.61f):Color.white);
            if(label)label.color=highlight?Color.white:style.theme.text;
            if(Application.isPlaying && isActiveAndEnabled){StopAllCoroutines();StartCoroutine(Tween());}
        }
        void SetScale(Vector3 value){
            if(visual)visual.localScale=value;
            // A text-only tab has an empty art slot. Keep its hit area stationary.
            if(captions==null)return;
            bool textOnly=!frame || !frame.enabled || !frame.sprite;
            foreach(var t in captions)
                if(t && t.transform.parent==transform && t.transform!=visual)
                    t.rectTransform.localScale=textOnly?value:Vector3.one;
        }
        System.Collections.IEnumerator Tween(){
            Vector3 from=visual.localScale;
            float sec=pressed?.065f:Mathf.Clamp(style.motion.hover,.115f,.165f);
            for(float t=0;t<sec;t+=Time.unscaledDeltaTime){
                if(Mathf.Approximately(from.x,scale)||root&&root.reduceMotion)break;
                SetScale(Vector3.LerpUnclamped(from,Vector3.one*scale,style.motion.ease.Evaluate(t/sec)));yield return null;
            }
            SetScale(Vector3.one*scale);
        }
    }
}

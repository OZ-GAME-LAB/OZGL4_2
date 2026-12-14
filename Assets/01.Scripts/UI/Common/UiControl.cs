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
        public string command;
        public UiStyle style;
        public bool selected;
        public Color normal=Color.white;
        bool hovered,focused,pressed;
        float scale=1;
        UiRoot root;
        public event System.Action<UiControl> Clicked,Pointed;
        void Awake(){root=GetComponentInParent<UiRoot>();button.onClick.AddListener(Click);}
        void Click(){
            if(root&&root.IsBlocked)return;
            if(root)root.Play(style.sounds.select);
            Clicked?.Invoke(this);
        }
        public void OnPointerEnter(PointerEventData d){hovered=true;Refresh();Pointed?.Invoke(this);}
        public void OnPointerExit(PointerEventData d){hovered=pressed=false;Refresh();}
        public void OnPointerDown(PointerEventData d){if(d.button==PointerEventData.InputButton.Left)pressed=true;Refresh();}
        public void OnPointerUp(PointerEventData d){pressed=false;Refresh();}
        public void OnSelect(BaseEventData d){focused=true;Refresh();}
        public void OnDeselect(BaseEventData d){focused=pressed=false;Refresh();}
        void OnEnable(){root=GetComponentInParent<UiRoot>();Refresh();}
        void OnDisable(){pressed=hovered=focused=false;scale=1;if(visual)visual.localScale=Vector3.one;}
        public void Refresh(){
            if(!button||!visual||!style)return;
            bool active=button.IsInteractable();
            bool highlight=active&&(hovered||focused||selected);
            scale=!active||root&&root.reduceMotion?1:pressed?style.feedback.pressScale:highlight?style.feedback.focusScale:1;
            if(frame)frame.color=normal*(!active?new Color(.62f,.58f,.58f,.85f):pressed?new Color(.78f,.7f,.61f):Color.white);
            if(label)label.color=highlight?Color.white:style.theme.text;
        if(Application.isPlaying && isActiveAndEnabled){StopAllCoroutines();StartCoroutine(Tween());}
        }
        System.Collections.IEnumerator Tween(){
            Vector3 from=visual.localScale;
            float sec=Mathf.Max(.01f,style.motion.hover);
            for(float t=0;t<sec;t+=Time.unscaledDeltaTime){
                if(Mathf.Approximately(from.x,scale)||root&&root.reduceMotion)break;
                visual.localScale=Vector3.LerpUnclamped(from,Vector3.one*scale,style.motion.ease.Evaluate(t/sec));yield return null;
            }
            visual.localScale=Vector3.one*scale;
        }
    }
}

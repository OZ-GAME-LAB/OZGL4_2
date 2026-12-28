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
        internal bool Highlighted => hovered || focused;
        internal bool Pressed => pressed;
        internal System.Func<bool> CanPress;
        UiRoot root;
        ButtonFinish finish;
        ButtonMotion motion;
        public event System.Action<UiControl> Clicked,Pointed;
        void Awake(){
            root=GetComponentInParent<UiRoot>();
            TryGetComponent(out finish);
            button.onClick.AddListener(Click);
            // The title has its own lettering, side rules and sweep.
            if(!TryGetComponent<SilkLight>(out _))
                motion=new ButtonMotion(this,button,frame,visual,root);
        }
        void Click(){
            if((root && root.IsBlocked) || !button.IsInteractable() || CanPress?.Invoke()==false)return;
            motion?.Confirm();
            if(root)root.PlayButton(ClickSound);
            Clicked?.Invoke(this);
        }
        public void OnPointerEnter(PointerEventData d){hovered=true;Refresh();Pointed?.Invoke(this);}
        public void OnPointerExit(PointerEventData d){
            if(pressed && d.pointerPress==gameObject)d.eligibleForClick=false;
            hovered=pressed=false;Refresh();
        }
        public void OnPointerDown(PointerEventData d){
            if(d.button!=PointerEventData.InputButton.Left)return;
            if(!button.IsInteractable() || root && root.IsBlocked || CanPress?.Invoke()==false){d.eligibleForClick=false;return;}
            motion?.PressAt(d);
            pressed=true;
            Refresh();
        }
        public void OnPointerUp(PointerEventData d){
            if(d.button!=PointerEventData.InputButton.Left)return;
            pressed=false;Refresh();
        }
        public void OnSelect(BaseEventData d){focused=d is not PointerEventData;Refresh();}
        public void OnDeselect(BaseEventData d){focused=pressed=false;Refresh();}
        void OnEnable(){root=GetComponentInParent<UiRoot>();Refresh();}
        void OnDisable(){
            pressed=hovered=focused=false;
            motion?.Clear();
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
            bool waiting=finish && finish.Waiting;
            if(frame)frame.color=waiting?ButtonFinish.WaitingFrame:normal*(!active?new Color(.62f,.58f,.58f,.85f):pressed?new Color(.78f,.7f,.61f):Color.white);
            if(label)label.color=waiting?ButtonFinish.WaitingInk:highlight?Color.white:style.theme.text;
            if(Application.isPlaying && isActiveAndEnabled)motion?.Set(active&&(hovered||focused),pressed);
        }
    }
}

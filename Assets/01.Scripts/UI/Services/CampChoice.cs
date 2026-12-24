using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace GameLab.UI
{
    public sealed class CampChoice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        public Image field, upper, lower, seal;
        [UnityEngine.Serialization.FormerlySerializedAs("light")] public Image emblemGlow;
        public RectTransform cursor;
        public CompassRim compass;
        public Color accent, shade;
        public Button button;

        bool hover, focus, held;
        UiRoot root;
        float emphasis;
        Vector2 markHome, iconHome;
        Color ruleStart, fieldStart;

        void Awake()
        {
            iconHome=seal.rectTransform.anchoredPosition;
            markHome=cursor.anchoredPosition;
            ruleStart=upper.color;
            fieldStart=field.color;
        }
        void OnEnable()
        {
            root=GetComponentInParent<UiRoot>();
            Draw(0);
        }
        void OnDisable()
        {
            hover=focus=held=false;
            emphasis=0;
            if(cursor)Draw(0);
        }

        public void OnPointerEnter(PointerEventData e)=>hover=true;
        public void OnPointerExit(PointerEventData e)=>hover=held=false;
        public void OnPointerDown(PointerEventData e)=>held=e.button==PointerEventData.InputButton.Left;
        public void OnPointerUp(PointerEventData e)=>held=false;
        public void OnSelect(BaseEventData e)=>focus=e is not PointerEventData;
        public void OnDeselect(BaseEventData e)=>focus=false;

        void Update()
        {
            bool active=(hover || focus) && button.IsInteractable() && (!root || !root.CapturesGameInput);
            float target=active?(held?.42f:1):0;
            if(emphasis==target)return;
            emphasis=root && root.reduceMotion?target:Mathf.MoveTowards(emphasis,target,Time.unscaledDeltaTime*(held?14:6));
            Draw(Mathf.SmoothStep(0,1,emphasis));
        }
        void Draw(float amount)
        {
            upper.color=lower.color=Color.Lerp(ruleStart,accent,amount);
            field.color=Color.Lerp(fieldStart,shade,amount);
            emblemGlow.color=new Color(accent.r,accent.g,accent.b,.25f+.48f*amount);
            if(root && root.reduceMotion)amount=0;
            compass.rectTransform.localRotation=Quaternion.Euler(0,0,-7*amount);
            seal.rectTransform.anchoredPosition=iconHome+Vector2.up*(4*amount);
            seal.rectTransform.localScale=Vector3.one*(1+.065f*amount);
            cursor.anchoredPosition=markHome+Vector2.right*(6*amount);
        }
    }
}

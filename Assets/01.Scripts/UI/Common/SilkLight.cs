using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 마우스와 키보드가 같은 강조 효과를 사용. 입력 영역은 고정
    [RequireComponent(typeof(Button))]
    public sealed class SilkLight : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        ISelectHandler, IDeselectHandler, IPointerDownHandler, IPointerUpHandler
    {
        public CanvasGroup halo;
        public RectTransform rule;
        public TMP_Text label;
        public float extension=.18f;
        public TitleRelief shine;
        Button button;
        UiRoot root;
        float signal, scan;
        Color baseInk;
        bool over, focus, down;
        Vector2 origin;

        void Awake()
        {
            button = GetComponent<Button>();
            root = GetComponentInParent<UiRoot>();
            if (label) { baseInk = label.color; origin = label.rectTransform.anchoredPosition; }
        }
        public void OnPointerEnter(PointerEventData e) => over=true;
        public void OnPointerExit(PointerEventData e) => over=down=false;
        public void OnPointerDown(PointerEventData e) => down=e.button==PointerEventData.InputButton.Left;
        public void OnPointerUp(PointerEventData e) => down=false;
        public void OnSelect(BaseEventData e) => focus=e is not PointerEventData;
        public void OnDeselect(BaseEventData e) => focus=down=false;
        void OnDisable()
        {
            focus=over=down=false;
            signal=scan=0;
            Apply();
        }
        void LateUpdate()
        {
            bool hot=(focus||over) && button.IsInteractable();
            float target=hot?(down?.35f:1f):0f;
            bool calm=root && root.reduceMotion;
            if (shine) {
                if (!hot || calm) scan=0;
                else scan=Mathf.Min(1,scan+Time.unscaledDeltaTime*1.2f);
                shine.Tick(scan);
            }
            if (signal==target) return;
            signal=calm?target:Mathf.MoveTowards(signal,target,Time.unscaledDeltaTime*(down?15:4.7f));
            Apply();
        }
        void Apply()
        {
            float t=Mathf.SmoothStep(0,1,signal);
            if(halo)halo.alpha=t;
            if(rule)rule.localScale=new Vector3(1+t*extension,1,1);
            if(label){
                label.color=Color.Lerp(baseInk,new Color(1,.9f,.68f),t);
                label.rectTransform.anchoredPosition=origin+Vector2.up*(root && root.reduceMotion?0:2.7f*t);
            }
        }
    }
}

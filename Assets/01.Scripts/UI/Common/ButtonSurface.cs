using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameLab.UI
{
    // Standalone buttons draw their frame on the input rectangle itself. Move only its vertices.
    [RequireComponent(typeof(Button)),DisallowMultipleComponent]
    public sealed class ButtonSurface : BaseMeshEffect,IPointerEnterHandler,IPointerExitHandler,
        IPointerDownHandler,IPointerUpHandler,ISelectHandler,IDeselectHandler
    {
        public Graphic caption;
        Button button;
        UiRoot root;
        bool over,down,focus;
        ButtonMotion motion;
        bool fit;

        public static void Fit(Image frame)
        {
            if(!frame || frame.type!=Image.Type.Sliced || !frame.overrideSprite)return;
            float height=frame.rectTransform.rect.height;
            var sprite=frame.overrideSprite;
            if(height<=0 || sprite.border==Vector4.zero)return;
            float multiplier=sprite.rect.height/(Mathf.Max(.001f,frame.pixelsPerUnit)*height);
            if(Mathf.Abs(frame.pixelsPerUnitMultiplier-multiplier)>.001f)
                frame.pixelsPerUnitMultiplier=multiplier;
        }

        protected override void Awake()
        {
            base.Awake();
            if(!Application.isPlaying)return;
            button=GetComponent<Button>();
            fit=TryGetComponent<ButtonFinish>(out _);
            root=GetComponentInParent<UiRoot>();
            motion=new ButtonMotion(this,button,GetComponent<Image>(),caption?caption.rectTransform:null,root);
            button.onClick.AddListener(motion.Confirm);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if(fit)Fit(button.image);
        }
        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            if(fit && button && isActiveAndEnabled)Fit(button.image);
        }
        protected override void OnDisable()
        {
            over=down=focus=false;
            motion?.Clear();
            base.OnDisable();
        }
        public void OnPointerEnter(PointerEventData e){over=true;Change();}
        public void OnPointerExit(PointerEventData e){
            if(down && e.pointerPress==gameObject)e.eligibleForClick=false;
            over=down=false;Change();
        }
        public void OnPointerDown(PointerEventData e){
            if(e.button!=PointerEventData.InputButton.Left)return;
            if(!button.IsInteractable() || root && root.IsBlocked){e.eligibleForClick=false;return;}
            motion?.PressAt(e);
            down=true;Change();
        }
        public void OnPointerUp(PointerEventData e){
            if(e.button!=PointerEventData.InputButton.Left)return;
            down=false;Change();
        }
        public void OnSelect(BaseEventData e){focus=e is not PointerEventData;Change();}
        public void OnDeselect(BaseEventData e){focus=down=false;Change();}
        void Change()=>motion?.Set(over||focus,down);

        public override void ModifyMesh(VertexHelper vh)
        {
            if(!IsActive() || motion==null || !button || !button.IsInteractable())return;
            Vector2 scale=motion.Scale;
            if(scale==Vector2.one && motion.Lift==0)return;
            var center=graphic.rectTransform.rect.center;
            var vertex=new UIVertex();
            for(int i=0;i<vh.currentVertCount;i++){
                vh.PopulateUIVertex(ref vertex,i);
                vertex.position=center+Vector2.Scale((Vector2)vertex.position-center,scale)+Vector2.up*motion.Lift;
                vh.SetUIVertex(vertex,i);
            }
        }
    }
}

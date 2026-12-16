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
        float depth;
        Coroutine transition;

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

        protected override void OnEnable()
        {
            base.OnEnable();
            button=GetComponent<Button>();
            root=GetComponentInParent<UiRoot>();
            if(Application.isPlaying)Fit(button.image);
        }
        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            if(Application.isPlaying && button && isActiveAndEnabled)Fit(button.image);
        }
        protected override void OnDisable()
        {
            if(transition!=null)StopCoroutine(transition);
            transition=null;depth=0;over=down=focus=false;
            if(caption)caption.rectTransform.localScale=Vector3.one;
            base.OnDisable();
        }
        public void OnPointerEnter(PointerEventData e){over=true;Change();}
        public void OnPointerExit(PointerEventData e){over=down=false;Change();}
        public void OnPointerDown(PointerEventData e){if(e.button==PointerEventData.InputButton.Left){down=true;Change();}}
        public void OnPointerUp(PointerEventData e){down=false;Change();}
        public void OnSelect(BaseEventData e){focus=e is not PointerEventData;Change();}
        public void OnDeselect(BaseEventData e){focus=down=false;Change();}
        void Change()
        {
            if(!isActiveAndEnabled)return;
            if(transition!=null)StopCoroutine(transition);
            float to=!button.IsInteractable() || root && root.reduceMotion?0:down?-1:over||focus?1:0;
            transition=StartCoroutine(Move(to));
        }
        System.Collections.IEnumerator Move(float to)
        {
            float from=depth,duration=to<0?.065f:.14f;
            for(float t=0;t<1;t+=Time.unscaledDeltaTime/duration){
                if(!button.IsInteractable() || root && root.reduceMotion){to=0;break;}
                depth=Mathf.SmoothStep(from,to,t);
                Redraw();
                yield return null;
            }
            depth=to;Redraw();
        }
        void Redraw()
        {
            if(graphic)graphic.SetVerticesDirty();
            if(caption)caption.rectTransform.localScale=Vector3.one*(1+depth*.025f);
        }
        public override void ModifyMesh(VertexHelper vh)
        {
            if(!IsActive() || !button || !button.IsInteractable() || depth==0 || root && root.reduceMotion)return;
            var center=(Vector3)graphic.rectTransform.rect.center;
            var vertex=new UIVertex();
            for(int i=0;i<vh.currentVertCount;i++){
                vh.PopulateUIVertex(ref vertex,i);
                vertex.position=center+(vertex.position-center)*(1+depth*.013f)+Vector3.up*(depth*.95f);
                vh.SetUIVertex(vertex,i);
            }
        }
    }
}

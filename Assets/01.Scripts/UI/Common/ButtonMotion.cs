using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameLab.UI
{
    // Hit rectangles stay fixed. UiControl moves a child, ButtonSurface moves only mesh vertices.
    internal sealed class ButtonMotion
    {
        readonly MonoBehaviour owner;
        readonly Button button;
        readonly Image face;
        readonly RectTransform moving;
        readonly ButtonSurface surface;
        readonly UiRoot root;
        ButtonGlint glint;
        Coroutine running;
        Sprite lastArt;
        bool hot, down, decorated, primary, danger, reduced;
        float fromHot, fromDown, hover, press, changed, entered, hit;
        float fired = float.NegativeInfinity;
        float restY;
        float lastY;
        public Vector2 Scale { get; private set; } = Vector2.one;
        public float Lift { get; private set; }

        internal ButtonMotion(MonoBehaviour owner, Button button, Image face, RectTransform moving, UiRoot root)
        {
            this.owner=owner;
            this.button=button;
            this.face=face;
            this.moving=moving;
            this.root=root;
            surface=owner as ButtonSurface;
        }

        internal void PressAt(PointerEventData e)
        {
            var area=(RectTransform)button.transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area,e.position,e.pressEventCamera,out var p);
            hit=Mathf.InverseLerp(area.rect.xMin,area.rect.xMax,p.x)-.5f;
        }

        internal void Set(bool highlight, bool held)
        {
            if(!owner.isActiveAndEnabled)return;
            if(!button.IsInteractable()){ Clear();return; }
            if(hot==highlight && down==held)return;
            fromHot=hover;fromDown=press;
            changed=Time.unscaledTime;
            if(highlight && !hot)entered=changed;
            if(!highlight || held)fired=float.NegativeInfinity;
            hot=highlight;down=held;
            Start();
        }

        internal void Confirm()
        {
            if(!owner.isActiveAndEnabled || !button.IsInteractable() || root && root.IsBlocked)return;
            fired=Time.unscaledTime;
            if(!hot)hit=0;
            Start();
        }

        void Start()
        {
            if(running==null)running=owner.StartCoroutine(Animate());
        }

        internal void Clear()
        {
            if(running!=null)owner.StopCoroutine(running);
            running=null;
            hot=down=false;
            hover=press=0;
            fired=float.NegativeInfinity;
            Move(Vector2.one,0);
            if(glint)glint.gameObject.SetActive(false);
        }

        // Same normalized cubic and quartic easing as the FEEL preview, independent of the optional package.
        static float Out(float x,bool quartic=false)
        {
            float a=1-Mathf.Clamp01(x);
            return 1-a*a*a*(quartic?a:1);
        }
        static float Smooth(float t)=>t<.5f?4*t*t*t:1-4*(1-t)*(1-t)*(1-t);
        IEnumerator Animate()
        {
            // Coalesce up and onClick in one frame. A cancelled release never plays the accent.
            yield return null;
            bool settled=false;
            float sampled=changed,release=fired;
            while(owner && button && button.IsInteractable()){
                bool quiet=root && root.reduceMotion;
                var art=face && face.enabled?face.overrideSprite:null;
                if(settled && sampled==changed && release==fired && reduced==quiet && art==lastArt){
                    if(!hot && !down)break;
                    yield return null;
                    continue;
                }
                if(art!=lastArt){
                    lastArt=art;
                    string name=art?art.name:string.Empty;
                    primary=name.StartsWith("Kit2action.");
                    danger=name.StartsWith("Kit2danger.");
                    decorated=primary || danger || name.StartsWith("Kit2secondary.") || name.StartsWith("Kit2gate.");
                }
                sampled=changed;release=fired;reduced=quiet;
                float now=Time.unscaledTime;
                float age=now-changed;
                float a=hot?Out(age/.15f):Smooth(Mathf.Clamp01(age/.164f));
                hover=Mathf.Lerp(fromHot,hot?1:0,quiet?1:a);
                press=Mathf.Lerp(fromDown,down?1:0,quiet?1:Out(age/(down?.068f:.128f),!down));
                float bounce=Mathf.Clamp01((now-fired)/.214f)*Mathf.PI;
                float kick=hot && !down?Mathf.Sin(bounce)*Mathf.Sin(1.31f*bounce):0;
                var size=((RectTransform)button.transform).rect.size;
                bool small=size.y<66;
                float amp=small?.68f:1;
                float light=hover*(1-press);
                float x=Mathf.Min(3/Mathf.Max(1,size.x),.009f)*(light-press+.22f*kick);
                float y=amp*(.012f*light-.031f*press+.009f*kick);
                Move(quiet?Vector2.one:new Vector2(1+x,1+y),quiet?0:amp*(1.7f*light-1.8f*press+.82f*kick));
                float scan=Mathf.Clamp01((now-entered)/(small?.312f:.438f));
                float burst=Mathf.Clamp01((now-fired)/.305f);
                if(decorated && !quiet && (light>.001f || burst<1)){
                    if(!glint)glint=ButtonGlint.Create(face.rectTransform);
                    glint.Paint(primary,danger,light,hot && !down?Mathf.Lerp(scan,Smooth(scan),.44f):1,burst,hit,
                        surface?Scale:Vector2.one,surface?Lift:0);
                }else if(glint && glint.gameObject.activeSelf)glint.gameObject.SetActive(false);
                settled=quiet || age>=.164f && (!hot || scan>=1) && burst>=1;
                yield return null;
            }
            running=null;
            if(!button || !button.IsInteractable())Clear();
        }

        void Move(Vector2 scale,float lift)
        {
            if(Scale==scale && Lift==lift)return;
            bool wasLifted=Lift!=0;
            Scale=scale;Lift=lift;
            if(surface && face)face.SetVerticesDirty();
            if(!moving)return;
            moving.localScale=new Vector3(scale.x,scale.y,1);
            // Keep the layout's resting position. A stretched RectTransform can round a write,
            // so compare against the value Unity actually kept before accepting a new layout.
            var p=moving.anchoredPosition;
            if(!wasLifted || !Mathf.Approximately(p.y,lastY))restY=p.y;
            p.y=restY+lift;
            moving.anchoredPosition=p;
            lastY=moving.anchoredPosition.y;
        }
    }
}

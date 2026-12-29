using UnityEngine;

namespace GameLab.UI
{
    // Animate panel pieces, leaving the fixed header, HUD and pointer feedback in place.
    public sealed class UiEntrance : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Part
        {
            public CanvasGroup group;
            public Vector2 from;
            [Min(0)] public float delay;
            [Min(.01f)] public float duration;
            [Range(.8f,1.05f)] public float scale=1;
            [System.NonSerialized] public Vector2 rest;
            [System.NonSerialized] public Vector3 size;
            [System.NonSerialized] public RectTransform rect;
        }

        public Part[] parts;
        public AnimationCurve ease;
        UiRoot root;
        float clock,end;
        public bool Running {get;private set;}

        float rate;
        public void Play(UiRoot owner) => Play(owner, 1f);

        internal void Play(UiRoot owner, float speed)
        {
            Finish();
            rate=speed;
            if(owner.reduceMotion)return;
            root=owner;
            clock=end=0;
            foreach(var p in parts){
                p.rect=(RectTransform)p.group.transform;
                p.rest=p.rect.anchoredPosition;
                p.size=p.rect.localScale;
                end=Mathf.Max(end,p.delay+p.duration);
            }
            Running=true;
            Sample(0);
        }

        public void Sample(float time)
        {
            if(!Running)return;
            foreach(var p in parts){
                float t=Mathf.Clamp01((time-p.delay)/p.duration);
                float a=ease.Evaluate(t);
                p.group.alpha=Mathf.SmoothStep(0,1,t*1.35f);
                p.group.blocksRaycasts=t>=.45f;
                p.rect.anchoredPosition=p.rest+p.from*(1-a);
                p.rect.localScale=p.size*Mathf.LerpUnclamped(p.scale,1,a);
            }
        }

        void Update()
        {
            if(!Running)return;
            clock+=Mathf.Min(Time.unscaledDeltaTime,.1f)*rate;
            if(clock>=end || root.reduceMotion)Finish();
            else Sample(clock);
        }

        public void Finish()
        {
            if(!Running)return;
            Running=false;
            foreach(var p in parts){
                p.group.alpha=1;
                p.group.blocksRaycasts=true;
                p.rect.anchoredPosition=p.rest;
                p.rect.localScale=p.size;
            }
        }
        void OnDisable()=>Finish();
    }
}

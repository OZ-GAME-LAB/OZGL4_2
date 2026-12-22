using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    public sealed class MerchantPortrait : MonoBehaviour
    {
        public RectTransform figure, painting;
        public Graphic glow, glint;
        public Graphic[] embers;
        public CanvasGroup welcome, details;
        float previous, target, pose, age, time;
        bool still;

        internal void ResetPose(bool reduceMotion)
        {
            previous=target=pose=time=0;
            age=1;
            still=reduceMotion;
            DrawPose();
            Breathe();
        }

        internal void ShowOffer(bool hasItem)
        {
            float next=hasItem?1:0;
            if(target==next)return;
            previous=pose;
            target=next;
            age=still?1:0;
            if(still)pose=target;
            DrawPose();
        }

        void Update()
        {
            if(still)return;
            if(age<1)
            {
                age=Mathf.Min(1,age+Time.unscaledDeltaTime/.42f);
                pose=Mathf.Lerp(previous,target,1-Mathf.Pow(1-age,3));
                DrawPose();
            }
            time+=Time.unscaledDeltaTime;
            Breathe();
        }

        void DrawPose()
        {
            figure.localScale=Vector3.one*Mathf.Lerp(1,.51f,pose);
            welcome.alpha=1-Mathf.SmoothStep(0,1,pose/.39f);
            details.alpha=Mathf.SmoothStep(0,1,(pose-.48f)/.52f);
            ((RectTransform)details.transform).anchoredPosition=Vector2.down*(9*(1-details.alpha));
            ((RectTransform)welcome.transform).anchoredPosition=Vector2.down*(8*(1-welcome.alpha));
        }

        void Breathe()
        {
            float phase=time*(Mathf.PI/3.2f);
            float lift=Mathf.Sin(phase);
            painting.anchoredPosition=Vector2.up*lift*1.3f;
            painting.localRotation=Quaternion.Euler(0,0,.17f*lift);
            float lit=.5f+.5f*Mathf.Cos(2*phase);
            glow.rectTransform.localScale=Vector3.one*(.82f+.34f*lit);
            glow.canvasRenderer.SetAlpha(.52f+.48f*lit);
            glint.canvasRenderer.SetAlpha(.19f+.8f*lit*lit);
            glint.rectTransform.localRotation=Quaternion.Euler(0,0,36*lift);
            for(int i=0;i<embers.Length;i++)
            {
                float t=Mathf.Repeat(time/4.2f+.378f*i,1);
                var spark=embers[i];
                spark.canvasRenderer.SetAlpha(Mathf.Sin(Mathf.PI*t)*(1-t)*1.35f);
                spark.rectTransform.anchoredPosition=new Vector2(8*Mathf.Sin(i*32+t*5)+i*4-12,t*77);
            }
        }
    }
}

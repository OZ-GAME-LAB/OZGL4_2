using UnityEngine;
using UnityEngine.UI;
using TMPro;
namespace GameLab.UI
{
    public sealed class UiFeedback : MonoBehaviour
    {
        public CanvasGroup group;
        public RectTransform streak,halo;
        public Image streakImage,haloImage;
        public TMP_Text amount;
        public UiStyle style;
        Vector2 from,to;
        float t=1;
        bool minimal;
        public void Stop(){t=1;group.alpha=0;amount.text="";}
        public void Play(Vector2 origin,Vector2 destination,Color tint,bool reduced,string value=""){
            transform.SetAsLastSibling();
            from=origin;to=destination;t=0;minimal=reduced;
            streakImage.color=tint;haloImage.color=tint;amount.text=value;
            group.alpha=0;streak.anchoredPosition=origin;halo.anchoredPosition=destination;
        }
        public void Tick(float delta){
            if(t>=1)return;
            t=Mathf.Min(1,t+delta/(minimal?.35f:.8f));
            var p=style.motion.ease.Evaluate(Mathf.Min(1,1.55f*t));
            group.alpha=Mathf.SmoothStep(0,1,t*6)*Mathf.SmoothStep(0,1,(1-t)*2.2f);
            streak.anchoredPosition=minimal?to:Vector2.Lerp(from,to,p)+Vector2.up*(Mathf.Sin(Mathf.PI*p)*26);
            streak.localRotation=Quaternion.Euler(0,0,minimal?0:90*p);
            float k=minimal?1:Mathf.Sin(Mathf.PI*t);
            halo.localScale=Vector3.one*(.62f+k*.46f);
            amount.rectTransform.anchoredPosition=to+Vector2.up*(minimal?0:33.6f*t);
        }
        void OnDisable()=>Stop();
    }
}

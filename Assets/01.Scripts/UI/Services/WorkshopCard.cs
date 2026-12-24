using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // Shared material and type layout. The live bag stays at the same anchor in both screens.
    public sealed class WorkshopCard : MonoBehaviour
    {
        public Image portrait;
        public TMP_Text category,title,caption,note,current,next,before,after,arrow;
        public Image[] marks;
        public Image[] rules;
        int lit;
        float age;

        internal void FinishActions(UiWidget back,UiWidget submit)
        {
            submit.anchor.gameObject.SetActive(false);
            var pos=back.anchor.anchoredPosition;
            var panel=(RectTransform)transform;
            back.anchor.anchoredPosition=new Vector2(panel.anchoredPosition.x,pos.y);
            if(back.control.TryGetComponent<ButtonFinish>(out var finish))
                finish.Present(new UiWidgetState{skin="action"});
        }

        public void Progress(int value,int total,bool instant)
        {
            age=instant || value<=lit?1:0;
            lit=value;
            for(int i=0;i<marks.Length;i++){
                var mark=marks[i];
                mark.gameObject.SetActive(i<total);
                mark.rectTransform.anchoredPosition=new Vector2(736.8f+(i-(total-1)*.5f)*42f,-249.6f);
                mark.color=i<value?Color.white:new Color(.63f,.56f,.50f,.82f);
                mark.rectTransform.localScale=Vector3.one;
            }
            foreach(var rule in rules)rule.enabled=total>0;
            enabled=age<1;
        }

        void Update()=>Advance(Time.unscaledDeltaTime);

        public void Advance(float dt)
        {
            if(!enabled)return;
            age=Mathf.Min(1,age+dt/.36f);
            if(lit>0 && lit<=marks.Length){
                var mark=marks[lit-1];
                float t=Mathf.Sin(Mathf.PI*age);
                mark.rectTransform.localScale=Vector3.one*(1+.12f*t);
                mark.color=Color.Lerp(Color.white,new Color(1.35f,1.22f,1),t);
            }
            if(age>=1)enabled=false;
        }
    }
}

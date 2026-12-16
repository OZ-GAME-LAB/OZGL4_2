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

        // Both the bag (nested in the desk) and the two full-screen pages use this frame.
        static readonly Rect Page=new Rect(732f,186f,1080f,720f);
        internal const float ActionY=602.4f,ActionHeight=74.4f;
        internal static void PlacePage(RectTransform page,RectTransform desk=null)
        {
            var rect=Page;
            if(desk){
                var corner=desk.anchoredPosition+new Vector2(desk.rect.xMin,desk.rect.yMax);
                rect.position-=new Vector2(corner.x,-corner.y);
            }
            UiWidget.Place(page,rect);
        }

        public void PlaceActions(UiWidget cancel,UiWidget accept)
        {
            transform.SetAsLastSibling();
            PlacePage((RectTransform)transform);
            Place(cancel,112.8f);
            Place(accept,552f);

            void Place(UiWidget button,float left)
            {
                UiWidget.Place(button.anchor,new Rect(Page.x+left,Page.y+ActionY-ActionHeight*.5f,415.2f,ActionHeight));
                UiWidget.Place(button.control.visual,new Rect(0,0,415.2f,ActionHeight));
                UiWidget.Place(button.texts[0].rectTransform,new Rect(14.4f,0,386.4f,ActionHeight));
                button.anchor.SetAsLastSibling();
            }
        }

        internal void FinishActions(UiWidget back,UiWidget submit)
        {
            submit.anchor.gameObject.SetActive(false);
            var pos=back.anchor.anchoredPosition;
            back.anchor.anchoredPosition=new Vector2(Page.center.x,pos.y);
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

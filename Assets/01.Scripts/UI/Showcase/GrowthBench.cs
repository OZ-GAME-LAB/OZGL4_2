using TMPro;
using UnityEngine;

namespace GameLab.UI
{
    // Only the live growth view uses the workshop. Practice keeps its own controls.
    public sealed class GrowthBench : MonoBehaviour
    {
        public RectTransform page;
        public Sprite room;
        public TMP_Text before,after,hint;
        public StitchLine thread,progress;
        public void Present(UiPanel panel,TalkingBag bag,BagInventory model,bool minimal)
        {
            var grid=bag.grid;
            int total=model.SelectionTarget, count=model.ExpansionSelection.Count;
            int remaining=total-count;
            page.gameObject.SetActive(true);
            page.SetAsLastSibling();
            panel.Find("room_journey_0").graphic.sprite=room;
            before.text=model.OpenCount+"칸";
            after.text=(model.OpenCount+total)+"칸";
            hint.text=count==0?$"가방 가장자리의 + 표시를 눌러 {total}칸을 고르세요.":
                remaining>0?remaining+"칸 더 고르면 가방을 넓힐 수 있어요.":$"선택한 자리에 수납칸 {total}개가 생겨요.";
            var rt=thread.rectTransform;
            if(rt.parent!=grid.content){
                rt.SetParent(grid.content,false);
                rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;
                rt.anchoredPosition=rt.sizeDelta=Vector2.zero;
            }
            rt.SetAsLastSibling();
            thread.gameObject.SetActive(true);
            thread.Display(grid,model,minimal);
            progress.Display(null,model,minimal);
            bag.SetAction($"{count} / {total}칸 선택","");
            bag.action.button.interactable=false;
            bag.action.Refresh();
            bag.action.label.alpha=1;
            Place(1,"growth:clear","다시 고르기",count>0,914.4f);
            Place(0,"action",total+"칸 확장",remaining==0,1262.4f);
            void Place(int index,string command,string text,bool active,float left){
                var w=panel.Find("control_j-btn_"+index);
                UiWidget.Place(w.anchor,new Rect(left,789.6f,324f,74.4f));
                UiWidget.Place(w.control.visual,new Rect(0,0,324f,74.4f));
                UiWidget.Place(w.texts[0].rectTransform,new Rect(9.6f,0,304.8f,74.4f));
                w.texts[0].fontSize=22.8f;
                w.control.command=command;w.texts[0].text=text;
                w.control.button.interactable=active;
                w.control.Refresh();
                w.texts[0].alpha=active?1:.62f;
                w.anchor.SetAsLastSibling();
            }
        }
        public void Close(){
            page.gameObject.SetActive(false);
            thread.gameObject.SetActive(false);
            thread.rectTransform.SetParent(page,false);
        }
    }
}

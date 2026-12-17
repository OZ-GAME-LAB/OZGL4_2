using TMPro;
using UnityEngine.UI;
using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class InventoryDesk
    {
        string DefaultNote=>Show.PracticeTools?SampleHint:
            Expanding?"선택한 칸을 다시 누르면 해제됩니다.":"장비와 보석을 옮겨 연계 효과를 확인하세요.";

        internal void RefreshTools()
        {
            if(!bound || Sorting)return;
            Page(page);
            Refresh();
            Note(DefaultNote);
        }

        public Sprite bagLedger,bagEmblem;
        [SerializeField] GameObject shortcuts;
        bool layoutReady,ledgerVisible;

        void SetDeskLayout(bool tools)
        {
            if(layoutReady && ledgerVisible!=tools)return;
            layoutReady=true;
            var area=(RectTransform)controls.transform;
            var frame=controls.GetComponent<Image>();
            ledgerVisible=!tools;
            frame.sprite=tools?library.backgrounds[2]:bagLedger;
            frame.type=tools?Image.Type.Sliced:Image.Type.Simple;
            // Two explicit layouts let the gallery serialize the real bag without changing F4.
            void Place(RectTransform rect,float x,float y,float w,float h)
            {
                rect.sizeDelta=new Vector2(w,h);
                rect.anchoredPosition=new Vector2(x,-y);
            }
            void Label(TMP_Text text,float x,float y,float w,float h,float size,bool left=false)
            {
                Place(text.rectTransform,x,y,w,h);
                text.alignment=left?TextAlignmentOptions.MidlineLeft:TextAlignmentOptions.Midline;
                text.fontSize=text.fontSizeMax=size;
                text.fontSizeMin=size*.76f;
                text.enableAutoSizing=tools || text==description || text==feedback || text==stats || text==title;
            }
            if(tools){
                Place(area,520.8f,420f,1041.6f,840f);
                Place(portrait.rectTransform,151.2f,153.6f,139.2f,139.2f);
                Label(category,492.6f,82.8f,452.4f,33.6f,20.4f,true);
                Label(title,505.2f,129.6f,480f,55.2f,37.2f,true);
                Label(description,500.4f,182.4f,468f,38.4f,24f,true);
                Label(status,504.6f,224.4f,476.4f,31.2f,19.2f,true);
                Label(area.Find("Combat").GetComponent<TMP_Text>(),147f,562.8f,162f,48f,25.2f,true);
                Label(stats,601.2f,562.8f,746.4f,48f,21.6f,true);
                Place((RectTransform)expand.transform,402.6f,693f,214.8f,66f);
                Label(feedback,519f,616.8f,906f,38.4f,22.8f,true);
                Place((RectTransform)use.transform,861.6f,91.2f,220.8f,57.6f);
                Place((RectTransform)enhance.transform,861.6f,154.8f,220.8f,57.6f);
                Place((RectTransform)remove.transform,804f,218.4f,105.6f,57.6f);
                Place((RectTransform)discard.transform,919.2f,218.4f,105.6f,57.6f);
                Label(hint,520.8f,761.4f,940.8f,39.6f,19.2f);
                return;
            }
            // 연습판에서 장비 상세로 돌아올 때의 배치
            Place(area,487.2f,450,1080,720);
            Place(portrait.rectTransform,328.8f,206.4f,168f,168f);
            Label(category,736.8f,108f,468f,43.2f,24f);
            Label(title,736.8f,175.2f,542.4f,80.4f,48f);
            Label(description,736.8f,253.2f,511.2f,54f,25.2f);
            Label(status,736.8f,313.2f,516f,40.8f,20.4f);
            Label(area.Find("Combat").GetComponent<TMP_Text>(),189.6f,438f,146.4f,43.2f,25.2f,true);
            Label(stats,480f,438f,444f,43.2f,22.8f,true);
            Place((RectTransform)expand.transform,858f,438f,218.4f,60f);
            Label(feedback,540f,Show.Run?536f:511.2f,916.8f,40.8f,21.6f);
            Place((RectTransform)enhance.transform,252f,617,273.6f,74.4f);
            Place((RectTransform)remove.transform,540f,617,273.6f,74.4f);
            if(Show.Run)Place((RectTransform)discard.transform,830.4f,438f,225.6f,62.4f);
            else Place((RectTransform)discard.transform,828f,617,273.6f,74.4f);
            Label(hint,540f,663.6f,940.8f,38.4f,19.2f);
        }

        void PresentDesk()
        {
            bool tools=Show.PracticeTools;
            SetDeskLayout(tools);
            var area=(RectTransform)controls.transform;
            area.Find("Shelf").gameObject.SetActive(tools);
            foreach(var tab in tabs)tab.gameObject.SetActive(tools);
            foreach(RectTransform child in area)
                if(child.name=="Divider")child.gameObject.SetActive(tools);
            use.gameObject.SetActive(tools);
            turn.gameObject.SetActive(tools);
            reset.gameObject.SetActive(tools);
            lootButton.gameObject.SetActive(tools);
            area.Find("Combat").GetComponent<TMP_Text>().text=tools?"연습 전투":"수납 현황";
            if(!tools)stats.text=$"{Model.UsedCount} / {Model.OpenCount}칸 사용      ·      빈칸 {Model.OpenCount-Model.UsedCount}개";
            bool guide=Show.Run && !Expanding;
            shortcuts.SetActive(guide);
            hint.gameObject.SetActive(!guide);
            hint.text=Expanding?"클릭  칸 선택 및 해제      ·      Esc  선택 초기화":ControlsHint;
        }
    }
}

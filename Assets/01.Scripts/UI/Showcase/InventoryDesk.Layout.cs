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
                Place(area,434,350,868,700);
                Place(portrait.rectTransform,126,128,116,116);
                Label(category,410.5f,69,377,28,17,true);
                Label(title,421,108,400,46,31,true);
                Label(description,417,152,390,32,20,true);
                Label(status,420.5f,187,397,26,16,true);
                Label(area.Find("Combat").GetComponent<TMP_Text>(),122.5f,469,135,40,21,true);
                Label(stats,501,469,622,40,18,true);
                Place((RectTransform)expand.transform,335.5f,577.5f,179,55);
                Label(feedback,432.5f,514,755,32,19,true);
                Place((RectTransform)use.transform,718,76,184,48);
                Place((RectTransform)enhance.transform,718,129,184,48);
                Place((RectTransform)remove.transform,670,182,88,48);
                Place((RectTransform)discard.transform,766,182,88,48);
                Label(hint,434,634.5f,784,33,16);
                return;
            }
            WorkshopCard.PlacePage(area,(RectTransform)transform);
            Place(portrait.rectTransform,274,172,140,140);
            Label(category,614,90,390,36,20);
            Label(title,614,146,452,67,40);
            Label(description,614,211,426,45,21);
            Label(status,614,261,430,34,17);
            Label(area.Find("Combat").GetComponent<TMP_Text>(),158,365,122,36,21,true);
            Label(stats,400,365,370,36,19,true);
            Place((RectTransform)expand.transform,715,365,182,50);
            Label(feedback,450,426,764,34,18);
            Place((RectTransform)enhance.transform,210,WorkshopCard.ActionY,228,WorkshopCard.ActionHeight);
            Place((RectTransform)remove.transform,450,WorkshopCard.ActionY,228,WorkshopCard.ActionHeight);
            Place((RectTransform)discard.transform,690,WorkshopCard.ActionY,228,WorkshopCard.ActionHeight);
            Label(hint,450,553,784,32,16);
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
            hint.text=Expanding?"클릭  칸 선택 및 해제      ·      Esc  선택 초기화":ControlsHint;
        }
    }
}

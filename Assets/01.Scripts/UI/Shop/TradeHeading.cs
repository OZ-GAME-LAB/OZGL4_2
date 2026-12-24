using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 거래 상세와 끌어놓기 확인창에 같은 장비 정보 표시
    public sealed class TradeHeading : MonoBehaviour
    {
        public RectTransform tile, copy, seam;
        public Image icon;
        public TMP_Text kind, title, cells;
        public ItemShapeGlyph shape;

        internal void Present(BagItem item, Sprite sprite)
        {
            var data = item.Record;
            int count=0;
            foreach(var _ in item.OccupiedCells())count++;
            icon.sprite=sprite?sprite:item.Data.Icon;
            kind.text=ItemText.Type(data);
            cells.text=count+"칸";
            title.text=data.displayName+(item.Enhancement>0?"  +"+item.Enhancement:"");

            bool sizeToFit=title.enableAutoSizing;
            title.enableAutoSizing=false;
            title.fontSize=title.fontSizeMax;
            float kindWidth=Mathf.Ceil(kind.GetPreferredValues(kind.text).x);
            shape.Display(data,cells);
            float glyph=shape.rectTransform.sizeDelta.x*shape.rectTransform.localScale.x;
            cells.margin=Vector4.zero;
            PlaceX(seam,kindWidth+12);
            shape.rectTransform.anchoredPosition=new Vector2(kindWidth+25+glyph*.5f,seam.anchoredPosition.y);
            PlaceX(cells.rectTransform,kindWidth+34+glyph);
            float metadata=kindWidth+34+glyph+cells.GetPreferredValues(cells.text).x;
            float gap=21;
            float tileWidth=tile.rect.width;
            float width=Mathf.Min(((RectTransform)transform).rect.width-tileWidth-gap,
                Mathf.Ceil(Mathf.Max(metadata,title.GetPreferredValues(title.text).x))+4);
            tile.anchoredPosition=Vector2.left*((gap+width)*.5f);
            copy.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width);
            copy.anchoredPosition=Vector2.right*((gap+tileWidth)*.5f);
            title.enableAutoSizing=sizeToFit;
        }

        static void PlaceX(RectTransform rt,float x)
        {
            var position=rt.anchoredPosition;
            position.x=x;
            rt.anchoredPosition=position;
        }
    }
}

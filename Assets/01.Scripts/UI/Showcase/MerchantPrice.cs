using TMPro;
using UnityEngine;

namespace GameLab.UI
{
    public sealed class MerchantPrice : MonoBehaviour
    {
        public TMP_Text amount;
        public RectTransform coin;

        internal void Bind(BagItemView view, int value, bool available)
        {
            var entry=view.entry;
            var grid=view.owner;
            var step=grid.CellStep;
            var tail=entry.size-Vector2Int.one;
            if(entry.cells is {Length:>0})
            {
                tail=entry.cells[0];
                foreach(var cell in entry.cells)
                    if(cell.y>tail.y || cell.y==tail.y && cell.x>tail.x)tail=cell;
            }
            var text=value.ToString();
            amount.text=text;
            amount.color=available?new Color32(255,228,171,255):new Color32(253,169,127,255);
            var pitch=grid.Pitch;
            amount.fontSize=Mathf.Clamp(pitch*.24f,13,16);
            float h=amount.fontSize+6;
            float width=Mathf.Min(step.x-BagGrid.ItemGap-2,Mathf.Ceil(amount.GetPreferredValues(text).x)+24);
            var size=new Vector2(width,h);
            var end=(Vector2)(tail+Vector2Int.one)*step-Vector2.one*(BagGrid.ItemGap+2);
            UiWidget.Place((RectTransform)transform,new Rect(end-size,size));
            coin.sizeDelta=Vector2.one*(h*.54f);
            // 점유칸 위에 가격표만 겹쳐 표시
            transform.SetAsLastSibling();
        }
    }
}

using UnityEngine;
using UnityEngine.UI;
using TMPro;
namespace GameLab.UI
{
    public sealed class ItemTooltip : MonoBehaviour
    {
        public RectTransform panel;
        public TMP_Text title,body;
        public Image icon;
        public void Hide()=>panel.gameObject.SetActive(false);
        public void Inspect(RectTransform anchor,RectTransform area,Sprite art,string name,string info,Material effect=null){
            panel.gameObject.SetActive(true);panel.SetAsLastSibling();
            var r=panel.rect;var a=anchor.rect;
            Vector2 point=area.InverseTransformPoint(anchor.TransformPoint(a.center));
            float dx=a.width*.5f+14+r.width*.5f;
            float x=point.x+dx+r.width*.5f>area.rect.xMax-12?point.x-dx:point.x+dx;
            panel.anchoredPosition=new Vector2(
                Mathf.Clamp(x,area.rect.xMin+12+r.width*.5f,area.rect.xMax-12-r.width*.5f),
                Mathf.Clamp(point.y,area.rect.yMin+12+r.height*.5f,area.rect.yMax-12-r.height*.5f));
            title.text=name;body.text=info;
            icon.preserveAspect=true;
            icon.material=effect;
            icon.sprite=art;
        }
    }
}

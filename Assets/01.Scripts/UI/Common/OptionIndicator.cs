using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    public sealed class OptionIndicator : MonoBehaviour
    {
        public Image indicator;
        public Sprite on,off;

        public void Display(bool state)
        {
            // Menu rows have a baked switch. Keep the pictogram and render the state separately.
            var art=GetComponent<Image>();
            if(art!=indicator){
                art.type=Image.Type.Filled;
                art.fillMethod=Image.FillMethod.Horizontal;
                art.fillOrigin=(int)Image.OriginHorizontal.Left;
                art.fillAmount=.76f;
            }
            indicator.sprite=state?on:off;
            indicator.preserveAspect=true;
            indicator.rectTransform.sizeDelta=new Vector2(86.4f,54f);
        }
    }
}

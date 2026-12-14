using UnityEngine;
using UnityEngine.UI;
using TMPro;
namespace GameLab.UI
{
    public sealed class ManaStrip : MonoBehaviour
    {
        public Image[] pips,halos;
        public Image gauge,heldGauge;
        public GameObject large;
        public Sprite full,held,empty;
        public TMP_Text count;
        public UiStyle style;
        public int Value{get;private set;}
        public int Limit{get;private set;}
        public int Reserved{get;private set;}
        float pulse;
        public void Display(int value,int limit,int reserve=0){
            pulse=Value==value&&Reserved==reserve?0:1;
            Limit=Mathf.Max(1,limit);Value=Mathf.Clamp(value,0,Limit);Reserved=Mathf.Clamp(reserve,0,Value);
            count.text=(Reserved>0?Value+" → "+(Value-Reserved):Value.ToString())+" / "+Limit;
            count.rectTransform.sizeDelta=new Vector2(90,19);
            count.rectTransform.anchoredPosition=new Vector2(219,-9.5f);
            count.fontSize=Reserved>0?13:15;
            bool bar=Limit>pips.Length;
            large.SetActive(bar);
            gauge.rectTransform.sizeDelta=new Vector2(118f*(Value-Reserved)/Limit,7);
            heldGauge.rectTransform.sizeDelta=new Vector2(118f*Value/Limit,7);
            float gap=Mathf.Min(19,148f/Limit);
            for(int i=0;i<pips.Length;i++){
                var pip=pips[i];bool active=!bar&&i<Limit;
                pip.gameObject.SetActive(active);if(!active)continue;
                pip.rectTransform.anchoredPosition=new Vector2((i-(Limit-1)*.5f)*gap-(Reserved>0?17:0),0);
                pip.rectTransform.sizeDelta=i>=Value-Reserved?new Vector2(18,17):new Vector2(30,29);
                pip.sprite=i>=Value?empty:i>=Value-Reserved?held:full;
                halos[i].enabled=i<Value;
            }
        }
        public void Tick(float time,float dt,bool reduce){
            pulse=Mathf.Max(0,pulse-dt/style.feedback.glintDuration);
            if(large.activeSelf)return;
            for(int i=0;i<Value;i++){
                float wave=.5f+.5f*Mathf.Sin(time*6.283f/style.feedback.manaBreath-i*.88f);
                bool preview=i>=Value-Reserved;
                float a=reduce?.12f:.08f+.12f*wave+.18f*pulse;
                Color color=preview?style.theme.brass:style.theme.mana;color.a=a;
                halos[i].color=color;
                float scale=reduce?1:1+.065f*pulse+(preview?.05f*wave:0);
                pips[i].rectTransform.localScale=Vector3.one*scale;
            }
        }
    }
}

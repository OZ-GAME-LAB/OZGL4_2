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
        float shortage;
        Color normal;
        public void Denied(){if(shortage<=0)normal=count.color;shortage=.48f;}
        void OnDisable(){if(shortage>0)count.color=normal;shortage=0;}
        // 전투 계산은 적 모션보다 먼저 끝난다. 내 턴 배너에서 실제 남은 마나를 다시 받는다.
        internal bool PendingTurn {get;set;}
        public void Display(int value,int limit,int reserve=0){
            if(PendingTurn)return;
            pulse=Value==value&&Reserved==reserve?0:1;
            Limit=Mathf.Max(1,limit);Value=Mathf.Clamp(value,0,Limit);Reserved=Mathf.Clamp(reserve,0,Value);
            count.text=(Reserved>0?Value+" → "+(Value-Reserved):Value.ToString())+" / "+Limit;
            count.rectTransform.sizeDelta=new Vector2(108f,27f);
            count.rectTransform.anchoredPosition=new Vector2(262.8f,-11.4f);
            count.fontSize=Reserved>0?17f:21f;
            bool bar=Limit>pips.Length;
            large.SetActive(bar);
            gauge.rectTransform.sizeDelta=new Vector2(141.6f*(Value-Reserved)/Limit,8.4f);
            heldGauge.rectTransform.sizeDelta=new Vector2(141.6f*Value/Limit,8.4f);
            float gap=Mathf.Min(26.5f,177.6f/Limit);
            float scale=Mathf.Clamp(gap/22.8f,1,1.16f);
            for(int i=0;i<pips.Length;i++){
                var pip=pips[i];bool active=!bar&&i<Limit;
                pip.gameObject.SetActive(active);if(!active)continue;
                pip.rectTransform.anchoredPosition=new Vector2((i-(Limit-1)*.5f)*gap-(Reserved>0?20.4f:0),0);
                pip.rectTransform.sizeDelta=scale*(i>=Value-Reserved?new Vector2(21.6f,20.4f):new Vector2(36f,34.8f));
                pip.sprite=i>=Value?empty:i>=Value-Reserved?held:full;
                halos[i].enabled=i<Value;
                if(i>=Value)pip.rectTransform.localScale=Vector3.one;
            }
        }
        public void Tick(float time,float dt,bool reduce){
            if(shortage>0){
                shortage=Mathf.Max(0,shortage-dt);
                count.color=Color.Lerp(normal,new Color32(255,126,83,255),Mathf.SmoothStep(0,1,shortage*4));
            }
            pulse=Mathf.Max(0,pulse-dt/style.feedback.glintDuration);
            if(large.activeSelf)return;
            for(int i=0;i<Value;i++){
                bool preview=i>=Value-Reserved;
                // 보석의 윤곽은 고정한다. 예약된 칸은 기존 황동색을 유지한다.
                Color color=preview?style.theme.brass:style.theme.mana;
                color.a=preview?.16f:.045f+(reduce?0:.055f*pulse);
                var halo=halos[i];
                halo.color=color;
                halo.rectTransform.localScale=Vector3.one*(preview?1f:.81f);
                pips[i].rectTransform.localScale=Vector3.one;
            }
        }
    }
}

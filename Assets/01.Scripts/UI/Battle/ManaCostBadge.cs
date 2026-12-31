using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 전투 그리드의 확정된 비용을 그대로 사용한다. 강화 등급과 장비 상태 표시는 별도 레이어다.
    public sealed class ManaCostBadge : MonoBehaviour
    {
        public TMP_Text value;
        int displayed=-1;
        Image border, backing;
        Color normalInk, normalEdge, normalPaper;
        bool warning;
        internal void Show(int cost, Vector2 corner, float scale, bool top, bool shortOfMana=false)
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            // 설정을 켠 경우에도 같은 태그 하나만 사용하고, 마나를 채우면 프리팹의 색으로 되돌린다.
            if(warning!=shortOfMana)
            {
                if(!border)
                {
                    border=transform.Find("Border").GetComponent<Image>();
                    backing=transform.Find("Backing").GetComponent<Image>();
                    normalInk=value.color;
                    normalEdge=border.color;
                    normalPaper=backing.color;
                }
                warning=shortOfMana;
                value.color=warning?new Color32(255,132,115,255):normalInk;
                border.color=warning?new Color32(198,93,73,241):normalEdge;
                backing.color=warning?new Color32(52,18,20,249):normalPaper;
            }
            if(displayed!=cost)
            {
                displayed=cost;
                value.SetText("{0}",cost);
            }
            var r=(RectTransform)transform;
            var size=r.sizeDelta*.5f*scale;
            r.localScale=Vector3.one*scale;
            r.anchoredPosition=corner+new Vector2(-size.x,top?-size.y:size.y);
        }
    }
}

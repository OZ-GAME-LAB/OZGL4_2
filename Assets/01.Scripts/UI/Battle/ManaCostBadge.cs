using TMPro;
using UnityEngine;

namespace GameLab.UI
{
    // 전투 그리드의 확정된 비용을 그대로 사용한다. 강화 등급과 장비 상태 표시는 별도 레이어다.
    public sealed class ManaCostBadge : MonoBehaviour
    {
        public TMP_Text value;
        int displayed=-1;
        internal void Show(int cost, Vector2 corner, float scale, bool top)
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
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

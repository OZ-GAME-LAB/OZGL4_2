using TMPro;
using UnityEngine;

namespace GameLab.UI
{
    // 새 지도가 펼쳐진 뒤 한 번만 재생한다. 경로 선택과 취소는 계속 가능하다.
    public sealed class MapAscent : MonoBehaviour
    {
        [SerializeField] CanvasGroup ribbon;
        [SerializeField] TMP_Text heading, detail;
        [SerializeField] RectTransform left, right;
        [SerializeField] AudioClip arrival;
        UiRoot root;
        float clock;
        bool sounded;

        internal void Play(UiRoot owner, int loop, float scale)
        {
            if (!ribbon) return;
            root=owner;
            heading.text=$"{loop}회차 시작";
            int boost=Mathf.RoundToInt((scale-1f)*100);
            int mid = Dungeon.RunMode.AttackAt(MonsterGrade.MidBoss, 0);
            int final = Dungeon.RunMode.AttackAt(MonsterGrade.FinalBoss, 0);
            detail.text=$"적 체력 +{boost:N0}%  ·  중간 보스 공격 {mid}  ·  최종 보스 공격 {final}";
            ribbon.transform.SetAsLastSibling();
            ribbon.gameObject.SetActive(true);
            ribbon.alpha=0;
            sounded=false;
            clock=0;
            enabled=true;
        }

        void Update()
        {
            if(!root || !ribbon || root.HasModal) { enabled=false; return; }
            clock+=Mathf.Min(.09f,Time.unscaledDeltaTime);
            bool still=root.reduceMotion;
            float t=clock-(still?0:.46f);
            if(t<0)return;
            if(!sounded){root.PlayAccent(arrival,.65f);sounded=true;}
            float rise=still ? 1 : 1-Mathf.Pow(1-Mathf.Clamp01(t/.4f),3);
            float fade=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.05f,2.47f,t));
            ribbon.alpha=rise*(1-fade);
            float edge=still?1:Mathf.SmoothStep(.08f,1,Mathf.Clamp01(t/.52f));
            left.localScale=right.localScale=new Vector3(edge,1,1);
            heading.rectTransform.anchoredPosition=new Vector2(0,21-(1-rise)*14);
            if(fade>=1) enabled=false;
        }

        void OnDisable()
        {
            if(ribbon)ribbon.gameObject.SetActive(false);
            enabled=false;
        }
    }
}

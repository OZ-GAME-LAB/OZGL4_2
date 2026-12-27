using OZGL4.Growth;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameLab.UI
{
    public sealed class ThreadBadge : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        [SerializeField] TMP_Text amount, gain, summary, detail;
        [SerializeField] RectTransform spool;
        [SerializeField] ThreadFilament winding;
        [SerializeField] CanvasGroup tip, popup;
        [SerializeField] GameObject knot;
        [SerializeField] AudioClip rustle, glint;
        [SerializeField] Color gold;
        UiRoot audioRoot;
        float elapsed;
        bool sounded, chimed, hover, selected;
        public RectTransform Rect => (RectTransform)transform;

        internal static ThreadBadge Create(string prefab, Transform parent) =>
            Instantiate(Resources.Load<ThreadBadge>("GameLab/" + prefab), parent, false);

        // 재봉실과 마력 부여의 수량 설명은 같은 패널을 쓴다. 지갑과 획득 연출은 복제하지 않는다.
        internal static RectTransform CreateBalanceTip(Transform parent, out TMP_Text heading, out TMP_Text breakdown)
        {
            var source = Resources.Load<ThreadBadge>("GameLab/ThreadBalance");
            var panel = Instantiate(source.tip, parent, false);
            panel.gameObject.SetActive(false);
            panel.alpha = 1;
            heading = panel.transform.GetChild(source.summary.transform.GetSiblingIndex()).GetComponent<TMP_Text>();
            breakdown = panel.transform.GetChild(source.detail.transform.GetSiblingIndex()).GetComponent<TMP_Text>();
            return (RectTransform)panel.transform;
        }

        internal float Award(UiRoot root, long delta, bool boss)
        {
            gameObject.SetActive(true);
            audioRoot = root;
            sounded = chimed = false;
            amount.text = "재봉실 +" + delta;
            float width = amount.preferredWidth + 5;
            amount.rectTransform.sizeDelta = new Vector2(width, 52);
            Rect.sizeDelta = new Vector2(width + 64, 58);
            knot.SetActive(boss);
            return Rect.rect.width;
        }

        internal void Position(float x, float y)
        {
            Rect.anchoredPosition = new Vector2(x, y);
        }

        internal void Sample(float clock, bool reduced)
        {
            float t = reduced ? 1 : Mathf.Clamp01((clock - .61f) / .34f);
            float flash = Mathf.Sin(t * Mathf.PI);
            amount.color = Color.Lerp(gold, Color.white, flash);
            spool.localScale = Vector3.one * (1 + flash * .14f);
            spool.localRotation = Quaternion.Euler(0, 0, flash * -10);
            winding.Wind(t);
            if (!audioRoot || reduced) return;
            if (!sounded && clock >= .58f) { sounded = true; audioRoot.Play(rustle); }
            if (!chimed && clock >= .78f) { chimed = true; audioRoot.Play(glint); }
        }

        internal void ShowBalance(UiRoot root, long total, ThreadJournal log, long delta)
        {
            audioRoot = root;
            if (tip)
            {
                amount.text = total.ToString("N0");
                // 실타래와 숫자를 한 묶음으로 가운데 정렬
                float width = Mathf.Min(77, Mathf.Ceil(amount.GetPreferredValues(amount.text).x) + 2);
                amount.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
                amount.rectTransform.anchoredPosition = new Vector2(25, 0);
                spool.anchoredPosition = new Vector2(-.5f * (width + 9), 0);
                summary.text = $"재봉실     {total:N0}개";
                detail.text = $"이번 모험   +{log.Earned:N0}개" + (log.Revision == 0 ? "" :
                    $"\n최근 획득   {log.Last.Reason} +{log.Last.Total}개");
            }
            if (delta == 0) return;
            gain.text = !tip ? $"투기장 승리   ·   재봉실 +{delta:N0}" :
                 $"재봉실  +{delta:N0}";
            elapsed = 0;
            popup.alpha = 1;
            if (!root.reduceMotion) root.Play(glint);
        }

        void Update()
        {
            if (!popup || popup.alpha <= 0) return;
            elapsed += Time.unscaledDeltaTime;
            const float duration = 1.1f;
            popup.alpha = 1 - Mathf.SmoothStep(0, 1, (elapsed - duration + .25f) / .25f);
            float t = audioRoot.reduceMotion ? 1 : Mathf.SmoothStep(0,1,elapsed/.26f);
            ((RectTransform)popup.transform).anchoredPosition = new Vector2(0, -77 - 12*t);
            if (spool) spool.localScale = Vector3.one * (1 + .12f * Mathf.Sin(t*Mathf.PI));
        }

        void OnDisable()
        {
            selected = hover = false;
            if (tip) tip.alpha = 0;
            if (popup) popup.alpha = 0;
            if (spool) spool.localScale = Vector3.one;
        }

        void Reveal()
        {
            if (!tip) return;
            tip.alpha = hover || selected ? 1 : 0;
            if (tip.alpha > 0) { popup.alpha = 0; spool.localScale = Vector3.one; }
        }
        public void OnPointerEnter(PointerEventData e) { hover = true; Reveal(); }
        public void OnPointerExit(PointerEventData e) { selected = hover = false; Reveal(); }
        public void OnPointerClick(PointerEventData e) { selected = !selected; Reveal(); }
    }
}

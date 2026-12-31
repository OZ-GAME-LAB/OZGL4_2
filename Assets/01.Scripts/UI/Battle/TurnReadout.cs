using TMPro;
using UnityEngine;

namespace GameLab.UI
{
    public sealed class TurnReadout : MonoBehaviour
    {
        public TMP_Text mode;
        public UiControl menu;
        [SerializeField] HudTrim seal, highlight, hintPlate;
        [SerializeField] TMP_Text unit;
        BattleHud hud;
        TMP_Text number, phase;
        int lastNumber;
        string lastPhase;
        float age = 1, hover;
        bool calm;
        const float Duration = .28f;

        void Awake() => menu.Clicked += _ => hud.OpenSettings?.Invoke();

        internal void Bind(BattleHud view, bool endless, int loop)
        {
            hud = view;
            mode.text = endless ? $"무한 {loop}회차" : "스토리";
            lastPhase = null;
            lastNumber = 0;
        }

        // 턴 배너가 보관한 차례만 표시한다. 피해 연출보다 먼저 다음 턴으로 넘어가지 않는다.
        internal void SetPhase(TMP_Text[] stamp, int turn, string title, bool reduced)
        {
            calm = reduced;
            number = stamp[0];
            phase = stamp[1];
            if (lastNumber == turn && lastPhase == title && phase.text == title) return;
            bool enemy = title is "적의 턴" or "패배";
            bool won = title == "승리";
            age = lastPhase == null || calm ? Duration : 0;
            lastPhase = phase.text = title;
            lastNumber = turn;
            number.text = turn.ToString("00");
            number.fontSize = number.fontSizeMax = turn >= 100 ? 20 : 24;
            number.color = enemy ? new Color32(255,222,193,255) : new Color32(255,237,196,255);
            phase.color = won ? new Color32(255,230,149,255) :
                enemy ? new Color32(255,171,137,255) : new Color32(255,242,216,255);
            unit.color = enemy ? new Color32(242,173,113,255) : new Color32(248,212,147,255);
            seal.SetRegionX(won ? 184 : enemy ? 92 : 0);
            Sample();
        }

        void Sample()
        {
            float t = Mathf.Clamp01(age / Duration);
            float lift = 1 - Mathf.SmoothStep(0,1,t);
            float beat = t >= 1 ? 0 : Mathf.Sin(t * Mathf.PI) * (1-t);
            seal.rectTransform.localScale = Vector3.one * (1 + beat * .074f);
            number.rectTransform.localScale = Vector3.one * (1 + beat * .052f);
            phase.rectTransform.anchoredPosition = new Vector2(282.75f, -49.5f - lift * 3);
            phase.alpha = 1 - .37f * lift;
        }

        void LateUpdate()
        {
            if (age < Duration && phase)
            {
                age = calm ? Duration : age + Mathf.Min(Time.unscaledDeltaTime,.05f);
                Sample();
            }

            if (!highlight) return;
            float to = menu.Highlighted && menu.button.IsInteractable() ? 1 : 0;
            if (hover == to)
            {
                if (menu.label.alpha!=hover) menu.label.alpha=hover;
                return;
            }
            hover = calm ? to : Mathf.MoveTowards(hover, to, Time.unscaledDeltaTime * 9);
            highlight.color = new Color(1,1,1,hover);
            if (hintPlate) hintPlate.color = new Color(1,1,1,hover);
            menu.label.alpha = hover;
        }

        void OnDisable()
        {
            hover = 0;
            if (highlight) highlight.color = new Color(1,1,1,0);
            if (hintPlate) hintPlate.color = new Color(1,1,1,0);
            if (menu && menu.label) menu.label.alpha = 0;
            if (phase && number && seal) { age = Duration; Sample(); }
        }
    }
}

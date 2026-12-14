using System;
using UnityEngine;
using UnityEngine.UI;

namespace Dungeon
{
    /// <summary>
    /// 랜덤 칸에 들어갔을 때 보이는 화면 (TMP 없이 Legacy Text 사용).
    /// 화면 표시만 맡는다. 선택지 효과(회복·피해·전투)는 RunFlow가 처리한다.
    /// 흐름: Open(이벤트) → 선택지 클릭 → ChoiceSelected → (RunFlow) ShowResult 또는 Hide → 계속 → Closed
    /// </summary>
    public class RandomEventScreen : MonoBehaviour
    {
        [Tooltip("켜고 끌 패널. 이 스크립트가 붙은 오브젝트의 자식으로 둘 것")]
        [SerializeField] private GameObject panel;

        [Header("글")]
        [SerializeField] private Text titleText;
        [SerializeField] private Text descriptionText;
        [Tooltip("가방의 한마디 (선택)")]
        [SerializeField] private Text bagLineText;
        [Tooltip("선택 후 결과 글")]
        [SerializeField] private Text resultText;

        [Header("그림 (선택)")]
        [SerializeField] private Image illustration;

        [Header("버튼")]
        [Tooltip("선택지 버튼 3개. 각 버튼의 자식에 Legacy Text 하나")]
        [SerializeField] private Button[] choiceButtons;
        [SerializeField] private Button continueButton;

        /// <summary>선택지를 눌렀을 때</summary>
        public event Action<EventChoice> ChoiceSelected;

        /// <summary>결과를 보고 "계속"을 눌러 화면이 닫혔을 때</summary>
        public event Action Closed;

        private EventData current;
        private Text[] choiceLabels;

        private void Awake()
        {
            panel.SetActive(false);

            choiceLabels = new Text[choiceButtons.Length];
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                int index = i;   // 람다가 같은 i를 공유하지 않게 복사
                choiceLabels[i] = choiceButtons[i].GetComponentInChildren<Text>(true);
                choiceButtons[i].onClick.AddListener(() => OnChoiceClicked(index));
            }

            continueButton.onClick.AddListener(Close);
        }

        public void Open(EventData data)
        {
            current = data;

            titleText.text = data.Title;
            descriptionText.text = data.Description;

            if (bagLineText != null)
            {
                bool hasLine = !string.IsNullOrEmpty(data.BagLine);
                bagLineText.gameObject.SetActive(hasLine);
                if (hasLine) bagLineText.text = data.BagLine;
            }

            if (illustration != null)
            {
                illustration.gameObject.SetActive(data.Illustration != null);
                illustration.sprite = data.Illustration;
            }

            var choices = data.Choices;
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                bool used = choices != null && i < choices.Length && choices[i] != null;
                choiceButtons[i].gameObject.SetActive(used);
                if (used && choiceLabels[i] != null) choiceLabels[i].text = choices[i].Label;
            }

            if (choices == null || choices.Length == 0)
                Debug.LogWarning($"[RandomEventScreen] '{data.name}' 이벤트에 선택지가 없습니다.", data);
            if (choices != null && choices.Length > choiceButtons.Length)
                Debug.LogWarning($"[RandomEventScreen] '{data.name}' 선택지가 버튼 수({choiceButtons.Length})보다 많습니다.", data);

            resultText.gameObject.SetActive(false);
            continueButton.gameObject.SetActive(false);
            panel.SetActive(true);
        }

        /// <summary>선택지 버튼을 숨기고 결과 글과 "계속" 버튼을 보인다</summary>
        public void ShowResult(string text)
        {
            foreach (var button in choiceButtons) button.gameObject.SetActive(false);

            resultText.text = text;
            resultText.gameObject.SetActive(true);
            continueButton.gameObject.SetActive(true);
        }

        /// <summary>Closed 이벤트 없이 닫는다 (전투로 넘어갈 때)</summary>
        public void Hide()
        {
            panel.SetActive(false);
            current = null;
        }

        private void OnChoiceClicked(int index)
        {
            if (current == null) return;
            ChoiceSelected?.Invoke(current.Choices[index]);
        }

        private void Close()
        {
            Hide();
            Closed?.Invoke();
        }
    }
}

using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Dungeon
{
    /// <summary>
    /// 랜덤 칸 결과를 알려 주는 화면 (TextMeshPro 사용).
    /// 글을 보여 주고 "확인"을 누르면 닫힌다. 회복·피해 적용은 RunFlow가 한다.
    /// </summary>
    public class RandomEventScreen : MonoBehaviour
    {
        [Tooltip("켜고 끌 패널. 이 스크립트가 붙은 오브젝트의 자식으로 둘 것")]
        [SerializeField] private GameObject panel;

        [Tooltip("제목 (선택). 예: 3층 랜덤 이벤트")]
        [SerializeField] private TMP_Text titleText;

        [Tooltip("결과 글. 예: 체력이 15 늘었다.")]
        [SerializeField] private TMP_Text messageText;

        [SerializeField] private Button confirmButton;

        /// <summary>"확인"을 눌러 화면이 닫혔을 때</summary>
        public event Action Closed;

        private void Awake()
        {
            panel.SetActive(false);
            confirmButton.onClick.AddListener(Close);
        }

        public void Open(string title, string message)
        {
            if (titleText != null) titleText.text = title;
            messageText.text = message;
            panel.SetActive(true);
        }

        private void Close()
        {
            panel.SetActive(false);
            Closed?.Invoke();
        }
    }
}
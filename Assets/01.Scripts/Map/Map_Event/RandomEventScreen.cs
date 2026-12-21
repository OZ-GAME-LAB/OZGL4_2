using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Dungeon
{
    /// <summary>
    /// 랜덤 칸 결과를 알려 주는 화면 (TextMeshPro 사용).
    /// 글을 보여 주고 "확인"을 누르면 닫힌다. 회복·피해 적용은 RunFlow가 한다.
    /// 2026-12-21 한승범 | 선택지 2개(예: 참가 / 포기)도 띄울 수 있게 OpenChoice 추가. 두 번째 버튼은 선택 사항.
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

        // 2026-12-21 한승범 | 두 번째 버튼 (예: 포기). 비워 두면 OpenChoice 도 확인 버튼 하나로 동작
        [Tooltip("(선택) 두 번째 선택지 버튼. 예: 투기장 [포기]. 자식에 TMP 글자 하나")]
        [SerializeField] private Button declineButton;

        /// <summary>"확인"을 눌러 화면이 닫혔을 때 (Open 으로 연 경우만)</summary>
        public event Action Closed;

        private TMP_Text confirmLabel, declineLabel;
        private string confirmDefault;
        private Action onAccept, onDecline;

        private void Awake()
        {
            panel.SetActive(false);
            confirmButton.onClick.AddListener(Close);
            confirmLabel = confirmButton.GetComponentInChildren<TMP_Text>(true);
            if (confirmLabel != null) confirmDefault = confirmLabel.text;

            if (declineButton != null)
            {
                declineButton.onClick.AddListener(Decline);
                declineLabel = declineButton.GetComponentInChildren<TMP_Text>(true);
                declineButton.gameObject.SetActive(false);
            }
        }

        public void Open(string title, string message)
        {
            onAccept = onDecline = null;
            if (titleText != null) titleText.text = title;
            messageText.text = message;
            if (confirmLabel != null && confirmDefault != null) confirmLabel.text = confirmDefault;
            if (declineButton != null) declineButton.gameObject.SetActive(false);
            panel.SetActive(true);
        }

        /// <summary>
        /// 2026-12-21 한승범 | 선택지 2개짜리 창. 확인 → onAccept, 두 번째 버튼 → onDecline.
        /// 두 번째 버튼이 연결돼 있지 않으면 확인 버튼만 보이고 onAccept 로 간다.
        /// </summary>
        public void OpenChoice(string title, string message, string acceptLabel, string declineText,
            Action accept, Action decline)
        {
            Open(title, message);
            onAccept = accept;
            onDecline = decline;

            if (confirmLabel != null && !string.IsNullOrEmpty(acceptLabel)) confirmLabel.text = acceptLabel;
            if (declineButton != null && decline != null)
            {
                declineButton.gameObject.SetActive(true);
                if (declineLabel != null && !string.IsNullOrEmpty(declineText)) declineLabel.text = declineText;
            }
        }

        private void Close()
        {
            panel.SetActive(false);
            var accept = onAccept;
            onAccept = onDecline = null;

            if (accept != null) accept();   // OpenChoice 로 연 경우
            else Closed?.Invoke();          // Open 으로 연 경우
        }

        private void Decline()
        {
            panel.SetActive(false);
            var decline = onDecline;
            onAccept = onDecline = null;
            decline?.Invoke();
        }
    }
}

using System;
using UnityEngine;
using UnityEngine.UI;

namespace Dungeon
{
    /// <summary>
    /// 전투 · 휴식 · 상점 · 랜덤 이벤트 자리에 임시로 띄우는 화면 (TMP 없이 기본 Text 사용).
    /// 각 담당자의 실제 화면이 들어오면 RunFlow에서 이 대신 그쪽을 부르면 된다.
    /// </summary>
    public class PlaceholderScreen : MonoBehaviour
    {
        [Tooltip("켜고 끌 패널. 이 스크립트가 붙은 오브젝트의 자식으로 둘 것")]
        [SerializeField] private GameObject panel;

        [Tooltip("UI > Legacy > Text. 한글이 □로 나오면 Font에 한글 .ttf를 지정")]
        [SerializeField] private Text titleText;

        [Tooltip("완료 / 승리")]
        [SerializeField] private Button successButton;

        [Tooltip("패배 (전투 칸에서만 보임)")]
        [SerializeField] private Button failButton;

        /// <summary>true = 성공(승리·완료), false = 패배</summary>
        public event Action<bool> Finished;

        private void Awake()
        {
            panel.SetActive(false);
            successButton.onClick.AddListener(() => Close(true));
            failButton.onClick.AddListener(() => Close(false));
        }

        public void Open(string title, bool canFail)
        {
            titleText.text = title;
            failButton.gameObject.SetActive(canFail);
            panel.SetActive(true);
        }

        private void Close(bool success)
        {
            panel.SetActive(false);
            Finished?.Invoke(success);
        }
    }
}

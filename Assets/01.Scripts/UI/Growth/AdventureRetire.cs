using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    public sealed class AdventureRetire : MonoBehaviour
    {
        [SerializeField] Button open, confirm, cancel;
        [SerializeField] GameObject prompt;
        [SerializeField] GameObject runWarning, practiceWarning;
        [SerializeField] RawImage keptThread;
        internal RawImage KeptThread => keptThread;
        UiRoot root;
        Action retire;
        void Awake()
        {
            open.onClick.AddListener(() =>
            {
                if (root.CapturesGameInput) return;
                root.PlayButton();
                root.OpenModal(prompt, cancel.gameObject, Cancel);
            });
            cancel.onClick.AddListener(Cancel);
            confirm.onClick.AddListener(() =>
            {
                if (!prompt.activeSelf || root.IsBlocked) return;
                root.CloseModal();
                root.PlayButton();
                retire();
            });
        }

        void Cancel()
        {
            root.DismissModal();
        }

        TMP_Text question, explanation;
        string initialQuestion, initialNote;

        internal void Show(UiRoot owner, Action onConfirm, bool practice, int floor = 0, bool endless = false)
        {
            root = owner;
            retire = onConfirm;
            bool combat = floor > 0 || endless;
            if (!question)
            {
                // 두 경고문과 같은 프레임 안에 있는 제목을 사용한다.
                var content = practiceWarning.transform.parent;
                foreach (Transform line in content)
                    if (line.TryGetComponent<TMP_Text>(out var heading)) { question = heading; break; }
                explanation = practiceWarning.GetComponentInChildren<TMP_Text>(true);
                initialQuestion = question.text;
                initialNote = explanation.text;
            }
            open.GetComponentInChildren<TMP_Text>(true).text = combat ? "전투 포기" : "모험 포기";
            cancel.GetComponentInChildren<TMP_Text>(true).text = combat ? "취소" : "계속하기";
            confirm.GetComponentInChildren<TMP_Text>(true).text = !combat ? "모험 포기" : endless ? "전투 포기" : "다시 도전";
            question.text = !combat ? initialQuestion : endless ? "전투를 포기할까요?" : $"{floor}층 전투에 다시 도전할까요?";
            explanation.text = !combat ? initialNote : endless
                ? "무한 모드에서 전투를 포기하면\n모험가가 사망하고 이번 모험이 끝나요."
                : "체력과 가방, 골드가 전투 전으로 돌아가요.\n같은 적과 첫 턴부터 다시 싸워요.";
            ButtonSurface.Pair(cancel, confirm, combat || !practice);
            runWarning.SetActive(!combat && !practice);
            practiceWarning.SetActive(combat || practice);
            if (prompt.transform.parent != owner.popupLayer)
                prompt.transform.SetParent(owner.popupLayer, false);
        }
    }
}

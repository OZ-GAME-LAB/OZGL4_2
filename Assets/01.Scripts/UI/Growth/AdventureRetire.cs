using System;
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

        internal void Show(UiRoot owner, Action onConfirm, bool practice)
        {
            root = owner;
            retire = onConfirm;
            ButtonSurface.Pair(cancel, confirm, !practice);
            runWarning.SetActive(!practice);
            practiceWarning.SetActive(practice);
            if (prompt.transform.parent != owner.popupLayer)
                prompt.transform.SetParent(owner.popupLayer, false);
        }
    }
}

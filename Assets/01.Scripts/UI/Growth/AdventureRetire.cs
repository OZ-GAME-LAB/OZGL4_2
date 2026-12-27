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
        [SerializeField] TMP_Text message;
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
            root.CloseModal();
            root.PlayButton();
        }

        internal void Show(UiRoot owner, Action onConfirm, bool practice)
        {
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            root = owner;
            retire = onConfirm;
            ButtonSurface.Pair(cancel, confirm, !practice);
            message.text = practice ? "연습 기록과 재봉실은 타이틀로\n돌아가면 사라져요." :
                "모은 재봉실은 남지만\n이 모험은 이어서 할 수 없어요.";
            prompt.transform.SetParent(owner.popupLayer, false);
        }
    }
}

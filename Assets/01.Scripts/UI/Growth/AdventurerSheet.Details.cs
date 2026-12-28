using System;
using OZGL4.Growth;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static GameLab.UI.MasteryArt;

namespace GameLab.UI
{
    public sealed partial class AdventurerSheet
    {
        [Serializable]
        public sealed class StageColumn
        {
            public RectTransform root;
            public GameObject divider, highlight;
            public TMP_Text label, value, cost;
        }

        [Serializable]
        public sealed class Investment
        {
            public TMP_Text label, rank, spent;
        }

        [Header("상세 및 배분")]
        public CanvasGroup dialog;
        public GameObject detailPage, historyPage, promptPage;
        public TMP_Text detailTitle, rule, condition, limit, metric, rankLabel, historyTitle,
            summary, footnote, prompt, warning, acceptLabel;
        public Button dismiss, redistribute, close, accept, refuse;
        public StageColumn[] columns;
        public Investment[] investments;

        float dialogTime;
        GameObject restore;
        bool refund, dismissing;
        float dialogExit;

        void WireDialog()
        {
            dismiss.onClick.AddListener(CloseDialog);
            close.onClick.AddListener(CloseDialog);
            refuse.onClick.AddListener(CloseDialog);
            redistribute.onClick.AddListener(() =>
            {
                if (!Open || !historyPage.activeInHierarchy || !saved.ranks.Active || Reserved != 0) return;
                refund = true;
                prompt.text = "포인트를 다시 배분할까요?";
                warning.text = $"{MasteryText.Heroes[H]}에게 쓴 {draft.Spent}P를 모두 돌려받습니다.\n레벨과 시작 무기는 그대로 유지됩니다.";
                acceptLabel.text = "포인트 회수";
                Present(promptPage, refuse);
            });
            accept.onClick.AddListener(() =>
            {
                if (!Open || !promptPage.activeInHierarchy || dialogTime < .15f) return;
                DismissDialog(false);
                if (refund) Save(default);
                else if (pendingStep != 0) TurnPage(pendingStep);
                else Exit();
            });
        }

        void Present(GameObject view, Button first)
        {
            var es = EventSystem.current;
            if (!dialog.gameObject.activeSelf) restore = es ? es.currentSelectedGameObject : null;
            dismissing = false;
            dialogExit = 0;
            dialog.blocksRaycasts = dialog.interactable = true;
            dialog.gameObject.SetActive(true);
            content.interactable = content.blocksRaycasts = false;
            detailPage.SetActive(view == detailPage);
            historyPage.SetActive(view == historyPage);
            promptPage.SetActive(view == promptPage);
            if (es) es.SetSelectedGameObject(first.gameObject);
            root.PlayButton();
            dialogTime = 0;
            SampleDialog(0, root.reduceMotion);
        }

        void SampleDialog(float dt, bool still)
        {
            dialogTime += dt;
            if (dismissing) dialogExit += dt;
            float phase = still ? 1 : Smooth(0,.21f,dialogTime);
            float gone = dismissing ? (still ? 1 : Smooth(0,.145f,dialogExit)) : 0;
            dialog.alpha = phase*(1-gone);
            var panel = detailPage.activeSelf ? detailPage : historyPage.activeSelf ? historyPage : promptPage;
            float seat = still ? 1 : Ease(dialogTime/.37f);
            panel.transform.localScale = Vector3.one * (.963f+.037f*seat-.018f*gone);
            ((RectTransform)panel.transform).anchoredPosition = new Vector2(0,-17*(1-seat)-10*gone);
            if (gone < 1) return;
            dismissing = false;
            dialog.gameObject.SetActive(false);
            if (notifyClose) root.DismissSound();
        }

        bool notifyClose;
        void CloseDialog() => DismissDialog(true);

        void DismissDialog(bool feedback)
        {
            if (!Open || !dialog.gameObject.activeSelf || dismissing) return;
            notifyClose = feedback;
            dismissing = true;
            dialogExit = 0;
            dialog.blocksRaycasts = dialog.interactable = false;
            if (root.reduceMotion) SampleDialog(0,true);
            content.interactable = content.blocksRaycasts = true;
            var es = EventSystem.current;
            if (es) es.SetSelectedGameObject(restore && restore.activeInHierarchy ? restore : null);
            restore = null;
        }

        void AskDiscard(int step)
        {
            refund = false;
            pendingStep = step;
            prompt.text = "선택한 강화를 취소할까요?";
            warning.text = $"아직 적용하지 않은 {Reserved}P 선택이 사라집니다.\n이미 적용한 강화는 그대로 유지됩니다.";
            acceptLabel.text = "선택 취소";
            Present(promptPage, refuse);
        }

        void Inspect(int row)
        {
            if (!Ready) return;
            bool auto = row == 3;
            int cap = MasteryRanks.Cap(row), active = saved.ranks[row], target = draft[row];
            detailTitle.text = MasteryText.Titles[H][row];
            rule.text = MasteryText.Rules[H][row];
            condition.text = MasteryText.Conditions[H][row];
            metric.text = MasteryText.Metrics[H][row];
            rankLabel.text = target > active ? $"{target}단계 선택 중" : active == 0 ? "기본 효과" : $"{active}단계 적용 중";
            for (int i = 0; i < columns.Length; i++)
            {
                var c = columns[i];
                c.root.gameObject.SetActive(i <= cap);
                if (i > cap) continue;
                bool on = i == target;
                Anchor(c.root, 960 + (i - cap * .5f) * 146);
                c.divider.SetActive(i > 0);
                c.highlight.SetActive(on);
                c.label.text = i == 0 ? "기본" : $"{i}단계";
                c.value.text = MasteryText.Value(H, row, i, draft);
                c.cost.text = i == 0 ? "기본 효과" : auto ? $"누적 {3*i}P" : $"{MasteryRanks.Price(row, i-1)}P";
                c.label.color = c.cost.color = on ? Gold : Beige;
                c.value.color = on ? (active == target ? Gold : Mint) : Cream;
            }
            limit.text = auto ? "포인트를 3P, 6P, 9P 투자하면 자동으로 강화됩니다." :
                H == 5 ? "연격은 한 턴에 한 번만 발동합니다." : "각 단계 아래에 그 단계로 올릴 때 드는 포인트가 표시됩니다.";
            Present(detailPage, dismiss);
        }

        void History()
        {
            if (!Ready) return;
            historyTitle.text = MasteryText.Heroes[H] + " 강화 내역";
            summary.text = $"Lv.{saved.Level}      ·      누적 경험치 {saved.experience} XP      ·      남은 포인트 {saved.Remaining}";
            for (int i = 0; i < investments.Length; i++)
            {
                int rank = saved.ranks[i];
                var line = investments[i];
                line.label.text = MasteryText.Titles[H][i];
                line.rank.text = rank > 0 ? $"{rank}단계" : "강화 전";
                line.spent.text = i == 3 ? "자동 강화" : rank > 0 ? $"{MasteryRanks.Total(i, rank)}P 사용" : "미사용";
                line.label.color = rank > 0 ? Cream : Beige;
                line.rank.color = rank > 0 ? Gold : Beige;
            }
            redistribute.interactable = saved.ranks.Active && Reserved == 0;
            redistribute.GetComponent<ButtonSurface>().caption.color = redistribute.interactable ? Cream : new Color(.69f,.62f,.56f,.54f);
            footnote.text = Reserved > 0 ? "선택 중인 강화를 적용하거나 취소한 뒤 다시 배분할 수 있습니다." :
                "포인트를 회수해도 모험가 레벨과 경험치는 그대로 유지됩니다.";
            Present(historyPage, close);
        }
    }
}

using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    public sealed partial class InventoryDesk
    {
        public Button discard, trayDiscard, discardAccept, discardCancel;
        public GameObject discardPrompt;
        public TMP_Text discardName, discardHint;
        public Image[] promptIcons;
        public TMP_Text promptOverflow;

        BagItem discardTarget;
        bool choosingDiscard,leavingLoot,resettingLoot;
        TMP_Text promptQuestion,acceptLabel,cancelLabel;
        public bool LeavingLoot=>leavingLoot && discardPrompt.activeSelf && Show.root.HasModal;

        void BindDiscard()
        {
            promptQuestion=discardName.transform.parent.Find("Confirm").GetComponent<TMP_Text>();
            acceptLabel=discardAccept.GetComponentInChildren<TMP_Text>(true);
            cancelLabel=discardCancel.GetComponentInChildren<TMP_Text>(true);
            discard.onClick.AddListener(() => AskDiscard(Selected));
            trayDiscard.onClick.AddListener(ToggleDiscard);
            discardCancel.onClick.AddListener(CloseDiscard);
            discardAccept.onClick.AddListener(ConfirmDiscard);
        }

        void ToggleDiscard()
        {
            if (!Sorting || Reward || Show.root.HasModal || Show.root.Dragging) return;
            SetDiscardMode(!choosingDiscard);
            Note(choosingDiscard ? "가방에서 버릴 아이템을 고르세요." : "버리기를 취소했습니다.");
        }

        void SetDiscardMode(bool active)
        {
            if (choosingDiscard == active) return;
            choosingDiscard = active;
            trayDiscard.GetComponentInChildren<TMP_Text>().text = active ? "버리기 취소" : "버리기";
        }

        System.Action<bool> answer;
        internal void AskTrade(BagItem item,bool sale,int price,System.Action<bool> respond)
        {
            if(Show.root.CapturesGameInput || answer!=null)return;
            leavingLoot=false;
            discardTarget=null;
            answer=respond;
            Show.tooltip.Hide();
            string action=sale?"판매":"구매";
            promptQuestion.text=$"{price} G에 {action}하시겠습니까?";
            cancelLabel.text="취소";
            acceptLabel.text=action;
            discardName.text=item.Record.displayName+(item.Enhancement>0?"  +"+item.Enhancement:"");
            discardHint.text=sale?"판매한 물건은 이 상점에서 다시 살 수 있습니다.":"선택한 가방 칸에 넣습니다.";
            PreviewItems(item,1);
            Show.root.OpenModal(discardPrompt,discardCancel.gameObject);
        }
        internal bool CancelPrompt(){
            if(!discardPrompt || !discardPrompt.activeSelf || !Show.root.HasModal)return false;
            CloseDiscard();
            return true;
        }
        internal bool CancelTrade(){
            if(answer==null)return false;
            CloseDiscard();
            return true;
        }

        void CloseDiscard()
        {
            if (discardPrompt.activeSelf && Show.root.HasModal) Show.root.CloseModal();
            leavingLoot=resettingLoot=false;
            discardTarget = null;
            SetDiscardMode(false);
            var pending=answer;
            answer=null;
            pending?.Invoke(false);
        }

        void PreviewItems(BagItem single, int total)
        {
            int count = Mathf.Min(total, promptIcons.Length);
            int shown = total > count ? count - 1 : count;
            int index = 0;
            for (int i = 0; i < promptIcons.Length; i++)
            {
                var image = promptIcons[i];
                var slot = (RectTransform)image.transform.parent;
                slot.gameObject.SetActive(i < count);
                slot.anchoredPosition = new Vector2((i - (count - 1) * .5f) * 100.8f, 70.8f);
                image.sprite = null;
                image.enabled = false;
            }
            promptOverflow.gameObject.SetActive(total > shown);
            promptOverflow.text = total > shown ? "+" + (total - shown) : "";

            void Add(BagItem item)
            {
                if (index >= shown) return;
                var image = promptIcons[index++];
                var sprite = library.Find(item)?.sprite;
                image.sprite = sprite ? sprite : item.Data.Icon;
                image.enabled = image.sprite;
            }
            if(resettingLoot){
                foreach(var item in arrangement.Offers)if(arrangement.Contains(item))Add(item);
                foreach(var item in arrangement.Owned)if(Moved(item))Add(item);
            }
            else if (single != null) Add(single);
            else
            {
                // Include belongings taken out of the bag first, then offers across all pages.
                foreach (var item in unpacked) Add(item);
                foreach (var item in arrangement.Offers)
                    if (!arrangement.Contains(item)) Add(item);
            }
        }

        bool Moved(BagItem item)
        {
            var original=Live.Find(item.Uid);
            return !arrangement.Contains(item) || original==null ||
                item.Position!=original.Position || item.QuarterTurns!=original.QuarterTurns;
        }

        int ChangedCount()
        {
            int count=arrangement.Taken;
            foreach(var item in arrangement.Owned)if(Moved(item))count++;
            return count;
        }

        void AskToReset()
        {
            if(!Sorting || committing || Show.root.CapturesGameInput)return;
            if(!Reward){ResetTray();return;}
            int changed=ChangedCount();
            if(changed==0 && !floorMoved)return;
            resettingLoot=true;
            leavingLoot=false;
            discardTarget=null;
            Show.tooltip.Hide();
            discardName.text="배치 초기화";
            PreviewItems(null,changed);
            promptQuestion.text="가방과 전리품 배치를 되돌릴까요?";
            discardHint.text="이미 챙긴 금화는 그대로 남습니다.";
            cancelLabel.text="취소";
            acceptLabel.text="초기화";
            Show.root.OpenModal(discardPrompt,discardCancel.gameObject);
        }

        void AskToLeave()
        {
            if(!Reward || committing || Show.root.CapturesGameInput)return;
            int left=arrangement.Offers.Count-arrangement.Taken;
            if(left==0 && unpacked.Count==0){CommitTray();return;}
            leavingLoot=true;
            discardTarget=null;
            Show.tooltip.Hide();
            discardName.text=unpacked.Count>0?$"내 물건 {unpacked.Count}개    ·    전리품 {left}개":$"남은 전리품 {left}개";
            PreviewItems(null, unpacked.Count + left);
            promptQuestion.text=Show.Run?"바닥에 남은 아이템은 모두 사라집니다.":"바닥에 있는 아이템은 모두 사라집니다.";
            discardHint.text=Show.Loot?.HasCoins==true?"금화는 모두 챙깁니다. 이대로 이동할까요?":"가방에 담은 물건만 챙겨서 이동할까요?";
            cancelLabel.text="다시 살펴보기";
            acceptLabel.text="이대로 이동";
            Show.root.OpenModal(discardPrompt,discardCancel.gameObject);
        }

        void AskDiscard(BagItem item)
        {
            if (item!=null && !item.CanRemove) { Note(item.Locked?"상점에 도착하면 봉인이 풀려요.":"주머니에 회복약이 남아 있어요.");return; }
            if (Reward || item == null || Expanding || committing || Show.root.CapturesGameInput ||
                Model.Find(item.Uid) != item) return;
            if (choosingDiscard){
                SetDiscardMode(false);
                Note("클릭해서 담거나 원하는 칸으로 끌어 놓으세요.");
            }
            Show.tooltip.Hide();
            leavingLoot=false;
            promptQuestion.text="이 아이템을 버릴까요?";
            cancelLabel.text="취소";
            acceptLabel.text="버리기";
            discardTarget = item;
            PreviewItems(item, 1);
            discardName.text = item.Record.displayName + (item.Enhancement > 0 ? " +" + item.Enhancement : "")
                + $"  <size=65%> ·   {Count(item)}칸</size>";
            discardHint.text = Sorting ? "변경을 확정하기 전까지 취소할 수 있습니다." : "버리면 되돌릴 수 없습니다.";
            Show.root.OpenModal(discardPrompt, discardCancel.gameObject);
        }

        void ConfirmDiscard()
        {
            if (!discardPrompt.activeSelf || !Show.root.HasModal) return;
            if(answer!=null){
                var pending=answer;
                answer=null;
                CloseDiscard();
                pending(true);
                return;
            }
            if(resettingLoot){
                CloseDiscard();
                ResetTray();
                return;
            }
            if(LeavingLoot){
                CloseDiscard();
                CommitTray();
                return;
            }
            var item = discardTarget;
            CloseDiscard();
            if (item == null || Model.Find(item.Uid) != item || Expanding || committing) return;
            if (Sorting)
            {
                if (arrangement.Discard(item)) Note("변경을 확정하면 이 아이템을 버립니다.");
            }
            else if (Model.Remove(item))
            {
                SelectionChanged?.Invoke(null);
                PlayBag(sounds?sounds.discard:null,Show.root.style.sounds.hit);
                Note(item.Record.displayName + " 아이템을 버렸습니다.");
            }
        }
    }
}

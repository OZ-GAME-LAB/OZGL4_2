using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    public sealed partial class MemoryLoom
    {
        [Serializable] sealed class UnlockRow
        {
            public GameObject root;
            public Image icon;
            public TMP_Text name, kind, state, fee;
            public Button buy;
            public int itemId;
            public long price;
        }

        [SerializeField] GameObject catalogue;
        [SerializeField] UnlockRow[] listings = new UnlockRow[5];
        [SerializeField] Button previousPage, nextPage;
        [SerializeField] TMP_Text pageNo, summary;
        readonly List<ItemAppearance> listed = new();
        IItemUnlocks unlocks;
        int pageIndex, pendingItem;
        long quoted, revision;
        bool HasCatalogue => catalogue && unlocks != null;
        bool ShowingItems => tab == 2 && HasCatalogue;

        void InitCatalogue()
        {
            if (!catalogue) return;
            Listen(previousPage, () => Browse(-1));
            Listen(nextPage, () => Browse(1));
            foreach (var row in listings) Listen(row.buy, () => AskUnlock(row));
        }

        void Browse(int offset)
        {
            if (Root.NavigationScope != room.transform) return;
            pageIndex += offset;
            Root.PlayButton();
            ListOffers();
        }

        void ListOffers()
        {
            listed.Clear();
            int owned = 0;
            if (unlocks != null)
            {
                foreach (var art in library.entries)
                {
                    if (!art.item || !art.sprite) continue;
                    int id = art.item.Data.id;
                    if (!unlocks.TryGetPrice(id, out var price) || price < 0) continue;
                    listed.Add(art);
                    if (unlocks.IsUnlocked(id)) owned++;
                }
            }
            int pages = Mathf.Max(1, Mathf.CeilToInt((float)listed.Count / listings.Length));
            pageIndex = Mathf.Clamp(pageIndex, 0, pages-1);
            pageNo.text = $"{pageIndex+1}  /  {pages}";
            previousPage.interactable = pageIndex > 0;
            nextPage.interactable = pageIndex + 1 < pages;
            summary.text = listed.Count == 0 ? "해금할 아이템이 없어요." : $"해금 완료   {owned} / {listed.Count}";
            notice.text = plan.Dirty ? "강화를 먼저 적용하거나 취소해 주세요." : "해금한 아이템은 무한 모드에서 등장해요.";
            pending.text = plan.Dirty ? $"재봉실  {plan.Spent}개 사용" : "아이템별로 구매해요.";
            for (int i=0; i<listings.Length; ++i)
            {
                int index = pageIndex*listings.Length+i;
                var row = listings[i];
                row.root.SetActive(index < listed.Count);
                if (index >= listed.Count) continue;
                var art = listed[index];
                var data = art.item.Data;
                row.itemId = data.id;
                row.icon.sprite = art.sprite;
                row.name.text = data.displayName;
                row.kind.text = ItemText.Type(data);
                bool done = unlocks.IsUnlocked(row.itemId);
                bool ready = unlocks.TryGetPrice(row.itemId, out row.price) && row.price >= 0 && plan.Remaining >= row.price;
                row.state.text = done ? "해금 완료" : !ready ? "재봉실 부족" : plan.Dirty ? "변경 대기" : "구매 가능";
                row.state.color = done ? Ink("9FD7BF") : !ready ? Ink("EDAE8A") : gold;
                row.fee.text = done ? "보유 중" : row.price + "개로 해금";
                row.buy.interactable = !done && ready && !plan.Dirty;
            }
        }

        void AskUnlock(UnlockRow row)
        {
            if (!ShowingItems || submitting || plan == null || plan.Dirty || !row.buy.interactable ||
                Root.NavigationScope != room.transform) return;
            pendingItem = row.itemId;
            quoted = row.price;
            revision = ui.Run.Threads.Revision;
            title.text = "아이템을 해금할까요?";
            entries[0].label.text = row.name.text;
            entries[0].amount.text = $"재봉실 {quoted}개";
            LayoutReview(1);
            question.text = $"재봉실   {plan.Balance}개   →   {plan.Balance-quoted}개";
            accept.text = "해금하기";
            keep.text = "돌아가기";
            Root.PlayButton();
            Root.OpenModal(confirm.gameObject,no.gameObject);
            Size();
        }

        void Purchase()
        {
            if (revision != ui.Run.Threads.Revision || unlocks.IsUnlocked(pendingItem) ||
                !unlocks.TryGetPrice(pendingItem,out long price) || price != quoted)
            {
                Root.CloseModal();
                ReloadOffers();
                if (plan != null) notice.text = "가격이나 잔액이 바뀌었어요. 다시 확인해 주세요.";
                return;
            }
            if (!unlocks.TryUnlock(pendingItem,revision,out string reason))
            {
                question.text = string.IsNullOrWhiteSpace(reason) || reason.Length > 22 ? "해금하지 못했어요." : reason;
                return;
            }
            Root.CloseModal();
            Root.Play(Root.style.sounds.expand);
            ReloadOffers();
        }

        void ReloadOffers()
        {
            pendingItem = 0;
            CancelEdit();
            plan = growth.BeginEdit();
            if (plan == null || !plan.Valid(HasCatalogue))
            {
                CancelEdit();
                Root.CloseModal();
                Toast("강화 정보를 다시 확인해 주세요.");
                return;
            }
            Refresh(false);
        }

#if UNITY_EDITOR
        internal bool IsExample => growth is MemoryDraft;
        internal void PreviewUnlocks()
        {
            if (growth is not MemoryDraft draft || plan != null || !catalogue) return;
            unlocks ??= new UnlockPreview(draft,library);
            tabs[2].text.text = "아이템 해금";
            Show();
            if (plan != null) Select(2);
        }

        void BuildCatalogue()
        {
            catalogue = Box(board,"Unlocks",521,461,1042,922).gameObject;
            var p = catalogue.transform;
            for (int i=0; i<listings.Length; ++i)
            {
                var line = Box(p,"Offer "+(i+1),521,168+96*i,1042,96);
                if (i>0) Line(line,521,0,880);
                var icon = Fill(line,138,55,78,78,"FFFFFF");
                icon.preserveAspect = true;
                var row = listings[i] = new UnlockRow {
                    root=line.gameObject, icon=icon,
                    name=Label(line,"",365,35,342,46,28,"FFF0D0",true,TextAlignmentOptions.Left),
                    kind=Label(line,"",365,77,342,37,21,"DFCAB0",false,TextAlignmentOptions.Left),
                    state=Label(line,"",615,55,176,50,22)
                };
                row.buy = Command(line,"해금","secondary.215.66",836,55,232,62,22,out row.fee);
            }
            Line(p,521,613,880);
            summary=Label(p,"",290,656,390,56,22,"DFCAB0",false,TextAlignmentOptions.Left);
            previousPage=Command(p,"이전","secondary.106.58",645,656,106,52,20,out _);
            pageNo=Label(p,"",773,656,132,54,21);
            nextPage=Command(p,"다음","secondary.106.58",900,656,106,52,20,out _);
            catalogue.SetActive(false);
        }
#endif
    }
}

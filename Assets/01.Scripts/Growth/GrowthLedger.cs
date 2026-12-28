using System;
using GameLab.UI;

namespace OZGL4.Growth
{
    /// <summary>
    /// 영구 강화 구매와 아이템 해금 규칙.
    /// - 편집 중에는 단계와 쓸 재봉실만 계산하고, 적용할 때 재봉실 차감과 결과를 한 번에 저장한다.
    /// - 저장값을 읽을 수 없으면 아무것도 사거나 덮어쓰지 않는다.
    /// </summary>
    internal sealed class GrowthLedger : IMemoryGrowth, IItemUnlocks
    {
        // 강화 화면에 나오는 강화 수 (MemoryUpgrade 의 앞 8개, 자수 제외)
        const int UpgradeCount = 8;

        // 편집 한 번 동안 유지하는 임시 상태
        sealed class Draft
        {
            public ThreadWallet Wallet;
            public long Revision, Balance, Spent;
            public GrowthSave Save;
            public readonly int[] Saved = new int[UpgradeCount];
            public readonly int[] Ranks = new int[UpgradeCount];
        }

        readonly GrowthCatalog catalog;
        readonly Func<ThreadWallet> currentWallet;
        Draft draft;

        public GrowthLedger(GrowthCatalog catalog, Func<ThreadWallet> currentWallet)
        {
            this.catalog = catalog;
            this.currentWallet = currentWallet;
        }

        // ───────────── 강화 편집 ─────────────

        public MemoryGrowthView BeginEdit()
        {
            draft = null;
            for (int i = 0; i < UpgradeCount; i++)
                if (catalog.Find((MemoryUpgrade)i) == null) return null;
            if (!TryLoad(out ThreadWallet wallet, out GrowthSave save)) return null;

            var next = new Draft
            {
                Wallet = wallet, Revision = wallet.Revision, Balance = wallet.Balance, Save = save
            };
            for (int i = 0; i < UpgradeCount; i++)
                next.Ranks[i] = next.Saved[i] = RankOf(save, (MemoryUpgrade)i);
            draft = next;
            return Read();
        }

        public MemoryGrowthView Preview(MemoryEdit edit)
        {
            if (draft == null) return null;
            int i = (int)edit.Upgrade;
            bool known = i >= 0 && i < UpgradeCount;
            switch (edit.Action)
            {
                case MemoryAction.Increase:
                    if (!known || !Increase(i)) return null;
                    break;
                case MemoryAction.Decrease:
                    if (!known || !Decrease(i)) return null;
                    break;
                case MemoryAction.Reset:
                    draft.Saved.CopyTo(draft.Ranks, 0);
                    draft.Spent = 0;
                    break;
                default:
                    return null;
            }
            return Read();
        }

        public bool TryApply(out long remaining, out string reason)
        {
            remaining = draft?.Balance ?? 0;
            reason = "변경한 강화가 없어요.";
            if (draft == null || !HasChanges()) return false;

            // 편집을 연 뒤 지갑이 바뀌었으면 저장하지 않는다
            reason = "재봉실이 바뀌었어요. 다시 열어 주세요.";
            if (!ReferenceEquals(draft.Wallet, currentWallet()) || draft.Wallet.Revision != draft.Revision) return false;

            // 실패해도 편집 상태가 남도록 사본에 기록
            reason = "강화를 저장하지 못했어요.";
            if (!GrowthSave.TryParse(draft.Save.ToJson(), out GrowthSave result)) return false;
            for (int i = 0; i < UpgradeCount; i++)
                if (draft.Ranks[i] != draft.Saved[i]) result.SetRank((MemoryUpgrade)i, draft.Ranks[i]);
            if (!draft.Wallet.TrySpend(draft.Spent, draft.Revision, result.ToJson())) return false;

            remaining = draft.Wallet.Balance;
            reason = null;
            draft = null;
            return true;
        }

        public void Cancel() => draft = null;

        bool Increase(int i)
        {
            GrowthCatalog.Upgrade data = catalog.Find((MemoryUpgrade)i);
            int next = draft.Ranks[i] + 1;
            if (data.Limit > 0 && next > data.Limit) return false;
            long cost = data.Cost(next);
            if (cost > draft.Balance - draft.Spent) return false;
            draft.Ranks[i] = next;
            draft.Spent += cost;
            return true;
        }

        // 이번 편집에서 올린 단계만 되돌릴 수 있다
        bool Decrease(int i)
        {
            if (draft.Ranks[i] <= draft.Saved[i]) return false;
            draft.Spent -= catalog.Find((MemoryUpgrade)i).Cost(draft.Ranks[i]);
            draft.Ranks[i]--;
            return true;
        }

        bool HasChanges()
        {
            for (int i = 0; i < UpgradeCount; i++)
                if (draft.Ranks[i] != draft.Saved[i]) return true;
            return false;
        }

        // 화면에 넘길 현재 편집 상태
        MemoryGrowthView Read()
        {
            var view = new MemoryGrowthView { Balance = draft.Balance, Spent = draft.Spent };
            for (int i = 0; i < UpgradeCount; i++)
            {
                var type = (MemoryUpgrade)i;
                GrowthCatalog.Upgrade data = catalog.Find(type);
                int rank = draft.Ranks[i];
                // 직업마다 시작 체력이 달라서 강화 화면에는 영구 강화로 늘어난 양만 보낸다.
                int baseline = type == MemoryUpgrade.Health ? data.baseValue : 0;
                view.Offers[type] = new MemoryOffer
                {
                    Rank = rank, Limit = data.Limit,
                    Current = data.Value(rank) - baseline, Next = data.Value(rank + 1) - baseline, Price = data.Cost(rank + 1),
                    Pending = rank > draft.Saved[i]
                };
            }
            return view;
        }

        // ───────────── 아이템 해금 ─────────────

        public bool IsUnlocked(int itemId)
        {
            itemId = WeaponTiers.UnlockId(itemId);
            return catalog.FindUnlock(itemId) == null || (TryLoad(out _, out GrowthSave save) && save.Owns(itemId));
        }

        public bool TryGetPrice(int itemId, out long price)
        {
            GrowthCatalog.Unlock data = catalog.FindUnlock(WeaponTiers.UnlockId(itemId));
            price = data == null ? 0 : data.price;
            return data != null;
        }

        public bool TryUnlock(int itemId, long expectedRevision, out string reason)
        {
            reason = "해금할 수 없는 아이템이에요.";
            GrowthCatalog.Unlock data = catalog.FindUnlock(WeaponTiers.UnlockId(itemId));
            if (data == null) return false;
            itemId = data.itemId;
            long price = data.price;

            reason = "해금 정보를 불러오지 못했어요.";
            if (!TryLoad(out ThreadWallet wallet, out GrowthSave save)) return false;

            reason = "이미 해금한 아이템이에요.";
            if (save.Owns(itemId)) return false;

            reason = "재봉실이 부족해요.";
            if (wallet.Balance < price) return false;

            reason = "해금을 저장하지 못했어요.";
            save.Own(itemId);
            if (!wallet.TrySpend(price, expectedRevision, save.ToJson())) return false;
            reason = null;
            return true;
        }

        // ───────────── 저장된 단계 읽기 ─────────────

        /// <summary>저장된 단계의 효과가 0단계보다 얼마나 큰지. 저장값을 읽을 수 없으면 0</summary>
        public int SavedBonus(MemoryUpgrade type)
        {
            GrowthCatalog.Upgrade data = catalog.Find(type);
            if (data == null || !TryLoad(out _, out GrowthSave save)) return 0;
            return (int)Math.Min(int.MaxValue, data.Value(RankOf(save, type)) - data.baseValue);
        }

        /// <summary>출발 전 준비 (추가 칸, 무료 교체, 휴식처 마력 부여 추가 횟수)</summary>
        public AdventurePreparation ReadPreparation() => new AdventurePreparation(
            SavedBonus(MemoryUpgrade.BagCells), SavedBonus(MemoryUpgrade.ShopRefresh),
            SavedBonus(MemoryUpgrade.Enchant) > 0, SavedBonus(MemoryUpgrade.Health), SavedBonus(MemoryUpgrade.Mana));

        // 데이터에서 최대 단계를 줄여도 화면과 효과가 최대 단계를 넘지 않게 한다
        int RankOf(GrowthSave save, MemoryUpgrade type)
        {
            int limit = catalog.Find(type).Limit, rank = save.Rank(type);
            return limit > 0 ? Math.Min(limit, rank) : rank;
        }

        bool TryLoad(out ThreadWallet wallet, out GrowthSave save)
        {
            save = null;
            wallet = currentWallet();
            return wallet != null && wallet.Available && GrowthSave.TryParse(wallet.GrowthSave, out save);
        }
    }
}

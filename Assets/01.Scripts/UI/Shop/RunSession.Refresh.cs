using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        public IItemUnlocks Unlocks { get; set; }

        bool CanStock(ItemData item) => Unlocks == null || Unlocks.IsUnlocked(item.Data.id);

        internal bool RefreshMarket()
        {
            if (Route != "shop" || trading || RefreshesLeft <= 0 || Root.CapturesGameInput ||
                !market.CanRefresh()) return false;

            if (!market.ReplaceGoods(OpenStock(refresh: true))) return false;
            Progress.SpendRefresh();
            market.PresentRefresh(RefreshesLeft);
            if (!Root.PlayContact(Root.Sounds?.restock, 1.08f)) Root.PlayButton();
            return true;
        }
    }

    public sealed partial class MerchantCounter
    {
        Button refresh;
        TMP_Text refreshLabel;
        internal void PresentRefresh(int remaining)
        {
            // A resumed run can enter its first shop with all exchanges spent.
            if (!refresh)
            {
                var template = Resources.Load<Button>("GameLab/ShopRefresh");
                if (!template) return;
                refresh = Instantiate(template, stock.transform, false);
                // 반대쪽 거래 버튼과 같은 높이에 맞춘다. 소진 안내도 이 기준점을 쓴다.
                ((RectTransform)refresh.transform).anchoredPosition += Vector2.down * 72;
                refreshLabel = refresh.GetComponentInChildren<TMP_Text>(true);
                refresh.onClick.AddListener(() => { if (show && show.Run) show.Run.RefreshMarket(); });
            }
            if (!refresh) return;
            refresh.gameObject.SetActive(remaining > 0);
            refreshLabel.text = $"무료 교체   {remaining}회";
        }

        internal bool CanRefresh()
        {
            return isActiveAndEnabled && interactive && show && counter.gameObject.activeInHierarchy &&
                   shelf != null && !player.IsExpanding && !receipt.Pending;
        }

        internal bool ReplaceGoods(MerchantStock next)
        {
            if (next == null) { Idle("새로 진열할 상품이 없어요."); return false; }
            Clear();
            Draw();
            Idle("상품을 새로 채웠어요.");
            return true;
        }
    }
}

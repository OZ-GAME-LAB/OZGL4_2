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
                !market.TryGetRefreshStock(out var current)) return false;

            var next = OpenStock(current);
            if (!market.ReplaceGoods(next)) return false;

            RefreshesLeft--;
            market.PresentRefresh(RefreshesLeft);
            Root.PlayButton();
            return true;
        }
    }

    public sealed partial class MerchantCounter
    {
        Button refresh;
        TMP_Text refreshLabel;
        internal void PresentRefresh(int remaining)
        {
            if (!refresh && remaining > 0)
            {
                var template = Resources.Load<Button>("GameLab/ShopRefresh");
                if (!template) return;
                refresh = Instantiate(template, stock.transform, false);
                refreshLabel = refresh.GetComponentInChildren<TMP_Text>(true);
                refresh.onClick.AddListener(() => { if (show && show.Run) show.Run.RefreshMarket(); });
            }
            if (!refresh) return;
            refresh.gameObject.SetActive(remaining > 0);
            refreshLabel.text = $"무료 교체   {remaining}회";
        }

        internal bool TryGetRefreshStock(out MerchantStock current)
        {
            current = shelf;
            return isActiveAndEnabled && interactive && show && counter.gameObject.activeInHierarchy &&
                   current != null && !player.IsExpanding && !receipt.Pending;
        }

        internal bool ReplaceGoods(MerchantStock next)
        {
            if (next == null) { Idle("새로 진열할 상품이 없어요."); return false; }
            Clear();
            shelf = next;
            Draw();
            Idle("상품을 새로 채웠어요.");
            return true;
        }
    }
}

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
                !market.isActiveAndEnabled || !market.ReplaceGoods(this)) return false;
            RefreshesLeft--;
            market.PresentRefresh(this);
            Root.PlayButton();
            return true;
        }
    }

    public sealed partial class MerchantCounter
    {
        Button refresh;
        TMP_Text refreshLabel;
        internal void PresentRefresh(RunSession run)
        {
            if (!refresh && run.RefreshesLeft > 0)
            {
                var template = Resources.Load<Button>("GameLab/ShopRefresh");
                if (!template) return;
                refresh = Instantiate(template, stock.transform, false);
                refreshLabel = refresh.GetComponentInChildren<TMP_Text>(true);
                refresh.onClick.AddListener(() => { if (show && show.Run) show.Run.RefreshMarket(); });
            }
            if (!refresh) return;
            refresh.gameObject.SetActive(run.RefreshesLeft > 0);
            refreshLabel.text = $"무료 교체   {run.RefreshesLeft}회";
        }

        internal bool ReplaceGoods(RunSession run)
        {
            if (!interactive || !show || !counter.gameObject.activeInHierarchy || shelf==null ||
                player.IsExpanding || show.root.HasModal) return false;
            var next = run.OpenStock(shelf);
            if (next == null) { Idle(); note.text="새로 진열할 상품이 없어요."; return false; }
            Clear();
            shelf = next;
            Draw();
            Idle();
            note.text="상품을 새로 채웠어요.";
            return true;
        }
    }
}

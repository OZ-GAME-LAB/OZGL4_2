using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class UiShowcase
    {
        void TradePreview()
        {
            if (!merchant || !merchant.ReadyToTrade) return;
            var request = currentPanel.requests;
            if (!request.Request(UiIntent.Trade, Current, merchant.RequestKey)) return;
            var order = merchant.BeginTrade(gold);
            BagItem received = null;
            bool success = order != null && !refuseNext && order.Commit(gold, out received);
            refuseNext = false;
            if (success) gold += order.Delta;
            if (order != null) merchant.FinishTrade(gold, received);
            if (success)
            {
                PresentWallet();
                PlayTrade(order.Delta);
            }
            request.Reply(request.Current.ticket, success);
        }

        internal void InspectAtForge(BagItem item)
        {
            if(!LiveBag || item==null || testBag.Inventory.Find(item.Uid)!=item)return;
            smithItem=item;
            if(history.Count>0 && samples.Resolve(history.Peek().route)?.screen=="forge"){Back();return;}
            forgeFromBag=true;
            Show("forge",true);
        }

        void ReforgePreview()
        {
            if(!forge.CanSubmit(gold))return;
            var item=forge.Selected;
            int price=forge.Price;
            if(refuseNext || !testBag.Inventory.TryEnhance(item,InventoryActions.MaxEnhancement)){
                refuseNext=false;
                forge.Reject();
                return;
            }
            gold-=price;
            PresentWallet();
            forge.Complete(gold);
        }

        void RestPreview()
        {
            int before=previewHP;
            previewHP=48;
            Show("rest/full",true);
            if(before<previewHP)PlayRest(before);
        }
    }
}

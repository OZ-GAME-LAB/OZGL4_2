using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class UiShowcase
    {
        void TradePreview()
        {
            if (!merchant || !merchant.ReadyToTrade) return;
            var request = currentPanel.requests;
            int delta = merchant.Delta;
            if (!request.Request(UiIntent.Trade, Current, merchant.RequestKey)) return;
            bool success = merchant.Confirm(gold, !refuseNext);
            refuseNext = false;
            if (success)
            {
                gold += delta;
                PresentWallet();
                PlayTrade(delta);
            }
            request.Reply(request.Current.ticket, success);
        }

        internal void InspectAtForge(BagItem item)
        {
            if(!LiveBag || item==null || testBag.Inventory.Find(item.Uid)!=item)return;
            smithItem=item;
            if(history.Count>0 && samples.Resolve(history.Peek())?.screen=="forge"){Back();return;}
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
            inventory.PlayEnhancement(item.Enhancement);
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

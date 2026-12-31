using System;
using Dungeon;
using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        float nextEnchant;
        internal int ExtraEnchants => Progress.ExtraEnchants;
        public int Attempts => Progress.Attempts;
        TMPro.TMP_Text restCount, enchantHeading, enchantBreakdown;
        RectTransform enchantTip;
        BagItem lastForged;
        bool forged=>lastForged!=null;
        MerchantCounter market;
        ForgeStation forge;
        void ResetServices()
        {
            market=Array.Find(ui.panels,p=>p.screenId=="shop").GetComponent<MerchantCounter>();
            forge=Array.Find(ui.panels,p=>p.screenId=="forge").GetComponent<ForgeStation>();
            rooms.Market.Reset();
            market.ResetStock();
            Progress.EndRest();
            lastForged=null;
        }

        void BeginRest()
        {
            Progress.BeginRest(rooms.upgradesPerRest);
            nextEnchant = 0;
            lastForged = null;
        }

        void HideEnchantTip()
        {
            if (enchantTip && enchantTip.gameObject.activeSelf) enchantTip.gameObject.SetActive(false);
        }

        void CheckEnchantTip()
        {
            var label = Route switch { "rest" => restCount, "forge" => forge.card.category, _ => null };
            if (!label || !label.isActiveAndEnabled || label.textInfo.linkCount == 0 ||
                Root.CapturesGameInput || forge.Busy || UnityEngine.InputSystem.Mouse.current is not { } mouse ||
                TMPro.TMP_TextUtilities.FindIntersectingLink(label, mouse.position.ReadValue(), null) < 0)
            {
                HideEnchantTip();
                return;
            }
            if (!enchantTip)
                enchantTip = ThreadBadge.CreateBalanceTip(Root.tooltipLayer, out enchantHeading, out enchantBreakdown);
            if (!enchantTip.gameObject.activeSelf)
            {
                enchantHeading.text = $"마력 부여     {Attempts}회";
                enchantBreakdown.text = $"휴식처 기본   {Progress.RestEnchants}회\n영구 강화   +{ExtraEnchants}회";
                enchantTip.gameObject.SetActive(true);
                enchantTip.SetAsLastSibling();
            }
            BattleItemTip.PlaceByPointer(enchantTip, label.canvas, label.rectTransform);
        }

        void EnterShop(MapNode node,Action leave)
        {
            finishRoom=leave;
            rooms.Market.Reset();
            market.ResetStock();
            ui.Show("shop");
        }

        void PresentServiceHeader()
        {
            SetLabels("panel_j-header_0",Endless ? $"{loop}회차   ·   "+(Floor==0?"던전 입구":$"제{Floor}층") : Floor==0?"던전 입구":$"제{Floor}층   /   {map.Data.FloorCount}층");
        }

        void PresentShop(BagItem item, bool selling)
        {
            market.Open(ui, Wallet.Gold, false, false);
            market.PresentRefresh(RefreshesLeft);
            market.RestoreSelection(item, selling);
            RunRoomView.ReturnLink(Page.Find("control_j-btn_4"));
        }

        void PresentForge(BagItem item)
        {
            forge.Open(ui, item ?? lastForged, Wallet.Gold, false);
            var back = Page.Find("control_j-btn_2");
            back.control.command = "forge-back";
            RunRoomView.ReturnLink(back);
            var submit = Page.Find("control_j-btn_3").anchor;
            submit.anchoredPosition = new Vector2(((RectTransform)forge.card.transform).anchoredPosition.x, submit.anchoredPosition.y);
        }

        void LeaveForge()
        {
            if(forge.Busy)return;
            if(forged)Depart();
            else ui.Show("rest");
        }

        bool ServiceCommand(string screen, string key)
        {
            switch(screen){
                case "map":return MapCommand(key);
                case "shop":
                    if(key=="trade"){Trade();return true;}
                    if(key=="go:map"){Depart();return true;}
                    break;
                case "forge":
                    if(forge.Busy)return true;
                    if(key=="forge-back"){LeaveForge();return true;}
                    if(key!="forge")break;
                    if(finishRoom==null || Attempts<=0 || Time.unscaledTime < nextEnchant || !forge.CanSubmit(Wallet.Gold))return true;
                    var chosen=forge.Selected;
                    if(!Progress.Enhance(chosen)){forge.Reject();return true;}
                    // 연출을 건너뛸 때도 한 번의 더블 클릭으로 두 횟수를 쓰지 않는다.
                    nextEnchant = Time.unscaledTime + .3f;
                    bool first = !forged;
                    lastForged=chosen;
                    RunRoomView.ReturnLink(Page.Find("control_j-btn_2"));
                    forge.Complete(Wallet.Gold);
                    if(first)AfterForge();
                    return true;
            }
            return false;
        }
        bool trading;
        internal void Trade()
        {
            if(trading || ui.Current!="shop")return;
            trading=true;
            try{
                var order = market.BeginTrade(Wallet.Gold);
                if (order == null) return;

                int change = order.Delta;
                var kind = order.Item.Record.category;
                if (order.WeaponExchange)
                {
                    int count = order.ExchangeWeapons(NewWeapons());
                    market.FinishExchange(count);
                    if (count == 0) return;
                }
                else
                {
                    if (!order.Commit(Wallet, out var received))
                    {
                        market.FinishTrade(Wallet.Gold, null);
                        return;
                    }
                    if (CountsForBags && !order.Selling)
                    {
                        if (order.BuyingNew && kind == ItemCategory.Consumable) received.DeliveryLoop = loop;
                        CheckShards(received);
                    }
                    if(order.BuyingNew && !order.Selling)BoughtItem(order.Item.Record.FamilyId);
                    market.FinishTrade(Wallet.Gold, received);
                }
                AtMarket(change,kind);
                Status();
                if(journey)journey.TradeChange(change);
                var clip = order.WeaponExchange ? Root.Sounds.exchange :
                    order.Selling ? Root.Feedback.sale : Root.Sounds.purchase;
                if (clip) Root.PlayContact(clip, order.WeaponExchange ? .96f : .94f);
                else Root.Play(Root.Sounds.select);
            }
            finally{trading=false;}
        }
    }
}

using System;
using Dungeon;
using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        [Header("휴식처 강화")]
        [Min(1)] public int upgradesPerRest=1;
        public int Attempts {get;private set;}
        BagItem lastForged;
        bool forged=>lastForged!=null;
        MerchantCounter market;
        ForgeStation forge;
        void ResetServices()
        {
            market=Array.Find(ui.panels,p=>p.screenId=="shop").GetComponent<MerchantCounter>();
            forge=Array.Find(ui.panels,p=>p.screenId=="forge").GetComponent<ForgeStation>();
            market.ResetStock();
            lastForged=null;
        }

        void BeginRest(){Attempts=Mathf.Max(1,upgradesPerRest);lastForged=null;}

        void EnterShop(MapNode node,Action leave)
        {
            finishRoom=leave;
            market.ResetStock();
            ui.Show("shop");
        }

        void PresentService(BagItem item,bool selling)
        {
            switch(ui.active.screen)
            {
                case "shop":
                    market.Open(ui,Wallet.Gold,false,false);
                    market.PresentRefresh(RefreshesLeft);
                    market.RestoreSelection(item,selling);
                    break;
                case "forge":
                    forge.Open(ui,item??lastForged,Wallet.Gold,false);
                    Button(2,OpeningEnchant?(forged?"던전 입장":"강화 없이 출발"):forged?UiShowcase.MapReturnCaption:"휴식처로 돌아가기","forge-back");
                    break;
                case "map":PresentMap();break;
            }
        }
        void LeaveForge()
        {
            if(forge.Busy)return;
            if(OpeningEnchant)
            {
                if(!ui.visits || !ui.visits.Depart(DepartEnchant)) DepartEnchant();
                return;
            }
            if(forged)Depart();
            else ui.Show("rest");
        }

        bool ServiceBack()
        {
            if(ui.active.screen!="forge")return false;
            LeaveForge();
            return true;
        }
        bool ServiceCommand(string key)
        {
            switch(ui.active.screen){
                case "map":return MapCommand(key);
                case "shop":
                    if(key=="trade"){Trade();return true;}
                    if(key=="go:map"){Depart();return true;}
                    break;
                case "forge":
                    if(forge.Busy)return true;
                    if(key=="forge-back"){LeaveForge();return true;}
                    if(key!="forge")break;
                    if(Attempts<=0 || !forge.CanSubmit(Wallet.Gold) || !CanEnchant(forge.Selected))return true;
                    var chosen=forge.Selected;
                    if(!Bag.TryEnhance(chosen,InventoryActions.MaxEnhancement)){forge.Reject();return true;}
                    lastForged=chosen;
                    Attempts--;
                    Button(2,OpeningEnchant?"던전 입장":UiShowcase.MapReturnCaption,"forge-back");
                    forge.Complete(Wallet.Gold);
                    if(!OpeningEnchant)AfterForge();
                    return true;
            }
            return false;
        }
        bool trading;
        internal void Trade()
        {
            if(trading || ui.Current!="shop" || !market.ReadyToTrade)return;
            trading=true;
            try{
                int change=market.Delta;
                var kind=market.Selected.Record.category;
                if(!market.Confirm(Wallet.Gold,Wallet.Gold+change>=0))return;
                if(change<0)Wallet.WithdrawUpTo(-change);
                else Wallet.Deposit(change);
                AtMarket(change,kind);
                Status();
                Root.Play(Root.style.sounds.select);
            }
            finally{trading=false;}
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Dungeon;
using OZGL4.Growth;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        static readonly int[] SpecialPrices={22,18,18,18,19,18,14,24,20,32,26,22,26,22};
        Button stockTab;
        string restVisit;
        int[] stocked=Array.Empty<int>();

        internal static int[] StockAt(int seed,bool late)
        {
            var random=new System.Random(seed);
            bool Rare(int i)=>i is 12006 or 15010 or 11029 or 11031;
            var early=ItemProgress.Specials.Where(i=>!Rare(i)).ToArray();
            for(int i=0;i<3;i++){
                int k=random.Next(i,early.Length);
                (early[k],early[i])=(early[i],early[k]);
            }
            if(!late)return new[]{early[0],early[1]};
            return new[]{early[2],ItemProgress.Specials.Where(Rare).ElementAt(random.Next(4))};
        }
        void ShowStock()
        {
            if(stockTab)stockTab.gameObject.SetActive(false);
            if(!TracksItems || !Endless || Floor is not (6 or 14) || map.Current.Type!=NodeType.Rest)return;
            if(restVisit!=EncounterKey)
            {
                restVisit=EncounterKey;
                int seed=loop;
                foreach(char c in RunGrowth.RunKey)seed=unchecked(seed*31+c);
                stocked=StockAt(seed,Floor==14).Where(RunGrowth.Owned).ToArray();
            }
            if(stocked.Length==0)return;
            if(!stockTab){
                var prefab=Resources.Load<GameObject>("GameLab/SpecialStock");
                stockTab=Instantiate(prefab,Page.transform,false).GetComponent<Button>();
                stockTab.onClick.AddListener(()=>{
                    if(ui.Current=="rest" && !Root.CapturesGameInput && stocked.Length>0)
                        ShowChoice(stocked,false);
                });
            }
            stockTab.gameObject.SetActive(true);
            stockTab.transform.SetAsLastSibling();
        }
        bool PackItem(ItemData item,bool commit)
        {
            using var plan=new BagInventory.Arrangement(Bag,new[]{item},1);
            return plan.Pack(plan.Offers[0]) && (!commit || plan.Commit(out _));
        }

        bool OfferExchange()
        {
            if(!TracksItems || !Endless || map.Current.Type==NodeType.Arena || Loot.RandomSlots.Count==0 ||
                RunGrowth.Exchanges.Count==0 || !GrowthSave.TryParse(Threads.GrowthSave,out var state))return false;
            var ids=state.trials.Where(i=>RunGrowth.Exchanges.Contains(i) && Art(i)?.item &&
                WeaponTiers.InSupply(Art(i).item.Data,Floor) && PackItem(Art(i).item,false)).ToArray();
            if(ids.Length==0)return false;
            StartCoroutine(AfterBagReady(ids));
            return true;
        }
        System.Collections.IEnumerator AfterBagReady(int[] ids)
        {
            while(resolving && Root.CapturesGameInput)yield return null;
            if(resolving)ShowChoice(ids,true);
        }

        void ShowChoice(int[] ids,bool exchange)
        {
            var view=Instantiate(Folio.choice,Root.popupLayer,false);
            view.enabled=false;
            var row=view.accept.transform.parent;
            var next=row.Find("Next").GetComponent<Button>();
            var offer=row.Find("Offer").GetComponent<Button>();
            var slots=exchange?Loot.RandomSlots:null;
            int index=0,take=0;
            bool closed=false;
            void Show()
            {
                int id=ids[index];
                var art=Art(id);
                view.heading.Present(new BagItem(0,art.item,Vector2Int.zero),art.sprite);
                string count=ids.Length>1?$"  {index+1}/{ids.Length}":"";
                view.action.text=exchange?"교환":"구매";
                view.cancel.GetComponentInChildren<TMP_Text>(true).text=exchange?"건너뛰기":"돌아가기";
                if(exchange)
                {
                    var slot=slots[take];
                    view.question.text="첫 교환"+count+"   ·   전리품 한 개와 교환";
                    view.total.text=$"내줄 물건   {slot.chest.items[slot.index].Data.displayName}   {take+1}/{slots.Count}";
                }
                else
                {
                    int price=SpecialPrices[Array.IndexOf(ItemProgress.Specials,id)];
                    bool fits=PackItem(art.item,false);
                    view.question.text=$"휴식처 특수품{count}   ·   {price} G";
                    view.total.text=!fits?"가방에 빈자리가 부족해요.":Gold<price?$"{price-Gold} G 부족":$"소지 골드   {Gold} G  →  {Gold-price} G";
                    view.accept.interactable=fits && Gold>=price;
                }
            }
            void Close(bool accept,bool skip)
            {
                if(closed)return;
                int id=ids[index];
                if(exchange && (accept || skip))
                {
                    if(!ItemProgress.Update(Threads,s=>s.trials.RemoveAll(i=>ids.Contains(i))>0))
                    {view.total.text="저장하지 못했어요. 다시 시도해 주세요.";return;}
                    RunGrowth.Exchanges.ExceptWith(ids);
                    if(accept){
                        var slot=slots[take];
                        slot.chest.items[slot.index]=Art(id).item;
                    }
                }
                else if(accept)
                {
                    int price=SpecialPrices[Array.IndexOf(ItemProgress.Specials,id)];
                    if(ui.Current!="rest" || !stocked.Contains(id) || Gold<price || !PackItem(Art(id).item,true))
                    {Show();return;}
                    Wallet.WithdrawUpTo(price);
                    BoughtItem(id);
                    stocked=Array.Empty<int>();
                    stockTab.gameObject.SetActive(false);
                    Root.Play(Root.Sounds.purchase);
                    Status();
                }
                closed=true;
                Root.CloseModal();
                Destroy(view.gameObject);
                if(exchange)PresentChest();
            }
            next.gameObject.SetActive(ids.Length>1);
            offer.gameObject.SetActive(exchange && slots.Count>1);
            next.onClick.AddListener(()=>{index=(index+1)%ids.Length;Show();});
            offer.onClick.AddListener(()=>{take=(take+1)%slots.Count;Show();});
            view.accept.onClick.AddListener(()=>Close(true,false));
            view.cancel.onClick.AddListener(()=>Close(false,true));
            view.page.alpha=1;
            Root.OpenModal(view.gameObject,view.cancel.gameObject,()=>Close(false,false));
            Show();
        }
    }
}

using System.Linq;
using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        // 현재 전투 수신기 기준. 첫 전투 전에는 미연결 몬스터 효과만 제외
        internal bool PendingEffect(ItemRecord item)
        {
            if(battle?.Pack!=null && item.Effect is EffectKey.Burn or EffectKey.Weaken or EffectKey.Boost)return false;
            if(!OZGL4.BattleCore.BattleStatus.TryCreate(item.Effect,item.value,item.duration,out var status))return false;
            return battle!=null && !battle.Statuses.CanApply(status,out _);
        }

        internal int Gold => Wallet.Gold;
        internal MerchantStock CurrentStock => rooms.Market.Stock;

        // 아이콘과 해금 여부만 걸러서 상점에 넘긴다.
        ItemData[] Goods() => ui.inventory.library.entries
            .Where(e => e.item && e.sprite && CanStock(e.item)).Select(e => e.item).ToArray();

        internal MerchantStock OpenStock(bool refresh = false)
        {
            if (!refresh && CurrentStock != null) return CurrentStock;
            return rooms.Market.Open(Goods(), Floor, map.Data?.FloorCount ?? 0, Bag, Wallet.Gold, PendingEffect, ExtraStock());
        }

        ItemData[] NewWeapons() => rooms.Market.Weapons(Goods(), Floor, map.Data?.FloorCount ?? 0);
    }

    public sealed partial class MerchantCounter
    {
        bool Unavailable(BagItem item,bool sale)=>show.Run && !sale && show.Run.PendingEffect(item.Record);
        bool Fits(BagGrid src,BagItem item,Vector2Int at,ItemRecord shape)
        {
            var target=src.PreviewGrid;
            if(src==bag.grid){
                return target==src?player.CanPlace(shape,at,item):target==stock && item.CanRemove && item.Record.category!=ItemCategory.Event && Stock.CanPlace(shape,at);
            }
            return target==bag.grid && !Unavailable(item,false) && shelf.Price(item)<=wallet && player.CanPlace(shape,at);
        }

        void StartMove(BagItemView v)
        {
            show.tooltip.Hide();
            Idle();
            show.inventory.LiftSound();
            bool sell=v.owner==bag.grid;
            var item=v.entry.source;
            Detail(item);
            int amount=shelf.Price(item);
            string help=sell?"가방 안에서 옮기거나 진열대에 놓으세요.":"살 물건을 가방에 놓으세요.";
            string error=sell && item.Bottles>0?"회복약을 다 쓰면 판매할 수 있어요.":
                Unavailable(item,sell)?"전투 효과 준비 중 · 구매 불가":
                !sell && amount>wallet?$"{amount-wallet} G 더 필요해요.":null;
            Quote(sell?"판매가":"구매가",amount+" G",error??help,error!=null);
        }
        void StopMove(BagItemView v,bool valid)
        {
            if(valid)return;
            Idle();
            if(v.owner==stock)Choose(v.entry.source,false);
        }
        void PlaceGoods(BagItem item,BagItem pose)=>Ask(item,pose,false);
        void PlaceOwned(BagItem item,BagItem pose)
        {
            if(bag.grid.PreviewGrid==stock){Ask(item,pose,true);return;}
            if(!player.TryMoveAs(item,pose))return;
            Draw();
            bag.Received(item);
            Idle();
            show.inventory.PutSound(item);
        }
        void Ask(BagItem item,BagItem pose,bool sale)
        {
            Choose(item,sale,pose);
            if(!ReadyToTrade)return;
            var pending=offer;
            show.tooltip.Hide();
            receipt.transform.SetParent(show.root.popupLayer,false);
            receipt.Ask(show.root,item,show.inventory.library.Find(item)?.sprite,sale,offer.Amount,wallet,yes=>{
                if(pending!=offer || !show)return;
                if(yes)show.Run.Trade();
                else Idle();
            });
        }
    }
}

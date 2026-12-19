using System;
using System.Linq;
using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        [Header("상점 임시 설정 · 초반 / 후반")]
        [Min(1)] public int largerShopFloor=10;
        public Vector2Int stockCount=new(7,14);
        public Vector2Int minimumSide=new(5,7);
        [Min(2)] public int basePrice=12, tierStep=8, consumablePrice=8;

        // 현재 전투 수신기 기준. 첫 전투 전에는 미연결 몬스터 효과만 제외
        internal bool PendingEffect(ItemRecord item)
        {
            if(battle?.Pack!=null && item.Effect is EffectKey.Burn or EffectKey.Weaken or EffectKey.Boost)return false;
            if(!OZGL4.BattleCore.BattleStatus.TryCreate(item.Effect,item.value,item.duration,out var status))return false;
            return battle!=null && !battle.Statuses.CanApply(status,out _);
        }

        readonly System.Random marketRoll=new();
        internal ItemData[] NewWeapons()=>ui.inventory.library.entries
            .Where(e=>e.item && e.sprite && e.item.Data.category==ItemCategory.Weapon)
            .Select(e=>e.item).OrderBy(_=>marketRoll.Next()).ToArray();

        internal MerchantStock OpenStock()
        {
            bool later=Floor>=largerShopFloor;
            int wanted=later?stockCount.y:stockCount.x;
            int side=Mathf.Clamp(later?minimumSide.y:minimumSide.x,3,12);
            Bag.ReleasePacts();
            var pool=ui.inventory.library.entries.Where(e=>e.item && e.sprite && e.item.Data.category!=ItemCategory.Event)
                .Select(e=>e.item).ToArray();
            // 첫 진열은 분류별 교차 배치
            var groups=pool.OrderBy(x=>marketRoll.Next()).OrderByDescending(x=>x.Data.category==ItemCategory.Weapon?0:later?(int)x.Data.tier:-(int)x.Data.tier)
                .GroupBy(x=>x.Data.category).SelectMany(g=>g.Select((data,i)=>(data,i)));
            var goods=groups.OrderBy(p=>p.i).Take(Mathf.Max(1,wanted)).Select(p=>p.data).ToArray();
            int Price(ItemData x)=>x.Data.category==ItemCategory.Consumable?consumablePrice:
                basePrice+(int)x.Data.tier*tierStep;
            return new MerchantStock(goods,goods.Select(Price).ToArray(),Bag,side,Price);
        }
    }

    public sealed partial class MerchantCounter
    {
        bool Unavailable(BagItem item,bool sale)=>show.Run && !sale && show.Run.PendingEffect(item.Record);
        void ConnectGrids(bool active)
        {
            if(!active)show.inventory.CancelTrade();
            Hook(bag.grid,stock,PlaceOwned);
            Hook(stock,bag.grid,PlaceGoods);
            void Hook(BagGrid src,BagGrid dst,Action<BagItem,BagItem> place){
                if(active){
                    src.TradePartner=dst;
                    src.CanDrop=(item,at,shape)=>Fits(src,item,at,shape);
                    src.DragStarted+=StartMove;
                    src.DragFinished+=StopMove;
                    src.Placed+=place;
                }else{
                    src.CancelDrag();
                    src.TradePartner=null;
                    src.CanDrag=false;
                    src.CanDrop=null;
                    src.DragStarted-=StartMove;
                    src.DragFinished-=StopMove;
                    src.Placed-=place;
                }
            }
        }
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
            Idle();
            show.inventory.LiftSound();
            bool sell=v.owner==bag.grid;
            var item=v.entry.source;
            title.text=NameOf(item);
            body.text=Effect(item);
            status.color=Ready;
            balance.text=(sell?"판매가    ":"구매가    ")+shelf.Price(item)+" G";
            if(sell)status.text="가방 안에서 옮기거나 보관함으로 끌어 판매하세요.";
            else if(Unavailable(item,false)){status.color=Blocked;status.text="전투 효과 준비 중 · 구매 불가";}
            else if(shelf.Price(item)>wallet){status.color=Blocked;status.text=(shelf.Price(item)-wallet)+" G 더 필요해요.";}
            else status.text="구매할 물건을 가방에 놓으세요.";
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
            show.inventory.AskTrade(item,sale,offer.Amount,yes=>{
                if(pending!=offer || !show)return;
                if(yes)show.Run.Trade();
                else Idle();
            });
        }
    }
}

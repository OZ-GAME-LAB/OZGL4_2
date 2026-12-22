using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        [Header("상점 · 후반 진열과 연계 상품 시작 층")]
        [Min(1)] public int largerShopFloor=10;
        public Vector2Int stockCount=new(7,14);
        public Vector2Int minimumSide=new(5,7);
        [Header("가격표에 없는 신규 상품의 기본가")]
        [Min(2)] public int basePrice=ItemSupplyTable.DefaultBase, tierStep=ItemSupplyTable.DefaultStep,
            consumablePrice=ItemSupplyTable.DefaultConsumable;

        // 현재 전투 수신기 기준. 첫 전투 전에는 미연결 몬스터 효과만 제외
        internal bool PendingEffect(ItemRecord item)
        {
            if(battle?.Pack!=null && item.Effect is EffectKey.Burn or EffectKey.Weaken or EffectKey.Boost)return false;
            if(!OZGL4.BattleCore.BattleStatus.TryCreate(item.Effect,item.value,item.duration,out var status))return false;
            return battle!=null && !battle.Statuses.CanApply(status,out _);
        }

        readonly System.Random marketRoll=new();
        float ShopProgress
        {
            get
            {
                int last = map.Data?.FloorCount > 2 ? map.Data.FloorCount - 1 : Mathf.Max(2, largerShopFloor);
                return Mathf.InverseLerp(1, last, Floor);
            }
        }

        int Retail(ItemData item) => ItemSupplyTable.Price(item.Data, basePrice, tierStep, consumablePrice);

        internal ItemData[] NewWeapons() => ItemSupplyTable.Weapons(ui.inventory.library.entries
            .Where(e => e.item && e.sprite && e.item.Data.category == ItemCategory.Weapon && CanStock(e.item))
            .Select(e => e.item), ShopProgress, marketRoll).ToArray();

        // 보스 직전까지 1·2·3티어 가중치 6:3:1 → 1:3:6. 품목 수가 많은 티어도 같은 기준으로 추첨
        static IEnumerable<ItemData> ShelfOrder(IEnumerable<ItemData> shuffled,float progress,System.Random rng)
        {
            int low=Mathf.RoundToInt(Mathf.Lerp(60,10,progress));
            var tiers=shuffled.GroupBy(x=>x.Data.tier).Select(group=>(
                weight:group.Key switch { ItemTier.Tier1=>low,ItemTier.Tier2=>30,_=>70-low },
                stock:new Queue<ItemData>(group))).ToArray();
            int total=tiers.Sum(t=>t.weight);
            while(total>0)
            {
                int n=rng.Next(total);
                foreach(var tier in tiers)
                {
                    if(tier.stock.Count==0)continue;
                    n-=tier.weight;
                    if(n>=0)continue;
                    yield return tier.stock.Dequeue();
                    if(tier.stock.Count==0)total-=tier.weight;
                    break;
                }
            }
        }

        internal MerchantStock OpenStock(MerchantStock previous = null)
        {
            bool later=Floor>=largerShopFloor;
            int wanted=later?stockCount.y:stockCount.x;
            int side=Mathf.Clamp(later?minimumSide.y:minimumSide.x,3,12);
            if (previous == null) Bag.ReleasePacts();
            var pool=ui.inventory.library.entries.Where(e=>e.item && e.sprite && e.item.Data.category!=ItemCategory.Event && CanStock(e.item))
                .Select(e=>e.item).ToArray();
            float progress = ShopProgress;
            IEnumerable<ItemData> Order(IGrouping<ItemCategory, ItemData> group) => group.Key switch
            {
                ItemCategory.Weapon => ItemSupplyTable.Weapons(group, progress, marketRoll),
                ItemCategory.Gem or ItemCategory.Armor or ItemCategory.Support => ShelfOrder(group, progress, marketRoll),
                _ => group
            };

            // 각 분류에서 하나씩 번갈아 진열. 연계 후보까지 같은 추첨 순서 사용.
            var ordered = pool.OrderBy(_ => marketRoll.Next()).GroupBy(x => x.Data.category)
                .SelectMany(g => Order(g).Select((data, index) => (data, index)))
                .OrderBy(p => p.index).Select(p => p.data).ToArray();
            if (previous != null)
            {
                // 이미 구매해서 비어 있는 칸도 직전 진열 목록에 포함
                var fresh = ordered.Where(x => !previous.WasDisplayed(x)).ToArray();
                if (fresh.Length == 0 && previous.RemainingProducts >= Mathf.Min(wanted,ordered.Length)) return null;
                if (fresh.Length >= wanted) ordered = fresh;
                else ordered = ordered.OrderBy(previous.WasDisplayed).ToArray();
            }
            var goods = ordered.Take(Mathf.Max(1, wanted)).ToArray();
            var recommendations = previous == null ? ordered : ordered.Where(x => !previous.WasDisplayed(x)).ToArray();
            var linked = later ? MarketCatalog.PreferLink(recommendations, goods, Bag, Wallet.Gold, Retail, PendingEffect) : null;
            return new MerchantStock(goods, Bag, Retail, side, linked, previous);
        }
    }

    public sealed partial class MerchantCounter
    {
        bool Unavailable(BagItem item,bool sale)=>show.Run && !sale && show.Run.PendingEffect(item.Record);
        void ConnectGrids(bool active)
        {
            if(!active)receipt.Cancel();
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

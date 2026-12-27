using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameLab.UI
{
    // 방문 단위 재고와 매입가
    internal sealed class MerchantStock
    {
        readonly Dictionary<BagItem,int> quotes=new();
        readonly HashSet<BagItem> originalWeapons=new();
        readonly HashSet<BagItem> buybacks=new();
        internal IEnumerable<BagItem> Buybacks => Grid.Items.Where(buybacks.Contains);
        readonly HashSet<int> displayed = new();
        internal bool WasDisplayed(ItemData item) => displayed.Contains(item.Data.id);
        internal int RemainingProducts => Grid.Items.Count - buybacks.Count;
        public BagInventory Grid {get;}
        public Vector2Int Extent {get;}

        readonly BagItem linkedItem;
        internal BagItem LinkedItem => Grid.Items.Contains(linkedItem) ? linkedItem : null;
        readonly System.Func<ItemData,int> retail;
        internal static MerchantStock Create(ItemData[] goods,BagInventory player,System.Func<ItemData,int> retail,
            int minSide=3,ItemData linked=null,MerchantStock previous=null)
        {
            BagInventory grid = null;
            var layout=goods.OrderByDescending(x=>x.Data.height)
                .ThenBy(x=>x.Data.height==1?(int)x.Data.category:0)
                .ThenBy(x=>x.Data.height==1?x.Data.id:0).ToList();
            var sold = previous?.Buybacks.ToArray() ?? System.Array.Empty<BagItem>();
            var keep = sold.Select(x=>x.Data).ToArray();
            int area=layout.Sum(x=>x.Data.ShapeText.Count(c=>c=='1')) + sold.Sum(x=>x.OccupiedCells().Count());
            float best=float.NegativeInfinity;
            // Leave enough room for a sale. Keep stock positions stable throughout a visit.
            int limit=Mathf.Max(10,minSide,Mathf.CeilToInt(Mathf.Sqrt(area+4))+3);
            for(int w=minSide;w<=limit;w++)
            for(int h=Mathf.Max(minSide,w-2);h<=Mathf.Min(w+1,limit);h++){
                if(w*h-area<4)continue;
                var candidate=new BagInventory{MaxWidth=w,MaxHeight=h};
                candidate.ResetGrid(w,h);
                if(!layout.All(item=>candidate.TryAdd(item,out _)))continue;
                if (sold.Length > 0)
                {
                    using var draft = new BagInventory.Arrangement(candidate,keep,keep.Length);
                    bool fit = true;
                    for (int i=0; i<sold.Length; ++i)
                    {
                        var copy = draft.Offers[i];
                        copy.CopyRotationFrom(sold[i]);
                        copy.Enhancement = sold[i].Enhancement;
                        copy.Kills = sold[i].Kills;
                        copy.Awakened = sold[i].Awakened;
                        if (!draft.Pack(copy)) { fit = false; break; }
                    }
                    if (!fit || !draft.Commit(out _)) continue;
                }
                int fits=0;
                foreach(var own in player.Items){
                    using var attempt=new BagInventory.Arrangement(candidate,new[]{own.Data},1);
                    if(attempt.Pack(attempt.Offers[0]))fits++;
                }
                float fill=(float)area/(w*h);
                float unit=Mathf.Min(81.6f,535f/Mathf.Max(w,h));
                float score=fits*6+unit*.07f-Mathf.Abs(fill-.79f)*10-Mathf.Abs(w-h)*.26f-(w<h?.5f:0);
                if(score<=best)continue;
                best=score;
                grid=candidate;
            }
            if (grid == null)
            {
                if (previous != null) return null;
                // 첫 입장에서는 진열에 실패해도 물건을 팔고 나갈 수 있도록 한다.
                grid = new BagInventory { MaxWidth = minSide, MaxHeight = minSide };
                grid.ResetGrid(minSide, minSide);
                goods = System.Array.Empty<ItemData>();
            }
            return new MerchantStock(grid, goods, retail, linked, previous, sold);
        }

        MerchantStock(BagInventory grid, ItemData[] goods, System.Func<ItemData,int> retail,
            ItemData linked, MerchantStock previous, BagItem[] sold)
        {
            this.retail=retail ?? throw new System.ArgumentNullException(nameof(retail));
            Grid = grid;
            Extent = new Vector2Int(grid.MaxWidth, grid.MaxHeight);
            var remaining=new List<BagItem>(Grid.Items.Take(goods.Length));
            for (int i=0; i<sold.Length; ++i)
            {
                var copy = Grid.Items[goods.Length+i];
                buybacks.Add(copy);
                quotes.Add(copy,previous.Price(sold[i]));
            }
            for(int i=0;i<goods.Length;i++){
                var item=remaining.Find(it=>it.Data==goods[i]);
                quotes.Add(item,retail(goods[i]));
                displayed.Add(item.Record.id);
                if (goods[i] == linked) linkedItem = item;
                if(item.Record.category==ItemCategory.Weapon)originalWeapons.Add(item);
                remaining.Remove(item);
            }
        }

        // Retain the exact quote for a buyback, including duplicate stacks with different ranks.
        // 판매한 장비와 재구매 가격은 유지
        internal int Exchange(BagInventory player,BagItem token,ItemData[] alternatives)
        {
            if (token==null || token.Record.Effect!=EffectKey.ArenaToken || player.Find(token.Uid)!=token ||
                player.IsExpanding || Grid.IsExpanding) return 0;
            var excluded=Grid.Items.Select(it=>it.Record.id).ToHashSet();
            var weapons=Grid.Items.Where(originalWeapons.Contains).OrderByDescending(it=>it.Size.x*it.Size.y).ToArray();
            int swaps=0;
            foreach(var old in weapons)
            {
                var next=alternatives.FirstOrDefault(x=>x && x.Data.category==ItemCategory.Weapon &&
                    !excluded.Contains(x.Data.id) && Grid.CanPlace(x.Data,old.Position,old));
                if(!next || !Grid.Remove(old))continue;
                if(!Grid.TryAddAt(next,old.Position,out var replacement))
                {
                    Grid.TryAddAt(old.Data,old.Position,out var restored);
                    if(restored!=null){quotes[restored]=Price(old);originalWeapons.Add(restored);}
                    quotes.Remove(old);
                    originalWeapons.Remove(old);
                    continue;
                }
                originalWeapons.Remove(old);
                quotes.Remove(old);
                quotes[replacement]=retail(next);
                excluded.Add(next.Data.id);
                displayed.Add(next.Data.id);
                swaps++;
            }
            if (swaps>0)player.Remove(token);
            return swaps;
        }
        public int Price(BagItem item)=>quotes.TryGetValue(item,out int price)?price:
            Mathf.Max(1,retail(item.Data)/2);

        public sealed class Offer : System.IDisposable
        {
            readonly MerchantStock shop;
            readonly BagInventory from,to;
            readonly BagInventory.Arrangement draft;
            readonly int rank;
            public readonly bool Selling;
            internal readonly bool BuyingNew;
            public readonly BagItem Item,Placement;
            public readonly int Amount;
            public bool Available=>from.Find(Item.Uid)==Item && Item.Enhancement==rank
                && !from.IsExpanding && draft!=null && draft.CanFinish;
            public bool WeaponExchange => Selling && Item.Record.Effect == EffectKey.ArenaToken;
            public int Delta => WeaponExchange ? 0 : Selling ? Amount : -Amount;

            public int ExchangeWeapons(ItemData[] alternatives)
            {
                return WeaponExchange ? shop.Exchange(from, Item, alternatives) : 0;
            }

            public Offer(MerchantStock shop,BagInventory player,BagItem item,bool selling,BagItem pose=null)
            {
                this.shop=shop;
                Item=item;
                rank=item.Enhancement;
                Selling=selling;
                BuyingNew=!selling && !shop.buybacks.Contains(item);
                Amount=shop.Price(item);
                from=selling?player:shop.Grid;
                to=selling?shop.Grid:player;
                if(!item.CanRemove || item.Record.category==ItemCategory.Event)return;
                if(from.IsExpanding || to.IsExpanding || from.Find(item.Uid)!=item
                    || rank<0 || rank>InventoryActions.MaxEnhancement
                    || (rank>0 && item.Record.category==ItemCategory.Consumable))return;
                draft=new BagInventory.Arrangement(to,new[]{item.Data},1);
                var copy=draft.Offers[0];
                copy.Enhancement=rank;
                copy.Kills=item.Kills;
                copy.Awakened=item.Awakened;
                int turns=(pose??item).QuarterTurns;
                for(int i=0;i<turns;i++)draft.Rotate(copy,1);
                bool packed = pose != null
                    ? draft.Pack(copy, pose.Position)
                    : (!selling && item == shop.LinkedItem && MarketCatalog.TryLink(draft)) || draft.Pack(copy);
                if (packed) Placement = copy;
            }

            public bool Commit(int gold,out BagItem received)
            {
                received=null;
                if(WeaponExchange || !Available || gold+Delta<0 || !draft.Commit(out _))return false;
                var added=to.ItemAt(Placement.OccupiedCells().First());
                if(!from.Remove(Item)){
                    to.Remove(added);
                    return false;
                }
                shop.quotes.Remove(Item);
                shop.buybacks.Remove(Item);
                if(Selling){shop.quotes[added]=Amount;shop.buybacks.Add(added);}
                received=added;
                return true;
            }
            public void Dispose()=>draft?.Dispose();
        }
    }
}

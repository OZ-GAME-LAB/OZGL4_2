using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 상점 양쪽 그리드에 견적 하나만 유지
    public sealed partial class MerchantCounter : MonoBehaviour
    {
        public TalkingBag bag;
        public BagGrid stock;
        public RectTransform counter;
        public ItemData[] products;
        public int[] prices;
        public Sprite room;
        public TMP_Text kind,title,body,status,balance,note;
        public InventorySelection outline;
        public Image preview;
        public BagInventory Stock=>shelf?.Grid;
        public BagItem Selected=>offer?.Item;
        public BagItem Destination=>offer?.Placement;
        public bool Selling=>offer?.Selling==true;
        internal int Delta=>offer?.Delta??0;
        internal string RequestKey=>(Selling?"sell/":"buy/")+Selected.Uid;
        readonly List<BagEntry> entries=new();
        UiShowcase show;
        BagInventory player;
        MerchantStock shelf;
        MerchantStock.Offer offer;
        UiWidget submit;
        int wallet;
        bool interactive;
        static readonly Color Ready=new Color32(177,218,189,255),Blocked=new Color32(243,165,125,255);
        const string Help="가방에서 팔 물건을, 상인 보관함에서 살 물건을 고르세요.";

        public void ResetStock(){Clear();shelf=null;}

        public void Open(UiShowcase owner,int money,bool saleExample,bool poor)
        {
            show=owner;
            wallet=money;
            interactive=!poor;
            player=owner.testBag.Inventory;
            shelf??=owner.Run?owner.Run.OpenStock():new MerchantStock(products,prices,player);
            var panel=owner.currentPanel;
            var scenery=panel.Find("room_journey_0");
            scenery.graphic.sprite=room;
            foreach(var t in scenery.texts)t.gameObject.SetActive(false);
            counter.gameObject.SetActive(true);
            bag.transform.parent.SetAsLastSibling();
            counter.SetAsLastSibling();
            bag.Configure(false,new Rect(492f,121.2f,336f,88.8f),"","가방 정리","",true);
            bag.ask.interactable=bag.fold.interactable=false;
            bag.Requested+=BagAction;
            if(show.Run)bag.mana.Display(show.Run.player.CurrentMp,show.Run.player.MaxMp);
            else bag.mana.Display(show.inventory.Target.Mana,PracticeTarget.MaxMana);
            bag.grid.CanDrag=stock.CanDrag=show.Run;
            if(show.Run)ConnectGrids(true);
            bag.grid.FitAllCells=stock.FitAllCells=true;
            bag.grid.Chosen+=Sell;
            stock.Chosen+=Buy;
            bag.grid.Inspected+=Inspect;
            stock.Inspected+=Inspect;
            bag.grid.CellClicked+=ClearAt;
            stock.CellClicked+=ClearAt;
            submit=panel.Find("control_j-btn_5");
            LayoutActions(panel);
            Draw();
            Idle();
            if(saleExample && player.Items.Count>0)Choose(player.Items[0],true);
            if(poor && Stock.Items.Count>0){
                // Keep the insufficient funds example independent of stock sorting and rotation.
                var sample=Stock.Items[0];
                foreach(var item in Stock.Items){
                    if(item.Size!=Vector2Int.one || shelf.Price(item)<=wallet)continue;
                    sample=item;
                    break;
                }
                Choose(sample,false);
            }
        }
        internal void LayoutActions(UiPanel panel)
        {
            UiWidget.Place(stock.scroll.viewport,new Rect(0,55,535,427));
            PlaceButton(panel.Find("control_j-btn_4"),new Rect(896.4f,750.6f,364.8f,74.4f));
            PlaceButton(panel.Find("control_j-btn_5"),new Rect(1362.6f,750.6f,364.8f,74.4f));
        }
        static void PlaceButton(UiWidget w,Rect box)
        {
            w.anchor.SetAsLastSibling();
            UiWidget.Place(w.anchor,box);
            UiWidget.Place(w.graphic.rectTransform,new Rect(Vector2.zero,box.size));
            ButtonSurface.Fit(w.graphic);
            UiWidget.Place(w.texts[0].rectTransform,new Rect(9.6f,0,box.width-19.2f,box.height));
            w.texts[0].fontSize=22.8f;
        }
        public void Close()
        {
            Clear();
            if(!show)return;
            if(show.Run)ConnectGrids(false);
            bag.Requested-=BagAction;
            bag.grid.Chosen-=Sell;
            stock.Chosen-=Buy;
            bag.grid.Inspected-=Inspect;
            stock.Inspected-=Inspect;
            bag.grid.CellClicked-=ClearAt;
            stock.CellClicked-=ClearAt;
            counter.gameObject.SetActive(false);
            show=null;
        }
        void BagAction(string cmd){if(cmd=="action")show.Handle("go:bag");}
        void ClearAt(Vector2Int pos)=>Idle();
        internal void RestoreSelection(BagItem item,bool selling)
        {
            // 보유 여부 확인 후 현재 금액과 빈칸으로 재계산
            if(item!=null && (selling?player:Stock).Find(item.Uid)==item)Choose(item,selling);
        }
        public bool Deselect(){
            if(offer==null)return false;
            Idle();
            return true;
        }
        void Clear()
        {
            offer?.Dispose();
            offer=null;
            if(outline)outline.gameObject.SetActive(false);
            if(preview)preview.gameObject.SetActive(false);
        }
        void Idle()
        {
            Clear();
            Highlight(null);
            kind.text="유랑 상점";
            title.text="물건 고르기";
            body.text=player.Items.Count==0?"가방이 비었어요.":"물건을 누르면 가격이 보여요.";
            status.text="";balance.text="소지 골드    "+wallet+" G";
            note.text=Instructions;
            Submit("선택 대기",false);
        }
        void Draw()
        {
            DrawGrid(player,bag.grid);
            DrawGrid(Stock,stock);
            show.tooltip.Hide();
            note.enabled=true;
        }
        void DrawGrid(BagInventory model,BagGrid grid)
        {
            entries.Clear();
            foreach(var it in model.Items)entries.Add(show.inventory.library.Present(it,show.root.reduceMotion));
            grid.Present(model.OpenCells,null,entries,model.UsedCount);
        }
        void Highlight(BagItemView hover,BagItem received=null)
        {
            Mark(bag.grid);
            Mark(stock);
            void Mark(BagGrid grid){
                foreach(var v in grid.Items){
                    if(!v.isActiveAndEnabled)continue;
                    bool selected=v.entry.source==(received??Selected);
                    v.Select(selected||v==hover,false,!selected&&v==hover);
                }
            }
        }
        static string NameOf(BagItem item)=>item.Record.displayName+(item.Enhancement>0?"   +"+item.Enhancement:"");
        static string Effect(BagItem item)=>InventoryDesk.Describe(item.Record,item.Record.value+item.Enhancement);
        void Inspect(BagItemView v)
        {
            if(!show)return;
            Highlight(v);
            var tooltip=show.tooltip;
            note.enabled=!v || v.owner==bag.grid;
            if(!v){tooltip.Hide();return;}
            var obj=v.entry.source;
            bool sell=v.owner==bag.grid;
            var description=(Unavailable(obj,sell)?"전투 효과 준비 중":Effect(obj))+"   ·   "+(sell?"판매 ":"구매 ")+shelf.Price(obj)+" G";
            tooltip.Inspect((RectTransform)v.transform,show.root.tooltipLayer,v.entry.icon,NameOf(obj),description);
            if(sell)show.inventory.PlaceBagTip();
            else tooltip.PlaceAt(show.root.tooltipLayer,note.rectTransform);
        }
        void Sell(string id){if(!show.root.IsBlocked && int.TryParse(id,out int uid))Choose(player.Find(uid),true);}
        void Buy(string id){if(!show.root.IsBlocked && int.TryParse(id,out int uid))Choose(Stock.Find(uid),false);}
        void Submit(string text,bool enabled)
        {
            submit.texts[0].text=text;
            submit.control.button.interactable=enabled;
            submit.control.Refresh();
            submit.texts[0].alpha=enabled?1:.67f;
        }
        void Choose(BagItem item,bool sell,BagItem pose=null)
        {
            if(item==null)return;
            if(pose==null && item==Selected){Idle();return;}
            Clear();
            offer=new MerchantStock.Offer(shelf,player,item,sell,pose);
            var data=item.Record;
            string category=data.category switch{
                ItemCategory.Weapon=>"무기", ItemCategory.Armor=>"방어", ItemCategory.Gem=>"보석", _=>"소모품"
            };
            int cells=0;
            foreach(var _ in item.OccupiedCells())cells++;
            kind.text=category+(data.category==ItemCategory.Consumable?"":"   ·   "+(1+(int)data.tier)+"티어")+"   ·   "+cells+"칸";
            title.text=NameOf(item);
            body.text=Effect(item);
            Highlight(null);
            if(Unavailable(item,sell)){
                status.text="전투 효과가 준비되면 구매할 수 있어요.";
                status.color=Blocked;
                balance.text="구매가    "+offer.Amount+" G";
                Submit("구매 불가",false);
                return;
            }
            bool fit=offer.Available;
            if(fit)Preview(sell?stock:bag.grid,offer.Placement);
            int after=wallet+offer.Delta;
            bool allowed=fit && after>=0 && interactive;
            string mode=sell?"판매":"구매";
            status.text=!fit?(sell?"상인 보관함에 맞는 자리가 없어요":"가방에 맞는 자리가 없어요"):
                after<0?(-after)+" G 더 필요해요":sell?"상인 보관함에 들어갑니다":"가방에 들어갑니다";
            status.color=allowed?Ready:Blocked;
            balance.text=allowed?mode+" 후    "+after+" G":mode+"가    "+offer.Amount+" G";
            string action=$"{mode}　{offer.Amount} G";
            Submit(!fit?"공간 부족":after<0?"골드 부족":!interactive?"미리보기":action,allowed);
            note.text=Instructions;
        }
        void Preview(BagGrid grid,BagItem item)
        {
            var appearance=show.inventory.library.Find(item.Data);
            var origin=grid.CellCenter(item.Position);
            var end=grid.CellCenter(item.Position+item.Size-Vector2Int.one);
            var rt=(RectTransform)outline.transform;
            rt.sizeDelta=(Vector2)item.Size*grid.CellStep-Vector2.one*BagGrid.ItemGap;
            rt.position=(origin+end)*.5f;
            outline.gameObject.SetActive(true);
            outline.Preview(item.Record,grid.CellStep,true);
            rt.localRotation=Quaternion.identity;
            preview.gameObject.SetActive(true);
            preview.sprite=appearance.sprite;
            var pose=preview.rectTransform;
            pose.sizeDelta=new Vector2(item.Data.Data.width,item.Data.Data.height)*grid.Pitch*appearance.scale;
            pose.localRotation=Quaternion.Euler(0,0,-90*item.QuarterTurns);
            pose.position=rt.position+grid.content.TransformVector(pose.localRotation*(Vector3)(appearance.offset*grid.Pitch));
        }
        internal bool ReadyToTrade=>offer!=null && submit.control.button.IsInteractable();
        internal bool Confirm(int funds,bool accepted)
        {
            if(!ReadyToTrade)return false;
            bool sold=Selling;
            Submit("거래 중",false);
            if(!accepted||wallet!=funds||!offer.Commit(funds,out var received)){
                Draw();
                Idle();
                note.text="거래가 취소됐어요. 물건을 다시 골라 주세요.";
                return false;
            }
            wallet+=offer.Delta;
            Clear();
            Draw();
            Highlight(null,received);
            status.text=sold?"상인 보관함에 넣었어요.":"가방에 넣었어요.";
            balance.text="소지 골드    "+wallet+" G";
            Submit(sold?"판매 완료":"구매 완료",false);
            note.text=sold?"판매한 물건은 상인 보관함에서 다시 살 수 있어요.":"다른 물건을 고르거나 가방을 정리하세요.";
            return true;
        }
    }
}

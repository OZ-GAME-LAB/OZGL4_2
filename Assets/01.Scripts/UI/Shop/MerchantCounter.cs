using System;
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
        public Sprite room;
        public TMP_Text body,status,balance,note;
        public TMP_Text purse,totalLabel;
        public TradeHeading heading;
        public MerchantPortrait portrait;
        public MerchantPrice priceTag;
        public TradeReceipt receipt;
        public RectTransform purseCoin;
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
        MerchantStock example;
        MerchantStock shelf => show && show.Run ? show.Run.CurrentStock : example;
        MerchantStock.Offer offer;
        UiWidget submit;
        int exampleGold, quotedBalance;
        int wallet => show && show.Run ? show.Run.Gold : exampleGold;
        bool interactive;
        static readonly Color Blocked=new Color32(243,165,125,255);

        public void ResetStock(){Clear();example=null;}

        public void Open(UiShowcase owner,int money,bool saleExample,bool poor)
        {
            show=owner;
            if (!owner.Run) exampleGold = money;
            interactive=!poor;
            player = owner.Run ? owner.Run.Bag : owner.testBag.Inventory;
            if (owner.Run) owner.Run.OpenStock();
            else example ??= MerchantStock.Create(products, player, ItemSupplyTable.DefaultPrice);
            var panel=owner.currentPanel;
            var scenery=panel.Find("room_journey_0");
            scenery.graphic.sprite=room;
            foreach(var t in scenery.texts)t.gameObject.SetActive(false);
            counter.gameObject.SetActive(true);
            bag.transform.parent.SetAsLastSibling();
            counter.SetAsLastSibling();
            bag.Configure(false,new Rect(492f,121.2f,336f,88.8f),"","가방 정리","",true);
            bag.fold.interactable=false;
            bag.ask.interactable=true;
            bag.grid.FitAllCells=stock.FitAllCells=true;
            SetInputActive(true);
            submit=panel.Find("control_j-btn_5");
            panel.Find("control_j-btn_4").anchor.SetAsLastSibling();
            submit.anchor.SetAsLastSibling();
            portrait.ResetPose(show.root.reduceMotion);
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
        public void Close()
        {
            Clear();
            if(!show)return;
            show.tooltip.Hide();
            if(show.Run)receipt.Cancel();
            SetInputActive(false);
            receipt.transform.SetParent(transform,false);
            counter.gameObject.SetActive(false);
            show=null;
        }

        void SetInputActive(bool active)
        {
            if(active)bag.Requested+=BagAction;
            else bag.Requested-=BagAction;

            Connect(bag.grid,stock,Sell,PlaceOwned);
            Connect(stock,bag.grid,Buy,PlaceGoods);

            void Connect(BagGrid grid,BagGrid partner,Action<string> choose,Action<BagItem,BagItem> place)
            {
                if(active){
                    grid.Chosen+=choose;
                    grid.Inspected+=Inspect;
                    grid.CellClicked+=ClearAt;
                    grid.CanDrag=show.Run;
                    if(!grid.CanDrag)return;

                    grid.TradePartner=partner;
                    grid.CanDrop=(item,at,shape)=>Fits(grid,item,at,shape);
                    grid.DragStarted+=StartMove;
                    grid.DragFinished+=StopMove;
                    grid.Placed+=place;
                }else{
                    grid.Chosen-=choose;
                    grid.Inspected-=Inspect;
                    grid.CellClicked-=ClearAt;
                    if(!show.Run)return;

                    grid.CancelDrag();
                    grid.TradePartner=null;
                    grid.CanDrag=false;
                    grid.CanDrop=null;
                    grid.DragStarted-=StartMove;
                    grid.DragFinished-=StopMove;
                    grid.Placed-=place;
                }
            }
        }

        void BagAction(string cmd){if(cmd=="action")show.Handle("organize");}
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
            Quotation = QuoteKind.None;
            if(outline)outline.gameObject.SetActive(false);
            if(preview)preview.gameObject.SetActive(false);
        }
        void Idle(string feedback="")
        {
            Clear();
            Highlight(null);
            portrait.ShowOffer(false);
            note.text=feedback;
            purse.text=wallet+" G";
            purseCoin.anchoredPosition=new Vector2(-purse.GetPreferredValues(purse.text).x-28,0);
            Submit("",false);
        }

        internal static string AfterBalance(int gold,int delta)
        {
            string tint=delta>0?"A8DEC2":"F8D399";
            return $"<size=85%>{gold} G</size>  <color=#C29965>→</color>  <color=#{tint}>{gold+delta} G</color>";
        }

        void Detail(BagItem item)
        {
            note.text="";
            portrait.ShowOffer(true);
            heading.Present(item,show.inventory.library.Find(item)?.sprite);
            body.text=ItemText.Rule(item);
            if(string.IsNullOrWhiteSpace(body.text))body.text=ItemText.Summary(item);
        }

        void Quote(string caption,string value,string info,bool warning=false)
        {
            totalLabel.text=caption;
            balance.text=value;
            status.text=info;
            status.color=warning?Blocked:new Color32(244,218,175,255);
        }

        static string Stats(BagItem item)
        {
            var d=item.Record;
            if(item.Awakened)return "남은 마나에 비례한 피해";
            if(!ItemLinks.CanUse(d))return d.Effect switch {
                EffectKey.None=>"용도 불명",
                EffectKey.StraightPipe or EffectKey.ElbowPipe or EffectKey.ForkPipe=>"장비 연결",
                EffectKey.ChargePipe=>$"지나는 전류 +{d.value}",
                EffectKey.ValvePipe=>"전투 중 눌러서 방향 전환",
                EffectKey.CopyPipe=>$"다음 장비 추가 발동 {d.value}%",
                EffectKey.ResetPipe=>$"전류를 {d.value}로 · 무기 한 번 더",
                EffectKey.CrossPipe=>"가로와 세로 각각 통과",
                EffectKey.ResonancePipe=>$"인접 보석당 다음 무기 · 방패 +{d.value}",
                EffectKey.OverheatPipe=>$"가까운 무기와 방패 최대 +{d.value}",
                EffectKey.Gate=>"투사체 통과 시 발동",
                EffectKey.Moonwell=>"중복 적용 불가",
                _=>"가방 배치 효과"
            };
            if(d.Effect is EffectKey.PulseCore or EffectKey.BladeWheel)return d.Effect==EffectKey.PulseCore?"남은 마나 모두 소모":"발동한 장비의 마나 소모";
            if(ItemText.HasRoll(d.id)){
                string label=d.id==11034?"피해":"첫 타 피해";
                string mana=d.id==11034?"1~3":d.manaCost.ToString();
                return $"{label} {ItemText.DamageRange(d,item.Enhancement)}     <color=#A1E3E0>마나 {mana}</color>";
            }
            int value=InventoryActions.BaseAmount(item);
            string stat=d.Effect switch {
                EffectKey.Block or EffectKey.Crescent => $"기본 보호막 {value}",
                EffectKey.SealBuff => "강화 차단",
                EffectKey.Weaken or EffectKey.MassWeaken => $"공격력 -{value}",
                EffectKey.Burn or EffectKey.Ember => $"화상 {value} × {d.duration}턴",
                EffectKey.Heal or EffectKey.Mana or EffectKey.Boost => "한 번 사용",
                _ when d.category==ItemCategory.Weapon => $"기본 피해 {value}",
                _ => ""
            };
            string cost=d.manaCost>0?$"마나 {d.manaCost}":"마나 소모 없음";
            return (stat.Length>0?stat+"     ":"")+$"<color=#A1E3E0>{cost}</color>";
        }

        void Draw()
        {
            DrawGrid(player,bag.grid);
            DrawGrid(Stock,stock);
            foreach(var view in stock.Items)
            {
                if(!view.gameObject.activeSelf)continue;
                var tag=view.GetComponentInChildren<MerchantPrice>(true);
                if(!tag)tag=Instantiate(priceTag,view.transform,false);
                var item=view.entry.source;
                int price=shelf.Price(item);
                tag.gameObject.SetActive(true);
                tag.Bind(view,price,price<=wallet && !Unavailable(item,false));
            }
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
        void Inspect(BagItemView v)
        {
            if(!show)return;
            Highlight(v);
            var tooltip=show.tooltip;
            if(!v || show.root.Dragging || show.root.HasModal){tooltip.Hide();return;}
            var obj=v.entry.source;
            bool sell=v.owner==bag.grid;
            if(obj.Record.category==ItemCategory.Event)
                tooltip.InspectItem(show.root,v.entry,"거래 불가",(RectTransform)v.transform);
            else if(sell && !obj.CanRemove)
                tooltip.InspectItem(show.root,v.entry,"판매 불가",(RectTransform)v.transform,warning:true);
            else
            {
                // 선택·거래와 같은 견적을 읽되 실제 물건이나 잔액은 바꾸지 않는다.
                using var preview=new MerchantStock.Offer(shelf,player,obj,sell);
                string label=sell?"판매가":preview.BuyingNew?"구매가":"되사기";
                int after=wallet+preview.Delta;
                string reason=Unavailable(obj,sell)?"전투 효과 준비 중 · 구매 불가":
                    !preview.Available?sell?"진열대에 맞는 자리가 없습니다.":"가방에 맞는 자리가 없습니다.":
                    after<0?$"{-after} G 부족":"";
                tooltip.InspectItem(show.root,v.entry,label,(RectTransform)v.transform,preview.Amount,
                    bag:sell?player:null,library:show.inventory.library,trade:(wallet,reason));
            }
        }
        void Sell(string id){if(!show.root.IsBlocked && int.TryParse(id,out int uid))Choose(player.Find(uid),true);}
        void Buy(string id){if(!show.root.IsBlocked && int.TryParse(id,out int uid))Choose(Stock.Find(uid),false);}
        void Submit(string text,bool enabled)
        {
            submit.anchor.gameObject.SetActive(!string.IsNullOrEmpty(text));
            submit.texts[0].text=text;
            ButtonFinish.SetAvailable(submit.control.button,enabled);
            submit.control.Refresh();
            submit.texts[0].alpha=enabled?1:.67f;
        }
        void Choose(BagItem item,bool sell,BagItem pose=null)
        {
            if(item==null)return;
            if(pose==null && item==Selected){Idle();return;}
            Clear();
            quotedBalance = wallet;
            offer=new MerchantStock.Offer(shelf,player,item,sell,pose);
            Detail(item);
            Highlight(null);
            if(offer.WeaponExchange){
                Quote("소지 골드",wallet+" G","판매한 장비는 그대로 남아요.");
                Submit("무기 교체",interactive && show.Run);
                return;
            }
            if(sell && item.Bottles>0){
                Quote("소지 골드",wallet+" G","회복약을 다 쓰면 판매할 수 있어요.",true);
                Submit("판매 불가",false);
                return;
            }
            if(Unavailable(item,sell)){
                Quote("구매가",offer.Amount+" G","전투 효과가 준비되면 구매할 수 있어요.",true);
                Submit("구매 불가",false);
                return;
            }
            bool fit=offer.Available;
            if(fit)Preview(sell?stock:bag.grid,offer.Placement);
            int after=wallet+offer.Delta;
            bool allowed=fit && after>=0 && interactive;
            if (fit) Quotation = after >= 0 ? QuoteKind.Trade : QuoteKind.Short;
            string mode=sell?"판매":"구매";
            if(!fit || after<0)
                Quote(mode+"가",offer.Amount+" G",
                    !fit?(sell?"진열대에 맞는 자리가 없어요.":"가방에 맞는 자리가 없어요."):$"{-after} G 더 필요해요.",true);
            else
                Quote(mode+" 후",AfterBalance(wallet,offer.Delta),Stats(item));
            Submit(!fit?"공간 부족":after<0?"골드 부족":!interactive?"미리보기":$"{mode}　{offer.Amount} G",allowed);
        }

        void Preview(BagGrid grid,BagItem item)
        {
            var appearance=show.inventory.library.Find(item);
            var origin=grid.CellCenter(item.Position);
            var end=grid.CellCenter(item.Position+item.Size-Vector2Int.one);
            var rt=(RectTransform)outline.transform;
            // 상인 칸과 가방 칸의 캔버스 배율 차이
            var unit=rt.parent.InverseTransformVector(grid.content.TransformVector(Vector3.right)).magnitude;
            rt.localScale=new Vector3(unit,unit,1);
            rt.sizeDelta=(Vector2)item.Size*grid.CellStep-Vector2.one*BagGrid.ItemGap;
            rt.position=(origin+end)*.5f;
            outline.gameObject.SetActive(true);
            outline.Preview(item.Record,grid.CellStep,true);
            rt.localRotation=Quaternion.identity;
            preview.gameObject.SetActive(true);
            preview.sprite=appearance.sprite;
            var pose=preview.rectTransform;
            pose.localScale=rt.localScale;
            pose.sizeDelta=new Vector2(item.Data.Data.width,item.Data.Data.height)*grid.Pitch*appearance.scale;
            pose.localRotation=Quaternion.Euler(0,0,-90*item.QuarterTurns);
            pose.position=rt.position+grid.content.TransformVector(pose.localRotation*(Vector3)(appearance.offset*grid.Pitch));
        }
        internal bool ReadyToTrade=>offer!=null && submit.control.button.IsInteractable();
        internal MerchantStock.Offer BeginTrade(int funds)
        {
            if (!ReadyToTrade) return null;
            if (offer.WeaponExchange) return offer;
            Submit("거래 중", false);
            if (quotedBalance == funds) return offer;
            FinishTrade(funds, null);
            return null;
        }

        internal void FinishExchange(int count)
        {
            Draw();
            if (count == 0) show.root.PlayContact(show.root.Sounds?.tradeDenied, .94f, .22f);
            Idle(count == 0 ? "지금은 바꿀 수 있는 무기가 없어요." : $"무기 {count}개를 새로 꺼냈어요.");
        }

        internal void FinishTrade(int balance, BagItem received)
        {
            if (received == null)
            {
                Draw();
                show.root.PlayContact(show.root.Sounds?.tradeDenied, .94f, .22f);
                Idle("거래가 취소됐어요. 물건을 다시 골라 주세요.");
                return;
            }
            bool sold = Selling;
            if (!show.Run) exampleGold = balance;
            Draw();
            Idle(sold ? "판매했어요." : "가방에 넣었어요.");
            Highlight(null, received);
            if (!sold) bag.Received(received);
        }
    }
}

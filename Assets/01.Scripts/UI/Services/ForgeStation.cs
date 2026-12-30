using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 장비 선택과 부여 전후 비교
    public sealed class ForgeStation : MonoBehaviour
    {
        public TalkingBag bag;
        public RectTransform ledger;
        public WorkshopCard card;
        public TMPro.TMP_Text description;
        Image portrait=>card.portrait;
        [SerializeField, Min(0)] int previewFee = 8;
        public Sprite emptyIcon;
        public ForgeArrival arrival;
        float duration,peak,seal;
        bool struck,seated,resultSample;
        // 관리 씬의 무료 체험도 휴식처처럼 한 번만 허용한다. 개별 유료 예시는 기존 비용을 사용한다.
        bool previewSpent;
        bool UsesAttempts=>show.Run || previewFee==0;
        int Attempts=>show.Run ? show.Run.Attempts : previewSpent ? 0 : 1;
        bool Spent=>UsesAttempts && Attempts==0;
        // The result route previews the next rank without spending gold or changing the bag.
        int DisplayRank=>(Selected?.Enhancement??0)+(resultSample?1:0);
        public BagItem Selected {get;private set;}
        readonly List<BagEntry> entries=new();
        UiShowcase show;
        UiWidget submit;
        int balance;
        float remaining;
        BagInventory Model=>show.testBag.Inventory;
        InventoryLibrary Library=>show.inventory.library;
        const int Limit=InventoryActions.MaxEnhancement;

        public int Price => show && show.Run ? 0 : previewFee;
        internal bool ShowingResult { get; private set; }

        internal bool Busy=>remaining>0;
        bool Eligible(BagItem item)=>item!=null && ItemLinks.CanEnhance(item.Record) && item.Enhancement<Limit;

        public void Open(UiShowcase owner,BagItem preferred,int gold,bool fromBag)
        {
            show=owner;
            previewSpent=false;
            balance=gold;
            var panel=show.currentPanel;
            var room=panel.Find("room_journey_0");
            foreach(var label in room.texts)label.gameObject.SetActive(false);
            bag.transform.parent.SetAsLastSibling();
            ledger.SetAsLastSibling();
            var back=panel.Find("control_j-btn_2");
            if(fromBag){
                back.control.command="forge-back";
                back.texts[0].text="가방으로";
            }
            submit=panel.Find("control_j-btn_3");
            back.anchor.SetAsLastSibling();
            submit.anchor.SetAsLastSibling();
            if(arrival && arrival.Ready)arrival.Prepare(show);
            bag.Configure(false,new Rect(492f,121.2f,336f,88.8f),"","가방 정리","",true);
            bag.fold.interactable=false;
            bag.ask.interactable=true;
            bag.Requested+=BagAction;
            bag.grid.CanDrag=false;
            bag.grid.FitAllCells=true;
            bag.grid.Chosen+=Choose;
            bag.grid.Inspected+=Inspect;
            Selected=preferred!=null && Model.Find(preferred.Uid)==preferred && (Spent || Eligible(preferred))?preferred:null;
            // 결과 미리보기에만 예시 장비를 채운다. 가방에서 직접 고른 대상은 유지한다.
            if(owner.Current=="forge/done" && Selected==null && !Spent)
                foreach(var item in Model.Items)if(Eligible(item)){Selected=item;break;}
            resultSample=owner.Current=="forge/done" && Selected!=null;
            if(resultSample){Complete(gold);return;}
            RefreshGrid();
            Detail();
        }

        public void Close()
        {
            bag.Requested-=BagAction;
            bag.grid.Chosen-=Choose;
            bag.grid.Inspected-=Inspect;
            remaining=0;
            resultSample=false;
            if(arrival)arrival.EndInfusion();
            show=null;
        }

        void BagAction(string command){if(!Busy && command=="action")show.Handle("organize");}

        void RefreshGrid()
        {
            entries.Clear();
            foreach(var item in Model.Items){
                var entry=Library.Present(item,show.root.reduceMotion);
                if(resultSample && item==Selected){
                    entry.rank=DisplayRank;
                    entry.effect=Library.Effect(DisplayRank,show.root.reduceMotion);
                }
                entries.Add(entry);
            }
            bag.grid.Present(Model.OpenCells,null,entries,Model.UsedCount);
            Highlight(null);
        }

        void Highlight(BagItemView hover)
        {
            foreach(var view in bag.grid.Items){
                if(!view.isActiveAndEnabled)continue;
                var item=view.entry.source;
                bool available=!Spent && Eligible(item);
                bool selected=item==Selected;
                view.GetComponent<CanvasGroup>().alpha=available || selected && (remaining>0 || Spent)?1f:.35f;
                view.button.interactable=available && remaining<=0 && !resultSample;
                bool hot=view==hover && view.button.interactable && !selected;
                view.Select(selected && (available || remaining>0 || Spent) || hot,false,hot);
            }
        }

        void Choose(string id)
        {
            if(Spent || resultSample || remaining>0 || show.root.IsBlocked || !int.TryParse(id,out int uid))return;
            var item=Model.Find(uid);
            if(!Eligible(item) || item==Selected)return;
            Selected=item;
            foreach(var view in bag.grid.Items)
                if(view.isActiveAndEnabled && view.entry.source==item)bag.Attend(view.icon.transform.position,0);
            Highlight(null);
            Detail();
            show.root.Play(show.root.style.sounds.select);
        }

        void Inspect(BagItemView view)
        {
            Highlight(view);
            if(!view || Spent || remaining>0 || show.root.CapturesGameInput){show.tooltip.Hide();return;}
            var entry=view.entry;
            var item=entry.source;
            string reason=Eligible(item)?"마력 부여 가능":
                !ItemLinks.CanEnhance(item.Record)?"마력 부여 불가":"최대 단계";
            show.tooltip.InspectItem(show.root,entry,reason,(RectTransform)view.transform,warning:!Eligible(item),
                bag:Model,library:Library);
        }

        void Detail()
        {
            var item=Selected;
            bool has=item!=null;
            bool capped=false,canChoose=false;
            if(!has)foreach(var entry in Model.Items){
                if(Eligible(entry)){canChoose=true;break;}
                if(ItemLinks.CanEnhance(entry.Record) && entry.Enhancement>=Limit)capped=true;
            }
            card.caption.text="";
            bool waiting=canChoose && !Spent && !has;
            portrait.enabled=!waiting;
            description.text=has?ItemText.Rule(item):waiting?"왼쪽 가방에서 장비나 보석을\n하나 골라 주세요.":"";
            int rank=DisplayRank;
            card.Progress(rank,has?Limit:0,show.root.reduceMotion || remaining<=0);
            bool max=has && rank>=Limit;
            bool busy=remaining>0 || resultSample;
            bool result=busy || max || Spent;
            ShowingResult = result;
            bool compare=has && !result;
            card.title.fontSize=has?48f:37.2f;
            card.current.gameObject.SetActive(has);
            card.before.gameObject.SetActive(has);
            card.next.gameObject.SetActive(has);
            card.after.gameObject.SetActive(has);
            card.arrow.gameObject.SetActive(has);
            if(has){
                var data=item.Record;
                var art=Library.Find(item);
                portrait.sprite=art!=null && art.sprite?art.sprite:item.Data.Icon;
                float size=data.category switch { ItemCategory.Gem=>122.4f,ItemCategory.Armor=>163.2f,_=>192f };
                portrait.rectTransform.sizeDelta=Vector2.one*size;
                InventoryRadiance.Apply(portrait,Library.Effect(rank,show.root.reduceMotion));
                string category=ItemText.Type(data);
                card.category.text=category;
                card.title.text=data.displayName+(rank>0?"  <color=#F4C57C>+"+rank+"</color>":"");
                card.current.text=result?"부여 전":rank==0?"현재":"현재   +"+rank;
                card.next.text=result?"부여 완료   +"+rank:"부여 후   +"+(rank+1);
                var comparison=ItemText.Forge(item,result?rank-1:rank,show.inventory.OpeningBonus(item));
                card.before.text=comparison.before;
                card.after.text=comparison.after;
                card.caption.text=comparison.note;
            }else{
                portrait.sprite=emptyIcon;
                portrait.rectTransform.sizeDelta=Vector2.one*153.6f;
                InventoryRadiance.Apply(portrait,null);
                card.category.text="마력 부여";
                card.title.text=canChoose?"장비 선택":capped?"모든 장비가 최대 단계예요":"강화할 장비가 없어요";
            }
            bool poor=compare && balance<Price;
            card.note.text=!has?(canChoose?"장비를 고르면 마력 부여 전후의 효과를 비교할 수 있어요.":capped?"새 장비나 보석을 골라 주세요.":Model.Items.Count>0?"마력을 부여할 수 있는 장비가 없어요.":"가방에 장비나 보석을 넣어 주세요."):poor?$"골드가 {Price-balance} G 부족해요.":
                resultSample?"부여 완료   ·   미리보기":busy?$"부여 성공    ·    잔액  {balance} G":max?"다른 장비를 골라 보세요.":
                $"부여 후 잔액   <color=#FFDD98>{balance-Price} G</color>";
            submit.texts[0].text=!has?(canChoose?"마력 부여":"부여 불가"):max?"최대 단계":busy?"부여 완료":$"{Price} G　마력 부여";
            submit.control.button.interactable=compare && !poor;
            if(UsesAttempts){
                int left=Attempts;
                string kind=has ? card.category.text+"   <color=#987952>·</color>   " : "";
                card.category.text=$"{kind}<link=enchant>마력 부여 {left}회</link>";
                submit.control.button.interactable=compare && left>0;
                submit.texts[0].text=busy?"부여 완료":left==0?"횟수 소진":max?"최대 단계":has || canChoose?"마력 부여":"부여 불가";
                if(left==0 && !has){card.title.text="마력 부여를 마쳤어요.";card.note.text="지도로 돌아가세요.";}
                if(has)card.note.text=busy?"장비에 마력을 부여했어요.":left==0?"이곳에서 마력 부여를 마쳤어요.":
                    max?"다른 장비를 골라 보세요.":"마력을 부여하면 이곳에서 휴식할 수 없어요.";
            }
            if(waiting && show.Run){
                card.caption.text="";
                card.note.text="마력을 부여하면 이곳에서 휴식할 수 없어요.";
            }
            submit.control.Refresh();
            if(!Busy && (Spent || resultSample)){
                if(show.Run)submit.anchor.gameObject.SetActive(false);
                else card.FinishActions(show.currentPanel.Find("control_j-btn_2"),submit);
            }
        }

        public bool CanSubmit(int gold)=>!resultSample && !Spent && remaining<=0 && Eligible(Selected) &&
            Model.Find(Selected.Uid)==Selected && gold>=Price && submit.control.button.IsInteractable();

        public void Reject()=>card.note.text="지금은 강화할 수 없어요.";

        public void Complete(int gold)
        {
            show.tooltip.Hide();
            if(!show.Run && UsesAttempts)previewSpent=true;
            balance=gold;
            int rank=DisplayRank;
            bool ready=arrival && arrival.Ready;
            if(!resultSample){
                if(show.visits)show.visits.Pulse();
                if(ready)arrival.Infuse(rank,show);
                else show.inventory.PlayEnhancement(rank);
            }
            if(resultSample || show.root.reduceMotion || !ready){
                RefreshGrid();
                Detail();
                return;
            }
            peak=rank switch {1=>.99f,2=>1.09f,_=>1.20f};
            seal=peak+.65f+.055f*(rank-1);
            remaining=duration=seal+.86f;
            struck=seated=false;
            submit.control.button.interactable=false;
            submit.control.Refresh();
            submit.texts[0].text="부여 중";
            Highlight(null);
            arrival.Illuminate(0,rank,peak,seal);
        }

        void Update()=>Advance(Time.unscaledDeltaTime);

        public void Advance(float dt)
        {
            if(!show || !Busy)return;
            remaining=show.root.reduceMotion?0:Mathf.Max(0,remaining-dt);
            float elapsed=duration-remaining;
            int rank=DisplayRank;
            if(!struck && elapsed>=peak){
                struck=true;
                RefreshGrid();
                if(remaining>0)foreach(var view in bag.grid.Items){
                    if(!view.isActiveAndEnabled || view.entry.source!=Selected)continue;
                    view.icon.GetComponentInChildren<InventoryRadiance>()?.Ignite();
                    bag.Attend(view.icon.transform.position,.18f+.04f*rank,true);
                }
            }
            if(remaining<=0){
                arrival.EndInfusion();
                Highlight(null);
                Detail();
                return;
            }
            if(!seated && elapsed>=seal){
                seated=true;
                Detail();
                card.Progress(rank-1,Limit,true);
                card.Progress(rank,Limit,false);
            }
            arrival.Illuminate(elapsed,rank,peak,seal);
        }
    }
}

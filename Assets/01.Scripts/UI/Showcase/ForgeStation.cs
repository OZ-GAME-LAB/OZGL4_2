using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // View for the UI test scene. No item copies or changes to the shared economy.
    public sealed class ForgeStation : MonoBehaviour
    {
        public TalkingBag bag;
        public RectTransform ledger;
        public WorkshopCard card;
        Image portrait=>card.portrait;
        [SerializeField, Min(0)] int previewFee = 8;
        public Sprite emptyIcon;
        public Shader tempering;
        Material lightPass;
        Image surface;
        static readonly int Strike=Shader.PropertyToID("_Strike");
        float duration,beat;
        bool seated,resultSample;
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

        public int Price => previewFee;
        static bool Eligible(BagItem item)=>item!=null && item.Record.category!=ItemCategory.Consumable && item.Enhancement<Limit;

        public void Open(UiShowcase owner,BagItem preferred,int gold,bool fromBag)
        {
            show=owner;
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
            card.PlaceActions(back,submit);
            bag.Configure(false,new Rect(492f,121.2f,336f,88.8f),"","가방 정리","",true);
            bag.fold.interactable=false;
            bag.ask.interactable=false;
            bag.Requested+=BagAction;
            bag.grid.CanDrag=false;
            bag.grid.FitAllCells=true;
            bag.grid.Chosen+=Choose;
            bag.grid.Inspected+=Inspect;
            bag.mana.Display(show.inventory.Target.Mana,PracticeTarget.MaxMana);
            Selected=preferred!=null && Model.Find(preferred.Uid)==preferred && Eligible(preferred)?preferred:null;
            if(Selected==null)foreach(var item in Model.Items)if(Eligible(item)){Selected=item;break;}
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
            FinishLight();
            show=null;
        }

        void BagAction(string command){if(command=="action")show.Handle("go:bag");}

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
                bool available=Eligible(item);
                bool selected=item==Selected;
                view.GetComponent<CanvasGroup>().alpha=available || selected && remaining>0?1f:.35f;
                view.button.interactable=available && remaining<=0 && !resultSample;
                bool hot=view==hover && view.button.interactable && !selected;
                view.Select(selected && (available || remaining>0) || hot,false,hot);
            }
        }

        void Choose(string id)
        {
            if(resultSample || remaining>0 || show.root.IsBlocked || !int.TryParse(id,out int uid))return;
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
            if(!view || remaining>0 || Eligible(view.entry.source)){show.tooltip.Hide();return;}
            var entry=view.entry;
            string reason=entry.source.Record.category==ItemCategory.Consumable?"소모품은 강화할 수 없어요.":"최대 단계까지 강화했어요.";
            var layer=show.root.tooltipLayer;
            show.tooltip.Inspect((RectTransform)view.transform,layer,entry.icon,entry.title,reason);
            var slot=(RectTransform)bag.transform.parent;
            var tip=show.tooltip.panel;
            Vector2 below=layer.InverseTransformPoint(slot.TransformPoint(new Vector2(slot.rect.center.x,slot.rect.yMin)));
            tip.anchoredPosition=new Vector2(below.x,Mathf.Max(layer.rect.yMin+tip.rect.height*.5f+14.4f,below.y-tip.rect.height*.5f-18f));
        }

        void Detail()
        {
            var item=Selected;
            bool has=item!=null;
            bool capped=false;
            if(!has)foreach(var entry in Model.Items)
                if(entry.Record.category!=ItemCategory.Consumable){capped=true;break;}
            card.caption.text="";
            int rank=DisplayRank;
            card.Progress(rank,has?Limit:0,show.root.reduceMotion || remaining<=0);
            bool max=has && rank>=Limit;
            bool busy=remaining>0 || resultSample;
            bool result=busy || max;
            int bonus=has?show.inventory.Actions.Bonus(item):0;
            bool compare=has && !result;
            card.title.fontSize=has?48f:37.2f;
            card.current.gameObject.SetActive(has);
            card.before.gameObject.SetActive(has);
            card.next.gameObject.SetActive(has);
            card.after.gameObject.SetActive(has);
            card.arrow.gameObject.SetActive(has);
            if(has){
                var data=item.Record;
                var art=Library.Find(item.Data);
                portrait.sprite=art!=null && art.sprite?art.sprite:item.Data.Icon;
                float size=data.category switch { ItemCategory.Gem=>122.4f,ItemCategory.Armor=>163.2f,_=>192f };
                portrait.rectTransform.sizeDelta=Vector2.one*size;
                InventoryRadiance.Apply(portrait,Library.Effect(rank,show.root.reduceMotion));
                card.category.text="장비 강화　 /　 "+InventoryDesk.Type(data);
                card.title.text=data.displayName+(rank>0?"  <color=#F4C57C>+"+rank+"</color>":"");
                int amount=data.value+rank+bonus;
                card.current.text=result?"강화 전":rank==0?"현재":"현재   +"+rank;
                card.next.text=result?"강화 완료   +"+rank:"강화 후   +"+(rank+1);
                card.before.text=InventoryDesk.Describe(data,result?amount-1:amount);
                card.after.text=InventoryDesk.Describe(data,result?amount:amount+1);
            }else{
                portrait.sprite=emptyIcon;
                portrait.rectTransform.sizeDelta=Vector2.one*153.6f;
                InventoryRadiance.Apply(portrait,null);
                card.category.text="장비 강화";
                card.title.text=capped?"모든 장비가 최대 단계예요":"강화할 장비가 없어요";
            }
            bool poor=compare && balance<Price;
            card.note.text=!has?(capped?"새 장비나 보석을 골라 주세요.":Model.Items.Count>0?"소모품은 강화할 수 없어요.":"가방에 장비나 보석을 넣어 주세요."):poor?$"골드가 {Price-balance} G 부족해요.":
                resultSample?"강화 완료   ·   미리보기":busy?$"강화 성공    ·    잔액  {balance} G":max?"다른 장비를 골라 보세요.":
                (bonus>0?$"보석 연계 +{bonus} 포함    ·    ":"")+$"강화 후 잔액   <color=#FFDD98>{balance-Price} G</color>";
            submit.texts[0].text=!has?"강화 불가":max?"최대 강화":busy?"강화 완료":$"{Price} G　강화";
            submit.control.button.interactable=compare && !poor;
            submit.control.Refresh();
        }

        public bool CanSubmit(int gold)=>!resultSample && remaining<=0 && Eligible(Selected) &&
            Model.Find(Selected.Uid)==Selected && gold>=Price && submit.control.button.IsInteractable();

        public void Reject()=>card.note.text="지금은 강화할 수 없어요.";

        public void Complete(int gold)
        {
            show.tooltip.Hide();
            balance=gold;
            int rank=DisplayRank;
            // The first hammer contact is at zero. The resonant second attack varies by clip.
            beat=rank switch {1=>.18f,2=>.26f,_=>.32f};
            duration=rank switch {1=>.84f,2=>.98f,_=>1.16f};
            remaining=duration;
            RefreshGrid();
            Detail();
            seated=show.root.reduceMotion;
            if(seated)return;
            card.Progress(rank-1,Limit,true);
            if(tempering && tempering.isSupported){
                if(!lightPass)lightPass=new Material(tempering){hideFlags=HideFlags.HideAndDontSave};
                surface=ledger.GetComponent<Image>();
                surface.material=lightPass;
                lightPass.SetVector(Strike,new Vector4(0,duration,rank,beat));
            }
            portrait.GetComponentInChildren<InventoryRadiance>()?.Ignite();
            foreach(var view in bag.grid.Items)
                if(view.isActiveAndEnabled && view.entry.source==Selected){
                    view.icon.GetComponentInChildren<InventoryRadiance>()?.Ignite();
                    bag.Attend(view.icon.transform.position,.18f+.04f*rank,true);
                }
        }

        void Update()=>Advance(Time.unscaledDeltaTime);

        public void Advance(float dt)
        {
            if(!show || remaining<=0)return;
            remaining=Mathf.Max(0,remaining-dt);
            float elapsed=duration-remaining;
            if(!seated && (elapsed>=beat+.1f || show.root.reduceMotion)){
                card.Progress(DisplayRank,Limit,show.root.reduceMotion);
                seated=true;
            }
            if(surface){
                if(show.root.reduceMotion || remaining<=0)FinishLight();
                else lightPass.SetVector(Strike,new Vector4(elapsed,duration,DisplayRank,beat));
            }
            if(remaining>0)return;
            Highlight(null);
            Detail();
        }

        void FinishLight()
        {
            if(surface)surface.material=null;
            surface=null;
        }

        void OnDestroy()
        {
            if(lightPass)Destroy(lightPass);
        }
    }
}

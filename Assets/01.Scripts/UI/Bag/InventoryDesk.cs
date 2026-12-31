using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    public sealed partial class InventoryDesk : MonoBehaviour
    {
        public InventoryLibrary library;
        [SerializeField] internal BagFeeding feeding=new();
        public InventorySoundSet sounds;
        public AudioClip LastBagSound {get;private set;}
        public int BagSoundCount {get;private set;}
        int liftIndex;
        public Image portrait, backing;
        public InventoryLinks links;
        public TMP_Text title, category, description, stats, feedback, turnText, expandText, hint, status;
        public Button use, enhance, remove, turn, expand, reset;
        public Button[] tabs;
        [Serializable] public sealed class Sample {
            public Button button;
            public Image icon,frame;
            public TMP_Text label;
        }
        public Sample[] samples;
        public UiShowcase Show { get; private set; }
        ExampleBag example;
        PracticeTarget practiceTarget;
        InventoryActions liveActions;
        BagInventory Live => example?.Inventory ?? Show.testBag.Inventory;
        public BagInventory Model => arrangement?.Grid ?? Live;
        public InventoryActions Actions => trayActions ?? example?.Actions ?? liveActions;
        public PracticeTarget Target => example?.Target ?? practiceTarget;
        public const int MaxColumns=7, MaxRows=6;
        public const int MaxSlots=MaxColumns*MaxRows;
        public bool Expanding => Show && Model.IsExpanding;
        bool AtLimit=>Show.testLevel.IsMaxLevel || Model.OpenCount>=MaxSlots;
        public BagItem Selected { get; private set; }
        public event Action<BagItem> SelectionChanged;
        public event Action<BagItem> Inspected;
        public event Action<BagItem,bool> Dragged;
        int page;
        BagGrid Grid => Show.Bag.grid;
        bool bound,initialized;
        readonly List<BagEntry> entries = new();
        readonly List<Vector2Int> choices = new();
        const string SampleHint="F7  전체 전리품      ·      F8  랜덤 드롭      ·      F9  혼합 전리품";
        public const string ControlsHint="클릭  선택      ·      드래그  이동      ·      드래그 중 휠 또는 R  회전      ·      Esc  취소";

        internal void BindRun(UiShowcase owner)
        {
            Show=owner;
            if(!initialized)BindControls();
            discardPrompt.transform.SetParent(Show.root.popupLayer,false);
            liveActions=new InventoryActions(Live,null);
        }

        public void Attach(UiShowcase show)
        {
            Show = show;
            if(!initialized)BindControls();
            show.testBag.Open();
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            // 연습용 랜덤 드롭 버튼을 가방 중앙에 정렬
            var slot=show.currentPanel.bagSlot;
            var dock=(RectTransform)randomDrop.transform;
            var center=slot.TransformPoint(slot.rect.center);
            var offset=dock.parent.InverseTransformPoint(center)-dock.parent.InverseTransformPoint(dock.TransformPoint(dock.rect.center));
            dock.anchoredPosition+=Vector2.right*offset.x;
            foreach (var w in show.currentPanel.widgets)
                if (w.key.StartsWith("panel_j-") && w.key!="panel_j-header_0" ||
                    w.key=="panel_vellum_0" || w.key.StartsWith("control_j-") || w.key=="hud_readout_0")
                    w.anchor.gameObject.SetActive(false);
            show.Bag.Say("",true);
            show.Bag.fold.interactable=false;
            discardPrompt.transform.SetParent(Show.root.popupLayer,false);
            SetGridInput(true);
            links.rectTransform.SetParent(Grid.content,false);
            if(show.Current is "bag/range" or "bag/full")
                example = new ExampleBag(show.active, show.Current == "bag/range");
            Model.Changed+=Refresh;
            bound=true;
            if(example!=null){
                Selected=null;
                Page(0);Refresh();
                var gem=System.Linq.Enumerable.FirstOrDefault(Model.Items,i=>i.Record.category==ItemCategory.Gem);
                if(gem!=null)Select(gem);
                Note("미리보기에서 바꾼 배치는 실제 가방에 반영되지 않습니다.");
            }
            else if(Show.Run){
                Selected=null;
                liveActions=new InventoryActions(Live,null);
                Refresh();
                Page(0);
            }
            else if(Target==null)ResetBag();
            else {Refresh();Page(page);}
            RefreshTools();
        }

        public void Detach()
        {
            if (!bound) return;
            CloseGrowth();
            afterGrowth=null;
            afterExpansion=false;
            CloseDiscard();
            if(!Show.Run)discardPrompt.transform.SetParent(transform,false);
            if(Sorting)CloseTray();
            FinishRewardFade();
            ResetFeedback();
            Grid.CancelDrag();
            links.Display(Grid,null,true);
            ShowBow(null);
            links.rectTransform.SetParent(transform,false);
            SetGridInput(false);
            Model.Changed-=Refresh;
            if (example != null)
            {
                example = null;
                Selected = null;
            }
            Show.tooltip.Hide();
            bound=false;
            Show.testBag.Close();
            gameObject.SetActive(false);
        }

        void SetGridInput(bool active)
        {
            var grid=Grid;
            if(active){
                grid.Chosen+=Choose;
                grid.Inspected+=Hover;
                grid.Placed+=Drop;
                grid.Returned+=PutBack;
                grid.DiscardRequested+=DiscardFromGrid;
                grid.CellClicked+=Toggle;
                grid.Wheel+=Rotate;
                grid.PreviewRotated+=TurnSound;
                grid.DragStarted+=Begin;
                grid.OfferDrop=feeding.Offer;
                grid.DragFinished+=End;
                grid.CanDrop=CanDrop;
            }else{
                grid.Chosen-=Choose;
                grid.Inspected-=Hover;
                grid.Placed-=Drop;
                grid.Returned-=PutBack;
                grid.DiscardRequested-=DiscardFromGrid;
                grid.CellClicked-=Toggle;
                grid.Wheel-=Rotate;
                grid.PreviewRotated-=TurnSound;
                grid.DragStarted-=Begin;
                grid.OfferDrop=null;
                feeding.Cancel();
                grid.DragFinished-=End;
                grid.CanDrop=null;
            }
            grid.FitAllCells=active;
        }

        // 미리보기에서만 사용한다. 원래 가방의 대상과 동작은 교체하지 않는다.
        sealed class ExampleBag
        {
            internal readonly BagInventory Inventory = new() { MaxWidth = MaxColumns, MaxHeight = MaxRows };
            internal readonly PracticeTarget Target = new();
            internal readonly InventoryActions Actions;

            internal ExampleBag(UiExample sample, bool showRange)
            {
                Inventory.ResetGrid(sample.cells);
                foreach (var entry in sample.items)
                    if (entry.definition) Inventory.TryAddAt(entry.definition, entry.position, out _);
                if (showRange)
                {
                    foreach (var item in Inventory.Items)
                        if (item.Record.category == ItemCategory.Gem) Inventory.TryMove(item, new Vector2Int(0, 1));
                }
                Actions = new InventoryActions(Inventory, Target);
            }
        }

        void BindControls()
        {
            initialized=true;
            if(!sounds)sounds=Resources.Load<InventorySoundSet>(InventorySoundSet.ResourcePath);
            BindTray();
            BindDiscard();
            var theme=Show.root.style.theme;
            feedback.color=Color.Lerp(theme.text,theme.brass,.48f);
            use.onClick.AddListener(Use);
            enhance.onClick.AddListener(Enhance);
            remove.onClick.AddListener(Remove);
            reset.onClick.AddListener(ResetBag);
            turn.onClick.AddListener(Next);
            expand.onClick.AddListener(Expand);
            for(int i=0;i<tabs.Length;i++){ int index=i; tabs[i].onClick.AddListener(()=>Page(index)); }
            for(int i=0;i<samples.Length;i++){
                int index=i;
                samples[i].button.onClick.AddListener(()=>Add(index));
            }
        }

        public void ResetBag()
        {
            if(example!=null || Show.Run)return;
            FinishRewardFade();
            if(Sorting)CloseTray();
            Show.tooltip.Hide();
            Model.Changed-=Refresh;
            SeedPreview(Show);
            Model.Changed+=Refresh;
            Page(0);
            Refresh();
            Note(DefaultNote);
        }

        internal void SeedPreview(UiShowcase owner)
        {
            Show=owner;
            Show.testLevel.ResetLevel();
            afterExpansion=false;
            afterGrowth=null;
            Model.ResetGrid(4,3);
            practiceTarget = new PracticeTarget();
            liveActions = new InventoryActions(Model, practiceTarget);
            // 자료에 있는 네 종류. 검의 오른쪽에 붉은 보석을 둔다.
            void Put(int i,int x,int y) => Model.TryAddAt(library.entries[i].item,new Vector2Int(x,y),out _);
            Put(0,0,0);Put(13,1,0);Put(3,2,0);Put(24,3,2);
            Selected=null;
            page=0;
        }

        public void Page(int index)
        {
            page=index;
            for(int i=0;i<tabs.Length;i++){
                tabs[i].image.color=i==index?Color.white:new Color(.66f,.62f,.62f);
                tabs[i].GetComponentInChildren<TMP_Text>().color=i==index?Show.root.style.theme.text:Show.root.style.theme.brass;
            }
            Show.tooltip.Hide();
            for(int i=0;i<samples.Length;i++){
                var view=samples[i];
                int slot=page*8+i;
                view.button.gameObject.SetActive(Show.PracticeTools && slot<library.entries.Length);
                if(!view.button.gameObject.activeSelf)continue;
                var a=library.entries[slot];
                var d=a.item.Data;
                view.icon.sprite=a.sprite;
                InventoryLining.Bind(view.frame,library.neutral,d);
                view.label.text=d.displayName;
            }
        }

        public void Add(int index)
        {
            if(Sorting || Expanding)return;
            Show.tooltip.Hide();
            int slot=page*8+index;
            if(index<0 || index>=samples.Length || slot>=library.entries.Length)return;
            var a=library.entries[slot];
            if(!Model.TryAdd(a.item,out _)) {Note("자리가 부족합니다. 물건을 옮기거나 가방을 넓히세요.");return;}
            Select(Model.Items[Model.Items.Count-1]);
            if(CreatesLink(Selected))ActivateLinks(Selected);
            Note(a.item.Data.displayName+" 추가");
        }
        public void Choose(string id)
        {
            if(Expanding || Grid.IsDragging || Show.root.HasModal)return;
            if(choosingDiscard){AskDiscard(Get(id));return;}
            if(Sorting){PutBack(id);return;}
            var item=Get(id);
            if(item==null)return;
            if(Selected==item){ClearSelection();return;}
            Select(item);
            if(Show.Run){
                Note(item.Locked ? "다음 상점에 도착하면 계약서의 봉인이 풀려요." :
                    item.Record.Effect==EffectKey.ArenaToken ? "상점에서 증표를 눌러 무기를 바꿔 보세요." :
                    item.Record.Effect==EffectKey.RemedyPouch
                    ? item.Bottles==0 ? "작은 회복약을 주머니 위로 끌어 놓으세요." : "전투 중 주머니를 누르면 한 병씩 마실 수 있어요."
                    : Show.Run.PendingEffect(item.Record)?"전투 효과를 준비 중이라 아직 쓸 수 없습니다.":
                    item.Record.category==ItemCategory.Gem?"보석을 옮기면 효과를 받는 장비가 달라져요.":
                    item.Record.category==ItemCategory.Consumable?"소모품은 전투 중에 사용할 수 있어요.":
                    !ItemLinks.CanEnhance(item.Record)?"아이템을 옮겨 배치를 바꿀 수 있어요.":
                    item.Enhancement>=InventoryActions.MaxEnhancement?"최대 단계까지 마력을 부여했어요.":
                    "휴식처에서 이 장비에 마력을 부여할 수 있어요.");
                return;
            }
            if(!Show.PracticeTools){
                Note(item.Record.category switch {
                    ItemCategory.Consumable=>"소모품은 강화할 수 없어요.",
                    _ when item.Enhancement>=InventoryActions.MaxEnhancement=>"최대 단계까지 강화했어요.",
                    ItemCategory.Gem=>"보석을 옮기면 효과를 받는 장비가 달라져요.",
                    _=>"장비를 강화하거나 가방에서 꺼낼 수 있어요."
                });
                return;
            }
            Note(Selected.Record.category switch {
                ItemCategory.Gem=>"보석을 옮기면 효과를 받는 아이템이 달라집니다.",
                ItemCategory.Consumable=>"사용하면 가방에서 사라집니다.",
                _=>"사용하거나 강화할 수 있습니다."
            });
        }
        public bool ClearSelection()
        {
            if(choosingDiscard){SetDiscardMode(false);Note("버리기를 취소했습니다.");return true;}
            if(Selected==null)return false;
            Selected=null;
            HighlightLinks(null);
            Show.tooltip.Hide();
            Detail();
            SelectionChanged?.Invoke(null);
            if(!Sorting)Note(DefaultNote);
            return true;
        }
        void Select(BagItem item)
        {
            Selected=item;
            HighlightLinks(item);
            Detail();
            SelectionChanged?.Invoke(item);
            PlayBag(sounds?sounds.select:null,Show.root.style.sounds.select);
        }

        // A quick drag has two distinct contacts, even when both fit inside the menu click cooldown.
        void PlayBag(AudioClip clip,AudioClip fallback,float gain=1f)
        {
            var root=Show.root;
            if(!clip){clip=fallback;gain=1f;}
            if(!root.PlayContact(clip,gain))return;
            LastBagSound=clip;
            BagSoundCount++;
        }
        internal void LiftSound()
        {
            var clips=sounds?sounds.lift:null;
            PlayBag(clips!=null && clips.Length>0?clips[liftIndex++%clips.Length]:null,Show.root.style.sounds.select,1.32f);
        }
        internal void PutSound(BagItem item)
        {
            var category=item.Record.category;
            float gain=category switch {
                ItemCategory.Gem or ItemCategory.Support or ItemCategory.Event => 1.42f,
                ItemCategory.Consumable => 1.35f,
                _ => 1f
            };
            PlayBag(sounds?sounds.bag.For(category):null,Show.root.style.sounds.hit,gain);
        }
        void RejectPlacement(float gain=1f)
        {
            var root=Show.root;
            root.PlayContact(root.Sounds?.invalidPlacement,gain,.14f);
        }
        void PlaceSound(BagItem item,bool newLink)
        {
            Settle(item);
            Show.Bag.Received(item);
            if(!Show.PracticeTools && !newLink){
                foreach(var view in Grid.Items)
                    if(view.isActiveAndEnabled && view.entry.source==item)
                        Show.Bag.Attend(view.icon.transform.position,.08f+Mathf.Min(4,Count(item))*.022f);
            }
            if(newLink)ActivateLinks(item);
            else PutSound(item);
            if(item.Record.Effect==EffectKey.WindBow)ShowBow(item,true);
        }
        static bool Linked(BagItem a,BagItem b)=>InventoryActions.Affects(a,b) || InventoryActions.Affects(b,a) ||
            ItemLinks.Contact(a,b) || ItemLinks.Contact(b,a);

        readonly List<BagItem> gains=new();
        BagItem hoveredBag,previewPose;
        Vector2Int previewCell;
        int previewTurn;
        float linkHold;

        // A move can establish several pairs. Only those pairs flash, with a single sound.
        bool CreatesLink(BagItem after,BagItem before=null)
        {
            gains.Clear();
            if(after==null)return false;
            foreach(var other in Model.Items)
                if(other.Uid!=after.Uid && Linked(after,other) && (before==null || !Linked(before,other)))gains.Add(other);
            return gains.Count!=0;
        }
        void ActivateLinks(BagItem item)
        {
            HighlightLinks(item,false,true);
            linkHold=Show.root.reduceMotion?.42f:InventoryLinks.Duration;
            PlayBag(sounds?sounds.link:null,Show.root.style.sounds.select,1.12f);
            if(links.MarkerCount>0)LookAtBag(links.rectTransform.TransformPoint(links.FirstContact),.25f);
        }
        void LookAtBag(Vector3 world,float duration)
        {
            if(Show.root.reduceMotion)return;
            var viewport=Grid.scroll.viewport;
            Vector2 point=(Vector2)viewport.InverseTransformPoint(world)-viewport.rect.center;
            Show.Bag.face.Look(new Vector2(Mathf.Clamp(point.x*1.75f/viewport.rect.width,-.8f,.8f),
                .74f-.38f*point.y/viewport.rect.height),duration);
        }
        internal Action<ItemLinks.ProjectilePath,BagItem,BagItem,bool> BowGuide;
        internal bool HoldingBow => (hoveredBag??Selected)?.Record.Effect==EffectKey.WindBow;
        void ShowBow(BagItem item,bool placed=false)
        {
            if (placed) previewPose = null;
            if(item?.Record.Effect==EffectKey.WindBow && !Expanding)
                BowGuide?.Invoke(ItemLinks.Shot(Model,item),null,null,placed);
            else BowGuide?.Invoke(default,null,null,false);
        }
        void UpdateLinks(float dt)
        {
            // 손을 뗀 뒤 활이 슬롯에 안착할 때까지 실제 배치 경로를 이어서 보여 준다.
            bool previewLanding = InFlight && (linkOnArrival || initial.item?.Record.Effect == EffectKey.WindBow);
            var pose = Grid.PreviewValid ? Grid.Preview : previewLanding ? initial.item : null;
            if(pose!=null){
                if(previewPose==pose && previewTurn==pose.QuarterTurns && previewCell==pose.Position)return;
                previewPose=pose;
                previewTurn=pose.QuarterTurns;
                previewCell=pose.Position;
                var original=Model.Find(pose.Uid);
                var partner=Model.SwapTarget(original,pose.Position,pose.Record);
                bool bow=pose.Record.Effect==EffectKey.WindBow;
                var path=bow?ItemLinks.PreviewShot(Model,pose,original,partner):default;
                BowGuide?.Invoke(path,original,partner,false);
                if(Grid.IsDragging && original!=null){
                    if(bow){
                        int power=InventoryActions.BaseAmount(original);
                        int current=ItemLinks.Shot(Model,original).open;
                        int next=path.open;
                        Note($"{(partner==null?"이동":"교환")} 시 피해   {power+current} → {power+next}     ·     빈칸 {next}개  (+{next})");
                    }
                    else if(partner!=null)Note($"자리 교환    {original.Record.displayName} ↔ {partner.Record.displayName}");
                    else Note("놓으면 이 자리로 옮깁니다.");
                }
                foreach(var view in Grid.Items){
                    if(!view.gameObject.activeSelf)continue;
                    var other=view.entry.source;
                    bool linked=other==partner || other.Uid!=pose.Uid && Linked(pose,other);
                    view.Select(linked,linked);
                }
            }else if(previewPose!=null){
                if(Grid.IsDragging)Note(Grid.OverGrid?"여기에는 놓을 수 없습니다.":"가방 안에 놓아 주세요.");
                previewPose=null;
                HighlightLinks(null);
            }else if(linkHold>0){
                linkHold-=dt;
                if(linkHold<=0)HighlightLinks(hoveredBag??Selected,hoveredBag!=null,false,true);
            }
        }
        BagItem Get(string id) => int.TryParse(id,out var uid) ? Model.Find(uid) : null;
        void HighlightLinks(BagItem focus,bool hovering=false,bool activated=false,bool steady=false)
        {
            previewPose=null;
            linkHold=0;
            foreach(var view in Grid.Items){
                if(!view.gameObject.activeSelf)continue;
                var target=view.entry.source;
                bool linked=activated?gains.Contains(target):Linked(focus,target);
                bool current=target==focus && focus!=null;
                view.Select(current || linked,linked && !current,current && hovering && focus!=Selected);
            }
            links.Display(Grid,focus,Show.root.reduceMotion || steady,activated);
            ShowBow(focus);
        }
        public void Preview(Button button)
        {
            if(!bound)return;
            if(!button || Expanding || Grid.IsDragging || Show.root.HasModal){Show.tooltip.Hide();return;}
            int index=Array.FindIndex(samples,s=>s.button==button);
            if(index<0)return;
            var art=library.entries[page*8+index];
            var entry=library.Present(new BagItem(0,art.item,Vector2Int.zero),Show.root.reduceMotion);
            Show.tooltip.InspectItem(Show.root,entry,"아이템 정보",(RectTransform)button.transform);
        }
        void Hover(BagItemView view)
        {
            var item=view ? Get(view.entry.id) : null;
            Inspected?.Invoke(item);
            hoveredBag=item;
            if(!Show.root.Dragging && !InFlight && (linkHold<=0 || HoldingBow))
                HighlightLinks(Expanding?null:item??Selected,item!=null);
            if(item==null || Expanding || InFlight || Show.root.Dragging || Show.root.HasModal){Show.tooltip.Hide();return;}
            bool offer=Reward && IndexOf(arrangement.Offers,item)>=0;
            string context=offer?"전리품":"내 물건";
            bool bow = item.Record.Effect == EffectKey.WindBow;
            Show.tooltip.InspectItem(Show.root,view.entry,context,(RectTransform)view.transform,
                bowCells:bow ? ItemLinks.Shot(Model,item).open : -1, bowGrid:bow || !offer ? Grid.content : null,
                bag:Model,library:library);
        }

        void Begin(BagItemView view)
        {
            EndAccents();
            ClearSelection();
            hoveredBag=null;
            HighlightLinks(null);
            LookAtBag(view.icon.transform.position,.16f);
            LiftSound();
            if(Grid.Preview!=null)BeginLift(new LiftStart(view),Grid.PreviewImage);
            feeding.Begin(this,view,liftArt);
            Dragged?.Invoke(view.entry.source,true);
        }
        void End(BagItemView view,bool valid)
        {
            var dragged=view.entry?.source;
            FinishLift();
            feeding.End(view,valid);
            Dragged?.Invoke(dragged,false);
            if(!valid){HighlightLinks(Selected);Note("원래 자리에 두었습니다.");}
        }
        internal bool CanFeed => bound && Show.testBag.IsOpen && !committing && !Sorting && !Expanding && example==null &&
            Show.Current=="bag" && (!Show.Run || Show.Run.Route=="bag") && !Grid.TradePartner;

        bool CanDrop(BagItem item,Vector2Int pos,ItemRecord record)
        {
            return !Expanding && (Model.CanPlace(record,pos,item) || (!Sorting && Model.CanFill(item,Model.ItemAt(pos))) ||
                Model.SwapTarget(item,pos,record)!=null);
        }
        void Drop(BagItem item,BagItem pose)
        {
            if(!Sorting && Model.Fill(item,Model.ItemAt(pose.Position))){
                var pouch=Model.ItemAt(pose.Position);
                Select(pouch);
                // 회복약을 담을 때는 일반 아이템 배치와 별개로 기존 주머니 소리를 유지한다.
                if(sounds && sounds.fill)PlayBag(sounds.fill,Show.root.style.sounds.hit);
                else PutSound(pouch);
                Note(pouch.Bottles>=pouch.Record.value?"주머니가 가득 찼어요.":"회복약을 담았어요.");
                return;
            }
            if(item.Position==pose.Position && item.QuarterTurns==pose.QuarterTurns){
                if(item.Record.Effect==EffectKey.WindBow){
                    previewPose=null;
                    ShowBow(item,true);
                }
                Note("원래 자리에 두었습니다.");
                return;
            }
            bool newLink=CreatesLink(pose,item);
            var before=item.PreviewCopy();
            var partner=Model.SwapTarget(item,pose.Position,pose.Record);
            if(partner!=null && Model.TrySwap(item,pose,partner)){
                SetDownInBag(item,false);
                RememberMove(item,before,"두 아이템의 자리를 바꿨습니다.");
                swappedItem=partner;
            }
            else if(!Expanding && Model.TryMoveAs(item,pose)){
                SetDownInBag(item,newLink);
                RememberMove(item,before,"배치를 바꿨습니다.");
            }
            else {RejectPlacement();Note("빈칸으로 옮겨 주세요.");}
        }
        void Rotate(BagItemView view,int direction,Vector2Int pivot)
        {
            var item=Get(view.entry.id);
            if(Expanding || item==null)return;
            var before=item.PreviewCopy();
            if(Model.TryRotate(item,direction,pivot)){
                if(!Show.root.reduceMotion)view.AnimateTurn(direction);
                if(CreatesLink(item,before))ActivateLinks(item);
                else TurnSound(item);
                RememberMove(item,before,"90도 회전했습니다.");
                if(item.Record.Effect==EffectKey.WindBow)ShowBow(item,true);
            }
            else {RejectPlacement(.79f);Note("돌릴 자리가 부족합니다.");}
        }

        public void Use()
        {
            if(!Show.PracticeTools || Sorting || Expanding)return;
            var item=Selected;
            if(Actions.TryUse(item,out string message)){
                Show.Bag.React(item.Record.category==ItemCategory.Weapon ? BagReaction.Attack : BagReaction.Guard);
                Refresh();
            }
            Note(message);
        }
        public void Enhance()
        {
            if(Sorting || Expanding || Selected==null)return;
            if(Show.Run)return;
            if(!Show.PracticeTools){Show.InspectAtForge(Selected);return;}
            if(!Model.TryEnhance(Selected,InventoryActions.MaxEnhancement))return;
            Note(Selected.Record.displayName+"   +"+Selected.Enhancement+" 강화");
            if(!Show.root.reduceMotion){
                portrait.GetComponentInChildren<InventoryRadiance>()?.Ignite();
                foreach(var view in Grid.Items)
                    if(view.isActiveAndEnabled && view.entry.source==Selected)
                        view.icon.GetComponentInChildren<InventoryRadiance>()?.Ignite();
            }
            PlayEnhancement(Selected.Enhancement);
        }
        internal void PlayConfirmation()
        {
            if(!sounds)sounds=Resources.Load<InventorySoundSet>(InventorySoundSet.ResourcePath);
            PlayBag(sounds?sounds.confirm:null,Show.root.style.sounds.select);
        }
        internal void PlayService(AudioClip clip)=>PlayBag(clip,Show.root.style.sounds.jingle);
        internal void PlayEnhancement(int level)
        {
            if(!sounds)sounds=Resources.Load<InventorySoundSet>(InventorySoundSet.ResourcePath);
            var ranks=sounds?sounds.enhance:null;
            PlayBag(ranks!=null && ranks.Length>0?ranks[Mathf.Clamp(level,1,ranks.Length)-1]:null,
                Show.root.style.sounds.jingle);
        }
        public void Remove()
        {
            if(Sorting || Expanding || Selected==null)return;
            string id=Selected.Uid.ToString();
            if(OpenTray(Array.Empty<ItemData>(),0,null))PutBack(id);
        }
        public void Next()
        {
            if(Sorting || Expanding)return;
            Note(Target.NextTurn());
            Refresh();
        }
        public void Expand()
        {
            if(Show.Run && !Expanding)return;
            if(Sorting || example!=null)return;
            if(Expanding){Model.ClearExpansionSelection();return;}
            ClearSelection();
            var level=Show.testLevel;
            if(AtLimit)return;
            Show.Bag.SetFolded(false,false);
            level.AddExp(level.ExpToNext-level.Exp);
            Note("+ 표시에서 세 칸을 고르세요. 고른 칸을 다시 누르면 선택이 풀립니다.");
        }
        void CollectChoices()
        {
            choices.Clear();
            if(!Expanding)return;
            choices.AddRange(Model.ExpansionSelection);
            // 마지막 한 줄의 양쪽 후보를 모두 보여 주고 선택 직후 다시 계산한다.
            if(!Model.CanConfirmExpansion)choices.AddRange(Model.ExpansionCandidates());
        }

        internal Vector2Int? NextExpansion()
        {
            int first=Model.ExpansionSelection.Count;
            if(choices.Count<=first)return null;
            var preferred=new Vector2Int(first,3);
            return choices.Contains(preferred) && !Model.IsSelectedForExpansion(preferred)?preferred:choices[first];
        }

        void Toggle(Vector2Int p)
        {
            if(!Expanding){if(!Sorting)ClearSelection();return;}
            if(!Model.ToggleExpansionCell(p))return;
            if(!Show.PracticeTools && Model.IsSelectedForExpansion(p))Show.Bag.Attend(Grid.CellCenter(p),0);
            Note(Model.CanConfirmExpansion?"확정하면 선택한 칸이 열립니다.":
                $"가방을 넓힐 칸을 {Model.SelectionTarget-Model.ExpansionSelection.Count}개 더 고르세요.");
        }
        public void ConfirmExpansion()
        {
            if(!Model.CanConfirmExpansion)return;
            var opened=new List<Vector2Int>(Model.ExpansionSelection);
            if(!Model.ConfirmExpansion())return;
            Note("가방이 "+Model.OpenCount+"칸으로 늘었습니다.");
            PlayBag(sounds?sounds.expand:null,Show.root.style.sounds.expand);
            if(afterExpansion && !Expanding)OfferAfterGrowth();
            if(bound && !Show.PracticeTools && opened.Count>0)
                Show.Bag.Attend(Grid.CellCenter(opened[opened.Count-1]),.25f,true);
            if(bound)RevealCells(opened);
        }

        void Note(string text)=>(Sorting?trayNote:feedback).text=text;
        void Refresh()
        {
            ResetFeedback();
            hoveredBag=null;
            if(InFlight)FinishLift();
            Show.tooltip.Hide();
            if(Selected!=null && Model.Find(Selected.Uid)!=Selected)Selected=null;
            entries.Clear();
            foreach(var item in Model.Items)entries.Add(library.Present(item,Show.root.reduceMotion));
            CollectChoices();
            Vector2 scroll=Grid.scroll.normalizedPosition;
            Grid.CanDrag=!Expanding;
            Grid.Present(Model.OpenCells,choices,entries,Model.UsedCount);
            foreach(var view in Grid.Items)view.button.interactable=!Expanding;
            Grid.scroll.normalizedPosition=scroll;
            int order=1;
            foreach(var cell in Model.ExpansionSelection)Grid.MarkExpansion(cell,order++,!Show.PracticeTools);
            HighlightLinks(Selected);
            var bag=Show.Bag;
            bool practice=Show.PracticeTools && !Sorting && !Expanding;
            bag.ShowMana(practice);
            if(practice)bag.mana.Display(Target.Mana,PracticeTarget.MaxMana);
            if(!Expanding || Show.PracticeTools)CloseGrowth();
            // 보상 정리와 확장 확정은 가방 안에 남긴다. 일반 정비에서만 상단 이동 버튼을 쓴다.
            var link=Show.currentPanel.Find("control_j-btn_0");
            bool navigation=Show.Run && Show.CanReturn && Show.Current=="bag" && !Sorting && !Expanding && link!=null;
            if(link!=null)link.anchor.gameObject.SetActive(navigation);
            if(Sorting){DisplayTray();return;}
            if(navigation){
                link.control.command="action";
                ButtonFinish.SetAvailable(link.control.button,true);
                RunRoomView.ReturnLink(link);
                bag.SetStatus($"빈칸  {Model.OpenCount-Model.UsedCount}개");
            }else{
                bag.SetAction(Expanding?$"확장 확정  {Model.ExpansionSelection.Count}/{Model.SelectionTarget}":Show.ReturnCaption("정비 마치기"),"");
                bag.action.button.interactable=!Expanding || Model.CanConfirmExpansion;
                bag.action.Refresh();
            }
            var header=Show.currentPanel.Find("panel_j-header_0");
            if(header!=null)header.texts[0].text="모험가　 /　 Lv. "+Show.testLevel.Level;
            expandText.text=Expanding?"선택 해제":AtLimit?"확장 완료":"가방 확장";
            ButtonFinish.SetAvailable(expand, !Show.Run && example==null && (Expanding || !AtLimit));
            ButtonFinish.SetAvailable(reset, example==null);
            ButtonFinish.SetAvailable(turn, !Expanding);
            ButtonFinish.SetAvailable(lootButton, !Expanding);
            if(Show.Run){
                if(Expanding){PresentGrowth();return;}
                PresentDesk();
                expand.gameObject.SetActive(false);
                enhance.gameObject.SetActive(false);
                remove.gameObject.SetActive(false);
                Detail();
                return;
            }
            turnText.text=Target.Health==0 || Target.Enemy==0?"다시 연습":"다음 턴";
            foreach(var s in samples)s.button.interactable=!Expanding;
            stats.text=$"{Target.Turn}턴     체력 {Target.Health} / {PracticeTarget.MaxHealth}     보호막 {Target.Block}     적 체력 {Target.Enemy} / {PracticeTarget.MaxEnemy}";
            if(Target.Weaken>0)stats.text+="   약화 "+Target.Weaken;
            if(Target.Burn>0)stats.text+="   지속 "+Target.Burn;
            if(Target.Boost>0)stats.text+="   강화 "+Target.Boost;
            if(Expanding && !Show.PracticeTools){PresentGrowth();return;}
            PresentDesk();
            Detail();
        }
        static void Align(RectTransform rect,float left)
        {
            rect.anchoredPosition=new Vector2(left+rect.rect.width*rect.pivot.x,rect.anchoredPosition.y);
        }
        static void SetAction(Button button,bool enabled)
        {
            ButtonFinish.SetAvailable(button, enabled);
            button.GetComponentInChildren<TMP_Text>(true).alpha=enabled?1:.45f;
        }
        void Detail()
        {
            var item=Selected;
            bool active=item!=null && !Expanding;
            SetAction(use,Show.PracticeTools && active && PracticeTarget.Supports(item.Record));
            SetAction(enhance,!Show.Run && active && ItemLinks.CanEnhance(item.Record) && item.Enhancement<InventoryActions.MaxEnhancement);
            SetAction(remove,active && item.CanRemove);
            discard.gameObject.SetActive(!Show.Run || active);
            SetAction(discard,active && item.CanRemove);
            if(!ledgerVisible){
                var leading=item==null?backing.rectTransform:status.rectTransform;
                float x=leading.anchoredPosition.x-leading.rect.width*leading.pivot.x;
                Align(title.rectTransform,x);
                Align(description.rectTransform,x);
                Align(category.rectTransform,x);
            }
            backing.enabled=!ledgerVisible && item!=null;
            portrait.enabled=item!=null || ledgerVisible;
            if(ledgerVisible){
                portrait.rectTransform.sizeDelta=Vector2.one*(item?.Record.category switch {
                    ItemCategory.Weapon=>192f,ItemCategory.Gem or ItemCategory.Consumable=>129.6f,_=>158.4f});
            }
            if(item==null){
                bool empty=Model.Items.Count==0;
                if(ledgerVisible){
                    portrait.sprite=bagEmblem;
                    InventoryRadiance.Apply(portrait,null);
                    category.text="가방　 /　 소지품";
                    title.text=empty?"가방이 비었어요":"아이템 선택";
                    description.text=empty?"전리품을 획득하면 여기에 담겨요.":"가방에서 아이템을 골라 보세요.";
                    status.text=empty?"":"아이템을 끌어서 자리를 바꿀 수 있어요.";
                    return;
                }
                category.text=Expanding?"가방 확장":"아이템 정보";
                title.text=Expanding?"넓힐 칸을 고르세요":empty?"가방이 비었어요":"가방에서 아이템을 고르세요";
                description.text=Expanding?$"수납칸   {Model.OpenCount} → {Model.OpenCount+Model.SelectionTarget}칸":
                    empty?(Show.PracticeTools?"아래 목록에서 아이템을 넣어 보세요.":"전리품을 획득하면 이곳에 표시됩니다."):"아이템의 효과와 사용 조건을 볼 수 있습니다.";
                status.text="";
                return;
            }
            var d=item.Record;
            var a=library.Find(item) ?? new ItemAppearance { item=item.Data,sprite=item.Data.Icon };
            portrait.sprite=a.sprite;
            InventoryRadiance.Apply(portrait,library.Effect(item.Enhancement,Show.root.reduceMotion));
            InventoryLining.Bind(backing,library.neutral,d);
            title.text=d.displayName+(item.Enhancement>0?"   +"+item.Enhancement:"");
            category.text=ItemText.Type(d)+(!Show.PracticeTools?"":a.preview?"   /   시안":"   /   ID "+d.id);
            int bonus=OpeningBonus(item);
            description.text=item.Record.Effect==EffectKey.RemedyPouch
                ? $"작은 회복약   {item.Bottles} / {d.value}병"
                : d.Effect==EffectKey.WindBow
                    ? ItemText.Summary(d,InventoryActions.BaseAmount(item)+ItemLinks.Shot(Model,item).open)
                    : ItemText.Summary(item);
            status.text=$"점유 {Count(item)}칸     마나 {(item.Awakened?"전부":d.id==11034?"1~3":d.manaCost.ToString())}"+(ItemLinks.Direct(item) || d.Effect==EffectKey.Block ? "     보석 +"+bonus : "");
            if(d.category==ItemCategory.Gem){
                int total=0;
                foreach(var target in Model.Items)if(InventoryActions.Affects(item,target) || ItemLinks.Contact(item,target) || d.id==13021 && ItemLinks.Shot(Model,target).crystal==item)total++;
                status.text=$"점유 {Count(item)}칸     효과를 받는 장비 {total}개";
            }
        }
        static int Count(BagItem item){int n=0;foreach(var _ in item.OccupiedCells())n++;return n;}
        // 첫 직격 전의 고정 보너스만 표시. 조건부 발동은 전투 미리보기에서 계산.
        internal int OpeningBonus(BagItem item)
        {
            if(Show.PracticeTools || item.Record.Effect==EffectKey.Block)return Actions.Bonus(item);
            if(!ItemLinks.Direct(item))return 0;
            int bonus=0;
            foreach(var gem in Model.Items){
                var effect=gem.Record.Effect;
                if(effect==EffectKey.AdjacentAttackBonus && ItemLinks.Trace(Model,gem).Contains(item) ||
                    effect==EffectKey.ColumnAttackBonus && InventoryActions.Affects(gem,item))
                    bonus+=InventoryActions.BaseAmount(gem);
            }
            return bonus;
        }
    }
}

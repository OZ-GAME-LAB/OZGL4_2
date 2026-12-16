using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameLab.UI
{
    public sealed partial class InventoryDesk
    {
        public GameObject controls, tray;
        public RectTransform floor;
        public RawImage viewport;
        public InventoryLanding landing;
        public ItemData[] modelRewards;
        public Button randomDrop;
        readonly System.Random sampleRandom=new();
        bool sampleTray;
        public void Shortcut(int key)
        {
            if(!bound || committing || Show.root.Dragging)return;
            if(Expanding){Note("가방 확장을 먼저 마쳐 주세요.");return;}
            if(Sorting){
                if(!sampleTray){Note("지금 정리 중인 가방을 먼저 마쳐 주세요.");return;}
                if(key!=6 && (arrangement.HasUnpacked || arrangement.Taken>0 || arrangement.DiscardCount>0)){
                    Note("선택을 확정하거나 취소한 뒤 바꿀 수 있어요.");return;
                }
                if(key==8){RandomizeRewards();return;}
                CloseTray();
            }
            if(key==6){ClearSelection();Note("가방으로 돌아왔습니다.");}
            if(key==7)OpenModels();
            if(key==8)OpenRandom();
            if(key==9)OpenSample();
        }
        public Sprite ground;
        public Image mat, heldIcon;
        public Button lootButton, previous, following, switchTray, cancel, skip, confirm;
        public TMP_Text trayNote, counter, pageNumber, trayTab, acceptText, guidance;
        public InventoryPickButton[] picks;
        public ItemData[] sampleRewards;
        [Tooltip("테스트 전리품의 최대 선택 수. 0이면 가방에 들어가는 만큼 담습니다.")]
        [Min(0)] public int sampleLimit;

        public bool Sorting => arrangement != null;
        public InventoryDropStage Stage {get;private set;}
        public bool OnGround => Sorting;
        internal int Taken=>arrangement?.Taken??0;
        bool Reward => Sorting && (arrangement.Offers.Count>0 || Show.Run && resolved!=null);
        readonly List<BagItem> unpacked = new();
        // Floor indices are visual only. The arrangement keeps the original reward order.
        readonly List<BagItem> groundItems = new();
        InventoryPickButton[] regular,wide;
        // A four-drop encounter plus a full starting bag still fits on the same stone.
        void ReserveFloor()
        {
            if(wide==null){
                wide=new InventoryPickButton[InventoryDropStage.MaxVisible];
                Array.Copy(regular,wide,regular.Length);
                for(int i=regular.Length;i<wide.Length;i++){
                    wide[i]=Instantiate(regular[0],regular[0].transform.parent,false);
                    wide[i].gameObject.SetActive(false);
                }
            }
            picks=wide;
        }
        BagInventory.Arrangement arrangement;
        InventoryActions originalActions;
        BagItem heldOffer;
        InventoryPickButton heldPick;
        Action<int[]> resolved;
        int trayPage;
        bool committing;

        void BindTray()
        {
            regular=picks;
            landing.Bind(Show.root,sounds);
            lootButton.onClick.AddListener(OpenModels);
            randomDrop.onClick.AddListener(RandomizeRewards);
            previous.onClick.AddListener(()=>{trayPage--;DisplayTray();});
            following.onClick.AddListener(()=>{trayPage++;DisplayTray();});
            // Preserve the serialized artwork, but use one stone surface for both flows.
            mat.gameObject.SetActive(false);
            mat.enabled=false;
            switchTray.gameObject.SetActive(false);
            cancel.onClick.AddListener(ResetTray);
            skip.onClick.AddListener(SkipRewards);
            confirm.onClick.AddListener(ConfirmTray);
        }

        public void OpenSample() => ShowRewards(sampleRewards,sampleLimit,null,true);
        public void OpenModels() => ShowRewards(modelRewards,sampleLimit,null,true);

        void RandomizeRewards()
        {
            if(!sampleTray || !OnGround || committing || Show.root.Dragging || arrangement.Taken!=0 ||
                arrangement.HasUnpacked || arrangement.DiscardCount!=0)return;
            CloseTray();
            OpenRandom();
        }
        void OpenRandom()
        {
            var pool=(ItemData[])modelRewards.Clone();
            int n=Math.Min(picks.Length,pool.Length);
            for(int i=0;i<n;i++){
                int j=sampleRandom.Next(i,pool.Length);
                (pool[i],pool[j])=(pool[j],pool[i]);
            }
            Array.Resize(ref pool,n);
            ShowRewards(pool,sampleLimit,null,true);
        }
        bool afterExpansion;
        Action afterGrowth;
        public void OpenEncounter(bool levelUp,Action offer=null)
        {
            if(Sorting)return;
            if(levelUp && !Expanding && !Show.testLevel.IsMaxLevel)Expand();
            afterExpansion=Expanding;
            afterGrowth=offer??OpenModels;
            if(!afterExpansion)OfferAfterGrowth();
        }
        void OfferAfterGrowth()
        {
            afterExpansion=false;
            var next=afterGrowth;
            afterGrowth=null;
            next?.Invoke();
        }

        // 이미 결정된 보상만 받는다. 확정 시 입력 목록의 인덱스, 건너뛰면 빈 배열, 취소 시 지급 없음.
        public bool OpenRewards(IReadOnlyList<ItemData> drops,int limit,Action<int[]> onResolved)=>
            ShowRewards(drops,limit,onResolved,false);

        bool ShowRewards(IReadOnlyList<ItemData> drops,int limit,Action<int[]> onResolved,bool sample)
        {
            if(sample && limit==0 && drops!=null)limit=drops.Count;
            if(!bound || drops==null || drops.Count==0 && !(Show.Run && onResolved!=null) || limit<=0 || Sorting)return false;
            foreach(var data in drops){
                if(!data || (!library.Find(data)?.sprite && !data.Icon) || data.Data.width<1 || data.Data.height<1){
                    Note("아이템 정보나 아이콘이 빠져 있어 전리품을 열 수 없습니다.");
                    return false;
                }
            }
            return OpenTray(drops,limit,onResolved,sample);
        }

        bool OpenTray(IReadOnlyList<ItemData> drops,int limit,Action<int[]> onResolved,bool sample=false)
        {
            if(!bound || Sorting || Expanding || Show.root.Dragging)return false;
            FinishRewardFade();
            ClearSelection();
            sampleTray=sample;
            Live.Changed-=Refresh;
            arrangement=new BagInventory.Arrangement(Live,drops,limit);
            Live.Changed+=SourceChanged;
            Model.Changed+=Refresh;
            originalActions=Actions;
            Actions=new InventoryActions(Model,Target);
            if(Selected!=null)Selected=Model.Find(Selected.Uid);
            resolved=onResolved;
            groundItems.Clear();
            groundItems.AddRange(arrangement.Offers);
            trayPage=0;
            Grid.ReturnArea=floor;
            Grid.DiscardArea=Reward?null:(RectTransform)trayDiscard.transform;
            controls.SetActive(false);
            tray.SetActive(true);
            Show.currentPanel.Find("room_journey_0").graphic.overrideSprite=ground;
            Show.currentPanel.Find("panel_j-header_0").texts[1].text=Reward?"전리품":"가방 정리";
            Refresh();
            Note(Reward?"클릭하거나 끌어서 가방과 바닥 사이로 물건을 옮기세요.":"가방에서 물건을 꺼내 자리를 바꿔 보세요.");
            return true;
        }

        void SourceChanged()
        {
            if(committing)return;
            CloseTray();
            Note("가방이 바뀌어 선택을 취소했습니다.");
        }

        void CloseTray(int acquired=0)
        {
            CloseDiscard();
            FinishLift();
            CancelOffer();
            Grid.CancelDrag();
            Grid.ReturnArea=null;
            Grid.DiscardArea=null;
            Live.Changed-=SourceChanged;
            Model.Changed-=Refresh;
            arrangement.Dispose();
            arrangement=null;
            groundItems.Clear();
            unpacked.Clear();
            resolved=null;
            Actions=originalActions;
            originalActions=null;
            Live.Changed+=Refresh;
            controls.SetActive(true);
            if(Stage)Stage.Close();
            if(picks!=regular){
                for(int i=regular.Length;i<picks.Length;i++)picks[i].gameObject.SetActive(false);
                picks=regular;
            }
            if(acquired==0 || Show.root.reduceMotion)HideTray();
            if(Selected!=null)Selected=Live.Find(Selected.Uid);
            Refresh();
            if(acquired>0 && !Show.root.reduceMotion)RevealRewards(acquired);
        }

        void ResetTray()
        {
            if(!Sorting || committing || Show.root.CapturesGameInput)return;
            var items=new List<ItemData>();
            foreach(var it in arrangement.Offers)items.Add(it.Data);
            var done=resolved;
            int cap=arrangement.Limit;
            CloseTray();
            if(OpenTray(items,cap,done,sampleTray))Show.Loot?.RestorePiles();
        }
        internal void BackFromTray()
        {
            // A pending encounter still needs a decision. Loose practice drops can be closed.
            if(Reward && resolved!=null && !sampleTray)ResetTray();
            else CancelTray();
        }

        public void CancelTray()
        {
            if(!Sorting || committing)return;
            CloseTray();
            Note("원래 배치로 돌아왔습니다.");
        }
        void SkipRewards()
        {
            if(Reward && arrangement.Taken==0)AskToLeave();
        }
        public void ConfirmTray()
        {
            if(!Sorting || committing || Show.root.CapturesGameInput)return;
            if(Reward){AskToLeave();return;}
            if(arrangement.CanFinish)CommitTray();
        }

        void CommitTray()
        {
            if(!Sorting || committing || Show.root.CapturesGameInput)return;
            var done=resolved;
            int discarded=arrangement.DiscardCount+(Reward?unpacked.Count:0);
            committing=true;
            int[] picked;
            try {
                bool ok=Reward?arrangement.CommitLoot(out picked,Show.Run && arrangement.Offers.Count==0):arrangement.Commit(out picked);
                if(!ok){Note("배치를 다시 확인해 주세요.");return;}
            } finally {committing=false;}
            CloseTray(picked.Length);
            Note(discarded>0 && picked.Length==0?$"아이템 {discarded}개를 버렸습니다.":
                discarded>0?$"전리품 {picked.Length}개를 챙기고 아이템 {discarded}개를 버렸습니다.":
                picked.Length>0?$"전리품 {picked.Length}개를 챙겼습니다.":"가방을 정리했습니다.");
            done?.Invoke(picked);
            // Screen navigation resets the voice. Start the cue once the destination is active.
            if(this && Show)PlayBag(sounds?(discarded>0 && picked.Length==0?sounds.discard:sounds.confirm):null,Show.root.style.sounds.jingle);
        }

        void DisplayTray()
        {
            FinishLift();
            hovered=null;
            Show.tooltip.Hide();
            unpacked.Clear();
            foreach(var it in arrangement.Owned)if(!arrangement.Contains(it))unpacked.Add(it);
            IReadOnlyList<BagItem> items=Reward?groundItems:unpacked;
            landing.gameObject.SetActive(true);
            int pages=Mathf.Max(1,(items.Count+picks.Length-1)/picks.Length);
            trayPage=Mathf.Clamp(trayPage,0,pages-1);
            previous.gameObject.SetActive(pages>1);
            following.gameObject.SetActive(pages>1);
            ButtonFinish.SetAvailable(previous, trayPage>0);
            ButtonFinish.SetAvailable(following, trayPage<pages-1);
            pageNumber.text=pages>1?$"{trayPage+1} / {pages}":"";
            int taken=arrangement.Taken;
            int count=Math.Min(picks.Length,items.Count-trayPage*picks.Length);
            for(int i=0;i<picks.Length;i++){
                int slot=trayPage*picks.Length+i;
                var it=slot<items.Count?items[slot]:null;
                picks[i].Present(it,it==null?null:library.Present(it,Show.root.reduceMotion),
                    it!=null && arrangement.Contains(it),Reward && taken>=arrangement.Limit && IndexOf(arrangement.Offers,it)>=0);
            }
            if(!Stage)Stage=InventoryDropStage.Create(library.dropStage);
            Stage.SetView(viewport,landing,false);
            Stage.Present(picks,count,floor.rect.size,Show.root.reduceMotion);
            counter.text=!Reward?$"꺼낸 물건   {unpacked.Count}개":
                Show.Run?$"챙긴 전리품   {taken}개":sampleTray && sampleLimit==0?$"전리품    {taken}개 선택":$"선택    {taken}  /  {arrangement.Limit}";
            switchTray.gameObject.SetActive(false);
            bool empty=Reward && taken==0;
            trayDiscard.gameObject.SetActive(!Reward);
            ButtonFinish.SetAvailable(trayDiscard, !Reward && Model.Items.Count>0);
            skip.GetComponentInChildren<TMP_Text>(true).text=Show.Run && Reward?"다음으로":unpacked.Count>0?"이대로 이동":"모두 두고 가기";
            randomDrop.gameObject.SetActive(sampleTray && Reward);
            ButtonFinish.SetAvailable(randomDrop, empty && !arrangement.HasUnpacked);
            skip.gameObject.SetActive(empty);
            confirm.gameObject.SetActive(!empty);
            ButtonFinish.SetAvailable(confirm, Reward?taken>0:arrangement.CanFinish);
            acceptText.text=arrangement.DiscardCount>0?"변경 확정":Reward?"획득 확정":"정리 완료";
            if(Reward)acceptText.text=taken+"개 획득 확정";
            string mode=sampleTray && Reward?"F6 가방   ·   F7 전체   ·   F8 랜덤   ·   F9 혼합     |     ":"";
            guidance.text=mode+(arrangement.HasUnpacked?"꺼낸 물건을 모두 다시 담아야 확정할 수 있습니다.":
                arrangement.DiscardCount>0?$"버릴 아이템 {arrangement.DiscardCount}개   ·   Esc 취소":
                "드래그 중 휠 또는 R 회전   ·   Esc 취소");
            if(Reward){
                int left=unpacked.Count+arrangement.Offers.Count-taken;
                guidance.text=mode+(unpacked.Count>0?$"바닥에 내 물건 {unpacked.Count}개가 있어요.":
                    taken>0 && left>0?$"바닥에 남은 {left}개는 두고 갑니다.":"드래그 중 휠 또는 R 회전   ·   Esc 취소");
            }
            if((Show.Run || Show.Loot!=null) && Reward){
                Show.Loot?.LootHeader();
                guidance.text=unpacked.Count>0?$"바닥에 내 물건 {unpacked.Count}개가 있어요.   ·   남은 금화는 자동으로 챙깁니다.":
                    "금화는 클릭하거나 가방에 놓으세요. 남은 금화는 이동할 때 챙깁니다.";
            }
            Show.Bag.SetAction(Show.Run?"배치 초기화":"선택 취소","");
            Show.Bag.action.button.interactable=true;
            Show.Bag.action.Refresh();
        }
        void PutBack(string id)=>PutBack(id,null);
        void PutBack(string id,PointerEventData pointer)
        {
            if(!Sorting)return;
            var item=Get(id);
            if(item==null)return;
            if(Reward){
                int index=groundItems.IndexOf(item);
                if(index<0){
                    int first=trayPage*picks.Length;
                    int end=Math.Min(first+picks.Length,groundItems.Count);
                    for(int i=first;i<end;i++){
                        if(!arrangement.Contains(groundItems[i]))continue;
                        index=i;
                        groundItems[i]=item;
                        break;
                    }
                    if(index<0){index=groundItems.Count;groundItems.Add(item);}
                }
                if(groundItems.Count>regular.Length && arrangement.Offers.Count<=regular.Length && picks==regular)
                    ReserveFloor();
                trayPage=index/picks.Length;
            }else trayPage=0;
            if(!arrangement.Unpack(item))return;
            if(!Reward){trayPage=unpacked.IndexOf(item)/picks.Length;DisplayTray();}
            var pick=Array.Find(picks,p=>p.Item==item);
            if(pick)ReleaseOnStone(pick,pointer);
            Note("바닥에 내려놓았어요. 다시 누르면 가방에 담을 수 있어요.");
        }
        void ReleaseOnStone(InventoryPickButton pick,PointerEventData pointer)
        {
            Vector2 point=floor.InverseTransformPoint(pick.transform.position);
            if(pointer!=null)
                RectTransformUtility.ScreenPointToLocalPointInRectangle(floor,pointer.position,pointer.pressEventCamera,out point);
            if(Show.Run || Show.Loot!=null || unpacked.Contains(pick.Item))point=ClearLanding(pick,point);
            bool carried=pointer!=null && pick.Appearance?.model && lifted;
            var grip=carried?lifted.Rotation:Quaternion.Euler(0,0,-90*pick.Item.QuarterTurns);
            Stage.DropAt(picks,Array.IndexOf(picks,pick),point-floor.rect.center,grip,
                carried?sway:Vector2.zero,carried?lifted.Length:0,carried?angularSpeed:0);
        }
        // Keep the requested position whenever possible. Search outwards only for an occluded drop.
        Vector2 ClearLanding(InventoryPickButton picked,Vector2 point)
        {
            var half=picked.Bounds*.47f;
            var area=floor.rect;
            float Room(Vector2 at){
                float room=Show.Loot?.CoinRoom(at,half)??float.PositiveInfinity;
                foreach(var other in picks){
                    if(other==picked || !other.isActiveAndEnabled || !other.icon.enabled)continue;
                    Vector2 delta=at-(Vector2)floor.InverseTransformPoint(other.transform.position);
                    var span=half+other.Extent*.5f;
                    room=Mathf.Min(room,Mathf.Max(Mathf.Abs(delta.x)-span.x,Mathf.Abs(delta.y)-span.y));
                }
                return room;
            }
            var best=point;
            float free=Room(best);
            if(free>=6f)return best;
            for(float radius=14.4f;radius<=216f;radius+=14.4f){
                for(int i=0;i<16;i++){
                    float angle=i*Mathf.PI/8;
                    var attempt=point+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius;
                    if(!area.Contains(attempt-half) || !area.Contains(attempt+half))continue;
                    float score=Room(attempt);
                    if(score>=10.8f)return attempt;
                    if(score>free){best=attempt;free=score;}
                }
            }
            return best;
        }
        static int IndexOf(IReadOnlyList<BagItem> items,BagItem item)
        {
            for(int i=0;i<items.Count;i++)if(items[i]==item)return i;
            return -1;
        }

        InventoryPickButton hovered;
        public void InspectOffer(InventoryPickButton pick)
        {
            hovered=pick;
            if(!Sorting || !pick || Show.root.Dragging || Show.root.HasModal){Show?.tooltip.Hide();return;}
            var it=pick.Item;
            var d=it.Record;
            Show.tooltip.icon.preserveAspect=true;
            Show.tooltip.Inspect((RectTransform)pick.transform,Show.root.tooltipLayer,pick.Front,
                TipTitle(d,it.Enhancement,Count(it)),(Reward && unpacked.Contains(it)?"내 물건   ·   ":"")+Describe(d,d.value+it.Enhancement),
                library.Effect(it.Enhancement,Show.root.reduceMotion));
            PositionTooltip(pick);
            Inspected?.Invoke(it);
        }
        void PositionTooltip(InventoryPickButton pick)
        {
            var layer=Show.root.tooltipLayer;
            var box=Show.tooltip.panel;
            var point=layer.InverseTransformPoint(pick.transform.TransformPoint(Vector3.up*pick.Extent.y*.5f));
            var pad=box.rect.size*.5f+Vector2.one*14.4f;
            float x=point.x, y=point.y+pad.y;
            // Near the header, use the side with the most space instead of covering the page controls.
            float top=layer.InverseTransformPoint(floor.TransformPoint(new Vector2(0,floor.rect.yMax))).y;
            if(y+pad.y>top){
                var center=layer.InverseTransformPoint(pick.transform.position);
                float dx=pick.Extent.x*.5f+pad.x;
                x=center.x+dx+pad.x<=layer.rect.xMax?center.x+dx:center.x-dx;
                y=Mathf.Min(top-pad.y,point.y);
            }else{
                // Keep the hovered item under the tooltip. Slide only as far as necessary to clear neighbours.
                float left=layer.rect.xMin+pad.x,right=layer.rect.xMax-pad.x;
                float origin=Mathf.Clamp(point.x,left,right);
                x=origin;
                float best=float.PositiveInfinity;
                void Evaluate(float candidate){
                    candidate=Mathf.Clamp(candidate,left,right);
                    if(Mathf.Abs(candidate-point.x)>box.rect.width*.5f-9.6f)return;
                    float cost=Mathf.Abs(candidate-origin);
                    foreach(var other in picks){
                        if(other==pick || !other.isActiveAndEnabled || !other.icon.enabled)continue;
                        Vector2 p=layer.InverseTransformPoint(other.transform.position);
                        Vector2 gap=pad+other.Extent*.5f;
                        float w=gap.x-Mathf.Abs(candidate-p.x),h=gap.y-Mathf.Abs(y-p.y);
                        if(w>0 && h>0)cost+=w*h;
                    }
                    if(cost<best){best=cost;x=candidate;}
                }
                Evaluate(origin);
                if(best>0)foreach(var other in picks){
                    if(other==pick || !other.isActiveAndEnabled || !other.icon.enabled)continue;
                    float middle=layer.InverseTransformPoint(other.transform.position).x;
                    float span=pad.x+other.Extent.x*.5f;
                    Evaluate(middle-span);
                    Evaluate(middle+span);
                }
            }
            box.anchoredPosition=new Vector2(Mathf.Clamp(x,layer.rect.xMin+pad.x,layer.rect.xMax-pad.x),
                Mathf.Clamp(y,layer.rect.yMin+pad.y,layer.rect.yMax-pad.y));
        }
        public void TurnOffer(BagItem item,int dir)
        {
            if(!Sorting || Show.root.CapturesGameInput || !arrangement.Rotate(item,dir))return;
            TurnSound(item);
            int index=Array.FindIndex(picks,p=>p.Item==item);
            if(index>=0)Stage.Turn(index,dir);
            DisplayTray();
            Note("90도 회전했습니다.");
        }

        public void Take(InventoryPickButton pick)
        {
            var item=pick.Item;
            if(!Sorting || Show.root.CapturesGameInput || item==null || arrangement.Contains(item))return;
            int before=item.QuarterTurns;
            var start=new LiftStart(pick);
            bool ok=arrangement.Pack(item);
            Placed(item,ok);
            if(ok){LiftSound();FlyToBag(start,Motion.Pickup,CreatesLink(item));}
            if(ok && before!=item.QuarterTurns)Note("빈칸에 맞춰 돌려 담았습니다.");
        }
        void Placed(BagItem item,bool ok)
        {
            if(!ok){
                Note(Reward && IndexOf(arrangement.Offers,item)>=0 && arrangement.Taken>=arrangement.Limit?
                    $"전리품은 최대 {arrangement.Limit}개까지 담을 수 있습니다.":"빈칸이 맞지 않습니다. 물건을 돌리거나 옮겨 보세요.");
                return;
            }
            HighlightLinks(null);
            Note(Reward && arrangement.Taken==arrangement.Limit?"다 담았습니다. 확정하기 전까지 바꿀 수 있습니다.":"가방에 담았습니다.");
        }

        public void StartOffer(InventoryPickButton pick,PointerEventData e)
        {
            if(!Sorting || Show.root.CapturesGameInput || heldOffer!=null)return;
            EndAccents();
            ClearSelection();
            LiftSound();
            if(!Show.root.reduceMotion)Show.Bag.face.Look(new Vector2(.76f,.38f),.16f);
            var item=pick.Item;
            heldOffer=item;
            heldPick=pick;
            var start=new LiftStart(pick);
            pick.ShowArt(false);
            hovered=null;
            HighlightLinks(null);
            Show.tooltip.Hide();
            heldIcon.sprite=pick.Front;
            heldIcon.material=pick.icon.material;
            heldIcon.gameObject.SetActive(true);
            var rect=heldIcon.rectTransform;
            rect.SetParent(Show.root.dragLayer,false);
            rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one*.5f;
            Grid.BeginPreview(item,heldIcon,library.Find(item.Data),arrangement.CanPack);
            Show.root.SetDrag(CancelOffer);
            Dragged?.Invoke(item,true);
            DragOffer(item,e,false);
            BeginLift(start,heldIcon);
        }
        void CancelOffer()
        {
            if(heldOffer==null)return;
            FinishLift();
            var prev=heldOffer;
            heldOffer=null;
            if(heldPick)heldPick.ShowArt(true);
            heldPick=null;
            heldIcon.gameObject.SetActive(false);
            heldIcon.transform.SetParent(tray.transform,false);
            Show.root.SetDrag(null);
            Grid.ClearPreview();
            if(Stage)Stage.Project(picks);
            Dragged?.Invoke(prev,false);
        }
        public void DragOffer(BagItem item,PointerEventData e,bool release)
        {
            if(heldOffer==null || heldOffer!=item)return;
            Grid.UpdatePreview(e);
            if(!release)return;
            bool inside=Grid.OverGrid,valid=Grid.PreviewValid;
            bool returned=!inside && RectTransformUtility.RectangleContainsScreenPoint(floor,e.position,e.pressEventCamera);
            var pose=Grid.Preview;
            var released=heldPick;
            CancelOffer();
            if(inside && Sorting){
                bool packed=valid && arrangement.Pack(item,pose.Position,pose);
                Placed(item,packed);
                if(packed)SetDownInBag(item,CreatesLink(item));
            }
            else if(returned && Sorting)ReleaseOnStone(released,e);
        }
    }
}

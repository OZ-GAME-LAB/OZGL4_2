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
        bool sampleTray, floorMoved;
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
        [SerializeField] TMP_Text lootBalance;

        internal void ShowFloorCount(int? gold)
        {
            lootBalance.gameObject.SetActive(gold.HasValue);
            counter.rectTransform.anchoredPosition = new Vector2(gold.HasValue ? 375 : 487.2f, 4);
            if (gold.HasValue) lootBalance.text = $"보유   {gold.Value:N0} G";
            counter.text = gold.HasValue || Reward ? $"{FloorCount}개 남음" : $"꺼낸 물건   {unpacked.Count}개";
        }

        internal int FloorCount => arrangement==null ? 0 : arrangement.Offers.Count-arrangement.Taken+unpacked.Count;
        bool Reward => Sorting && (arrangement.Offers.Count>0 || Show.Run && resolved!=null);
        readonly List<BagItem> unpacked = new();
        // Floor indices are visual only. The arrangement keeps the original reward order.
        readonly List<BagItem> groundItems = new();
        InventoryPickButton[] regular,wide;
        // 전리품이 많을 때만 바닥에 표시할 칸 추가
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
        InventoryActions trayActions;
        BagItem heldOffer;
        bool exclaimed;
        internal bool ShowingPrize(BagItem item)=>Sorting && (heldOffer==item || heldOffer==null && arrangement.Contains(item));
        InventoryPickButton heldPick;
        Action<int[]> resolved;
        int trayPage;
        bool committing;

        void BindTray()
        {
            var models=new List<ItemData>(modelRewards);
            foreach(var entry in library.entries)
                if(entry.model && entry.sprite && !models.Contains(entry.item))models.Add(entry.item);
            modelRewards=models.ToArray();
            regular=picks;
            landing.Bind(Show.root,sounds);
            lootButton.onClick.AddListener(OpenModels);
            randomDrop.onClick.AddListener(RandomizeRewards);
            previous.onClick.AddListener(()=>ChangePage(-1));
            following.onClick.AddListener(()=>ChangePage(1));
            // Preserve the serialized artwork, but use one stone surface for both flows.
            mat.gameObject.SetActive(false);
            mat.enabled=false;
            switchTray.gameObject.SetActive(false);
            ButtonFinish.OutlineChoice(cancel,cancel.GetComponentInChildren<TMP_Text>(true));
            cancel.onClick.AddListener(AskToReset);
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
            var pool=Array.FindAll(modelRewards,item=>item.Data.category!=ItemCategory.Event);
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
            exclaimed=false;
            Live.Changed+=SourceChanged;
            Model.Changed+=Refresh;
            trayActions = new InventoryActions(Model, Target);
            if(Selected!=null)Selected=Model.Find(Selected.Uid);
            floorMoved=false;
            resolved=onResolved;
            groundItems.Clear();
            groundItems.AddRange(arrangement.Offers);
            if(groundItems.Count>regular.Length)ReserveFloor();
            trayPage=0;
            Grid.ReturnArea=floor;
            Grid.DiscardArea=Reward?null:(RectTransform)trayDiscard.transform;
            controls.SetActive(false);
            tray.SetActive(true);
            Show.currentPanel.Find("room_journey_0").graphic.overrideSprite=ground;
            Show.currentPanel.Find("panel_j-header_0").texts[1].text=Reward?"전리품":"가방 정리";
            if(!Reward && sortingView?.table)StartBench();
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
            if(onBench)StopBench();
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
            trayActions = null;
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
            if(BusySorting || Reward && resolved!=null && !sampleTray)return;
            bool leave=direct;
            CancelTray();
            if(leave)Show.Back();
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

        void ChangePage(int delta)
        {
            if(!Sorting || onBench || committing || InFlight || Show.root.Dragging || Show.root.HasModal ||
               Show.Loot?.Opening==true || !(delta>0?following:previous).IsInteractable())return;
            trayPage+=delta;
            DisplayTray();
        }

        void DisplayTray()
        {
            FinishLift();
            hovered=null;
            Show.tooltip.Hide();
            unpacked.Clear();
            foreach(var it in arrangement.Owned)if(!arrangement.Contains(it))unpacked.Add(it);
            bool reward = Reward;
            IReadOnlyList<BagItem> items = reward ? groundItems : unpacked;
            landing.gameObject.SetActive(true);
            int pages=Mathf.Max(1,(items.Count+picks.Length-1)/picks.Length);
            trayPage=Mathf.Clamp(trayPage,0,pages-1);
            ButtonFinish.SetAvailable(previous, trayPage>0);
            ButtonFinish.SetAvailable(following, trayPage<pages-1);
            pageNumber.text=pages>1?$"{trayPage+1} / {pages}":"";
            int taken=arrangement.Taken;
            int count=Math.Min(picks.Length,items.Count-trayPage*picks.Length);
            for(int i=0;i<picks.Length;i++){
                int slot=trayPage*picks.Length+i;
                var it=slot<items.Count?items[slot]:null;
                picks[i].Present(it,it==null?null:library.Present(it,Show.root.reduceMotion),
                    it!=null && arrangement.Contains(it),reward && taken>=arrangement.Limit && IndexOf(arrangement.Offers,it)>=0);
            }
            if(!Stage)Stage=InventoryDropStage.Create(library.dropStage);
            Stage.SetView(viewport,landing,false);
            Stage.Present(picks,count,floor.rect.size,Show.root.reduceMotion);
            switchTray.gameObject.SetActive(false);
            trayDiscard.gameObject.SetActive(!reward);
            ButtonFinish.SetAvailable(trayDiscard, !reward && Model.Items.Count>0);
            skip.GetComponentInChildren<TMP_Text>(true).text = Show.Run && reward ? "다음으로" : unpacked.Count>0 ? "이대로 이동" : "모두 두고 가기";
            randomDrop.gameObject.SetActive(sampleTray && reward);
            ButtonFinish.SetAvailable(randomDrop, reward && taken==0 && !arrangement.HasUnpacked);
            ButtonFinish.SetAvailable(confirm, reward ? taken>0 : arrangement.CanFinish);
            acceptText.text = reward ? $"{taken}개 획득 확정" : arrangement.DiscardCount>0 ? "변경 확정" : "정리 완료";

            const string controlsHint = "드래그 중 휠 또는 R 회전   ·   Esc 취소";
            var loot = Show.Loot;
            if (!reward)
            {
                ShowFloorCount(null);
                guidance.text = arrangement.HasUnpacked ? "꺼낸 물건을 모두 다시 담아야 확정할 수 있습니다." :
                    arrangement.DiscardCount>0 ? $"버릴 아이템 {arrangement.DiscardCount}개   ·   Esc 취소" : controlsHint;
            }
            else if (loot != null)
            {
                loot.LootHeader();
            }
            else
            {
                ShowFloorCount(null);
                string mode = sampleTray ? "F6 가방   ·   F7 전체   ·   F8 랜덤   ·   F9 혼합     |     " : "";
                int left = arrangement.Offers.Count - taken;
                guidance.text = mode + (unpacked.Count>0 ? $"바닥에 내 물건 {unpacked.Count}개가 있어요." :
                    taken>0 && left>0 ? $"바닥에 남은 {left}개는 두고 갑니다." : controlsHint);
            }
            PresentTrayActions(loot?.Opening == true);
        }
        internal void PresentTrayActions(bool opening)
        {
            if(!Sorting)return;
            bool paging=!opening && !onBench && (Reward?groundItems:unpacked).Count>picks.Length;
            previous.gameObject.SetActive(paging);
            following.gameObject.SetActive(paging);
            pageNumber.gameObject.SetActive(paging);
            if(onBench){PresentBench();return;}
            int taken=arrangement.Taken;
            bool loot = Reward && !sampleTray;
            var run = Show.Loot;
            bool goldOnly = loot && !opening && run?.GoldOnly == true && unpacked.Count == 0;
            var bag=Show.Bag;
            if (loot)
            {
                if (!goldOnly) bag.SetStatus(opening ? "상자 여는 중" : $"담은 물건 {taken}개");
            }
            else{
                bag.SetAction(opening?"상자 여는 중":"선택 취소","");
                bag.action.button.interactable=true;
                bag.action.Refresh();
            }
            bool canReset = loot && (floorMoved || ChangedCount() > 0);
            bool reserveResetSpace = loot && (!goldOnly || canReset);
            cancel.gameObject.SetActive(reserveResetSpace && !opening);
            skip.gameObject.SetActive(!opening && Reward && taken==0);
            confirm.gameObject.SetActive(!opening && (!Reward || taken>0));
            if(loot){
                cancel.GetComponentInChildren<TMP_Text>(true).text="배치 초기화";
                ButtonFinish.SetAvailable(cancel, canReset);
            }
            var home=(RectTransform)cancel.transform;
            float center=((RectTransform)guidance.transform).anchoredPosition.x;
            home.anchoredPosition=new Vector2(center-150,home.anchoredPosition.y);
            var primary=(RectTransform)(skip.gameObject.activeSelf?skip:confirm).transform;
            primary.anchoredPosition=new Vector2(center+(reserveResetSpace?150:0),home.anchoredPosition.y);
            trayNote.gameObject.SetActive(!opening);
            if(opening)guidance.text="클릭 또는 Esc로 건너뛰기";
            else if (goldOnly)
            {
                bool hasCoins = run.HasCoins;
                bag.SetStatus(hasCoins ? $"보상  {run.OfferedGold} G" : "수령 완료");
                trayNote.text = hasCoins ? "금화를 누르거나 가방에 넣으세요." : $"골드 {run.OfferedGold} G를 챙겼습니다.";
                guidance.text = hasCoins ? "다음으로 넘어가도 금화는 자동으로 챙깁니다." : "";
            }
            else if (run != null && !run.HasCoins) guidance.text = unpacked.Count>0 ?
                $"바닥에 내 물건 {unpacked.Count}개가 있어요. 떠나기 전에 다시 챙기세요." :
                "바닥에 남은 물건은 두고 갑니다.";
            else if (run != null) guidance.text = unpacked.Count>0 ?
                $"바닥에 내 물건 {unpacked.Count}개가 있어요. 남은 금화는 이동할 때 챙깁니다." :
                "금화는 클릭하거나 가방에 놓으세요. 남은 금화는 이동할 때 챙깁니다.";
        }
        void PutBack(string id)=>PutBack(id,null);
        void PutBack(string id,PointerEventData pointer)
        {
            if(!Sorting)return;
            var item=Get(id);
            if(item==null)return;
            if(item.Bottles>0){
                Note("회복약이 남은 주머니는 내려놓을 수 없어요.");
                return;
            }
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
            MarkFloorMoved();
            Stage.DropAt(picks,Array.IndexOf(picks,pick),point-floor.rect.center,grip,
                carried?sway:Vector2.zero,carried?lifted.Length:0,carried?angularSpeed:0);
        }

        void MarkFloorMoved()
        {
            floorMoved=true;
            if(Reward && !sampleTray)ButtonFinish.SetAvailable(cancel,true);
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
        internal InventoryPickButton PickAt(Vector2 screen,Camera camera)
        {
            if(!Sorting || committing || Show.root.CapturesGameInput)return null;
            InventoryPickButton best=null;
            float nearest=float.PositiveInfinity, front=float.PositiveInfinity;
            // 실제 표면 우선, 같은 거리에서는 앞쪽 모델 우선
            foreach(var pick in picks){
                if(!pick.Hit(screen,camera,out float gap,out float depth))continue;
                if(gap>nearest || gap==nearest && depth>front)continue;
                best=pick;
                nearest=gap;
                front=depth;
            }
            return best;
        }

        public void InspectOffer(InventoryPickButton pick)
        {
            hovered=pick;
            if(!Sorting || !pick || Show.root.Dragging || Show.root.HasModal){Show?.tooltip.Hide();return;}
            var it=pick.Item;
            if(it==null){Show.tooltip.Hide();return;}
            var entry=library.Present(it,Show.root.reduceMotion);
            string context=Reward && IndexOf(arrangement.Offers,it)>=0?"전리품":"내 물건";
            Show.tooltip.InspectItem(Show.root,entry,context,(RectTransform)pick.transform);
            Inspected?.Invoke(it);
        }
        public void TurnOffer(BagItem item,int dir)
        {
            if(!Sorting || Show.root.CapturesGameInput)return;
            if(!arrangement.Rotate(item,dir)){RejectPlacement(.79f);return;}
            MarkFloorMoved();
            TurnSound(item);
            int index=Array.FindIndex(picks,p=>p.Item==item);
            if(index>=0)Stage.Turn(index,dir);
            Stage.Project(picks);
            if(hovered && hovered.Item==item && Show.tooltip.panel.gameObject.activeSelf)InspectOffer(hovered);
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
            if(ok){
                // 클릭으로 바로 담을 때는 착지나 연계만 들린다. 집는 소리는 드래그가 시작될 때 낸다.
                Show.root.SuppressClick();
                FlyToBag(start,Motion.Pickup,CreatesLink(item));
            }
            if(ok && before!=item.QuarterTurns)Note("빈칸에 맞춰 돌려 담았습니다.");
        }
        void Placed(BagItem item,bool ok)
        {
            if(!ok){
                RejectPlacement();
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
            if(onBench)lastSpot[item]=floor.InverseTransformPoint(pick.icon.transform.position);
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
            Grid.BeginPreview(item,heldIcon,library.Find(item),arrangement.CanPack);
            if(IndexOf(arrangement.Offers,item)>=0){
                var tier=item.Record.tier;
                if(tier is ItemTier.Tier2 or ItemTier.Tier3 && !Show.root.reduceMotion){
                    Show.Bag.Admire(item,tier==ItemTier.Tier3,!exclaimed);
                    exclaimed|=tier==ItemTier.Tier3;
                }
            }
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
            if(onBench && RectTransformUtility.RectangleContainsScreenPoint(sortingView.bin,e.position,e.pressEventCamera)){
                Toss(item,false);
                return;
            }
            if(inside && Sorting){
                bool packed=valid && arrangement.Pack(item,pose.Position,pose);
                Placed(item,packed);
                if(packed)SetDownInBag(item,CreatesLink(item));
            }
            else if(returned && Sorting)ReleaseOnStone(released,e);
        }
    }
}

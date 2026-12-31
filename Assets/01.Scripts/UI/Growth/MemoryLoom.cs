using OZGL4.Growth;
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 무한 모드 영구 강화. 단계와 비용은 IMemoryGrowth에서만 결정
    public sealed partial class MemoryLoom : MonoBehaviour
    {
        [Serializable] sealed class Row
        {
            public Button pick;
            public TMP_Text name, rank;
            public CanvasGroup light;
            public RectTransform art;
        }
        [Serializable] sealed class ReviewEntry
        {
            public RectTransform root;
            public TMP_Text label,amount;
            public RawImage icon;
        }
        [Serializable] sealed class Tab
        {
            public Button button;
            public TMP_Text text;
            public GameObject highlight;
        }

        [SerializeField] RectTransform page,board,dialog,hoop;
        [SerializeField] CanvasGroup room,confirm,detail;
        [SerializeField] TalkingBag bag;
        [SerializeField] GameObject[] sections=new GameObject[2];
        [SerializeField] Tab[] tabs=new Tab[2];
        [SerializeField] Button back,apply,undo,yes,no,inc,dec;
        [SerializeField] Row[] rows=new Row[8];
        [SerializeField] TMP_Text wallet,pending,title,question,accept,keep,caption,applyText;
        [SerializeField] TMP_Text level,namePlate,description,before,after,price,fee;
        [SerializeField] TMP_Text current;
        [SerializeField] GameObject line,cost,homeToast,trial;
        [SerializeField] RawImage patch;
        [SerializeField] TitleRelief weave,twinkle,motes;
        [SerializeField] AudioClip stitch,turn;
        [SerializeField] RectTransform reviewFrame,reviewTop,reviewBottom,reviewCenter;
        [SerializeField] RawImage needle;
        [SerializeField] BagTrim reviewGlow;
        [SerializeField] RoadShade[] needleRays;
        [SerializeField] ReviewEntry[] entries=new ReviewEntry[8];
        [SerializeField] InventoryLibrary library;
        IMemoryGrowth growth;
        MemoryGrowthView plan;
        readonly MemoryOffer[] applied = new MemoryOffer[8];
        [SerializeField] GameObject totalCost;
        [SerializeField] TMP_Text totalPrice;
        float returnedAt = -1;

#if UNITY_EDITOR
        internal bool IsExample => growth is MemoryDraft;
#endif

        static readonly Vector2[] iconCenters={
            new(204,197),new(553,197),new(901,185),new(1257,206),
            new(203,532),new(558,536),new(904,530),new(1252,539),
            new(195,871),new(550,870),new(901,865),new(1276,874)
        };
        internal static Rect ThreadRegion(int i)
        {
            Vector2 center=iconCenters[i];
            int z=i==2?335:i==6||i==9||i==10?324:318;
            return new Rect((center.x-z/2f)/1448,1-(center.y+z/2f)/1086,z/1448f,z/1086f);
        }

        void BeginDraft()
        {
            plan=growth.BeginEdit();
            if(plan!=null && plan.Valid(true))
                for(int i=0;i<applied.Length;i++)applied[i]=plan[i];
            returnedAt=-1;
        }
        UiShowcase ui;
        UiRoot Root=>ui.root;
        int tab,selected;
        readonly int[] lastPick={0,3};
        float entered,pressed,shown,switched;
        bool leaving,submitting;
        static Color Ink(string hex){ColorUtility.TryParseHtmlString("#"+hex,out var c);return c;}
        static readonly Color parchment=Ink("FFF1D4"),gold=Ink("F6CA81"),soft=Ink("C9AF96"),lit=Ink("FFDC94");
        static void Listen(Button control,Action action)=>control.onClick.AddListener(()=>action());

        internal static MemoryLoom ForTitle(UiShowcase owner,MemoryLoom prefab)
        {
            if(!owner || !owner.root || !owner.root.popupLayer)
                throw new ArgumentException("타이틀 UI가 준비되지 않았습니다.",nameof(owner));
            var layer=owner.root.popupLayer;
            var view=layer.GetComponentInChildren<MemoryLoom>(true);
            if(!view) {
                if(!prefab)throw new ArgumentNullException(nameof(prefab));
                view=Instantiate(prefab,layer,false);
            }
            if(!view.ui)view.Init(owner);
            return view;
        }

        // 타이틀 준비 후 1회 연결. 편집기 미리보기도 같은 인스턴스 재사용
        public static MemoryLoom Bind(UiShowcase owner,MemoryLoom prefab,IMemoryGrowth system,IItemUnlocks items=null)
        {
            if(system==null)throw new ArgumentNullException(nameof(system));
            var view=ForTitle(owner,prefab);
            if(view.room.gameObject.activeSelf && (!ReferenceEquals(view.growth,system) ||
                !ReferenceEquals(owner.AccountUnlocks,items??system as IItemUnlocks)))
                throw new InvalidOperationException("영구 강화 창을 닫은 뒤 연결하세요.");
            view.growth=system;
            // GrowthBootstrap replaces Run.Unlocks with its run snapshot after binding.
            owner.AccountUnlocks=items??system as IItemUnlocks;
            if(owner.Run)owner.Run.Unlocks=owner.AccountUnlocks;
            return view;
        }

        void Init(UiShowcase owner)
        {
            ui=owner;
            Listen(back,GoBack);
            Listen(undo,()=>{
                if(!Change(new MemoryEdit(MemoryAction.Reset)))return;
                Root.PlayButton();PresentBag();Refresh(false);
            });
            Listen(apply,()=>Ask(false));
            Listen(no,Root.DismissModal);
            Listen(yes,Finish);
            Listen(inc,()=>Step(true));Listen(dec,()=>Step(false));
            for(int k=0;k<tabs.Length;k++){
                int i=k;
                Listen(tabs[k].button,()=>{if(i!=tab){Root.PlayButton(turn);Select(i);}});
            }
            for(int k=0;k<rows.Length;k++){
                int i=k;
                rows[k].name.text = MemoryText.Names[i];
                Listen(rows[k].pick,()=>{
                    if(i==selected)return;
                    Root.PlayButton(turn);
                    lastPick[tab]=i;
                    selected=i;
                    Refresh(true);
                });
            }
        }

        void GoBack()
        {
            if(submitting || Root.NavigationScope!=room.transform)return;
            if(plan!=null && plan.Dirty){Ask(true);return;}
            CancelEdit();Root.DismissModal();
        }

        void CancelEdit()
        {
            if(plan==null)return;
            plan=null;
            growth.Cancel();
        }

        bool saveNotice;
        internal void ShowSaveNotice(string message)
        {
            Toast(message);
            saveNotice = true;
        }

        void Toast(string message)
        {
            saveNotice=false;
            caption.text=message;
            shown=Time.unscaledTime;
            homeToast.SetActive(true);
        }

        public void Show()
        {
            if(!isActiveAndEnabled || !ui || Root.CapturesGameInput || ui.Current!="title")return;
            CancelEdit();
            if(growth!=null){
                BeginDraft();
                if(plan==null || !plan.Valid(true)){
                    CancelEdit();Toast("강화 정보를 불러오지 못했습니다.");return;
                }
            }
            homeToast.SetActive(false);
            lastPick[0]=0;lastPick[1]=3;
            trial.SetActive(false);
#if UNITY_EDITOR
            trial.SetActive(IsExample);
#endif
            if(turn)Root.PlayContact(turn,.74f);
            else Root.PlayButton();
            Root.OpenModal(room.gameObject,back.gameObject,GoBack);
            entered=Time.unscaledTime;
            pressed=entered-1;
            Size();
            bag.Configure(false,new Rect(0,0,290,65),"","시작 가방","",true,true);
            bag.SetStatus("시작 가방");bag.grid.FitAllCells=true;
            PresentBag();
            Select(0);
            Animate();
            if(!Root.reduceMotion)bag.React(BagReaction.Open,false);
        }
        void PresentBag(){
            int extra=plan==null?0:(int)plan.Offers[MemoryUpgrade.BagCells].Current-12;
            var initial=Enumerable.Range(0,12).Select(i=>new Vector2Int(i%4,i/4)).ToArray();
            var cells=new AdventurePreparation(extra,0,false)
                .StartCells(initial,InventoryDesk.MaxColumns,InventoryDesk.MaxRows).ToList();
            BagEntry Item(int id,int x){
                var data=library.entries.First(e=>e.item&&e.item.Data.id==id).item;
                return library.Present(new BagItem(id,data,new Vector2Int(x,0)),Root.reduceMotion);
            }
            bag.grid.Present(cells,Array.Empty<Vector2Int>(),new[]{Item(11001,1),Item(12001,2)},6);
            int mana=plan==null?(ui.Run?ui.Run.StartingMana:3):(int)plan.Offers[MemoryUpgrade.Mana].Current;
            bag.mana.Display(mana,mana);
        }

        bool Change(MemoryEdit edit)
        {
            if(plan==null || submitting || Root.NavigationScope!=room.transform)return false;
            var next=growth.Preview(edit);
            if(next==null || !next.Valid(true)) {
                description.text="강화 조건을 다시 확인해 주세요.";
                return false;
            }
            if(next.Spent<plan.Spent) returnedAt=Time.unscaledTime;
            plan=next;
            return true;
        }

        void Step(bool add)
        {
            var action=add?MemoryAction.Increase:MemoryAction.Decrease;
            if(!Change(new MemoryEdit(action,(MemoryUpgrade)selected)))return;
            if(add){
                Root.PlayButton(stitch);
                pressed=Time.unscaledTime;
                if(!Root.reduceMotion)bag.React(BagReaction.Guard,false);
            }
            else Root.PlayButton();
            if(selected==4 || selected==5)PresentBag();
            Refresh(false);
        }

        void Select(int i)
        {
            if((uint)i >= (uint)sections.Length)return;
            tab=i;
            for(int k=0;k<tabs.Length;k++){
                var t=tabs[k];
                t.highlight.SetActive(k==i);
                t.text.color=k==i?lit:parchment;
            }
            for(int j=0;j<sections.Length;j++)sections[j].SetActive(j==tab);
            selected=lastPick[i];
            Refresh(true);
        }

        void Refresh(bool changed)
        {
            bool dirty=plan!=null && plan.Dirty;
            wallet.text=$"{plan?.Balance??ThreadWallet.Shared.Balance:N0}개";
            pending.gameObject.SetActive(dirty);
            pending.text=dirty?$"→    {plan.Remaining:N0}개":"";
            totalCost.SetActive(dirty);
            totalPrice.text=dirty?plan.Spent.ToString("N0"):"";
            applyText.rectTransform.anchoredPosition=new Vector2(dirty?95:151,-34.5f);
            undo.interactable=apply.interactable=dirty;
            applyText.alpha=dirty?1:.5f;
            undo.targetGraphic.color=dirty?parchment:soft;

            if(changed)switched=Time.unscaledTime;
            for(int k=0;k<rows.Length;k++) {
                var r=rows[k];
                var data=plan==null?default:plan[k];
                r.name.color=k==selected?lit:parchment;
                r.rank.color=data.Pending?lit:soft;
                r.rank.text=plan==null?"":data.Limit==0?data.Rank+"단계":data.Rank+" / "+data.Limit;
                r.light.alpha=k==selected?1:0;
            }
            namePlate.text=MemoryText.Names[selected];
            description.text=MemoryText.Details[selected];
            patch.uvRect=new Rect((selected%3)/3f,(2-selected/3)/3f,1f/3f,1f/3f);
            var offer=plan==null?default:plan[selected];
            bool full=offer.Limit>0 && offer.Rank>=offer.Limit;
            bool available=plan!=null && !offer.Locked && !full;
            bool enough=available && plan.Remaining>=offer.Price;
            level.text=plan==null?"무한 모드 전용":offer.Locked?"잠김":full?(offer.Pending?"적용 시 최대":"강화 완료"):
                offer.Limit==0?"단계 제한 없음":"최대 "+offer.Limit+"단계";
            line.SetActive(available && !offer.Pending);
            current.gameObject.SetActive(!available || offer.Pending);
            before.text=plan!=null?MemoryText.Format(selected,offer.Current):"";
            after.text=available?MemoryText.Format(selected,offer.Next):"";
            current.text=plan==null?"강화 준비 중":offer.Pending?
                $"<color=#E8D7BF>현재 {MemoryText.Format(selected,applied[selected].Current)}</color>    →    적용 후 {before.text}":before.text;
            inc.interactable=enough;
            dec.interactable=offer.Pending && !offer.Locked;
            cost.SetActive(available);
            price.text=plan==null?"준비 중":offer.Locked?"잠김":full?(offer.Pending?$"{offer.Rank-applied[selected].Rank}단계 예정":"최대 단계"):enough?"한 단계 추가":"재봉실 부족";
            price.rectTransform.anchoredPosition=new Vector2(available?101:146,-33);
            fee.text=available?offer.Price.ToString():"";
            fee.color=enough?lit:Ink("F2AE86");
        }
        static void SetY(RectTransform rect,float y){
            rect.anchoredPosition=new Vector2(rect.anchoredPosition.x,-y);
        }
        void LayoutReview(int count){
            bool split=count>6;
            int lines=split?(count+1)/2:count;
            float inset=(6-lines)*19f;
            reviewFrame.sizeDelta=new Vector2(836-inset,726-2*inset);
            SetY(title.rectTransform,305+inset);
            SetY(reviewTop,358+inset);
            SetY(reviewBottom,644-inset);
            reviewBottom.sizeDelta=reviewTop.sizeDelta=new Vector2(654-inset,1.5f);
            SetY(question.rectTransform,690-inset);
            SetY((RectTransform)no.transform,782-inset);
            SetY((RectTransform)yes.transform,782-inset);
            reviewCenter.gameObject.SetActive(split);
            reviewCenter.sizeDelta=new Vector2(1,lines*44-12);
            for(int i=0;i<entries.Length;i++){
                var row=entries[i].root;
                row.gameObject.SetActive(i<count);
                if(i>=count)continue;
                float x=split?(i<lines?783:1137):960;
                float y=501+(i%lines-(lines-1)*.5f)*44;
                row.anchoredPosition=new Vector2(x,-y);
                var entry=entries[i];
                entry.icon.rectTransform.anchoredPosition=new Vector2(split?14:-24,-21);
                entry.label.rectTransform.anchoredPosition=new Vector2(split?117:82,-22);
                entry.amount.rectTransform.anchoredPosition=new Vector2(split?233:263,-22);
            }
        }
        void Ask(bool discard){
            if(plan==null || !plan.Dirty || Root.NavigationScope!=room.transform)return;
            leaving=discard;Root.PlayButton();
            title.text=discard?"변경을 취소할까요?":"강화를 적용할까요?";
            title.color=discard?Ink("F7D5C2"):Ink("FFEAC6");
            reviewGlow.color=discard?Ink("B4562E22"):Ink("61419035");
            needle.color=discard?Ink("F9B7A0"):Ink("FFF4C6");
            var uv=ThreadRegion(8);
            needle.uvRect=discard?new Rect(uv.xMax,uv.y,-uv.width,uv.height):uv;
            foreach(var ray in needleRays){
                ray.start=discard?Ink("CE836E9B"):Ink("EAB96EA4");
                ray.end=new Color(ray.start.r,ray.start.g,ray.start.b,0);
                ray.GetComponentInChildren<Image>(true).color=ray.start;
                ray.SetVerticesDirty();
            }
            int count=0;
            for(int i=0;i<rows.Length;i++){
                if(!plan[i].Pending)continue;
                var row=entries[count++];
                row.icon.uvRect=ThreadRegion(i);
                row.icon.color=discard?Ink("EFC7B1"):Ink("FFF1DB");
                row.label.text=MemoryText.Names[i];
                row.amount.text=MemoryText.Format(i,plan[i].Current);
                row.amount.color=discard?Ink("E6B69B"):Ink("F8CC84");
            }
            LayoutReview(count);
            question.richText=!discard;
            question.color=discard?Ink("F3C5A8"):Ink("FFE1A1");
            question.text=discard?"변경을 취소하고 타이틀로 돌아갑니다.":
                $"재봉실   {plan.Balance}개    →    <color=#FFCE76>{plan.Remaining}개</color>";
            accept.text=discard?"변경 취소":"적용하기";keep.text=discard?"계속 편집":"돌아가기";
            Root.OpenModal(confirm.gameObject,no.gameObject);Size();
        }
        void Finish(){
            if(submitting || plan==null || Root.NavigationScope!=confirm.transform)return;
            submitting=true;
            try{
                long left=0;
                if(leaving){
                    CancelEdit();Root.DismissSound();
                }else{
                    if(!growth.TryApply(out left,out string reason)){
                        question.richText=false;
                        question.text=string.IsNullOrWhiteSpace(reason)||reason.Length>22||reason.Contains("\n")||reason.Contains("\r")
                            ?"강화를 적용하지 못했습니다.":reason;
                        return;
                    }
                    plan=null;
                    Root.Play(Root.style.sounds.expand);
                }
                Root.CloseModal();Root.CloseModal();
                if(!leaving)Toast("강화 적용 완료     ·     남은 재봉실  "+left+"개");
            }finally{submitting=false;}
        }
        void Size(){
            Vector2 s=((RectTransform)transform).rect.size;
            page.localScale=dialog.localScale=Vector3.one*Mathf.Min(s.x/1920,s.y/1080);
        }

        void OnDisable()
        {
            if(!Application.isPlaying || !ui || !ui.root)return;
            if(confirm && Root.NavigationScope==confirm.transform)Root.CloseModal();
            if(room && Root.NavigationScope==room.transform)Root.CloseModal();
            CancelEdit();
        }
        void LateUpdate()
        {
            if(!ui)return;
            if(homeToast.activeSelf && (!saveNotice && ui.Current!="title" || Time.unscaledTime-shown>2.5f))
                homeToast.SetActive(false);
            if(!room.gameObject.activeSelf){ CancelEdit();return; }
            Size();Animate();
        }
        void Animate()
        {
            bool still=Root.reduceMotion;
            float age=still?1:Time.unscaledTime-entered;
            float swap=still?1:Mathf.Clamp01((Time.unscaledTime-switched)/.42f);
            float pop=still?1:Mathf.Clamp01((Time.unscaledTime-pressed)/.48f);
            room.alpha=Mathf.SmoothStep(0,1,age/.32f);
            motes.Tick(age);
            float refund=still?1:Mathf.Clamp01((Time.unscaledTime-returnedAt)/.54f);
            float flash=Mathf.Sin(Mathf.PI*refund);
            wallet.color=Color.Lerp(parchment,Color.white,flash);
            pending.color=Color.Lerp(lit,Color.white,flash);
            totalPrice.color=Color.Lerp(lit,Color.white,flash);
            pending.rectTransform.localScale=wallet.rectTransform.localScale=Vector3.one*(1+.046f*flash);

            float settle=Mathf.Pow(1-swap,3);
            float kick=Mathf.Sin(pop*Mathf.PI)*(1-pop);
            detail.alpha=1-settle;
            hoop.localScale=Vector3.one*(1-.07f*settle+.075f*kick);
            hoop.localRotation=Quaternion.Euler(0,0,-7*settle+4*kick);
            weave.Tick(age);twinkle.Tick(age+selected);
            var group=sections[tab].transform;
            float t=Mathf.Clamp01(age/.68f);
            group.localScale=Vector3.one*(1-.06f*Mathf.Pow(1-t,3));
            for(int i=0;i<rows.Length;i++){
                if((i<3)!=(tab==0))continue;
                float x=i==selected?1.09f+.08f*kick:1;
                rows[i].art.localScale=Vector3.one*(still?x:Mathf.Lerp(rows[i].art.localScale.x,x,Time.unscaledDeltaTime*16));
            }
        }
    }
}

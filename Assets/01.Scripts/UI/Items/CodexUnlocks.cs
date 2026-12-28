using OZGL4.Growth;
using System.Linq;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // The account owns permanent unlocks. RunSession.Unlocks is the current run's drop filter.
    [RequireComponent(typeof(ItemBrowser)), DisallowMultipleComponent]
    public sealed class CodexUnlocks : MonoBehaviour
    {
        public GameObject account, hint, readOnly, offer, confirmation, complete, error;
        public Button filter, ask, cancel, confirm;
        public Image filterEdge, filterFace;
        public Sprite affordable, unavailable;
        public TMP_Text progress, balance, amount, action, remainder, notice, lockedCount;
        [SerializeField] TMP_Text offerIntro, offerTarget, confirmLabel, completeNote;
        string normalIntro, normalTarget, normalConfirm, normalComplete;
        public RectTransform accountLabels;
        public GameObject[] locks;
        [SerializeField] RectTransform unlockedMark;
        void HideMark(){if(unlockedMark)unlockedMark.gameObject.SetActive(false);}
        public Material monochrome;
        public CodexReveal reveal;

        ItemBrowser book;
        UiShowcase ui;
        IItemUnlocks catalog;
        ThreadWallet wallet;
        readonly HashSet<int> closed = new();
        int pending, rewarded;
        long quote, revision;
        bool title, submitting, changed;
        float finished;
        internal bool AtTitle => title;
        internal bool Revealing => rewarded!=0;
        public bool LockedOnly { get; private set; }
        GrowthSave state;
        public bool IsLocked(int id) => closed.Contains(ItemProgress.PurchaseId(id));
        string Condition(int id) => state!=null && IsLocked(id) && catalog is GrowthLedger ledger
            ? ledger.UnlockHint(state,id) : "";
        bool CanBrowse => ui && ui.currentPanel == book.panel && ui.active.screen=="codex"
            && !ui.root.CapturesGameInput && !submitting;
        bool CanUnlock => title && CanBrowse && ui.FromTitle;
        ThreadWallet Wallet => ui && ui.rehearsal && !ui.Run ? ui.rehearsal.Wallet
            : ui && ui.Run ? ui.Run.Threads ?? ThreadWallet.Shared : ThreadWallet.Shared;

        void Awake()
        {
            book=GetComponent<ItemBrowser>();
            if(offerIntro && offerTarget && confirmLabel && completeNote){
                normalIntro=offerIntro.text;
                normalTarget=offerTarget.text;
                normalConfirm=confirmLabel.text;
                normalComplete=completeNote.text;
            }
            filter.onClick.AddListener(Filter);
            ask.onClick.AddListener(Ask);
            cancel.onClick.AddListener(()=>{ if(CanUnlock) CancelPending(); });
            confirm.onClick.AddListener(Confirm);
        }

        internal void Enter(UiShowcase owner)
        {
            ui=owner;
            title=ui.FromTitle;
            if(!title)LockedOnly=false;
            Reload();
        }

        void Reload()
        {
            if(wallet!=null)wallet.Changed-=RefreshLater;
            wallet=Wallet;
            wallet.Changed+=RefreshLater;
            catalog=ui.AccountUnlocks;
            pending=rewarded=0;
            changed=false;
            closed.Clear();
            state=(catalog as GrowthLedger)?.Items;
            int total=0;
            if(catalog!=null)
                foreach(var entry in book.library.entries){
                    if(!entry.item)continue;
                    int id=entry.item.Data.id;
                    if(!ItemProgress.IsUnlock(id))continue;
                    total++;
                    if(state!=null ? !ItemProgress.Open(state,id) : !catalog.IsUnlocked(id))closed.Add(id);
                }
            bool show=total>0;
            account.SetActive(show);
            filter.gameObject.SetActive(show);
            if(!show || closed.Count==0)LockedOnly=false;
            if(show){
                progress.text=$"<color=#FFCF80>{total-closed.Count}</color><size=21><color=#A99677>  /  </color></size>{total}";
                balance.text=wallet.Available?wallet.Balance.ToString("N0"):"—";
                accountLabels.anchoredPosition=Vector2.left*Mathf.Clamp(balance.preferredWidth-34,0,166);
            }
            book.LayoutSearch(show);
        }

        void RefreshLater(){changed=true;}
        void Update()
        {
            if(!ui || ui.currentPanel!=book.panel || submitting)return;
            if(changed || wallet!=Wallet || catalog!=ui.AccountUnlocks){
                Reload();
                book.Refilter();
                return;
            }
            if(rewarded!=0 && unlockedMark.gameObject.activeSelf){
                float progress=Mathf.Clamp01((Time.unscaledTime-finished+1.6f)/.94f);
                if(progress>=1)HideMark();
                else if(!ui.root.reduceMotion)
                    unlockedMark.localScale=Vector3.one*(1+.16f*Mathf.Sin(Mathf.PI*Mathf.Min(1,progress*2)));
            }
            if(rewarded!=0 && Time.unscaledTime>=finished){
                rewarded=0;
                book.Refilter();
            }
        }

        void OnDisable()
        {
            if(wallet!=null)wallet.Changed-=RefreshLater;
            wallet=null;
            ui=null;
            catalog=null;
            closed.Clear();
            title=changed=false;
            pending=rewarded=0;
            HideMark();
            if(reveal)reveal.Stop();
        }

        internal void Card(int slot, int id)
        {
            bool locked=IsLocked(id);
            locks[slot].SetActive(locked);
            book.icons[slot].material=locked?monochrome:null;
            book.icons[slot].color=locked?new Color32(238,238,238,255):Color.white;
        }

        void DescribeUnlock(int id)
        {
            if(!title || !offerIntro || !offerTarget || !confirmLabel || !completeNote)return;
            offerIntro.text=normalIntro;
            offerTarget.text=normalTarget;
            confirmLabel.text=normalConfirm;
            completeNote.text=normalComplete;
        }

        internal void Render()
        {
            HideMark();
            pending=rewarded=0;
            account.transform.parent.SetAsLastSibling();
            int current=book.UnlockId;
            DescribeUnlock(current);
            bool locked=current!=0 && IsLocked(book.CurrentId);
            var ink=locked?monochrome:null;
            book.inspection.renderer3D.SetEffect(ink);
            book.portrait.material=ink;
            book.panel.Find("panel_j-header_0").texts[0].text=ui.CodexOrigin+"　 /　 소장품";
            filter.interactable=closed.Count!=0;
            filterEdge.color=LockedOnly?new Color32(204,156,88,255):new Color32(79,57,64,255);
            filterFace.color=LockedOnly?new Color32(80,48,23,255):new Color32(26,16,20,255);
            bool countLocks=LockedOnly && book.Total>0 && !book.HasPages;
            lockedCount.gameObject.SetActive(countLocks);
            if(countLocks)lockedCount.text=$"잠긴 아이템  <color=#F4C778>{book.UnlockCount}종</color>";
            if(current==0){Footer(null);return;}
            if(!locked){Footer(book.inspection.renderer3D.gameObject.activeSelf?hint:null);return;}
            string condition=Condition(book.CurrentId);
            if(!string.IsNullOrEmpty(condition) && (!closed.Contains(current) || !title || !catalog.TryGetPrice(current,out _))){
                notice.enableAutoSizing=true;
                notice.fontSizeMin=14;
                notice.fontSizeMax=23;
                notice.text="<color=#FFE1A9>"+condition+"</color>";
                Footer(error);return;
            }
            if(!title){Footer(readOnly);return;}
            if(!wallet.Available || !catalog.TryGetPrice(current,out long fee) || fee<0){
                Error("해금 정보를 불러오지 못했어요.");return;
            }
            if(offerIntro && offerTarget && !string.IsNullOrEmpty(condition)){
                offerIntro.text="무료 해금 조건";
                offerTarget.text=condition;
                offerTarget.enableAutoSizing=true;
                offerTarget.fontSizeMin=14;
                offerTarget.fontSizeMax=20;
            }
            bool enough=wallet.Balance>=fee;
            amount.text=fee.ToString("N0");
            action.text=enough?"해금하기":$"{fee-wallet.Balance:N0}개 부족";
            action.color=enough?new Color32(255,240,204,255):new Color32(239,172,142,255);
            ask.image.sprite=enough?affordable:unavailable;
            ask.interactable=enough;
            Footer(offer);
        }

        void Footer(GameObject state)
        {
            hint.SetActive(state==hint);
            readOnly.SetActive(state==readOnly);
            offer.SetActive(state==offer);
            confirmation.SetActive(state==confirmation);
            complete.SetActive(state==complete);
            error.SetActive(state==error);
        }
        void Error(string message){notice.text=message;Footer(error);}

        void Filter()
        {
            if(!CanBrowse || !filter.isActiveAndEnabled || !filter.interactable)return;
            ui.root.PlayButton();
            LockedOnly=!LockedOnly;
            book.Refilter();
        }

        void Ask()
        {
            if(!CanUnlock || !offer.activeSelf || !closed.Contains(book.UnlockId) || !ask.interactable)return;
            if(catalog!=ui.AccountUnlocks || wallet!=Wallet || !wallet.Available ||
                !catalog.TryGetPrice(book.UnlockId,out quote) || quote<0 || quote>wallet.Balance ||
                catalog.IsUnlocked(book.UnlockId)){changed=true;return;}
            pending=book.UnlockId;
            revision=wallet.Revision;
            remainder.text=$"<color=#FFE4AD>{wallet.Balance:N0}</color> → <color=#FFC879>{wallet.Balance-quote:N0}</color>";
            ui.root.PlayButton();
            Footer(confirmation);
        }

        public bool CancelPending()
        {
            if(pending==0){LockedOnly=false;return false;}
            pending=0;
            ui.root.PlayButton();
            Render();
            return true;
        }

        void Confirm()
        {
            int id=pending;
            if(!CanUnlock || !confirmation.activeSelf || id==0 || id!=book.UnlockId)return;
            pending=0;
            if(wallet!=Wallet || catalog!=ui.AccountUnlocks || !wallet.Available ||
                revision!=wallet.Revision || wallet.Balance<quote || catalog.IsUnlocked(id) ||
                !catalog.TryGetPrice(id,out var price) || price!=quote){changed=true;return;}
            submitting=true;
            try{
                ui.root.PlayButton();
                if(!catalog.TryUnlock(id,revision,out var reason)){
                    Error(string.IsNullOrEmpty(reason)?"해금을 저장하지 못했어요.":reason);
                    return;
                }
                // 마지막 검색 결과를 해금했을 때도 선택한 모델을 계속 보여 준다.
                bool filtered=LockedOnly;
                ui.root.Play(ui.root.style.sounds.expand);
                Reload();
                if(closed.Contains(id)){Error("해금 상태를 확인하지 못했어요.");return;}
                if(filtered && book.OnlyCurrentItem)LockedOnly=false;
                if(filtered && !LockedOnly)book.Refilter();
                else book.RefreshPage();
                lockedCount.gameObject.SetActive(false);
                rewarded=id;
                finished=Time.unscaledTime+1.6f;
                int slot=System.Array.IndexOf(book.icons,book.SelectedIcon);
                if(slot>=0 && slot<locks.Length){
                    var spot=(RectTransform)locks[slot].transform;
                    unlockedMark.SetParent(spot.parent,false);
                    unlockedMark.anchorMin=spot.anchorMin;unlockedMark.anchorMax=spot.anchorMax;
                    unlockedMark.anchoredPosition=spot.anchoredPosition;
                    unlockedMark.localScale=Vector3.one;
                    unlockedMark.gameObject.SetActive(true);
                }
                Footer(complete);
                if(!ui.root.reduceMotion)
                    reveal.Play(book.SelectedIcon,book.inspection.renderer3D,book.portrait,monochrome);
            }
            finally{submitting=false;}
        }
    }
}

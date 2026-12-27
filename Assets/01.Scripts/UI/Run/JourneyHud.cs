using OZGL4.Growth;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    public sealed class JourneyHud : MonoBehaviour
    {
        public UiControl bag, codex, journal, settings;
        public RectTransform goldRow, threadRow;
        public ThreadBadge balance;
        public CanvasGroup balanceTip;
        public TMP_Text level, mode, life, experience, gold, threads, gain;
        public RawImage modeSymbol;
        [SerializeField] internal HudTrim portrait;
        [SerializeField] TMP_Text hero;
        public RectTransform healthBar, expBar;
        public CanvasGroup notice;
        public AudioClip glint;
        UiShowcase ui;
        float remaining, tradeTime;
        [SerializeField] TMP_Text tradeAmount;

        internal void TradeChange(int delta)
        {
            if(delta==0)return;
            tradeAmount.text=delta.ToString("+0;−0;0");
            tradeAmount.color=delta>0?new Color32(173,233,204,255):new Color32(255,184,142,255);
            tradeTime=1.32f;
            tradeAmount.gameObject.SetActive(true);
        }

        void Awake()
        {
            bag.Clicked+=Open;
            codex.Clicked+=Open;
            journal.Clicked+=Open;
            settings.Clicked+=Open;
        }

        void Open(UiControl button)
        {
            if (ui && !ui.root.CapturesGameInput) ui.Handle(button.command);
        }

        void AlignWallet(bool endless)
        {
            float width=gold.GetPreferredValues(gold.text).x;
            if(endless)width=Mathf.Max(width,threads.GetPreferredValues(threads.text).x);
            // 두 자원의 아이콘과 숫자가 각각 같은 열에서 시작한다.
            float left=Mathf.Floor((169-44-Mathf.Min(107,width+3))*.5f);
            void Row(RectTransform slot,TMP_Text value)
            {
                var icon=slot.GetComponentInChildren<RawImage>(true);
                UiWidget.Place(icon.rectTransform,new Rect(left,5,32,32));
                UiWidget.Place(value.rectTransform,new Rect(left+44,0,Mathf.Min(107,169-left-44),42));
            }
            Row(goldRow,gold);
            if(endless)Row(threadRow,threads);
        }

        internal void Bind(UiShowcase owner, bool endless, string rank, string hp, float ratio,
                           string exp, float progress, int coins)
        {
            ui=owner;
            if (portrait && hero) hero.text=portrait.ShowPortrait(HudTrim.NumberOf(ui.Run ? ui.Run.player : null));
            mode.text=endless?"무한":"스토리";
            modeSymbol.uvRect=new Rect(endless ? .25f:.5f,0,.25f,1f/3);
            level.text=rank;
            life.text=hp;
            experience.text=exp;
            gold.text=$"{coins:N0} G";
            healthBar.anchorMax=new Vector2(Mathf.Clamp01(ratio),1);
            expBar.anchorMax=new Vector2(Mathf.Clamp01(progress),1);
            goldRow.anchoredPosition=new Vector2(0,endless?21:0);
            threadRow.gameObject.SetActive(endless);
            if(!endless) AlignWallet(false);
        }

        internal void ShowThreads(ThreadWallet account, ThreadJournal log, long delta)
        {
            bool available=account?.Available==true;
            threads.text=available?$"{account.Balance:N0}개":"—";
            AlignWallet(true);
            balance.gameObject.SetActive(available && log!=null);
            if (balance.gameObject.activeSelf) balance.ShowBalance(ui.root,account.Balance,log,0);
            if (delta<=0) return;
            gain.text=$"재봉실  +{delta:N0}";
            notice.alpha=1;
            remaining=1.1f;
            if(!ui.root.reduceMotion) ui.root.Play(glint);
        }

        void Update()
        {
            if(tradeTime>0){
                tradeTime=Mathf.Max(0,tradeTime-Time.unscaledDeltaTime);
                tradeAmount.alpha=ui.root.reduceMotion?1:Mathf.Min(1,tradeTime/.35f,(1.32f-tradeTime)/.13f);
                if(tradeTime==0)tradeAmount.gameObject.SetActive(false);
            }
            if (remaining<=0) return;
            remaining=balanceTip.alpha>0 ? 0 : remaining-Time.unscaledDeltaTime;
            notice.alpha=Mathf.Clamp01(remaining*4);
        }

        void OnDisable()
        {
            remaining=tradeTime=0;
            if(tradeAmount)tradeAmount.gameObject.SetActive(false);
            if(notice) notice.alpha=0;
        }
    }
}

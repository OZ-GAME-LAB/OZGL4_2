using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    public sealed class TradeReceipt : MonoBehaviour
    {
        public TradeHeading heading;
        public TMP_Text question, total, action;
        public Button accept, cancel;
        public CanvasGroup page;
        UiRoot owner;
        Action<bool> answer;
        float elapsed;
        internal bool Pending=>answer!=null;

        void Awake()
        {
            ButtonSurface.Pair(cancel,accept,true);
            cancel.onClick.AddListener(Cancel);
            accept.onClick.AddListener(()=>Close(true));
        }

        internal void Ask(UiRoot root,BagItem item,Sprite art,bool sale,int price,int gold,Action<bool> respond)
        {
            if(root.CapturesGameInput || root.IsBlocked || Pending)return;
            owner=root;
            string verb=sale?"판매":"구매";
            action.text=verb;
            question.text=$"<color=#F6CC82>{price} G</color>에 {verb}하시겠습니까?";
            total.text=$"소지 골드    {MerchantCounter.AfterBalance(gold,sale?price:-price)}";
            answer=respond;
            elapsed=owner.reduceMotion?1:0;
            Reveal();
            root.OpenModal(gameObject,cancel.gameObject,Cancel);
            heading.Present(item,art);
        }

        void Update()
        {
            if(elapsed>=1)return;
            elapsed=Mathf.Min(1,elapsed+Time.unscaledDeltaTime/.22f);
            Reveal();
        }

        void Reveal()
        {
            float tail=Mathf.Pow(1-elapsed,3);
            page.alpha=1-tail;
            page.transform.localScale=Vector3.one*(1-.046f*tail);
            ((RectTransform)page.transform).anchoredPosition=Vector2.down*(12*tail);
        }

        internal void Cancel()=>Close(false);
        void Close(bool accepted)
        {
            if(!Pending)return;
            var done=answer;
            answer=null;
            if(gameObject.activeSelf && owner && owner.HasModal){
                if(accepted)owner.CloseModal();
                else owner.DismissModal();
            }
            owner=null;
            done(accepted);
        }

        void OnDisable()
        {
            answer=null;
            owner=null;
        }
    }
}

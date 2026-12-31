using OZGL4.Growth;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 모험 선택은 타이틀의 모달 한 개. 스토리는 캐릭터 선택 생략
    public sealed partial class AdventureGate : MonoBehaviour, IScrollHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [Serializable] public sealed class Portrait
        {
            public Button button;
            public RawImage art;
            public CanvasGroup light;
            public TMP_Text label;
            public string description;
            public bool comingSoon;
            public CanvasGroup visibility;
            public TitleRelief seal;
            [NonSerialized] internal TitleRelief starlight;
            [NonSerialized] internal AdventurerPortrait live;
        }
        [SerializeField] Button story, endless, home, previous, depart;
        [SerializeField] Button growth;
        [SerializeField] TMP_Text growthLevel, unspent, heldThreads;
        [SerializeField] GameObject shortage;
        [SerializeField] GameObject paymentRow;
        [SerializeField] TMP_Text missingThreads, price, afterPayment;
        [SerializeField] AdventurerHighlights highlights;
        [SerializeField] CanvasGroup modal, routes, party, routeButtons, portraits, profile;
        [SerializeField] RectTransform page, landscape, vista;
        [SerializeField] Portrait[] travellers;
        [SerializeField] Material lockedPortrait;
        [SerializeField] Button browseLeft, browseRight;
        [SerializeField] TMP_Text equipment;
        [SerializeField] AdventurerTrait trait;
        [SerializeField] RectTransform strip;
        [SerializeField] TMP_Text hero, note, hp, mana, cells, caption;
        [SerializeField] GameObject loadout;
        [SerializeField] TMP_Text balance, question, payment, firstName, secondName;
        [SerializeField] Image firstIcon, secondIcon;
        [SerializeField] RectTransform healthMark, manaMark, spaceMark;
        [SerializeField] RawImage spool;
        [SerializeField] Button confirm, cancel;
        bool asking, equipped;
        long revision;
        float readyAt;
        ThreadWallet selectedWallet;
        ThreadWallet Wallet => ui.Run ? ui.Run.Threads : ui.rehearsal ? ui.rehearsal.Wallet : null;
        bool Preview => travellers[picked].comingSoon;
        bool Owned(int index) => !travellers[index].comingSoon && (index == 0 || selectedWallet?.OwnsAdventurer(index + 1) == true);
        bool CanPay => selectedWallet != null && selectedWallet.Available &&
            selectedWallet.Balance >= ThreadWallet.AdventurerPrice;
        [SerializeField] AudioClip turn, choose, leave;
        [SerializeField] TitleRelief embers;
        [SerializeField] CanvasGroup lockShade, padlock;
        [SerializeField] CanvasGroup dawn;
        [SerializeField] AudioClip unlock;
        [SerializeField] Button testUnlock;
        [SerializeField] TMP_Text endlessHint, chapter;
        [SerializeField] CanvasGroup tower;
        string hint, subtitle;
        bool locked;
        bool Unavailable => ui.Run && !ui.Run.EndlessUnlocked;
        Action beginStory;
        UiShowcase ui;
        UiRoot Root => ui.root;
        const int Playable = 0;
        int picked;
        float offset, pointerOrigin, nextWheel, center, spacing;
        int? dragging;
        bool CanDepart => !Preview && equipped && !asking && !dragging.HasValue && offset==0 && elapsed>=.38f &&
            Time.unscaledTime >= readyAt && (Owned(picked) || CanPay);
        bool choosing, moving;
        float elapsed, focusTime, opened, lift;
        bool lifting;

        void Awake()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            testUnlock.onClick.AddListener(()=> {
                if(!Ready || choosing || !ui.Run || !locked)return;
                ui.Run.EndlessUnlocked=true;
                Root.PlayButton(unlock);
                SetLock(false, true);
                if(EventSystem.current)EventSystem.current.SetSelectedGameObject(endless.gameObject);
            });
#endif
            confirm.onClick.AddListener(Buy);
            cancel.onClick.AddListener(Cancel);
            hint=endlessHint.text;
            subtitle=chapter.text;
            home.onClick.AddListener(Back);
            previous.onClick.AddListener(Back);
            story.onClick.AddListener(()=>StartRun(false));
            endless.onClick.AddListener(()=> {
                if(!Ready || choosing || Unavailable || lifting && lift<.3f)return;
                Root.PlayButton(turn);
                Page(true);
            });
            LayoutPortraits();
            browseLeft.onClick.AddListener(()=>Browse(-1));
            browseRight.onClick.AddListener(()=>Browse(1));
            for(int i=0;i<travellers.Length;i++) {
                var card=travellers[i];
                card.button.interactable=!card.comingSoon;
                if(card.comingSoon)
                {
                    card.label.text+=" (준비 중)";
                    continue;
                }
                card.starlight=PortraitLight.Bind(card);
                card.live=AdventurerPortrait.Bind(card,lockedPortrait);
                int slot = i;
                card.button.onClick.AddListener(() => {
                    int step = slot - picked;
                    if (step == 0) return;
                    int count = travellers.Length;
                    if (step > count / 2) step -= count;
                    if (step < -count / 2) step += count;
                    Browse(step);
                });
            }
            depart.onClick.AddListener(Depart);
            growth.onClick.AddListener(() =>
            {
                if (!Ready || !choosing || asking || !Owned(picked) || !growth.IsInteractable()) return;
                trait?.Hide();
                AdventurerSheet.Show(Root, selectedWallet, picked + 1, false, travellers[picked].art);
            });
        }

        void LayoutPortraits()
        {
            // 왼쪽 2/3는 인물 선택 영역이다. 왼쪽 화살표와 첫 번째 인물의 위치를 기준으로 삼는다.
            const float firstPortraitOffset = 169f;
            var left = (RectTransform)browseLeft.transform;
            var right = (RectTransform)browseRight.transform;
            float width = ((RectTransform)portraits.transform).rect.width * (2f / 3f);
            float inset = left.anchoredPosition.x;
            center = width * .5f;
            spacing = center - (inset + firstPortraitOffset);
            right.anchoredPosition = new Vector2(width - inset, right.anchoredPosition.y);

            float edge = strip.anchoredPosition.x + strip.rect.xMin;
            strip.SetInsetAndSizeFromParentEdge(RectTransform.Edge.Left, edge, width - 2f * edge);
        }

        bool Ready=>isActiveAndEnabled && !moving && ui && Root.NavigationScope==transform;

        internal void Show(UiShowcase owner, Action start)
        {
            ui=owner;
            beginStory=start;
            moving=false;
            opened=0;
            picked=0;
            Root.OpenModal(gameObject,null,Back);
            bool reveal = ui.Run && ui.Run.RevealEndless;
            SetLock(Unavailable, reveal);
            if (reveal)
            {
                ui.Run.AcknowledgeUnlock();
                Root.PlayAccent(unlock,.65f);
            }
            Page(false);
            if (!reveal) Root.PlayAccent(turn,.48f);
        }

        void SetLock(bool value, bool animate = false)
        {
            locked=value;
            endless.interactable=!value;
            lifting=animate && !value && !Root.reduceMotion;
            lift=0;
            lockShade.gameObject.SetActive(value || lifting);
            padlock.gameObject.SetActive(value || lifting);
            lockShade.alpha=padlock.alpha=value || lifting ? 1:0;
            padlock.transform.localScale=Vector3.one;
            padlock.transform.localRotation=Quaternion.identity;
            dawn.alpha=0;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            testUnlock.gameObject.SetActive(value);
#else
            testUnlock.gameObject.SetActive(false);
#endif
            tower.alpha=value || lifting ?.69f:1f;
            chapter.text=value ? "잠김" : Dungeon.RunMode.BestLoop>0 ?
                "최고 기록   "+Dungeon.RunMode.BestText : subtitle;
            endlessHint.text=value?"스토리 모드를 클리어하면 열립니다.":hint;
            if(value && (choosing || EventSystem.current && EventSystem.current.currentSelectedGameObject==endless.gameObject))
                Page(false);
        }

        void Page(bool showParty)
        {
            asking=false;
            choosing=showParty;
            if(!choosing && trait) trait.Hide();
            elapsed=0;
            dragging=null;
            offset=nextWheel=0;
            if(choosing){depart.interactable=false;Select(Playable);}
            Draw(0);
            var es=EventSystem.current;
            if(es)es.SetSelectedGameObject(choosing?travellers[picked].button.gameObject:
                (opened>0 && !locked?endless:story).gameObject);
        }

        void Back()
        {
            if(!Ready)return;
            if(asking) Cancel();
            else if(choosing){Root.PlayButton();Page(false);}
            else Root.DismissModal();
        }

        void Select(int index)
        {
            if(travellers[index].comingSoon)return;
            picked=index;
            focusTime=0;
            var actor=travellers[picked];
            hero.text=actor.label.text;
            selectedWallet=Wallet;
            revision=selectedWallet?.Revision ?? -1;
            for(int i=0;i<travellers.Length;i++)
            {
                var card=travellers[i];
                bool sealedCard=!Owned(i);
                card.seal.gameObject.SetActive(sealedCard && !card.comingSoon);
                card.art.material=sealedCard?lockedPortrait:null;
            }
            note.text=MasteryText.Summaries[picked];
            int number=index+1;
            var mastery=selectedWallet?.Mastery(number) ?? default;
            var kit=AdventurerKit.At(number, mastery.Level);
            growthLevel.text="Lv."+mastery.Level;
            unspent.text=mastery.Remaining+"P";
            var run=ui.Run;
            var extras=run?run.ReadPreparation?.Invoke() ?? default:default;
            equipment.gameObject.SetActive(!trait);
            if(trait)trait.Bind(number,kit.Trait,mastery.ranks);
            hp.text=((run?run.StartingHealth:100)+extras.Health+kit.Health).ToString();
            mana.text=Mathf.Min(run?run.player.MaxMpLimit:10,(run?run.StartingMana:3)+extras.Mana+kit.Mana).ToString();
            cells.text=((run?run.StartingSpace:12)+extras.ExtraCells)+"칸";
            float axis=hero.rectTransform.anchoredPosition.x;
            AlignPair(healthMark,hp,axis-149,8);
            AlignPair(manaMark,mana,axis,8);
            AlignPair(spaceMark,cells,axis+149,8);
            equipped=Gear(kit.First,firstIcon,firstName,axis-115) && Gear(kit.Second,secondIcon,secondName,axis+115) &&
                (!run || run.CanEquip(number,extras));
            bool owns=Owned(index);
            const int cost=ThreadWallet.AdventurerPrice;
            caption.text=!equipped?"장비 준비 중":owns?"모험 시작":
                selectedWallet?.Available==true?$"{cost}개로 해금":"재봉실 확인 불가";
            spool.gameObject.SetActive(!owns && equipped && selectedWallet?.Available==true);
            CenterCaption();
            balance.text = !owns && selectedWallet?.Available == true && CanPay ?
                $"보유 {selectedWallet.Balance:N0}개     →     <color=#FFDA89>{selectedWallet.Balance-cost:N0}개 남음</color>" : "";
            // 12/31 전찬우. 38번 A안은 비용 아래에 보유량과 부족분을 같이 표시한다.
            // heldThreads.text = selectedWallet?.Available == true ? $"{selectedWallet.Balance:N0}개" : "확인 불가";
            price.text = $"{cost}개";
            bool available = selectedWallet?.Available == true;
            heldThreads.text = available ? $"보유 {selectedWallet.Balance:N0}개" : "확인 불가";
            missingThreads.text = available && !CanPay ? $"{cost - selectedWallet.Balance}개 부족" : "";
            if (equipped) highlights.ShowGear(firstIcon, secondIcon);
            Confirming(false);
        }

        void CenterCaption()
        {
            float buttonCenter=((RectTransform)depart.transform).rect.width*.5f;
            if(spool.gameObject.activeSelf) AlignPair(spool.rectTransform,caption,buttonCenter,11);
            else caption.rectTransform.anchoredPosition=new Vector2(buttonCenter,caption.rectTransform.anchoredPosition.y);
        }

        // 숫자 자릿수나 장비 너비가 달라져도 아이콘과 글자를 한 묶음으로 가운데 맞춘다.
        static void AlignPair(RectTransform mark, TMP_Text text, float centerX, float gap)
        {
            var label=text.rectTransform;
            mark.anchoredPosition=new Vector2(centerX-(text.preferredWidth+gap)*.5f,mark.anchoredPosition.y);
            label.anchoredPosition=new Vector2(centerX+(mark.rect.width+gap)*.5f,label.anchoredPosition.y);
        }

        bool Gear(int id, Image icon, TMP_Text label, float middle)
        {
            ItemData item = null;
            Sprite image = null;
            foreach (var entry in ui.inventory.library.entries)
            {
                if (entry?.item == null || entry.item.Data.id != id) continue;
                item = entry.item;
                image = entry.sprite;
                break;
            }
            // 승급 무기는 상점 목록에 없어도 해당 등급의 실물 데이터를 쓴다.
            if (!item && DataManager.Instance) DataManager.Instance.TryGetItem(id, out item);
            if (!image && item) image = item.Icon;
            if (!item || !image) return false;
            icon.sprite = image;
            label.text = item.Data.displayName;
            var size = image.rect.size;
            icon.rectTransform.sizeDelta = size * Mathf.Min(89 / size.x, 94 / size.y);
            icon.rectTransform.anchoredPosition = new Vector2(middle, -593);
            icon.rectTransform.localEulerAngles = Vector3.forward * (size.x < size.y * .57f ? -15.47f : 0);
            label.rectTransform.anchoredPosition = new Vector2(middle, -657);
            return true;
        }

        void Confirming(bool value)
        {
            asking=value;
            if(value && trait)trait.Hide();
            portraits.interactable=!value;
            loadout.SetActive(!value && equipped);
            bool owned = Owned(picked);
            bool blocked = !Preview && !owned && !CanPay;
            shortage.SetActive(!value && blocked);
            balance.gameObject.SetActive(!value && !Preview && !owned && !blocked);
            depart.gameObject.SetActive(!value && !blocked);
            growth.gameObject.SetActive(!value && owned);
            growth.interactable = false;
            question.gameObject.SetActive(value);
            // 12/31 전찬우. 확인창을 열고 닫을 때 39번 A안의 결제 전후 수량과 장식을 한 묶음으로 전환.
            // payment.gameObject.SetActive(value);
            paymentRow.SetActive(value);
            highlights.ShowPrice(hero.rectTransform.anchoredPosition.x, !value && blocked, value);
            confirm.gameObject.SetActive(value);
            cancel.gameObject.SetActive(value);
            readyAt=Time.unscaledTime+.35f;
            depart.interactable=confirm.interactable=false;
        }

        void Depart()
        {
            if(!Ready || !choosing || Unavailable || !CanDepart || !depart.IsInteractable()) return;
            if(Owned(picked)){StartRun(true);return;}
            if(selectedWallet!=Wallet || selectedWallet.Revision!=revision){Select(picked);return;}
            question.text=hero.text+" 해금";
            // 12/31 전찬우. 기존 한 줄 문구 대신 승인한 두 수량 칸을 같은 지갑에서 갱신한다.
            // payment.text=$"재봉실   {selectedWallet.Balance:N0}개   →   <color=#FFD384>{selectedWallet.Balance-ThreadWallet.AdventurerPrice:N0}개 남음</color>";
            payment.text = $"{selectedWallet.Balance:N0}개";
            afterPayment.text = $"{selectedWallet.Balance-ThreadWallet.AdventurerPrice:N0}개";
            Confirming(true);
            if(EventSystem.current) EventSystem.current.SetSelectedGameObject(cancel.gameObject);
        }

        void Cancel()
        {
            if(!asking)return;
            Select(picked);
            FocusPortrait();
            Root.DismissSound();
        }

        void FocusPortrait()
        {
            if(EventSystem.current) EventSystem.current.SetSelectedGameObject(travellers[picked].button.gameObject);
        }

        void Buy()
        {
            if(!Ready || !choosing || !asking || Preview || Unavailable || !confirm.IsInteractable())return;
            confirm.interactable=false;
            bool ok=selectedWallet==Wallet && selectedWallet.TryUnlockAdventurer(picked+1,revision);
            Select(picked);
            if(!ok && !Owned(picked))balance.text="해금하지 못했습니다. 잔액을 확인해 주세요.";
            if(ok)Root.PlayAccent(unlock,.45f);
            FocusPortrait();
        }

        void Browse(int step)
        {
            if(!Ready || !choosing || asking || dragging.HasValue || Unavailable)return;
            // 준비 중인 초상화도 옆 칸에 남기고, 선택은 다음 캐릭터로 넘긴다.
            int count=travellers.Length;
            int next=(picked+step+count)%count;
            while(next!=picked && travellers[next].comingSoon)
            {
                step+=Math.Sign(step);
                next=(picked+step+count)%count;
            }
            if(next==picked)return;
            offset+=step;
            if(Root.reduceMotion || Mathf.Abs(offset)>Mathf.Abs(step)+.4f)offset=0;
            Select(next);
            Root.PlayButton(choose);
        }

        public void OnScroll(PointerEventData e)
        {
            if(!choosing || Time.unscaledTime<nextWheel ||
                !RectTransformUtility.RectangleContainsScreenPoint(strip,e.position,e.enterEventCamera))return;
            var d=e.scrollDelta;
            float wheel=Mathf.Abs(d.x)>Mathf.Abs(d.y)?d.x:-d.y;
            if(Mathf.Abs(wheel)<.01f)return;
            Browse(wheel>0?1:-1);
            nextWheel=Time.unscaledTime+.21f;
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if(!Ready || !choosing || asking || e.button!=PointerEventData.InputButton.Left || dragging.HasValue ||
                !RectTransformUtility.RectangleContainsScreenPoint(strip,e.pressPosition,e.pressEventCamera) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    page,e.pressPosition,e.pressEventCamera,out var origin))return;
            dragging=e.pointerId;
            pointerOrigin=origin.x;
            depart.interactable=false;
        }

        public void OnDrag(PointerEventData e)
        {
            if(dragging==e.pointerId && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                page,e.position,e.pressEventCamera,out var p))
                offset=Mathf.Clamp((p.x-pointerOrigin)/spacing,-1,1);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if(dragging!=e.pointerId)return;
            dragging=null;
            if(Mathf.Abs(offset)<.18f)return;
            Browse(offset<0?1:-1);
        }

        void StartRun(bool infinite)
        {
            if(!Ready || choosing!=infinite || (infinite && (Unavailable || !CanDepart || !depart.IsInteractable())))return;
            moving=true;
            Root.PlayButton(leave);
            if (ui.Run && infinite) Root.PrepareAdventure(false, () => EnterRun(true));
            else EnterRun(infinite);
        }

        void EnterRun(bool infinite)
        {
            var run=ui.Run;
            var start=beginStory;
            var extras=infinite && run ? run.ReadPreparation?.Invoke() ?? default : default;
            // 모달 입력 차단을 먼저 해제. BeginEndless의 타이틀·중복 검사 유지
            Root.CloseModal();
            if(!infinite){
                start?.Invoke();
                return;
            }
            if(!run){
                if(!ui.TryPreviewChallenge("endless"))ui.Show("village");
                return;
            }
            if (!run.BeginEndless(extras, picked + 1) && ui.Current=="title") Show(ui,start);
        }

        void HidePortraits()
        {
            if (travellers == null) return;
            foreach (var card in travellers) card?.live?.Hide();
        }

        void OnDisable()
        {
            HidePortraits();
            beginStory=null;
        }
        void Update()
        {
            if(!ui)return;
            if(choosing && (selectedWallet!=Wallet || revision!=(selectedWallet?.Revision ?? -1))) Select(picked);
            if(locked!=Unavailable)SetLock(Unavailable,locked);
            float delta=Mathf.Min(MasteryArt.MotionDelta,.08f);
            elapsed+=delta;
            focusTime+=delta;
            opened+=delta;
            Draw(delta);
        }

        static float Ease(float t) => 1-Mathf.Pow(1-Mathf.Clamp01(t),3);
        void Draw(float dt)
        {
            bool skip=Root.reduceMotion;
            Vector2 size=((RectTransform)transform).rect.size;
            page.localScale=Vector3.one*Mathf.Min(size.x/1920,size.y/1080);
            float t=skip?1:elapsed;
            float fade=skip?1:Mathf.SmoothStep(0,1,opened/.36f);
            modal.alpha=fade;
            modal.blocksRaycasts=true;
            if(lifting){
                lift=skip?1:Mathf.Min(1,lift+dt/.67f);
                float flash=Mathf.Sin(lift*Mathf.PI);
                lockShade.alpha=1-Ease(lift);
                tower.alpha=1-.31f*lockShade.alpha;
                dawn.alpha=flash*flash;
                padlock.alpha=1-Mathf.SmoothStep(0,1,lift*1.9f);
                padlock.transform.localScale=Vector3.one*(1+.24f*flash);
                padlock.transform.localRotation=Quaternion.Euler(0,0,-17f*flash);
                if(lift>=1) SetLock(false);
            }
            routes.blocksRaycasts=routes.interactable=!choosing;
            party.blocksRaycasts=party.interactable=choosing;
            float mix=choosing?Ease(t/.5f):1-Ease(t/.4f);
            if(opened==elapsed && !choosing)mix=0;
            routes.alpha=mix>=1?0:1;
            party.alpha=mix;
            if(routes.alpha>0) {
                landscape.localScale=Vector3.one*(1+.045f*(1-Ease(t/.98f)));
                routeButtons.alpha=Ease((t-.14f)/.52f);
                routeButtons.transform.localPosition=Vector3.down*(24*(1-Ease(t/.68f)));
                embers.Tick(skip?0:opened);
            }
            if(mix<=0){HidePortraits();return;}
            vista.localScale=Vector3.one*(1+.045f*(1-Ease(t/.95f)));
            portraits.alpha=Ease((t-.08f)/.4f);
            profile.alpha=Ease((t-.15f)/.5f);
            profile.transform.localPosition=Vector3.right*(43*(1-Ease(t/.65f)));
            // 모드 버튼 더블클릭이 같은 위치의 출발 버튼에 전달되지 않도록
            if(!dragging.HasValue)
                offset=skip?0:Mathf.MoveTowards(offset,0,dt*(2.2f+Mathf.Abs(offset)*6));
            depart.interactable=choosing && CanDepart;
            growth.interactable=choosing && !Preview && !asking && !dragging.HasValue && offset==0 && elapsed>=.38f &&
                Time.unscaledTime>=readyAt && selectedWallet?.CanTrain(picked+1)==true;
            confirm.interactable=asking && Time.unscaledTime>=readyAt && CanPay;
            for(int i=0;i<travellers.Length;i++){
                var p=travellers[i];
                // 양 끝에서 위치를 바꾸는 동안 초상화를 잠시 숨긴다.
                float half=travellers.Length*.5f;
                float lane=Mathf.Repeat(i-picked+offset+half,travellers.Length)-half;
                var rect=(RectTransform)p.button.transform;
                rect.anchoredPosition=new Vector2(center+lane*spacing,rect.anchoredPosition.y);
                p.visibility.alpha=1-Mathf.SmoothStep(0,1,(Mathf.Abs(lane)-1)/.38f);
                float to=i==picked?1:0;
                float f=skip || elapsed==0?to:Mathf.MoveTowards(p.light.alpha,to,dt*3.6f);
                p.light.alpha=f;
                p.live?.Draw(dt,skip);
                if(f>0 && p.starlight)p.starlight.Tick(skip?0:Mathf.Floor(opened*30)/30);
                float v=Mathf.SmoothStep(0,1,f);
                bool available=Owned(i);
                var tint=available?Color.white:new Color(.75f,.74f,.74f);
                p.art.color=Color.Lerp(available?new Color(.78f,.76f,.73f):new Color(.47f,.46f,.49f),tint,v);
                p.label.color=p.comingSoon?new Color(.72f,.72f,.72f):
                    Color.Lerp(new Color(.8f,.75f,.69f),new Color(1,.84f,.54f),v);
                p.art.rectTransform.localScale=Vector3.one*Mathf.Lerp(.816f,1,v);
                p.button.transform.localScale=Vector3.one*(.96f+.04f*Ease((t-.08f*i)/.49f));
            }
            hero.rectTransform.localScale=Vector3.one*(skip?1:1+.028f*Mathf.Sin(Mathf.PI*Mathf.Clamp01(focusTime/.31f)));
            highlights.Tick(dt, elapsed, focusTime, skip);
        }
    }
}

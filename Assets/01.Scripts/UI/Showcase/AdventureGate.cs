using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 모험 선택은 타이틀의 모달 한 개. 스토리는 캐릭터 선택 생략
    public sealed class AdventureGate : MonoBehaviour, IScrollHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [Serializable] public sealed class Portrait
        {
            public Button button;
            public RawImage art;
            public CanvasGroup light;
            public TMP_Text label;
            public string description;
            public CanvasGroup visibility;
            public TitleRelief seal;
        }
        [SerializeField] Button story, endless, home, previous, depart;
        [SerializeField] CanvasGroup modal, routes, party, routeButtons, portraits, profile;
        [SerializeField] RectTransform page, landscape, vista;
        [SerializeField] Portrait[] travellers;
        [SerializeField] Button browseLeft, browseRight;
        [SerializeField] TMP_Text equipment;
        [SerializeField] RectTransform strip;
        [SerializeField] TMP_Text hero, note, hp, mana, cells, caption;
        [SerializeField] GameObject loadout, unavailable;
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
        // 둘러보는 위치만 변경한다. 실제 출발 가능한 모험가는 현재 첫 번째 한 명이다.
        const int Playable = 0;
        int picked;
        float offset, pointerOrigin, nextWheel, center, spacing;
        int? dragging;
        bool CanDepart => picked==Playable && !dragging.HasValue && offset==0 && elapsed>=.38f;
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
            center=((RectTransform)travellers[Playable].button.transform).anchoredPosition.x;
            spacing=((RectTransform)travellers[1].button.transform).anchoredPosition.x-center;
            browseLeft.onClick.AddListener(()=>Browse(-1));
            browseRight.onClick.AddListener(()=>Browse(1));
            for(int i=0;i<travellers.Length;i++) {
                travellers[i].button.interactable=i==Playable;
                travellers[i].seal.gameObject.SetActive(i!=Playable);
            }
            travellers[Playable].button.onClick.AddListener(()=>{
                if(picked!=Playable)Browse(picked>travellers.Length/2?travellers.Length-picked:-picked);
            });
            depart.onClick.AddListener(()=>StartRun(true));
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
            choosing=showParty;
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
            Root.PlayButton();
            if(choosing)Page(false);
            else Root.CloseModal();
        }

        void Select(int index)
        {
            picked=index;
            focusTime=0;
            var actor=travellers[picked];
            hero.text=actor.label.text;
            note.text=actor.description;
            bool playable=index==Playable;
            equipment.text=playable?"시작 장비":"모험가 소개";
            loadout.SetActive(playable);
            unavailable.SetActive(!playable);
            caption.text=playable?"모험 시작":"준비 중";
            depart.interactable=false;
            if(!playable)return;
            var run=ui.Run;
            var extras=run?run.ReadPreparation?.Invoke() ?? default:default;
            hp.text=run?run.StartingHealth.ToString():"100";
            mana.text=run?run.StartingMana.ToString():"3";
            cells.text=((run?run.StartingSpace:12)+extras.ExtraCells)+"칸";
        }

        void Browse(int step)
        {
            if(!Ready || !choosing || dragging.HasValue || Unavailable)return;
            offset+=step;
            if(Root.reduceMotion || Mathf.Abs(offset)>1.4f)offset=0;
            Select((picked+step+travellers.Length)%travellers.Length);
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
            if(!Ready || !choosing || e.button!=PointerEventData.InputButton.Left || dragging.HasValue ||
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
            var run=ui.Run;
            var start=beginStory;
            var extras=infinite && run ? run.ReadPreparation?.Invoke() ?? default : default;
            moving=true;
            Root.PlayButton(leave);
            // 모달 입력 차단을 먼저 해제. BeginEndless의 타이틀·중복 검사 유지
            Root.CloseModal();
            if(!infinite){start?.Invoke();return;}
            if(!run){ui.Show("village");return;}
            if(!run.BeginEndless(extras) && ui.Current=="title")Show(ui,start);
        }

        void OnDisable()=>beginStory=null;
        void Update()
        {
            if(!ui)return;
            if(locked!=Unavailable)SetLock(Unavailable,locked);
            float delta=Mathf.Min(Time.unscaledDeltaTime,.08f);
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
            if(mix<=0)return;
            vista.localScale=Vector3.one*(1+.045f*(1-Ease(t/.95f)));
            portraits.alpha=Ease((t-.08f)/.4f);
            profile.alpha=Ease((t-.15f)/.5f);
            profile.transform.localPosition=Vector3.right*(43*(1-Ease(t/.65f)));
            // 모드 버튼 더블클릭이 같은 위치의 출발 버튼에 전달되지 않도록
            if(!dragging.HasValue)
                offset=skip?0:Mathf.MoveTowards(offset,0,dt*(2.2f+Mathf.Abs(offset)*6));
            depart.interactable=choosing && CanDepart;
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
                float v=Mathf.SmoothStep(0,1,f);
                var tint=i==Playable?Color.white:new Color(.75f,.74f,.74f);
                p.art.color=Color.Lerp(i==Playable?new Color(.78f,.76f,.73f):new Color(.47f,.46f,.49f),tint,v);
                p.label.color=Color.Lerp(new Color(.8f,.75f,.69f),new Color(1,.84f,.54f),v);
                p.art.rectTransform.localScale=Vector3.one*Mathf.Lerp(.816f,1,v);
                p.button.transform.localScale=Vector3.one*(.96f+.04f*Ease((t-.08f*i)/.49f));
            }
            hero.rectTransform.localScale=Vector3.one*(skip?1:1+.028f*Mathf.Sin(Mathf.PI*Mathf.Clamp01(focusTime/.31f)));
        }
    }
}

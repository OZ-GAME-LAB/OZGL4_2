using Dungeon;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 바깥에는 직전 지도, 원 안에는 실제로 입장한 방
    [RequireComponent(typeof(CanvasRenderer), typeof(Mask))]
    public sealed class RunMapGate : MaskableGraphic
    {
        public RunSession session;
        public UiShowcase preview;
        public AudioClip unroll, breach, threshold, swoop, unfold;
        public AudioClip waypoint, depart;
        public MerchantLid merchantLid;
        bool audioReady;
        public bool Running { get; private set; }
        internal bool Returning => Running && returning;
        RunMap route;
        UiRoot root;
        RectTransform page;
        MerchantLid lid;
        TalkingBag bag;
        Vector2 pageHome;
        Vector3 pageScale;
        float clock, duration, startClock;
        bool returning, visiting;
        Vector2 pivot;
        System.Action returned;
        TransitionClock timeline;
        VisitStage visit;
        const float ReturnTime = .82f;
        const float RestTime = 1.39f;
        static float BagStart(float x) => Mathf.Lerp(.59f, .705f, Mathf.InverseLerp(-690, 230, x));

        // 지도, 보관함, 가방과 입력 잠금은 한 시계를 이어 쓴다.
        internal static TransitionClock TravelClock(UiRoot owner, NodeType type, float length, float x)
        {
            if (!owner || owner.TransitionRate <= 1) return default;
            float rate = owner.TransitionRate;
            float start = length * .18f;
            if (type == NodeType.Shop)
            {
                float seat = MerchantLid.SeatTime;
                float end = start + seat + MerchantLid.Duration;
                return new TransitionClock(rate, end, (0, length, .42f), (seat-.44f, seat+.45f, .52f), (seat+.40f, end, .62f));
            }
            if (type == NodeType.Rest)
                return new TransitionClock(rate, start+RestTime, (0, length, .42f), (length, start+RestTime, .32f));
            if (type != NodeType.Fight) return default;
            float hide = length * BagStart(x);
            float finish = Mathf.Max(length, hide + TalkingBag.UnfoldAt + owner.style.bag.foldSeconds);
            return new TransitionClock(rate, finish, (0, length, .35f), (hide+.06f, finish, .5f));
        }

        internal void Reopen(RunMap map, UiRoot owner, System.Action done, bool shop)
        {
            route = map;
            root = owner;
            page = (RectTransform)map.transform.parent.parent;
            pivot = map.ReturnPivot;
            pageHome = page.anchoredPosition;
            pageScale = page.localScale;
            clock = 0;
            timeline = shop ? new TransitionClock(owner.TransitionRate, ReturnTime, (.11f,.66f,.44f)) : default;
            returned = done;
            Running = returning = true;
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            page.SetParent(transform, false);
            route.accent.transform.SetParent(transform.parent, false);
            route.accent.transform.SetAsLastSibling();
            root.inputBlocker.gameObject.SetActive(true);
            Advance(0);
        }
        void RevealMap()
        {
            float t = Mathf.Clamp01(clock / ReturnTime);
            float opening = .97f * (1 - 1.12f * t + .12f * Smooth(Mathf.InverseLerp(.18f, 1, t)));
            float zoom = .096f * Smooth(Mathf.InverseLerp(.1f, .86f, opening));
            page.localScale = pageScale * (1 + zoom);
            page.anchoredPosition = pageHome - pivot * zoom;
            route.vista.CenterOn(pivot);
            route.vista.SetPhase(Mathf.Lerp(.38f, 1, Smooth(Mathf.InverseLerp(.05f, .54f, t))), Mathf.Max(.001f, opening));
            route.accent.Sample(clock, 1 - Smooth(Mathf.InverseLerp(.82f, .995f, t)),
                Smooth(Mathf.InverseLerp(.12f, .77f, t)), false);
            SetVerticesDirty();
            if (t >= 1 || root.reduceMotion) Finish();
        }
        static float Smooth(float value)
        {
            float t = Mathf.Clamp01(value);
            return t * t * t * (t * (6 * t - 15) + 10);
        }

        internal void PrepareAudio()
        {
            if (audioReady) return;
            audioReady = true;
            // 권한 있는 로컬 팩 우선, 팀 기본음 유지
            AudioClip Resolve(AudioClip clip)
            {
                if (!clip) return null;
                var sound = Resources.Load<AudioClip>("GameLab/Route/" + clip.name) ?? clip;
                if (sound.loadState == AudioDataLoadState.Unloaded) sound.LoadAudioData();
                return sound;
            }
            unroll = Resolve(unroll);
            breach = Resolve(breach);
            threshold = Resolve(threshold);
            swoop = Resolve(swoop);
            unfold = Resolve(unfold);
            waypoint = Resolve(waypoint);
            depart = Resolve(depart);
            if (merchantLid) merchantLid.release = Resolve(merchantLid.release);
        }

        internal void Welcome(TalkingBag target, float delay)
        {
            PrepareAudio();
            target.Arrive(delay, swoop, unfold);
        }

        internal void Enter(RunMap map, MapController controller, MapNode node, float elapsed, float length, TransitionClock travel)
        {
            if (Running) return;
            route = map;
            var ui = session ? session.ui : preview;
            root = ui.root;
            page = (RectTransform)map.transform.parent.parent;
            if (!controller.Select(node) || page.gameObject.activeSelf) return;

            // 방 전환에서 시작한 공용 페이드 대신 지도 마스크 사용
            root.ResetView();
            Running = true;
            startClock = clock = elapsed;
            timeline = travel;
            visit = ui.visits;
            visiting = ui.visits && ui.visits.isActiveAndEnabled;
            duration = length;
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            pageHome = page.anchoredPosition;
            pageScale = page.localScale;
            page.SetParent(transform, false);
            page.gameObject.SetActive(true);
            route.accent.transform.SetParent(transform.parent, false);
            route.accent.transform.SetAsLastSibling();
            root.inputBlocker.gameObject.SetActive(true);
            bool battle = session ? session.Route == "battle" : ui.currentPanel.battle;
            var combat = session ? session.battlePanel : ui.currentPanel;
            if (battle && combat.bagSlot && combat.bagSlot.gameObject.activeInHierarchy)
                bag = combat.bag;
            if (ui.Current == "shop" && merchantLid && merchantLid.isActiveAndEnabled)
            {
                lid = merchantLid;
                bag = lid.counter.bag;
                lid.Begin(root);
            }
            // 보관함 이동음에 입장 소리 포함
            if (!lid || !lid.Playing || !lid.release)
                root.Play(battle ? breach : threshold);
            if (bag)
            {
                float start = BagStart(route.vista.Focus.x);
                bag.DrivenByTransition = true;
                Welcome(bag, visiting && lid && lid.Playing ? MerchantLid.BagTime : Mathf.Max(0, duration * start - elapsed));
            }
            Advance(0);
        }

        void Update()
        {
            if (Running) Advance(timeline.Step(Mathf.Min(.07f, Time.unscaledDeltaTime)));
        }

        void Advance(float dt)
        {
            clock += dt;
            if (returning) { RevealMap(); return; }
            if (root.reduceMotion || (bag && !bag.isActiveAndEnabled))
            {
                Finish();
                return;
            }
            if (page)
            {
                float phase = Mathf.Clamp01(clock / duration);
                route.vista.SetPhase(1, phase);
                float push = .116f * Smooth(Mathf.InverseLerp(.18f, .8f, phase));
                page.localScale = pageScale * (1 + push);
                page.anchoredPosition = pageHome - route.vista.Focus * push;
                route.accent.Sample(clock, 1, 0, false);
                SetVerticesDirty();
                if (phase >= 1) ReleasePage();
            }
            if (lid && lid.Playing) lid.Sample(visiting ? clock - startClock - MerchantLid.SeatTime : clock - duration);
            // 프레임 지연 시에도 가방과 덮개에 같은 시간 간격 적용
            if (bag && dt > 0) bag.Animate(dt, false);
            if (visiting && visit) visit.SampleArrival(clock - startClock);
            if (visiting && clock - startClock < RestTime) return;
            if (!page && (!lid || !lid.Playing) && (!bag || !bag.Arriving)) Finish();
        }

        void ReleasePage()
        {
            if (!page) return;
            if (!root || !root.screens || !route || !route.accent || !route.vista)
            {
                page = null;
                return;
            }
            if (!returning) page.gameObject.SetActive(false);
            route.accent.transform.SetParent(page, false);
            page.SetParent(root.screens, false);
            page.localScale = pageScale;
            page.anchoredPosition = pageHome;
            if (returning) {
                route.accent.transform.SetAsLastSibling();
                route.vista.SetPhase(1, 0);
                route.EndReturn();
            }
            page = null;
            SetVerticesDirty();
        }

        void ReleaseInput()
        {
            Running = false;
            if (root && root.inputBlocker) root.inputBlocker.gameObject.SetActive(false);
        }

        internal void RestoreLayout()
        {
            ReleasePage();
            if (lid) lid.Finish();
            lid = null;
            if (bag)
            {
                bag.DrivenByTransition = false;
                bag.FinishArrival();
            }
            bag = null;
            visit = null;
            returning = visiting = false;
            gameObject.SetActive(false);
        }

        void Finish()
        {
            var done = returned;
            returned = null;
            ReleaseInput();
            RestoreLayout();
            done?.Invoke();
        }

        protected override void OnDisable()
        {
            returned = null;
            try
            {
                if (!Running) return;
                ReleaseInput();
                // 부모를 끄는 중에는 SetParent를 호출할 수 없다. 남아 있는 UI에서만 배치를 복원한다.
                var ui = session ? session.ui : preview;
                if (ui) ui.interruptedGate = this;
            }
            finally { base.OnDisable(); }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!Running || !page) return;
            Vector2 center = route.vista.Focus;
            float radius = route.vista.WindowRadius;
            float outside = rectTransform.rect.size.magnitude + center.magnitude;
            const int count = 192;
            for (int i = 0; i <= count; i++)
            {
                float angle = 2 * Mathf.PI * i / count;
                Vector2 d = new(Mathf.Cos(angle), Mathf.Sin(angle));
                int j = mesh.currentVertCount;
                mesh.AddVert(center + d * radius, Color.white, Vector2.zero);
                mesh.AddVert(center + d * outside, Color.white, Vector2.zero);
                if (i == 0) continue;
                mesh.AddTriangle(j - 2, j, j + 1);
                mesh.AddTriangle(j + 1, j - 1, j - 2);
            }
        }
    }
}

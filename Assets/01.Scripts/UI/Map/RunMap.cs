using System;
using System.Collections.Generic;
using Dungeon;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameLab.UI
{
    [ExecuteAlways, RequireComponent(typeof(CanvasRenderer))]
    public sealed partial class RunMap : MaskableGraphic, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        public UiControl pinTemplate;
        public UiControl[] galleryPins;

#if UNITY_EDITOR
        protected override void OnEnable()
        {
            base.OnEnable();
            if (!Application.isPlaying && galleryPins?.Length > 0)
                Canvas.preWillRenderCanvases += PreviewGallery;
        }

        void PreviewGallery()
        {
            Canvas.preWillRenderCanvases -= PreviewGallery;
            if (!this || !isActiveAndEnabled || UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode ||
                !gate || !gate.preview || !gate.preview.display || !transform.IsChildOf(gate.preview.display.transform)) return;
            var preview = gate.preview.GetComponent<UiRehearsal>();
            if (!preview || !preview.map) return;
            preview.map.Generate(UiRehearsal.Seed);
            Display(preview.map, _ => { }, true);
        }
#endif
        public RunMapPaper paper;
        public RunMapVista vista;
        public RunMapGate gate;
        public RunMapAccent accent;
        public Sprite[] symbols;
        public Image seal;
        public TMP_Text hint;
        public Image origin;
        public TMP_Text originCaption;

        // ===== [한승범 2026-12-18] 추가 시작: 7열 지도 대응 (아래 mapHalfWidth ~ LayoutLanes 전체가 새 코드) =====
        // 2026-12-18 한승범 |
        [Tooltip("지도 중심에서 좌우로 칸을 놓을 수 있는 최대 거리.")]
        public float mapHalfWidth = 500f;   // [한승범 2026-12-18] 추가: 인스펙터에서 좌우 폭 조절

        const float Step = 210, Lane = 322, Focus = 482;

        // 열 수에 따른 배치 (지도 데이터가 바뀔 때 한 번 계산)
        MapData laidOut;   // [한승범 2026-12-18] 추가: 계산해 둔 지도
        float laneCenter = 1, laneGap = Lane, pinScale = 1;   // [한승범 2026-12-18] 추가: 가운데 열 / 열 간격 / 칸 크기 배율

        void LayoutLanes()
        {
            var data = map?.Data;
            if (data == null || data == laidOut) return;
            laidOut = data;

            int min = int.MaxValue, max = int.MinValue;
            foreach (var floor in data.Floors)
                foreach (var node in floor)
                {
                    if (node.Lane < min) min = node.Lane;
                    if (node.Lane > max) max = node.Lane;
                }
            if (min > max) { laneCenter = 1; laneGap = Lane; pinScale = 1; return; }

            laneCenter = (min + max) * .5f;
            float half = (max - min) * .5f;
            // 3열이면 예전과 같은 322, 7열이면 화면 폭에 맞게 좁힌다
            laneGap = half > 0 ? Mathf.Min(Lane, mapHalfWidth / half) : Lane;
            // 양 끝 열이 바깥으로 흔들려도 명패와 선택 장식이 지도 마스크 안에 남도록 한다.
            float inner = rectTransform.rect.width * .5f - 80f;
            if (half > 0 && inner > 0)
                laneGap = Mathf.Min(laneGap, inner / (half + 35f / Lane));
            // 칸 사이가 좁아지면 아이콘·이름표도 같이 줄여 겹치지 않게 한다 (3열은 1 그대로)
            pinScale = Mathf.Clamp(laneGap / 260f, .7f, 1f);
        }
        // ===== [한승범 2026-12-18] 추가 끝 =====
        float TravelTime => selected?.Type switch
        {
            NodeType.Fight or NodeType.Elite or NodeType.Arena => .89f,
            NodeType.MidBoss or NodeType.FinalBoss => 1.02f,
            _ => .97f
        };
        readonly List<Pin> pins = new();
        MapController map;
        MapNode selected, pending;
        Action<MapNode> choose;
        float topY, goalY, velocity, elapsed, entryTime;
        bool dragging, reduce;
        TransitionClock travelClock;
        bool SkipTravel => reduce || root && root.SkipTransition &&
            selected?.Type is NodeType.Shop or NodeType.Rest or NodeType.Fight;
        const float OpenTime = .86f;
        float scrollAge;
        Vector2 paperOrigin;
        CanvasGroup startGroup;
        UiRoot root;
        float ShowRow(Vector2 point, float pad = 66) => paper.Exposed(paperOrigin + point, pad);
        float InkAge => Mathf.Min(elapsed, scrollAge - .31f);
        public bool Entering => pending != null || (gate && gate.Running);
        public MapNode Selected => selected;
        public IReadOnlyList<MapNode> Options => map.Available;

        public static string NameOf(NodeType kind) => kind switch
        {
            NodeType.Fight => "일반 전투",
            NodeType.Elite => "엘리트 전투",
            NodeType.Arena => "투기장",
            NodeType.Shop => "상점",
            NodeType.Rest => "휴식처",
            NodeType.MidBoss => "중간 보스",
            NodeType.FinalBoss => "최종 보스",
            _ => "미지의 길"
        };

        sealed class Pin
        {
            public MapNode node;
            public UiControl control;
            public RectTransform rect, caption;
            public TMP_Text label;
            public CanvasGroup group;
            public Image badge, strip;
            public bool available, here;
        }

        float Limit => (map.Data.FloorCount - 1) * Step;
        float Target(int floor) => Mathf.Clamp((floor - 1) * Step, 0, Limit);
        float Row(int floor) => rectTransform.rect.height * .5f - Focus + (floor - 1) * Step - topY;
        Vector2 Point(MapNode n)
        {
            LayoutLanes();   // [한승범 2026-12-18] 추가: 열 간격 계산 (지도가 바뀔 때만 실제로 계산)
            float shift = n.Type is NodeType.FinalBoss or NodeType.MidBoss ? 0 :
                Mathf.Sin(n.Floor * 2.27f + n.Lane * .46f) * 35 * (laneGap / Lane);   // [한승범 2026-12-18] 변경: 전 "* 35" → 간격에 비례해 흔들림 축소
            // [한승범 2026-12-18] 변경: 전 "(n.Lane - 1) * Lane" (가운데=Lane 1, 간격 322 고정) → 열 수에 맞춘 가운데·간격
            return new Vector2((n.Lane - laneCenter) * laneGap + shift, Row(n.Floor));
        }

        Pin CreatePin()
        {
            var c = pins.Count < (galleryPins?.Length ?? 0) ? galleryPins[pins.Count] : Instantiate(pinTemplate, transform);
            var pin = new Pin
            {
                control = c,
                rect = (RectTransform)c.transform,
                group = c.GetComponent<CanvasGroup>(),
                badge = c.visual.GetComponent<Image>(),
                caption = (RectTransform)c.transform.Find("Route caption"),
                label = c.transform.Find("Text 1").GetComponent<TMP_Text>()
            };
            pin.strip = pin.caption.GetComponent<Image>();
            pin.rect.anchorMin = pin.rect.anchorMax = pin.rect.pivot = Vector2.one * .5f;
            pin.rect.sizeDelta = new Vector2(112, 112);
            CenterAt(c.visual, Vector2.zero, new Vector2(104, 104));
            CenterAt(pin.caption, new Vector2(0, -80), new Vector2(174, 40));
            CenterAt(pin.label.rectTransform, new Vector2(0, -80), new Vector2(166, 38));
            pin.label.enableAutoSizing = true;
            pin.label.fontSizeMin = 18;
            pin.label.fontSize = 20;
            pin.label.alignment = TextAlignmentOptions.Midline;
            pin.label.textWrappingMode = TextWrappingModes.NoWrap;
            pin.label.raycastTarget = false;
            pin.strip.raycastTarget = true;
            pin.strip.type = pin.strip.sprite.border == Vector4.zero ? Image.Type.Simple : Image.Type.Sliced;
            pin.badge.preserveAspect = true;
            c.ClickSound = gate.waypoint;
            c.Clicked += _ => ClickPin(pin.node);
            pins.Add(pin);
            return pin;
        }

        static void CenterAt(RectTransform target, Vector2 at, Vector2 size)
        {
            target.anchorMin = target.anchorMax = target.pivot = Vector2.one * .5f;
            target.anchoredPosition = at;
            target.sizeDelta = size;
        }

        void Bind(Pin pin, MapNode node)
        {
            pin.node = node;
            pin.available = map.CanSelect(node);
            pin.here = node == map.Current;
            pin.control.gameObject.SetActive(true);
            pin.control.button.interactable = pin.available;
            pin.group.blocksRaycasts = pin.available;
            pin.badge.sprite = SymbolFor(node);
            pin.control.normal = Color.white;
            pin.control.Refresh();
            pin.badge.color = pin.available || pin.here ? Color.white :
                node.Visited ? new Color32(201, 170, 139, 255) : new Color32(165, 145, 119, 255);
            pin.strip.color = pin.here ? new Color32(106, 242, 228, 255) : Color.white;
            ConfigureCompass(pin);
            pin.label.text = pin.here ? $"{node.Floor}층  현재 위치" : $"{node.Floor}층  {NameOf(node.Type)}";
        }

        Sprite SymbolFor(MapNode node)
        {
            var style = MapStyle;
            return node.Type switch {
                NodeType.Arena when style && style.arenaSeal => style.arenaSeal,
                NodeType.Elite when style && style.eliteSeal => style.eliteSeal,
                _ => symbols[(uint)node.Type < symbols.Length ? (int)node.Type : 0]
            };
        }

        public void Display(MapController source, Action<MapNode> pick, bool reduceMotion)
        {
            if (!root)
            {
                root = GetComponentInParent<UiRoot>();
                startGroup = origin.GetComponent<CanvasGroup>();
                if (Application.isPlaying) gate.PrepareAudio();
            }
            map = source;
            LayoutLanes();
            choose = pick;
            reduce = reduceMotion;
            lastClick = null;
            pending = null;
            dragging = false;
            velocity = 0;
            int count = 0;
            foreach (var floor in map.Data.Floors)
                foreach (var node in floor)
                {
                    if (!Application.isPlaying && count >= (galleryPins?.Length ?? 0)) break;
                    Bind(count == pins.Count ? CreatePin() : pins[count], node);
                    count++;
                }
            for (int i = count; i < pins.Count; i++)
            {
                pins[i].node = null;
                pins[i].control.gameObject.SetActive(false);
            }

            bool keep = map.CanSelect(selected);
            if (!keep) selected = map.Available.Count == 0 ? null : map.Available[0];
            goalY = keep ? Mathf.Clamp(topY, 0, Limit) : Target(selected?.Floor ?? map.Current?.Floor ?? 1);
            topY = reduce || keep ? goalY : map.Current != null ? Target(map.Current.Floor) : -62;
            originCaption.text = map.Current == null ? "현재 위치" : "던전 입구";
            hint.text = "드래그로 이동   ·   더블클릭으로 입장";
            scrollAge = keep || reduce || map.Current != null ? OpenTime : 0;
            paperOrigin = paper.rectTransform.InverseTransformPoint(rectTransform.position);
            Reveal(keep);
        }

        UiStyle MapStyle => root ? root.style : gate && gate.preview ? gate.preview.root.style : null;

        void Reveal(bool keep)
        {
            elapsed = reduce || keep ? 1 : 0;
            choose(selected);
            vista.enabled = selected != null;
            if (selected != null)
            {
                var style = MapStyle;
                Sprite extra = !style ? null : selected.Type == NodeType.Arena ? style.arenaVista :
                    selected.Type == NodeType.Elite ? style.eliteVista : null;
                vista.Show(selected.Type, style ? style.mapIllustrations : null, extra);
            }
            vista.SetPhase(reduce || keep ? 1 : .38f, 0);
            Pose();
            SampleAccent();
        }

        MapNode lastClick;
        double clickedAt;

        void ClickPin(MapNode node)
        {
            if (Entering || dragging || !map.CanSelect(node)) return;
            double now = Time.unscaledTimeAsDouble;
            bool enter = lastClick == node && selected == node && now - clickedAt <= .36;
            lastClick = enter ? null : node;
            clickedAt = now;
            Pick(node);
            if (!enter || !page) return;
            // Use the regular entry command, including story and arena prompts.
            var button = Widget("control_j-btn_3").control.button;
            if (button.isActiveAndEnabled && button.IsInteractable()) button.onClick.Invoke();
        }

        public void Pick(MapNode node)
        {
            if (Entering || dragging || !map.CanSelect(node)) return;
            goalY = Target(node.Floor);
            if (selected == node) return;
            selected = node;
            Reveal(false);
        }

        internal Vector2 ReturnPivot => map && map.Current != null
            ? vista.rectTransform.InverseTransformPoint(rectTransform.TransformPoint(Point(map.Current)))
            : vista.Focus;
        internal void EndReturn()
        {
            elapsed = .86f;
            Pose();
            SampleAccent();
        }

        public void Center()
        {
            if (selected != null && !Entering) goalY = Target(selected.Floor);
        }

        public void Travel()
        {
            if (Entering || dragging || !map.CanSelect(selected)) return;
            pending = selected;
            entryTime = 0;
            goalY = Target(pending.Floor);
            if (SkipTravel) { Arrive(); return; }
            travelClock=RunMapGate.TravelClock(root, selected.Type, TravelTime, vista.Focus.x);
        }

        void Arrive()
        {
            var node = pending;
            pending = null;
            // 연출 중 경로가 바뀐 경우 재선택
            if (!map.CanSelect(node))
            {
                Display(map, choose, reduce);
                return;
            }
            if (SkipTravel) map.Select(node);
            else gate.Enter(this, map, node, entryTime, TravelTime, travelClock);
        }

        protected override void OnDisable()
        {
#if UNITY_EDITOR
            Canvas.preWillRenderCanvases -= PreviewGallery;
#endif
            lastClick = null;
            pending = null;
            dragging = false;
            base.OnDisable();
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (Entering || e.button != PointerEventData.InputButton.Left) return;
            dragging = true;
            velocity = 0;
            lastClick = null;
            e.eligibleForClick = false;
        }

        public void OnDrag(PointerEventData e)
        {
            if (!dragging || Entering) return;
            float d = e.delta.y / Mathf.Max(.1f, canvas.scaleFactor);
            topY = goalY = Mathf.Clamp(topY - d, 0, Limit);
            Pose();
        }

        public void OnEndDrag(PointerEventData e) => dragging = false;
        public void OnScroll(PointerEventData e)
        {
            if (Entering || dragging) return;
            float wheel = Mathf.Clamp(e.scrollDelta.y, -1, 1);
            if (wheel * (goalY - topY) < 0)
            {
                goalY = Mathf.Round(topY / Step) * Step;
                velocity *= .16f;
            }
            goalY = Mathf.Clamp(goalY + wheel * Step, 0, Limit);
            e.Use();
        }

        void Update()
        {
            if (!map || map.Data == null || gate.Running) return;
            if (Application.isPlaying) Advance(Mathf.Min(.07f, Time.unscaledDeltaTime));
        }

        void Advance(float dt)
        {
            float previous = topY;
            float age = elapsed;
            elapsed += dt;
            if (Entering)
            {
                if (Mathf.Abs(topY - goalY) < 6 && scrollAge >= .51f) entryTime += travelClock.Step(dt);
                if (entryTime >= TravelTime * .18f) { Arrive(); return; }
            }
            if (!dragging && topY != goalY)
            {
                float distance = Mathf.Abs(topY - goalY);
                float damping = Mathf.Lerp(.176f, .335f, Mathf.InverseLerp(2 * Step, 9 * Step, distance));
                topY = reduce ? goalY : Mathf.SmoothDamp(topY, goalY, ref velocity,
                    Entering ? damping * .65f : damping, 5800, dt);
                if (Mathf.Abs(topY - goalY) < .05f)
                {
                    topY = goalY;
                    velocity = 0;
                }
            }
            bool unrolling = scrollAge < OpenTime;
            if (unrolling)
            {
                if (scrollAge < .09f && scrollAge + dt >= .09f) root.Play(gate.unroll);
                scrollAge = Mathf.Min(OpenTime, scrollAge + dt);
            }
            if (previous != topY || age < .68f || unrolling || Entering)
            {
                vista.SetPhase(Mathf.SmoothStep(.38f, 1, elapsed / .36f), Entering ? entryTime / TravelTime : 0);
                Pose();
            }
            SampleAccent();
            if (!reduce && seal.enabled)
            {
                float pulse = Mathf.Sin(elapsed * 2.7f);
                seal.rectTransform.localScale = Vector3.one * (1 + .026f * pulse);
            }
        }

        void SampleAccent()
        {
            var p = selected == null ? Vector2.zero : Point(selected);
            accent.Sample(elapsed, selected == null ? 0 : Edge(p.y) * ShowRow(p),
                Mathf.SmoothStep(0, 1, elapsed / .4f), reduce);
        }

        void Pose()
        {
            paper.Follow(Limit > 0 ? topY / Limit : 0, scrollAge / OpenTime);
            hint.alpha = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.51f, .74f, scrollAge));
            float beat = reduce ? 0 : Mathf.Sin(Mathf.Clamp01(InkAge / .35f) * Mathf.PI);
            foreach (var pin in pins)
            {
                if (pin.node == null) continue;
                var p = Point(pin.node);
                pin.rect.anchoredPosition = p;
                bool focus = pin.node == selected;
                float zoom = focus ? 1.05f + .055f * beat : pin.here ? .93f : pin.available ? .89f : .79f;
                if (focus && pending != null)
                {
                    float press = Mathf.Clamp01(entryTime / (TravelTime * .18f));
                    zoom *= 1 - .105f * Mathf.Sin(press * Mathf.PI);
                }
                float shown = ShowRow(p);
                zoom *= 1 - .12f * (1 - shown);
                float scale = pin.available ? .94f : pin.here ? .93f : .82f;
                pin.rect.localScale = Vector3.one * (scale * pinScale);   // [한승범 2026-12-18] 변경: 전 "Vector3.one * scale" → 칸이 좁으면 크기도 줄임
                pin.badge.rectTransform.sizeDelta = Vector2.one * (104 * zoom / scale);
                pin.label.fontSizeMax = pin.available ? Mathf.Clamp(20f / (scale * pinScale), 22f, 25f) : 20f;
                pin.label.color = focus ? new Color32(62, 34, 16, 255) :
                    pin.here ? new Color32(172, 255, 238, 255) : new Color32(255, 239, 208, 255);
                shown *= Edge(p.y);
                // 출구에 닿은 명패가 테두리에 잘리기 전에 감쇠
                float caption = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(73, 113, p.y + rectTransform.rect.height * .5f));
                pin.label.alpha = caption;
                // 선택한 이름표는 길과 같은 메시로 그리고 기존 터치 영역은 유지한다.
                pin.strip.color = new Color(1, 1, 1, focus ? 0 : caption);
                if(travellerCompass && pin.here)StyleCurrent(pin,p,caption);
                pin.group.alpha = shown * (pin.here || pin.available ? 1 : pin.node.Visited ? .9f : .8f);
                pin.group.blocksRaycasts = shown > .5f && pin.available;
            }
            if(travellerCompass)StyleOrigin();
            origin.rectTransform.anchoredPosition = new Vector2(0, Row(0));
            startGroup.alpha = Edge(Row(0)) * ShowRow(origin.rectTransform.anchoredPosition, 88);
            seal.enabled = selected != null;
            if (selected != null)
            {
                var point = Point(selected);
                var parent = vista.rectTransform;
                vista.CenterOn(parent.InverseTransformPoint(rectTransform.TransformPoint(point)));
                seal.rectTransform.anchoredPosition = point;
                seal.rectTransform.localScale = Vector3.one;
                seal.color = new Color(1, .87f, .54f, .22f * Edge(point.y) * ShowRow(point));
            }
            SetVerticesDirty();
        }

        float Edge(float y) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, 64, rectTransform.rect.height * .5f - Mathf.Abs(y)));
    }

    public sealed partial class RunSession
    {
        public RunMap routes;

        float travelAfter;

        void PresentMap()
        {
            routes.Present(Page, map, Root.reduceMotion, Endless ? loop : 0);
#if UNITY_EDITOR
            if (enableDeveloperTools) routes.ShowTrial();
#endif
            OfferDiscovery();
        }

        bool MapCommand(string command)
        {
            if (routes.Entering) return true;
#if UNITY_EDITOR
            if (command == "trial") { ShowTrials(); return true; }
#endif
            if (command == "center") { routes.Center(); return true; }
            if (command != "travel") return false;
            if (Time.unscaledTime < travelAfter) return true;
            if (routes.Selected?.Type == NodeType.Arena) ShowInvitation();
            else BeginTravel();
            return true;
        }
    }

    public sealed partial class RunMap
    {
        UiPanel page;
        UiWidget Widget(string key) => page.Find(key);
        void Button(int id, string label, string command, bool available)
        {
            var widget = Widget("control_j-btn_" + id);
            widget.texts[0].text = label;
            widget.control.command = command;
            ButtonFinish.SetAvailable(widget.control.button, available);
        }
        void SetLabels(string key, params string[] values)
        {
            var labels = Widget(key).texts;
            for (int i = 0; i < Math.Min(labels.Length, values.Length); i++) labels[i].text = values[i];
        }
        internal void Present(UiPanel panelView, MapController source, bool still, int loop = 0)
        {
            page = panelView;
            if (!accent.destination)
            {
                var desk = page.GetComponentInChildren<RoadDesk>(true);
                if (desk) desk.Attach(paper, accent);
            }
            int floor = source.Current?.Floor ?? 0;
            foreach (var w in page.widgets)
                if (w.key.StartsWith("control_pin_") || w.key == "room_journey_0")
                    w.anchor.gameObject.SetActive(false);
            paper.transform.SetSiblingIndex(Widget("room_journey_0").anchor.GetSiblingIndex());
            transform.parent.SetAsLastSibling();
            vista.transform.SetAsLastSibling();
            accent.transform.SetAsLastSibling();
            hint.transform.SetAsLastSibling();
            var panel = Widget("panel_vellum_0");
            panel.graphic.enabled = false;
            const float axis = RunMapLayout.Axis;
            const float width = RunMapLayout.InfoWidth;
            // 삽화는 고정하고 문양 아래의 설명과 입장 버튼은 프리팹의 문양 위치를 따라 이동한다.
            float top = accent.destination ? accent.BadgeY + 65 : RunMapLayout.InfoTop;
            UiWidget.Place(panel.anchor, new Rect(axis - width * .5f, top, width, 256));
            for (int i = 0; i < 3; i++)
            {
                var t = panel.texts[i];
                t.enableAutoSizing = false;
                t.fontSize = i == 0 ? 21 : i == 1 ? 50 : 23;
                t.alignment = TextAlignmentOptions.Midline;
                t.color = i == 0 ? new Color32(232, 190, 123, 255) : i == 1 ?
                    new Color32(255, 239, 203, 255) : new Color32(229, 212, 191, 255);
                t.lineSpacing = i == 2 ? 14 : 0;
                t.textWrappingMode = TextWrappingModes.NoWrap;
                float y = i == 0 ? 0 : i == 1 ? 43 : 122;
                float height = i == 0 ? 32 : i == 1 ? 76 : 94;
                UiWidget.Place(t.rectTransform, new Rect(0, y, width, height));
            }
            Widget("control_j-btn_2").anchor.gameObject.SetActive(false);
            var enter = Widget("control_j-btn_3");
            const float buttonWidth = 344, buttonHeight = 82;
            UiWidget.Place(enter.anchor, new Rect(axis - buttonWidth * .5f, top + 236, buttonWidth, buttonHeight));
            UiWidget.Place(enter.control.visual, new Rect(0, 0, buttonWidth, buttonHeight));
            UiWidget.Place(enter.texts[0].rectTransform, new Rect(16, 0, buttonWidth - 32, buttonHeight));
            enter.control.ClickSound = gate.depart;
            Display(source, SelectNode, still);
            string location = floor > 0 ? $"제{floor}층" : "던전 입구";
            string caption = loop > 0 ? $"{loop}회차   ·   {location}" :
                floor > 0 ? $"{location}   /   {map.Data.FloorCount}층" : location;
            SetLabels("panel_j-header_0", caption, "탐험 지도");
        }

#if UNITY_EDITOR
        internal void ShowTrial()
        {
            var trial = Widget("control_j-btn_2");
            var enter = Widget("control_j-btn_3");
            var pos = enter.anchor.anchoredPosition;
            trial.anchor.gameObject.SetActive(true);
            trial.anchor.SetAsLastSibling();
            const float width = 268, height = 56;
            UiWidget.Place(trial.anchor, new Rect(RunMapLayout.Axis - width * .5f, -pos.y + 54, width, height));
            UiWidget.Place(trial.control.visual, new Rect(0, 0, width, height));
            UiWidget.Place(trial.texts[0].rectTransform, new Rect(8, 0, width - 16, height));
            trial.texts[0].fontSize = 23;
            Button(2, "테스트 전투", "trial", true);
            trial.control.label = trial.texts[0];
        }
#endif

        internal static string FinalBossHint()
        {
            var db = DataManager.Instance;
            if (db)
                foreach (var boss in db.GetMonstersByGrade(MonsterGrade.FinalBoss))
                {
                    var row = boss.Data;
                    if (row.specialKey == MonsterSpecialKey.ForceEndTurn && row.specialValue > 0)
                        return $"장비를 {row.specialValue}번 쓸 때마다 턴이 끝납니다.\n연계로 발동한 장비도 하나씩 셉니다.";
                }
            return "행동 횟수를 다 쓰면 턴이 끝납니다.\n연계로 발동한 장비도 하나씩 셉니다.";
        }

        void SelectNode(MapNode node)
        {
            if (accent.destination)
            {
                accent.destination.sprite = node == null ? null : SymbolFor(node);
                accent.destination.enabled = accent.destination.sprite;
            }
            Button(3, node?.Type == NodeType.Arena ? "도전 정보" : "입장", "travel", map.CanSelect(node));
            if (node == null)
            {
                SetLabels("panel_vellum_0", "", "탐험 완료", "");
                return;
            }
            string detail = node.Type switch
            {
                NodeType.Fight => "몬스터를 모두 쓰러뜨리면\n경험치와 보상 상자를 얻습니다.",
                NodeType.Elite => "엘리트가 이끄는 무리와 싸웁니다.\n이기면 재봉실을 더 얻습니다.",
                NodeType.Arena => "경기 사이에는 체력이 회복되지 않습니다.\n보상은 도전을 마칠 때 받습니다.",
                NodeType.Shop => "상인과 물건을 사고팔거나\n가방을 정리할 수 있습니다.",
                NodeType.Rest => "장비에 마력을 부여하고\n쉬면서 체력을 회복할 수 있습니다.",
                NodeType.Random => "어떤 일이 벌어질지는\n이 길에 들어서야 알 수 있습니다.",
                NodeType.MidBoss => "중간 보스를 쓰러뜨리면\n위층으로 가는 길이 열립니다.",
                NodeType.FinalBoss => FinalBossHint(),
                _ => string.Empty
            };
            LayoutLanes();   // [한승범 2026-12-18] 추가
            // [한승범 2026-12-18] 변경: 전 "node.Lane == 0 ? 왼쪽 : node.Lane == 1 ? 가운데 : 오른쪽" (3열 고정) → 가운데 열 기준
            string side = node.Lane < laneCenter - .01f ? "왼쪽 길" : node.Lane > laneCenter + .01f ? "오른쪽 길" : "가운데 길";
            SetLabels("panel_vellum_0", $"제{node.Floor}층   ·   {side}", NameOf(node.Type), detail);
        }

    }
}

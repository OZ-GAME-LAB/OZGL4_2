using System.Collections.Generic;
using UnityEngine;

namespace GameLab.UI
{
    // 통합 씬의 실제 제목, 상태창과 버튼만 이동
    internal sealed class RunHeaders
    {
        sealed class Part
        {
            public readonly RectTransform rect;
            readonly RectTransform name, compass;
            public readonly CanvasGroup group;
            readonly Transform owner;
            readonly Vector2 travel;
            readonly float delay;
            readonly bool book;
            Vector2 home, line, frame, pivot;
            bool hit, interact, lifted;
            int index;

            public Part(UiWidget widget, Vector2 distance, float lag, bool title = false, bool bound = false)
            {
                rect = widget.anchor;
                owner = rect.parent;
                group = rect.GetComponent<CanvasGroup>();
                if (title)
                {
                    name = widget.texts[^1].rectTransform;
                    compass = widget.graphic.rectTransform;
                }
                travel = distance;
                delay = lag;
                book = bound;
            }

            public void Start(Transform screens, bool leaving)
            {
                home = rect.anchoredPosition;
                if (name)
                {
                    line = name.anchoredPosition;
                    frame = compass.anchoredPosition;
                    // 1500×122 머리말 원화의 나침반 축
                    pivot = Rect.NormalizedToPoint(compass.rect, new Vector2(46.5f / 1500, 62.5f / 122));
                }
                hit = group.blocksRaycasts;
                interact = group.interactable;
                // 지도 마스크 안에서는 원래 계층 유지
                lifted = leaving && !owner.gameObject.activeInHierarchy;
                if (lifted)
                {
                    index = rect.GetSiblingIndex();
                    rect.SetParent(screens, false);
                }
                if (leaving) group.interactable = group.blocksRaycasts = false;
            }

            public void Pose(float seconds, bool leaving)
            {
                float t = leaving ? Mathf.Clamp01(seconds / .184f) : Mathf.Clamp01((seconds - delay) / .438f);
                float x = leaving ? t * t : (1 - t) * (1 - t) * (1 - t) * (1 + 3 * t);
                rect.anchoredPosition = home + travel * (x * (leaving ? .76f : 1));
                if (name)
                {
                    float spin = leaving ? -17 * x : -33 * x + 3.4f * Mathf.Sin(Mathf.PI * t) * t;
                    compass.localRotation = Quaternion.Euler(0, 0, spin);
                    compass.anchoredPosition = frame + pivot - (Vector2)(compass.localRotation * pivot);
                    float lag = Mathf.Clamp01((seconds - delay - .05f) / .38f);
                    name.anchoredPosition = line + Vector2.left * (leaving ? 10 * x : 15 * (1 - Mathf.SmoothStep(0, 1, lag)));
                }
                if (!book) group.alpha = Mathf.SmoothStep(0, 1, leaving ? 1 - t : t * 1.37f);
                if (!leaving && hit) group.blocksRaycasts = t > .41f;
            }

            public void Restore()
            {
                if (!rect || !owner) return;
                if (lifted)
                {
                    rect.SetParent(owner, false);
                    rect.SetSiblingIndex(index);
                    lifted = false;
                }
                rect.anchoredPosition = home;
                if (name)
                {
                    name.anchoredPosition = line;
                    compass.localRotation = Quaternion.identity;
                    compass.anchoredPosition = frame;
                }
                if (!book) group.alpha = 1;
                group.blocksRaycasts = hit;
                group.interactable = interact;
            }
        }

        sealed class Bar
        {
            public readonly Part title, status, turn, first, second;
            public readonly bool book;
            static Part Bind(UiWidget w, Vector2 offset, float delay, bool title = false, bool book = false)
                => w != null && w.anchor.GetComponent<CanvasGroup>() ? new Part(w, offset, delay, title, book) : null;

            public Bar(UiPanel page)
            {
                bool battle = page.screenId == "battle";
                book = page.screenId == "codex";
                title = Bind(page.Find(battle ? "hud_place_0" : "panel_j-header_0"), new Vector2(-51, 3), 0, true, book);
                status = Bind(page.Find("panel_j-hud_0"), new Vector2(43, 17), .043f);
                if (battle) turn = Bind(page.Find("hud_turn-stamp_0"), new Vector2(43, 17), .043f);
                if (!battle && status == null) return;
                first = Bind(page.Find(battle ? "control_sound_0" : "control_j-btn_0"), new Vector2(43, 17), .085f);
                second = Bind(page.Find(battle ? "control_pause_0" : "control_j-btn_1"), new Vector2(43, 17), .116f);
            }
        }

        readonly UiShowcase ui;
        readonly UiPanel growth, combat;
        bool Gated => ui.Routes && ui.Routes.gate.Running;
        readonly Dictionary<UiPanel, Bar> bars = new();
        readonly List<Part> incoming = new(4), outgoing = new(4);
        UiPanel current;
        float age, delay, speed;
        bool returningMeters;

        internal RunHeaders(UiShowcase show)
        {
            ui = show;
            foreach (var page in ui.panels)
            {
                if (page.screenId == "expand") growth = page;
                if (page.Find("panel_j-header_0") != null) bars[page] = new Bar(page);
            }
            combat = ui.Run ? ui.Run.battlePanel : System.Array.Find(ui.panels, p => p.screenId == "battle");
            if (combat) bars[combat] = new Bar(combat);
        }

        void Add(Part part, bool leaving)
        {
            if (part == null || !part.rect.gameObject.activeSelf) return;
            part.Start(ui.root.screens, leaving);
            (leaving ? outgoing : incoming).Add(part);
        }

        void Bind(UiPanel page)
        {
            Finish();
            var old = current ? bars.GetValueOrDefault(current) : null;
            var next = page ? bars.GetValueOrDefault(page) : null;
            bool timed = ui.TimedTransition(current ? current.screenId : null, page ? page.screenId : null);
            speed = timed ? ui.root.TransitionRate : 1f;
            current = page;
            if (ui.root.reduceMotion || timed && ui.root.SkipTransition)
            {
                if (ui.Run && ui.Run.meters) ui.Run.meters.Follow(next?.status?.rect, ui.root.screens);
                return;
            }

            bool gate = Gated;
            bool keep = !gate && old?.status != null && next?.status != null;
            if (old != null)
            {
                if (!old.book) Add(old.title, true);
                if (!keep)
                {
                    Add(old.status, true);
                    Add(old.turn, true);
                    Add(old.first, true);
                    Add(old.second, true);
                }
            }
            if (next != null)
            {
                Add(next.title, false);
                if (!keep)
                {
                    Add(next.status, false);
                    Add(next.turn, false);
                    Add(next.first, false);
                    Add(next.second, false);
                }
            }
            // 눈금도 초상화와 같은 좌표, 같은 투명도
            var hud = next?.status ?? old?.status;
            returningMeters = next?.status == null && hud != null;
            if (hud != null && ui.Run && ui.Run.meters) ui.Run.meters.Follow(hud.rect, ui.root.screens);
            age = 0;
            delay = gate ? .463f : page && page.screenId == "forge" ? .225f : next?.book == true ? .586f : outgoing.Count > 0 ? .128f : .093f;
        }

        internal void Advance(float dt)
        {
            var page = ui.currentPanel;
            if (combat && combat.gameObject.activeInHierarchy) page = combat;
            else if (growth && growth.gameObject.activeInHierarchy) page = growth;
            if (current != page) Bind(page);
            if (incoming.Count + outgoing.Count == 0) return;
            age += dt * speed;
            if (ui.root.reduceMotion || age >= delay + .56f && !Gated)
            {
                Finish();
                return;
            }
            if (age >= .184f && !Gated) ReleaseOld();
            else foreach (var part in outgoing) part.Pose(age, true);
            foreach (var part in incoming) part.Pose(age - delay, false);
        }

        void ReleaseOld()
        {
            if (returningMeters && ui.Run && ui.Run.meters) ui.Run.meters.Follow(null, ui.root.screens);
            returningMeters = false;
            for (int i = outgoing.Count - 1; i >= 0; i--) outgoing[i].Restore();
            outgoing.Clear();
        }

        internal void Finish()
        {
            ReleaseOld();
            foreach (var part in incoming) part.Restore();
            incoming.Clear();
        }
    }
}

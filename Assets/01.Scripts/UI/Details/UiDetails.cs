using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine.EventSystems;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI.Details
{
    [DefaultExecutionOrder(410), DisallowMultipleComponent]
    public sealed partial class UiDetails : MonoBehaviour
    {
        UiShowcase showcase;
        [SerializeField]
        Inlay ornament;
        [SerializeField]
        TextMeshProUGUI copy;
        [SerializeField]
        Image image;
        [SerializeField]
        RawImage texture;
        [SerializeField]
        Texture compass;
        [SerializeField]
        Shader sheen;
        [SerializeField]
        Sprite bookIcon;
        [SerializeField]
        TMP_FontAsset serif;
        UiRoot Root => showcase.root;

        RunSession Run => showcase.Run;

        bool Calm => Root.reduceMotion;

        readonly List<Attachment> attached = new();
        readonly List<Material> materials = new();
        readonly List<UnityEngine.Object> temporaryArt = new();
        int screens = -1, dialogs = -1;
        string route;
        sealed class Attachment
        {
            internal Component owner;
            internal Action<bool> update;
            internal Action hide;
            internal bool shown;
            internal void Step()
            {
                bool active = owner.gameObject.activeInHierarchy;
                if (active)
                    update(!shown);
                else if (shown)
                    hide?.Invoke();
                shown = active;
            }
        }

        void Listen(Component owner, Action<bool> tick, Action hide = null)
        {
            attached.Add(new Attachment { owner = owner, update = tick, hide = hide });
        }

        void Start()
        {
            showcase = GetComponentInParent<UiShowcase>();
            if (!showcase || !Root || !Run || !ornament || !copy || !image || !texture || !compass || !sheen || !lockedPrice || !bookIcon || !serif)
            {
                Debug.LogError("UI 세부 연출 프리팹의 연결을 확인하세요.", this);
                enabled = false;
                return;
            }

            var hud = Run.battlePanel.battle;
            RevealPlates(hud);
            HeroEnamel(hud);
            hud.PlateFinish = sheen;
            WhenCreated(() => hud.Readout, body => GuardTransition(hud, body));
            OpenClasp(Run.battlePanel.bag);
            ManaLight(Run.battlePanel.bag.mana);
            SetExample(showcase.inventory);
            TrayHint(showcase.inventory);
            WindBowPath(showcase.inventory);
            WhenCreated(() => Run.CurrentStoryPage, page =>
            {
                Signature(page);
                NumberAnswers(page);
            });
            var menu = Screen<TitleMenu>();
            var links = menu.GetComponent<UiPanel>();
            TitleFocus(links.Find("control_j-btn_0").control, true);
            TitleFocus(links.Find("control_j-btn_1").control, false);
            TitleFocus(links.Find("control_j-btn_2").control, false);
            TitleFocus(links.Find("control_j-btn_3").control, false);
            RecordSeal(menu);
            var film = Screen<OpeningView>().GetComponentInParent<UiPanel>(true);
            Playbill(film, film.Find("control_select_0"), film.Find("room_veil_0").texts[0]);
            WhenCreated(() => Run.routes, Chart);
            ShowLevel(Screen<LevelUpView>());
            ShowExpansion(Screen<GrowthBench>());
            LabelTreasure(showcase.inventory);
            LeftBehind(showcase.inventory);
            EngraveEnding(Screen<EndingStill>().GetComponentInParent<UiPanel>(true));
            LastWords();
            FitRetirement();
            var book = Screen<ItemBrowser>();
            FitRankRules(book);
            SetFacets(book);
            BalanceDue(book);
            Collected(book);
            SearchAgain(book);
            WhenCreated(() => Run.JourneyBar, MeasureVitals);
            WhenCreated(() => Run.ActiveJournal, WritePage);
            WhenCreated(() => Run.TournamentBoard, FitBouts);
            var counter = Screen<MerchantCounter>();
            DressShelf(counter);
            FitLedger(counter);
            Warmth(Screen<RestGauge>());
            Temper(Screen<ForgeStation>());
            WhenCreated(() => Run.ActiveLessonCue, PlanLesson);
        }

        RoadView seenRoad;
        AdventureGate seenGate;
        void LateUpdate()
        {
            if (!showcase || !Root || !Run)
                return; // The view hierarchy may be released before its root.
            if (screens != Root.screens.childCount || dialogs != Root.popupLayer.childCount || route != showcase.Current)
            {
                screens = Root.screens.childCount;
                dialogs = Root.popupLayer.childCount;
                route = showcase.Current;
                if (!seenRoad && Root.screens.GetComponentInChildren<RoadView>(true)is RoadView road)
                {
                    seenRoad = road;
                    DecorateRoad(road);
                }

                if (!seenGate && Root.popupLayer.GetComponentInChildren<AdventureGate>(true)is AdventureGate gate)
                {
                    seenGate = gate;
                    SetLockCaption(gate);
                }

                var options = Screen<GameOptions>();
                if (options && FirstLink(options))
                    LayoutOptions(options);
            }

            for (int i = attached.Count - 1; i >= 0; i--)
            {
                var a = attached[i];
                if (!a.owner)
                {
                    attached.RemoveAt(i);
                    continue;
                }

                a.Step();
            }
        }

        void OnDestroy()
        {
            releaseTitle?.Invoke();
            releaseVital?.Invoke();
            releaseVital = null;
            foreach (var m in materials)
                if (m)
                    Destroy(m);
            foreach (var art in temporaryArt)
                if (art)
                    Destroy(art);
            temporaryArt.Clear();
            materials.Clear();
            attached.Clear();
        }

        // 보석의 면을 따라 짧은 반사광만 이동한다. 한 번에 한 알만, 잔여 마나 안에서 고른다.
        void ManaLight(ManaStrip strip)
        {
            var shine = Accent(strip.transform, "Mana facets", 320, 58, (m, t) =>
            {
                int filled = strip.Value - strip.Reserved;
                if (strip.large.activeSelf || filled <= 0) return;
                float span = filled == 1 ? 2.68f : 1.34f;
                int beat = Mathf.FloorToInt(Time.unscaledTime / span);
                int active = (beat + (filled > 2 ? beat / filled : 0)) % filled;
                // 반사 위치와 빛이 머무는 시간을 조금씩 바꾼다. 여러 알이 한꺼번에 밝아지지 않는다.
                float seed = Mathf.Repeat(beat * .618034f, 1);
                float age = Time.unscaledTime - beat * span - .39f * seed;
                float u = Mathf.Clamp01(age / (.54f + .31f * seed));
                for (int i = 0; i < filled; i++)
                {
                    var stone = strip.pips[i].rectTransform;
                    var at = m.rectTransform.InverseTransformPoint(stone.TransformPoint(stone.rect.center));
                    float r = stone.rect.width * .231f;
                    GemFacet(m, at, r, !Calm && i == active ? u : 1, seed);
                }
            });
            int current = -1, held = -1, max = -1;
            bool still = false;
            Listen(strip, opened =>
            {
                if (!opened && Calm && still && current == strip.Value && held == strip.Reserved && max == strip.Limit) return;
                current = strip.Value;
                held = strip.Reserved;
                max = strip.Limit;
                still = Calm;
                bool active = !strip.large.activeSelf && current > held;
                shine.Show(active);
                if (active) shine.SetVerticesDirty();
            });
        }

        static void GemFacet(Inlay m, Vector2 c, float r, float phase, float seed)
        {
            var deep = new Color32(16, 73, 97, 249);
            var sea = new Color32(23, 136, 161, 248);
            var tide = new Color32(45, 190, 206, 246);
            var mist = new Color32(152, 234, 232, 249);
            var ice = new Color32(228, 255, 251, 255);
            var top = c + At(0, r);
            var bottom = c - At(0, r);
            var left = c - At(r, 0);
            var right = c + At(r, 0);
            var a = c + At(-.09f, .53f) * r;
            var b = c + At(.50f, .06f) * r;
            var f = c + At(-.54f, .04f) * r;
            var g = c + At(.02f, -.48f) * r;
            m.Quad(left, top, a, f, tide, ice, mist, ice);
            m.Quad(top, right, b, a, mist, deep, sea, tide);
            m.Quad(right, bottom, g, b, sea, mist, tide, deep);
            m.Quad(bottom, left, f, g, mist, deep, sea, deep);
            m.Quad(f, a, b, g, sea, tide, tide, mist);
            m.Line(left, top, .92f, mist, ice);
            m.Line(top, right, .8f, ice, sea);
            m.Line(bottom, right, .85f, mist, tide);
            if (phase <= 0 || phase >= 1) return;
            float flash = Rise(phase);
            float light = flash * flash * (.78f + .22f * seed);
            m.Quad(f, a, b, g, Fade(ice, .06f * light), Fade(ice, .49f * light), Fade(ice, .23f * light), Fade(ice, 0));
            var p = seed < .68f
                ? Vector2.Lerp(left, top, .24f + .55f * Ease(phase))
                : Vector2.Lerp(right, top, .36f + .46f * Ease(phase));
            float focus = light * light;
            m.Glow(p.x, p.y, r * .88f, r * .83f, ice, .55f * light);
            float ray = r * (.38f + .65f * light);
            var hot = Fade(Color.white, focus);
            var end = Fade(ice, 0);
            for (int i = -1; i <= 1; i += 2)
            {
                var h = At(ray * i, (.22f - .38f * seed) * ray * i);
                var v = Vector2.Perpendicular(h) * .79f;
                m.Quad(p - v * .127f, p + h, p + v * .127f, p, hot, end, hot, hot);
                m.Quad(p - h * .12f, p + v, p + h * .12f, p, hot, end, hot, hot);
            }
            m.Glow(p.x, p.y, 2.3f, 2.3f, Color.white, light);
        }

        T Screen<T>()
            where T : Component => Root.screens.GetComponentInChildren<T>(true);
        static T Field<T>(Component origin, string path)
            where T : Component
        {
            var t = origin.transform.Find(path);
            if (t && t.TryGetComponent<T>(out var field))
                return field;
            throw new InvalidOperationException(origin.name + " / " + path + "  " + typeof(T).Name);
        }

        static RectTransform R(Component c) => (RectTransform)c.transform;
        static void Set(Component c, bool visible)
        {
            if (c.gameObject.activeSelf != visible)
                c.gameObject.SetActive(visible);
        }

        static void Place(Component c, float x, float y, float w, float h)
        {
            var r = R(c);
            r.anchorMin = r.anchorMax = Vector2.up;
            r.pivot = new Vector2(.5f, .5f);
            r.sizeDelta = new Vector2(w, h);
            r.anchoredPosition = new Vector2(x, -y);
        }

        static void Center(Component c, float x, float y, float w, float h)
        {
            var r = R(c);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f);
            r.sizeDelta = new Vector2(w, h);
            r.anchoredPosition = new Vector2(x, y);
        }

        static void Fit(TMP_Text t, float size, float min = 0)
        {
            t.fontSize = size;
            t.fontSizeMax = size;
            t.fontSizeMin = min > 0 ? min : size;
            t.enableAutoSizing = min > 0;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.alignment = TextAlignmentOptions.Center;
            t.margin = Vector4.zero;
        }

        Inlay Accent(Transform parent, string name, float w, float h, Action<Inlay, float> draw, float x = 0, float y = 0)
        {
            var k = Instantiate(ornament, parent, false);
            k.name = name;
            Center(k, x, y, w, h);
            k.Bind(Root, draw);
            Set(k, true);
            return k;
        }

        TextMeshProUGUI Text(Transform parent, string name, TMP_Text sample, float w, float h, float size, Color color, float x = 0, float y = 0)
        {
            var t = Instantiate(copy, parent, false);
            t.name = name;
            if (sample)
            {
                t.font = sample.font;
                t.fontSharedMaterial = sample.fontSharedMaterial;
                t.fontStyle = sample.fontStyle;
                t.fontWeight = sample.fontWeight;
            }

            t.raycastTarget = false;
            Fit(t, size, Mathf.Max(13, size * .81f));
            t.color = color;
            t.text = "";
            Center(t, x, y, w, h);
            Set(t, true);
            return t;
        }

        Image Icon(Transform parent, string name, Sprite sprite, float w, float h, float x = 0, float y = 0)
        {
            var im = Instantiate(image, parent, false);
            im.name = name;
            im.sprite = sprite;
            im.preserveAspect = true;
            im.raycastTarget = false;
            im.color = Color.white;
            Center(im, x, y, w, h);
            Set(im, true);
            return im;
        }

        RawImage Badge(Transform parent, string name, Texture pixels, float w, float h, float x = 0, float y = 0)
        {
            var im = Instantiate(texture, parent, false);
            im.name = name;
            im.texture = pixels;
            im.uvRect = new Rect(0, 0, 1, 1);
            im.raycastTarget = false;
            im.color = Color.white;
            Center(im, x, y, w, h);
            Set(im, true);
            return im;
        }

        static readonly Color Linen = new Color32(247, 226, 190, 255);
        static readonly Color Quiet = new Color32(209, 187, 153, 255);
        static readonly Color Honey = new Color32(249, 207, 132, 255);
        static readonly Color Clay = new Color32(248, 175, 135, 255);
        readonly struct LabelLayout
        {
            readonly TMP_Text line;
            readonly Vector2 size, at, anchors, pivot, far;
            readonly TextAlignmentOptions alignment;
            readonly float upper, lower, point;
            readonly bool autosize;
            readonly TextWrappingModes wrap;
            readonly Vector4 margin;
            readonly Color color;
            internal LabelLayout(TMP_Text field)
            {
                line = field;
                var rect = field.rectTransform;
                at = rect.anchoredPosition;
                size = rect.sizeDelta;
                anchors = rect.anchorMin;
                far = rect.anchorMax;
                pivot = rect.pivot;
                alignment = field.alignment;
                upper = field.fontSizeMax;
                lower = field.fontSizeMin;
                point = field.fontSize;
                wrap = field.textWrappingMode;
                autosize = field.enableAutoSizing;
                margin = field.margin;
                color = field.color;
            }

            internal void Set(float x, float y, float width, float height, float font, Color ink, TextAlignmentOptions align)
            {
                Fit(line, font, Mathf.Min(font, 18));
                line.alignment = align;
                line.color = ink;
                Place(line, align == TextAlignmentOptions.Left ? x + width * .5f : x, y, width, height);
            }

            internal void Restore(bool keepInk = false)
            {
                var rect = line.rectTransform;
                rect.anchorMin = anchors;
                rect.anchorMax = far;
                rect.pivot = pivot;
                rect.anchoredPosition = at;
                rect.sizeDelta = size;
                line.alignment = alignment;
                line.enableAutoSizing = autosize;
                line.fontSizeMax = upper;
                line.fontSizeMin = lower;
                line.fontSize = point;
                line.textWrappingMode = wrap;
                line.margin = margin;
                if (!keepInk)
                    line.color = color;
            }
        }

        readonly HashSet<Component> linked = new();
        bool FirstLink(Component c) => c && linked.Add(c);
        // Owners instantiate the HUD, modal panels and resource prefabs lazily and reuse them on the next visit.
        void WhenCreated<T>(Func<T> get, Action<T> install)
            where T : Component
        {
            var fitted = new HashSet<T>();
            T last = null;
            Listen(this, _ =>
            {
                var now = get();
                if (!now || now == last)
                    return;
                last = now;
                if (fitted.Count > 8)
                    fitted.RemoveWhere(o => !o);
                if (fitted.Add(now))
                    install(now);
            });
        }

        static readonly Color Moon = new Color32(186, 225, 242, 255);
        static void StretchToParent(Component c, float inset = 0)
        {
            var r = R(c);
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.pivot = new Vector2(.5f, .5f);
            r.sizeDelta = Vector2.one * (-2 * inset);
            r.anchoredPosition = Vector2.zero;
        }

        static void Size(Component c, float w, float h)
        {
            var r = R(c);
            r.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, w);
            r.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, h);
        }

        static void MoveBy(Component c, float dx, float dy) => R(c).anchoredPosition += At(dx, dy);
        static void AlignInside(Component child, Component basis, float dx = 0, float dy = 0)
        {
            var dest = R(child);
            var box = R(basis);
            var mid = (Vector2)dest.parent.InverseTransformPoint(box.TransformPoint(box.rect.center));
            var local = dest.localPosition;
            dest.localPosition = new Vector3(mid.x + dx, mid.y + dy, local.z);
        }

        static void Put(TMP_Text t, string value)
        {
            if (t.text != value)
                t.text = value;
        }

        static bool Focused(Component c) => c && EventSystem.current && EventSystem.current.currentSelectedGameObject == c.gameObject;
        static void EllipticStone(Inlay g, float x, float y, float r, Color fill, float amount = 1)
        {
            // Contiguous faces instead of wide independent line segments. The latter
            // leave a dark spoke between each pair, especially on small light buttons.
            const float fringe = .55f;
            int n = Mathf.Clamp(Mathf.CeilToInt(r * 1.45f), 36, 120);
            var origin = At(x, y);
            var a = origin + Vector2.right * (r - fringe);
            var b = origin + Vector2.right * (r + fringe);
            var body = Fade(fill, amount);
            var zero = Fade(fill, 0);
            for (int i = 1; i <= n; i++)
            {
                float angle = i * (2 * Mathf.PI / n);
                var dir = i == n ? Vector2.right : At(Mathf.Cos(angle), Mathf.Sin(angle));
                var c = origin + dir * (r - fringe);
                var d = origin + dir * (r + fringe);
                g.Quad(origin, c, a, origin, body, body, body, body);
                g.Quad(a, c, d, b, body, body, zero, zero);
                a = c;
                b = d;
            }
        }

        static void Terminal(Inlay g, float x, float y, float extent, float t, Color metal)
        {
            g.Rule(x, y, extent, metal, .78f);
            const float end = 14;
            for (int s = -1; s <= 1; s += 2)
            {
                g.Line(At(x + s * 7, y - 3), At(x + s * extent * .35f, y - 3), .9f, Fade(metal, .55f), Fade(metal, 0));
                g.Glint(x + s * (7 + (extent * .5f - end) * Ease(t)), y, 40, Rise(t), metal);
            }

            g.Bead(x, y, 4, metal);
        }

        // Listen through the existing Button path. No changes to raycast targets or event order.
        HoverLight Watch(Button button)
        {
            if (!button.TryGetComponent<HoverLight>(out var light))
                light = button.gameObject.AddComponent<HoverLight>();
            return light;
        }
    }

    internal sealed class HoverLight : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler, IPointerDownHandler, IPointerUpHandler
    {
        bool pointer, keyboard;
        internal bool PointerInside => pointer;
        internal bool Held { get; private set; }
        internal bool Hot => pointer || keyboard;

        public void OnPointerEnter(PointerEventData data) => pointer = true;
        public void OnPointerExit(PointerEventData data) => pointer = Held = false;
        public void OnPointerDown(PointerEventData data) => Held = data.button == PointerEventData.InputButton.Left;
        public void OnPointerUp(PointerEventData data) => Held = false;
        public void OnSelect(BaseEventData data) => keyboard = data is not PointerEventData;
        public void OnDeselect(BaseEventData data) => keyboard = Held = false;
        void OnDisable() => keyboard = pointer = Held = false;
    }
}

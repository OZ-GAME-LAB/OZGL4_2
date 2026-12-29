using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 휴식처 → 수정의 궤도 → 장비 홈
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ForgeArrival : MaskableGraphic
    {
        public ForgeStation station;
        public CanvasGroup details, cancel, submit;
        public Shader heat;
        public AudioClip strike;
        public Sprite backdrop;
        public AudioClip[] infusions;
        public EnchantmentOrbit orbit;
        public Shader inlay;

        const float Duration = 2.08f;
        const float WaveStart = .925f;
        const float WaveSpan = .905f;
        static readonly int WaveRadius = Shader.PropertyToID("_WaveRadius");
        static readonly int Seconds = Shader.PropertyToID("_Seconds");
        static readonly int Beat = Shader.PropertyToID("_Beat");
        static readonly int Bounds = Shader.PropertyToID("_Bounds");
        static readonly Vector4 Off = new(-1, 1, 1, 1.65f);
        readonly List<Graphic> graphics = new();
        readonly List<(Graphic graphic, Color ink, Vector2 rest, float start)> labels = new();
        readonly List<(TMPro.TMP_Text label, Color ink)> stats = new();
        UiRoot root;
        CanvasGroup camp;
        Image panel, room, face;
        Material plate, etching, basePanel, accent, lit, portrait;
        Vector2 basis, home;
        Vector3 scale;
        Color background;
        float age, clock;
        bool initialized, arriving, infusing;
        TalkingBag Bag => station.bag;
        internal bool Ready => station && details && submit && cancel && orbit && infusions?.Length == 3 && heat && heat.isSupported && inlay && inlay.isSupported;
        public override Texture mainTexture => panel && panel.sprite ? panel.sprite.texture : Texture2D.whiteTexture;

        static Material Pass(Shader shader, int layer)
        {
            var m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            m.SetFloat("_Face", layer);
            return m;
        }

        static AudioClip Resolve(AudioClip clip) => clip ? Resources.Load<AudioClip>("GameLab/Route/" + clip.name) ?? clip : null;

        internal void Prepare(UiShowcase ui)
        {
            root = ui.root;
            room = ui.currentPanel.Find("room_journey_0").graphic;
            room.overrideSprite = backdrop;
            room.color = background = new Color(.83f, .84f, .94f, 1);
            if (!initialized)
            {
                panel = station.ledger.GetComponent<Image>();
                face = station.card.portrait;
                plate = Pass(heat, 0);
                etching = Pass(heat, 1);
                basePanel = Pass(inlay, 0);
                lit = Pass(inlay, 1);
                accent = Pass(inlay, 2);
                accent.SetFloat("_Src", 1);
                accent.SetFloat("_Dst", 1);
                orbit.material = accent;
                strike = Resolve(strike);
                for (int i = 0; i < infusions.Length; i++) infusions[i] = Resolve(infusions[i]);
                initialized = true;
            }
            basePanel.SetVector(Beat, Off);
            panel.material = basePanel;
            orbit.transform.SetAsLastSibling();
            orbit.Rest(root.reduceMotion);
            clock = 0;
        }

        void SavePortrait(Material effect)
        {
            RectTransform icon = face.rectTransform;
            home = icon.anchoredPosition;
            scale = icon.localScale;
            portrait = face.material;
            if (face.sprite)
            {
                var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(face.sprite);
                effect.SetVector(Bounds, new Vector4(uv.x, uv.y, uv.z - uv.x, uv.w - uv.y));
            }
            face.material = effect;
        }

        void RestorePortrait()
        {
            face.material = portrait;
            face.rectTransform.localScale = scale;
            face.rectTransform.anchoredPosition = home;
        }

        TransitionClock timeline;
        VisitStage visit;
        internal void Begin(UiShowcase ui, CanvasGroup previous)
        {
            camp = previous;
            visit = ui.visits;
            timeline = new TransitionClock(root.TransitionRate, Duration,
                (.16f*Duration,.45f*Duration,.30f), (WaveStart,WaveStart+WaveSpan,.54f));
            basis = room.rectTransform.anchoredPosition;
            SavePortrait(etching);
            material = plate;
            // 배경판 → 장비와 문구 → 빛의 궤적
            transform.SetAsLastSibling();
            transform.SetSiblingIndex(station.ledger.GetSiblingIndex());
            orbit.transform.SetAsLastSibling();
            panel.enabled = false;
            camp.transform.SetAsLastSibling();
            root.inputBlocker.gameObject.SetActive(true);
            Bag.DrivenByTransition = true;
            // 가방 이동음과 펼침음은 전용 입장음에 포함
            Bag.Arrive(.224f, null, null);
            labels.Clear();
            station.ledger.GetComponentsInChildren(true, graphics);
            foreach (var g in graphics)
            {
                if (g == face || g == panel || g.transform.IsChildOf(face.transform)) continue;
                labels.Add((g, g.color, g.rectTransform.anchoredPosition, RevealAt(g)));
            }
            graphics.Clear();
            age = clock = 0;
            arriving = true;
            enabled = true;
            ui.inventory.PlayService(strike);
            Advance(0);
        }

        // 빛이 지나간 자리부터 장비 정보와 비교 수치 표시
        float RevealAt(Graphic element)
        {
            var card = station.card;
            if (element == card.category) return 1.29f;
            if (element == card.title) return 1.35f;
            if (element == station.description) return 1.48f;
            if (element == card.current || element == card.before) return 1.36f;
            if (element == card.arrow) return 1.44f;
            if (element == card.next || element == card.after) return 1.52f;
            if (element == card.caption || element == card.note) return 1.6f;
            var at = station.ledger.InverseTransformPoint(element.transform.position);
            return 1.4f + .086f * Mathf.InverseLerp(64, 340, at.x);
        }

        // 원래 좌표는 유지하고 이동량만 1/256px 단위로 맞춰 복귀 오차 누적 방지
        static Vector2 Slide(float pixels) => new(0, Mathf.Round(pixels * 256f) / 256f);

        // UI 정점 색상과 같은 8비트 단위로 페이드, 마지막 프레임은 원래 불투명도
        static float Opacity(float amount) => Mathf.Round(amount * byte.MaxValue) / byte.MaxValue;

        static float Radius(float time)
        {
            float x = Mathf.Clamp01((time - WaveStart) / WaveSpan);
            float progress = Mathf.Lerp(x, x * x * (3 - 2 * x), .25f);
            return Mathf.Lerp(128, 1016, progress);
        }

        static float Ease(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));
        static float Burn(float x) => Mathf.Exp(-x * x);
        void Update() => Advance(Time.unscaledDeltaTime);

        internal void Advance(float dt)
        {
            if (!arriving) return;
            age += timeline.Step(dt);
            if (visit && visit.isActiveAndEnabled) visit.SampleArrival(VisitStage.WalkDuration + age);
            if (age >= Duration || root.SkipTransition || !Bag.isActiveAndEnabled)
            {
                // 화면이 닫히는 중에는 형제 순서를 바꿀 수 없다. 입장이 끝난 경우에만 궤적을 맨 앞으로 보낸다.
                if (orbit.gameObject.activeInHierarchy) orbit.transform.SetAsLastSibling();
                RestoreArrival();
                return;
            }
            if (camp)
            {
                camp.alpha = 1 - Ease(.012f, .18f, age);
                if (camp.alpha <= 0) LeaveCamp();
            }
            float next = age < .29f ? age * .968f : age < .985f ? .28072f + .484f * (age - .29f) / .695f : .76472f + (age - .985f) * .635f;
            if (dt > 0) Bag.Animate(next - clock, false);
            clock = next;
            if (clock > .46f && clock < .99f) Bag.face.Look(Vector2.Lerp(new Vector2(.39f, .61f), new Vector2(.83f, .09f), Ease(.55f, .83f, clock)), .13f);
            float pan = 1 - Ease(.098f, 1.21f, age);
            pan = pan * pan * (1.75f - .75f * pan);
            room.rectTransform.localScale = Vector3.one * (1 + .54f * pan);
            room.rectTransform.anchoredPosition = basis + new Vector2(445, -170) * pan;
            var moon = Color.Lerp(background, new Color(.96f, 1, 1, 1), Burn((age - .392f) * 6));
            room.color = Color.Lerp(new Color(.12f, .135f, .205f, 1), moon, Ease(.135f, .369f, age));
            details.alpha = Ease(.873f, 1.146f, age);
            foreach (var (g, ink, rest, start) in labels)
            {
                float reveal = Ease(start, start + .275f, age);
                var c = ink;
                c.a *= Opacity(reveal);
                g.color = c;
                if (g is TMPro.TMP_Text)
                    g.rectTransform.anchoredPosition = rest - Slide(6 * (1 - reveal));
            }
            cancel.alpha = Ease(1.605f, 1.898f, age);
            submit.alpha = Ease(1.722f, 2.015f, age);
            float radius = Radius(age);
            plate.SetFloat(WaveRadius, radius);
            plate.SetFloat(Seconds, age);
            etching.SetFloat(Seconds, age);
            float lift = 1 - Ease(.902f, 1.424f, age);
            face.rectTransform.localScale = scale * (1 + .13f * lift);
            face.rectTransform.anchoredPosition = home + Slide(lift * 16 - 1.7f * Burn((age - 1.366f) * 13));
            orbit.Arrive(age, pan, radius);
        }

        void LeaveCamp()
        {
            if (!camp) return;
            camp.gameObject.SetActive(false);
            camp.alpha = 1;
            camp = null;
        }

        void RestoreArrival()
        {
            if (!arriving) return;
            arriving = false;
            LeaveCamp();
            room.rectTransform.anchoredPosition = basis;
            room.rectTransform.localScale = Vector3.one;
            room.color = background;
            RestorePortrait();
            foreach (var (g, ink, rest, _) in labels)
            {
                if (!g) continue;
                g.color = ink;
                if (g is TMPro.TMP_Text) g.rectTransform.anchoredPosition = rest;
            }
            labels.Clear();
            panel.enabled = true;
            details.alpha = cancel.alpha = submit.alpha = 1;
            Bag.DrivenByTransition = false;
            Bag.FinishArrival();
            orbit.Rest(root.reduceMotion);
            root.inputBlocker.gameObject.SetActive(false);
            enabled = false;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!arriving) return;
            var bounds = panel.rectTransform.rect;
            Vector2 center = rectTransform.InverseTransformPoint(panel.rectTransform.TransformPoint(bounds.center));
            var top = Vector2.up * (bounds.height * .5f);
            var right = Vector2.right * (bounds.width * .5f);
            mesh.AddVert(center - top - right, Color.white, Vector2.zero);
            mesh.AddVert(center + top - right, Color.white, Vector2.up);
            mesh.AddVert(center + top + right, Color.white, Vector2.one);
            mesh.AddVert(center - top + right, Color.white, Vector2.right);
            mesh.AddTriangle(0, 1, 2);
            mesh.AddTriangle(0, 2, 3);
        }

        internal void Infuse(int level, UiShowcase ui)
        {
            ui.inventory.PlayService(infusions[Mathf.Clamp(level, 1, infusions.Length) - 1]);
            if (root.reduceMotion) return;
            infusing = true;
            SavePortrait(lit);
            var c = station.card;
            stats.Clear();
            foreach (var label in new[] { c.note, c.after, c.current, c.next, c.before, c.arrow })
                stats.Add((label, label.color));
        }

        internal void Illuminate(float t, int level, float peak, float seal)
        {
            if (!infusing) return;
            if (face.material != lit) face.material = lit;
            Vector4 pulse = new(t, level, peak, seal);
            basePanel.SetVector(Beat, pulse);
            lit.SetVector(Beat, pulse);
            float offset = t - seal;
            float fade = Ease(0, .43f, t) * (1 - Ease(.14f, .86f, offset));
            float rise = Ease(.09f, peak - .08f, t) * (1 - Ease(.15f, .79f, offset));
            face.rectTransform.anchoredPosition = home + Slide(8.1f * rise - 2.6f * Burn((t - peak - .13f) * 6.6f));
            face.rectTransform.localScale = scale * (1 + .069f * fade + .048f * Burn((t - peak - .086f) * 6.7f));
            float shade = Ease(0, .58f, t) * (1 - Ease(.14f, .84f, offset));
            room.color = new Color(background.r * (1 - .22f * shade), background.g * (1 - .21f * shade), background.b * (1 - .13f * shade), background.a);
            float dim = Ease(0, .29f, t) * (1 - Ease(.02f, .245f, offset));
            foreach (var (label, tone) in stats)
            {
                var ink = tone;
                ink.a *= Opacity(1 - dim * (label == station.card.note ? 1 : .55f));
                label.color = ink;
            }
            orbit.Show(pulse);
        }

        internal void EndInfusion()
        {
            if (!infusing) return;
            infusing = false;
            basePanel.SetVector(Beat, Off);
            RestorePortrait();
            room.color = background;
            foreach (var (label, tone) in stats) label.color = tone;
            stats.Clear();
            orbit.Rest(root.reduceMotion);
        }

        protected override void OnDisable() { RestoreArrival(); base.OnDisable(); }
        protected override void OnDestroy()
        {
            foreach (var m in new[] { plate, etching, basePanel, accent, lit }) if (m) Destroy(m);
            base.OnDestroy();
        }
    }
}

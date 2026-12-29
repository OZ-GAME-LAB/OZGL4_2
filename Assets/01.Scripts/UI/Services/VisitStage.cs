using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using TMPro;

namespace GameLab.UI
{
    // 세 장소는 한 무대를 공유하고, 휴식처와 마력 부여 사이만 카메라로 이동
    public sealed partial class VisitStage : MonoBehaviour
    {
        public GameObject[] slices;
        public Camera view;
        public Material embers;
        public AudioClip[] beds;
        public AudioClip guidingSpark, recovery, wind, closeShop, closeForge;

        readonly Vector3 focus = new(160, 0, 180);
        readonly Vector3[] origins = { new(-13.5f, 0, 4.01f), new(16.31f, 0, 4.07f), Vector3.zero };
        readonly GameObject[] sites = new GameObject[3];
        readonly AudioSource[] ambience = new AudioSource[3];
        readonly List<Behaviour> paused = new();
        readonly List<Behaviour> backdrop = new();
        UiShowcase ui;
        UiRoot root => ui.root;
        CanvasGroup curtain;
        Light sun;
        Color fogTint, sky;
        FogMode fogMode;
        bool fog, awakeScene, walking, departing;
        bool blockingInput;
        float density, age, departure, pulseTime;
        TransitionClock exitClock;
        internal const float WalkDuration = 2.32f;
        int sampledFrame = -1;
        internal void SampleArrival(float seconds)
        {
            if (root.TransitionRate <= 1) return;
            age = seconds;
            sampledFrame = Time.frameCount;
        }
        int area;
        public bool Busy => walking || departing;
        internal void Pulse() => pulseTime = 0;
        void Build()
        {
            for (int i = 0; i < sites.Length; i++)
            {
                var site = sites[i] = Instantiate(slices[i], focus + origins[i] - Vector3.up * 30, Quaternion.identity, transform);
                foreach (Transform g in site.transform)
                    if (g.name != "Models" && i != 2) g.gameObject.SetActive(false);
                foreach (Transform model in site.transform.Find("Models"))
                {
                    float x = model.position.x - focus.x;
                    if ((x < -7.11f ? 0 : x > 7.74f ? 1 : 2) != i) model.gameObject.SetActive(false);
                }
                site.SetActive(true);
                var stem = ambience[i] = gameObject.AddComponent<AudioSource>();
                stem.playOnAwake = false;
                stem.loop = true;
                var sound = root.Sounds;
                stem.clip = i == 0 && sound && sound.lantern ? sound.lantern :
                    i == 1 && sound && sound.forgeRoom ? sound.forgeRoom : beds[i];
                stem.volume = 0;
            }
            moon = Array.Find(sites[2].GetComponentsInChildren<Light>(true), l => l.type == LightType.Directional);
            SetupEffects();
        }

        void BeginScene()
        {
            if (awakeScene) return;
            sun = RenderSettings.sun;
            sky = RenderSettings.ambientSkyColor;
            fog = RenderSettings.fog;
            fogTint = RenderSettings.fogColor;
            fogMode = RenderSettings.fogMode;
            density = RenderSettings.fogDensity;
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.enabled) { paused.Add(l); l.enabled = false; }
            foreach (var volume in FindObjectsByType<Volume>(FindObjectsSortMode.None))
                if (volume.enabled) { paused.Add(volume); volume.enabled = false; }
            var world = Camera.main;
            if (world && world.enabled && !world.targetTexture) { paused.Add(world); world.enabled = false; }
            awakeScene = true;
            if (!grade) Build();
            gameObject.SetActive(true);
            LightScene();
            foreach (var source in ambience) source.volume = 0;
            foreach (var fire in GetComponentsInChildren<ParticleSystem>())
                if ((fire.transform.position - focus).sqrMagnitude < 380 && !fire.transform.parent.GetComponent<ParticleSystem>())
                {
                    fire.Simulate(2.35f, true, true);
                    fire.Play(true);
                }
        }

        void ClearCurtain()
        {
            foreach (var b in backdrop) if (b) b.enabled = true;
            backdrop.Clear();
            if (curtain) curtain.alpha = 1;
            curtain = null;
        }
        // 지도에 입력 차단을 넘긴 뒤에도 시설 배경은 복귀 연출이 끝날 때까지 남는다.
        void SetInputBlocked(bool blocked)
        {
            if (blockingInput == blocked) return;
            blockingInput = blocked;
            if (ui && root && root.inputBlocker) root.inputBlocker.gameObject.SetActive(blocked);
        }

        void OnDisable()
        {
            if (!awakeScene) return;
            StopAllCoroutines();
            SetInputBlocked(false);
            ClearCurtain();
            awakeScene = walking = departing = false;
            foreach (var source in ambience) if (source) source.Stop();
            foreach (var b in paused) if (b) b.enabled = true;
            paused.Clear();
            RenderSettings.sun = sun;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.fog = fog;
            RenderSettings.fogMode = fogMode;
            RenderSettings.fogColor = fogTint;
            RenderSettings.fogDensity = density;
        }

        internal void Hide()
        {
            if (this) gameObject.SetActive(false);
        }
        internal void Present(UiShowcase owner, string previous, string screen)
        {
            ui = owner;
            ClearCurtain();
            if (departing && screen == "map") return;
            if (screen is not ("shop" or "forge" or "rest")) { Hide(); return; }
            BeginScene();
            foreach (var w in owner.currentPanel.widgets)
                if ((w.key == "background_scene_0" || w.key == "room_journey_0") && w.graphic && w.graphic.enabled)
                {
                    w.graphic.enabled = false;
                    backdrop.Add(w.graphic);
                }
            area = screen == "shop" ? 0 : screen == "forge" ? 1 : 2;
            departure = 0;
            pulseTime = 10;
            bool shopPreview = area == 0 && owner.rehearsal && previous is not ("settings" or "bag" or "shop");
            if (!walking) age = (previous == "map" || shopPreview) && !root.SkipTransition ? 0 : 5;
            // 상점은 덮개와 가방이 독립적으로 등장
            if (area != 0 && age < 3)
            {
                curtain = owner.currentPanel.GetComponent<CanvasGroup>();
                if (curtain) curtain.alpha = 0;
            }
            Compose(age, Time.unscaledTime);
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .07f);
            bool still = root.reduceMotion;
            if (!walking && sampledFrame != Time.frameCount) age += dt;
            if (departing) departure += exitClock.Step(dt);
            pulseTime += dt;
            if (!Busy && curtain)
            {
                float fade = still ? 1 : area == 1 ? Smooth(2.33f, 2.55f, age) : Smooth(.87f, 1.39f, age);
                curtain.alpha = fade;
                if (fade >= 1) curtain = null;
            }
            float level = root.muted ? 0 : root.style.sounds.volume * Mathf.Clamp01(root.volume);
            float change = walking ? Smooth(.13f, 2.3f, age) : 1;
            float tail = departing ? 1 - Smooth(.82f, 1.68f, departure) : 1;
            for (int i = 0; i < ambience.Length; ++i)
            {
                float mix = i == area ? change : walking && i == 2 ? 1 - change : 0;
                var source = ambience[i];
                if (source.clip != beds[i]) mix *= i == 0 ? .47f : .54f;
                if (i == 1) mix *= Mathf.Lerp(.48f, 1f, Smooth(.35f, 1.18f, pulseTime));
                float target = mix * level * tail;
                source.volume = level <= 0 ? 0 : Mathf.MoveTowards(source.volume, target, dt * 1.7f);
                if (source.volume > 0 && !source.isPlaying) source.Play();
                else if (source.volume <= 0 && source.isPlaying) source.Stop();
            }
            Compose(still ? 5 : age, still ? 0 : Time.unscaledTime);
        }

        internal bool ToFont()
        {
            if (!isActiveAndEnabled || area != 2 || root.SkipTransition) return false;
            if (!Busy) StartCoroutine(Travel());
            return true;
        }

        IEnumerator Travel()
        {
            walking = true;
            SetInputBlocked(true);
            root.PlayAccent(guidingSpark, 1);
            var old = ui.currentPanel.GetComponent<CanvasGroup>();
            area = 1;
            var walk = new TransitionClock(root.TransitionRate, WalkDuration,
                (.04f,.46f,.30f), (.42f,1.77f,.46f), (1.93f,WalkDuration,.36f));
            for (age = 0; age < WalkDuration; age += walk.Step(Mathf.Min(.07f, Time.unscaledDeltaTime)))
            {
                if (old) old.alpha = 1 - Smooth(.04f, .46f, age);
                yield return null;
            }
            SetInputBlocked(false);
            ui.Show("forge", true);
            if (old) { old.gameObject.SetActive(false); old.alpha = 1; }
            walking = false;
        }

        internal bool Depart(Action finish, int health = 0, int gain = 0, int maximum = 0)
        {
            if (!isActiveAndEnabled || root.reduceMotion || !ui.Routes || area == 0 && root.SkipTransition) return false;
            if (!Busy) StartCoroutine(Leave(finish, health, gain, maximum));
            return true;
        }
        IEnumerator Leave(Action finish, int health, int gain, int maximum)
        {
            departing = true;
            departure = 0;
            SetInputBlocked(true);
            var page = ui.currentPanel;
            var fade = page.GetComponent<CanvasGroup>();
            var gate = ui.Routes.gate;
            bool shop = area == 0, camp = area == 2;
            var lid = shop ? gate.merchantLid : null;
            var book = area == 1 ? page.GetComponentInChildren<ForgeStation>(true).ledger : null;
            var scale = book ? book.localScale : Vector3.one;
            var rotation = book ? book.localRotation : Quaternion.identity;
            var bag = ui.VisibleBag;
            var slot = bag ? (RectTransform)bag.transform : null;
            var home = slot ? slot.anchoredPosition : Vector2.zero;
            var meter = camp && gain > 0 ? page.GetComponentInChildren<RestGauge>(true) : null;
            var result = meter ? Array.Find(page.GetComponentsInChildren<TMP_Text>(true), x => x.text == (health + gain).ToString()) : null;
            var color = result ? result.color : Color.white;
            float duration = shop ? 1.38f : camp ? 1.46f : .95f;
            exitClock = shop ? new TransitionClock(root.TransitionRate, duration, (.01f,.84f,.38f), (.45f,1.17f,.37f)) : default;
            try
            {
                if (bag) bag.SetFolded(true, true);
                if (lid) { lid.Begin(root, true); lid.Sample(1.448f); }
                if (!camp || gain > 0) root.PlayAccent(shop ? closeShop : camp ? recovery : closeForge, 1);
                while (departure < duration)
                {
                    float t = departure;
                    if (lid) lid.Sample(1.448f - 1.408f * Smooth(.01f, .84f, t) - .46f * Smooth(.79f, 1.6f, t));
                    if (slot)
                    {
                        float d = shop ? Smooth(.3f, 1.17f, t) : Smooth(.2f, .96f, t);
                        slot.anchoredPosition = home + new Vector2(-575 * d, 49 * d + 16 * Wave(d));
                    }
                    if (book)
                    {
                        float d = Smooth(.06f, .94f, t);
                        book.localScale = scale * (1 + .008f * Wave(t / .32f) - .145f * d);
                        book.localRotation = rotation * Quaternion.Euler(3 * d, -5.8f * d, 0);
                    }
                    if (meter)
                    {
                        int healed = Mathf.RoundToInt(gain * Smooth(.14f, .77f, t));
                        meter.Display(health + healed, gain - healed, maximum);
                        if (result) result.color = Color.Lerp(color, new Color(1, .81f, .387f), Wave((t - .3f) / 1.07f));
                    }
                    if (fade) fade.alpha = 1 - Smooth(shop ? .92f : camp ? .96f : .29f, shop ? 1.34f : camp ? 1.42f : .87f, t);
                    yield return null;
                }
            }
            finally
            {
                if (result) result.color = color;
                if (slot) slot.anchoredPosition = home;
                if (book) { book.localScale = scale; book.localRotation = rotation; }
                if (lid && lid.Playing) lid.Finish();
                if (fade) fade.alpha = 1;
                SetInputBlocked(false);
            }
            finish();
            if (ui.active.screen != "map") { departing = false; yield break; }
            root.ResetView();
            root.PlayAccent(wind, 1);
            root.PlayAccent(gate.unroll, .18f);
            gate.Reopen(ui.Routes, root, Hide, shop);
        }
    }
}

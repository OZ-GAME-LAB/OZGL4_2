using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 타이틀과 두 선택 화면의 진입점
    public sealed class TitleMenu : MonoBehaviour
    {
        [SerializeField] AdventureGate choices;
        [SerializeField] MemoryLoom growth;
        [SerializeField] Button upgrade, wardrobe, codex;
        [SerializeField] CanvasGroup menu;
        [SerializeField] RectTransform scenery, compass;
        [SerializeField] Image logo;
        [SerializeField] TitleRelief flight, trace, gleam;
        [SerializeField] CanvasGroup moon, sunset, eye, brass;
        [SerializeField] AudioClip choose;
        [SerializeField] TMP_Text quit, best;
        [SerializeField] UiControl play;
        [SerializeField] GameObject[] behindExit;
        [SerializeField] TMP_Text exitQuestion;

        UiShowcase ui;
        AdventureGate gate;
        float time;
        Vector2 drift;

        void Awake()
        {
            upgrade.onClick.AddListener(Upgrade);
            wardrobe.onClick.AddListener(Dress);
            if(codex)codex.onClick.AddListener(OpenCodex);
            play.ClickSound = choose;
        }

        internal void Present(UiShowcase owner, UiExample data)
        {
            ui = owner;
            bool exit = data.route == "title/exit";
            foreach (var layer in behindExit) layer.SetActive(!exit);
            ShowBest(Dungeon.RunMode.BestLoop, Dungeon.RunMode.BestFloor);
            menu.blocksRaycasts = menu.interactable = !exit;
            wardrobe.interactable = ui.Run;
            if (data.mode != "en" && quit.text=="종료") quit.text="게임 종료";
            foreach (var part in data.layout)
                if (part.key == "logo_wordmark_0" && part.sprite) logo.sprite = part.sprite;
                else if (exit && part.key == "panel_vellum_0" && part.labels.Length > 1)
                    exitQuestion.text = part.labels[1].text;
            time = exit || ui.root.reduceMotion ? 2 : 0;
            drift = Vector2.zero;
            Draw();
        }

        internal void ShowBest(int loop, int floor)
        {
            if (!best) return;
            best.gameObject.SetActive(loop > 0 && floor > 0);
            if (best.gameObject.activeSelf)
                best.text = $"무한 모드 최고 기록     <color=#FFE3AA>{loop}회차  {floor}층</color>";
        }

        void Upgrade()
        {
            if (!ui || ui.root.CapturesGameInput || !menu.interactable) return;
            MemoryLoom.ForTitle(ui, growth).Show();
        }

        void OpenCodex()
        {
            if(!ui || ui.root.CapturesGameInput || !menu.interactable || ui.currentPanel.gameObject!=gameObject)return;
            ui.root.PlayButton();
            ui.Show("codex",true);
        }

        void Dress()
        {
            if (!ui || !ui.Run || ui.root.CapturesGameInput || !menu.interactable) return;
            ui.root.PlayButton();
            ui.Run.EnterDressing();
        }

        internal void Choose(Action story)
        {
            if (!ui || ui.root.CapturesGameInput || !menu.interactable) return;
            if (TryGetComponent<UiEntrance>(out var intro)) intro.Finish();
            if (!gate) gate = Instantiate(choices, ui.root.popupLayer, false);
            gate.Show(ui, story);
        }

        void OnDestroy()
        {
            if (gate && Application.isPlaying) Destroy(gate.gameObject);
        }

        void Update()
        {
            if (!ui || !ui.root || ui.root.HasModal) return;
            if (ui.root.reduceMotion) {
                if (time != 2 || drift != Vector2.zero) { time = 2; drift = Vector2.zero; Draw(); }
                return;
            }
            float dt = Mathf.Min(Time.unscaledDeltaTime, .075f);
            time += dt;
            if (Mouse.current != null) {
                var p = Mouse.current.position.ReadValue();
                var edge = new Vector2(Mathf.Clamp(p.x/Screen.width-.5f,-.5f,.5f),
                                       Mathf.Clamp(p.y/Screen.height-.5f,-.5f,.5f));
                drift = Vector2.Lerp(drift, -edge*5, 1-Mathf.Exp(-dt*4));
            }
            Draw();
        }

        void Draw()
        {
            float t = Mathf.Clamp01(time/1.95f);
            float zoom = 1.006f + .046f * Mathf.Pow(1-t, 3);
            scenery.localScale = Vector3.one*zoom;
            scenery.anchoredPosition = drift + (1-zoom)*new Vector2(211,65);
            float turn = Mathf.Clamp01((time-.07f)/1.24f);
            compass.localRotation = Quaternion.Euler(0,0,70*Mathf.Pow(1-turn,2)*Mathf.Cos(turn*5));
            moon.alpha = .61f + .34f * Mathf.Sin(time*.76f);
            sunset.alpha = .62f + .35f * Mathf.Cos(time*.64f);
            eye.alpha = .52f + .42f * Mathf.Sin(time*1.46f);
            brass.alpha = Mathf.Pow(Mathf.Max(0,Mathf.Cos((time-3)*.87f)),26);
            flight.Tick(time);
            trace.Tick(time);
            gleam.Tick(time);
        }
    }
}

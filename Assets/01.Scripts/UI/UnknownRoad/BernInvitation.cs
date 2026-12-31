using System;
using OZGL4.Monsters;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameLab.UI
{
    [DisallowMultipleComponent]
    public sealed class BernInvitation : MonoBehaviour
    {
        public MonsterFormationSet book;
        public AudioClip bell, accept;
        public RawImage chapel;
        public RectTransform page;
        public CanvasGroup copy, controls;
        public TMP_Text floor, vitality, stakes;
        public Image landmark;
        public Button leave, challenge;
        public Material vigil;
        static readonly int Moment = Shader.PropertyToID("_Moment");
        static readonly int Resolve = Shader.PropertyToID("_Resolve");
        static readonly int Veil = Shader.PropertyToID("_Veil");
        Material lightPass;
        UiRoot root;
        Action<bool> decision;
        float age, clock, resolve, fade;
        bool departing, chosen, sounded, pointerFocus;

        internal bool Ready => book && book.groups is { Length: > 0 } && book.groups[0] != null &&
            chapel && chapel.texture && page && copy && controls && floor && vitality && stakes &&
            landmark && leave && challenge && vigil;

        void Awake()
        {
            leave.onClick.AddListener(() => Choose(false));
            challenge.onClick.AddListener(() => Choose(true));
            ButtonSurface.Pair(leave, challenge, true);
            if (vigil && vigil.shader.isSupported)
            {
                lightPass = new Material(vigil) { hideFlags = HideFlags.HideAndDontSave };
                chapel.material = lightPass;
            }
        }

        internal void Present(UiRoot owner, int level, int hp, int max, bool practice, Sprite symbol, Action<bool> done)
        {
            root = owner;
            decision = done;
            chosen = departing = sounded = false;
            pointerFocus = true;
            age = clock = resolve = fade = 0;
            floor.text = practice ? $"연습   /   제{level}층   /   미지의 길" : $"제{level}층   /   미지의 길";
            landmark.sprite = symbol;
            landmark.enabled = symbol;
            vitality.text = $"<color=#{(hp * 4 <= max ? "FF9386" : "FFF0D1")}>{hp}</color>  /  {max}";
            stakes.text = practice ? "패배하면 연습이 끝납니다." : "패배하면 이번 모험이 끝납니다.";
            controls.interactable = false;
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            Fit();
            Paint();
        }

        void OnEnable() => Canvas.preWillRenderCanvases += Fit;

        // Screens는 화면비가 바뀌어도 1920×1080을 유지한다. 가운데 원화와 버튼은
        // 같은 위치에 두고, 양옆이나 위아래에 남는 공간만 예배당 배경으로 덮는다.
        void Fit()
        {
            if (!chapel || !page) return;
            var size = ((RectTransform)transform).rect.size;
            float scale = Mathf.Min(size.x / 1920, size.y / 1080);
            if (scale < .001f) return;
            var canvas = chapel.canvas;
            var area = canvas && canvas.rootCanvas.renderMode != RenderMode.WorldSpace
                ? Vector2.Max(size, ((RectTransform)canvas.rootCanvas.transform).rect.size)
                : size;
            var back = chapel.rectTransform;
            if (back.sizeDelta != area - size) back.sizeDelta = area - size;
            var zoom = new Vector3(scale, scale, 1);
            if (page.localScale != zoom) page.localScale = zoom;
            float w = area.x / (1920 * scale), h = area.y / (1080 * scale);
            chapel.uvRect = new Rect((1-w)*.5f, (1-h)*.5f, w, h);
        }

        static bool Holding()
        {
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            return Pointer.current?.press.isPressed == true ||
                keys != null && (keys.enterKey.isPressed || keys.numpadEnterKey.isPressed ||
                    keys.spaceKey.isPressed || keys.escapeKey.isPressed) ||
                pad != null && (pad.buttonSouth.isPressed || pad.buttonEast.isPressed);
        }

        void Update()
        {
            if (!root || decision == null || root.CapturesGameInput) return;
            float dt = Mathf.Min(.0667f, Time.unscaledDeltaTime);
            age += dt;
            clock += dt * root.TransitionRate;
            if (!sounded)
            {
                sounded = true;
                root.PlayAccent(bell, .42f);
            }
            if (departing)
            {
                fade = root.SkipTransition ? 1 : Mathf.MoveTowards(fade, 1, dt * root.TransitionRate / (chosen ? .32f : .2f));
                if (fade >= 1)
                {
                    var finish = decision;
                    decision = null;
                    gameObject.SetActive(false);
                    finish(chosen);
                    return;
                }
            }
            else if (!controls.interactable)
            {
                // 지도에서 누른 키를 떼기 전에는 선택을 받지 않는다.
                if (age >= .16f && (root.SkipTransition || clock >= .48f) && !Holding())
                {
                    controls.interactable = true;
                    if (EventSystem.current) EventSystem.current.SetSelectedGameObject(leave.gameObject);
                }
            }
            else if (Keyboard.current?.escapeKey.wasPressedThisFrame == true ||
                     Gamepad.current?.buttonEast.wasPressedThisFrame == true)
            {
                Choose(false);
            }
            bool ready = departing ? chosen : controls.interactable && Focused();
            resolve = Mathf.MoveTowards(resolve, ready ? 1 : 0, dt * (departing ? 8 : 4));
            Paint();
        }

        bool Focused()
        {
            var pointer = Pointer.current;
            var pad = Gamepad.current;
            if (pointer != null && (pointer.delta.ReadValue().sqrMagnitude > .25f || pointer.press.wasPressedThisFrame))
                pointerFocus = true;
            if (Keyboard.current?.anyKey.wasPressedThisFrame == true ||
                pad != null && (pad.dpad.ReadValue().sqrMagnitude > .25f || pad.leftStick.ReadValue().sqrMagnitude > .25f))
                pointerFocus = false;

            var selected = EventSystem.current;
            if (selected && !selected.currentSelectedGameObject)
                selected.SetSelectedGameObject(leave.gameObject);

            if (pointerFocus && pointer != null)
            {
                var p = pointer.position.ReadValue();
                var camera = chapel.canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : chapel.canvas.worldCamera;
                if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)challenge.transform, p, camera)) return true;
                if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)leave.transform, p, camera)) return false;
            }
            return selected && selected.currentSelectedGameObject == challenge.gameObject;
        }

        void Paint()
        {
            float elapsed = root.SkipTransition ? 1 : clock;
            float veil = Mathf.SmoothStep(0, 1, fade);
            copy.alpha = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.05f, .42f, elapsed)) * (1 - veil);
            controls.alpha = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.24f, .48f, elapsed));
            if (!lightPass) return;
            lightPass.SetFloat(Moment, root.reduceMotion ? 1.6f : age);
            lightPass.SetFloat(Resolve, root.reduceMotion ? 0 : resolve);
            lightPass.SetFloat(Veil, Mathf.Lerp(.68f, 0, Mathf.SmoothStep(0, 1, elapsed/.44f)) + veil);
        }

        void Choose(bool fight)
        {
            if (departing || decision == null || !controls.interactable || root.CapturesGameInput) return;
            chosen = fight;
            departing = true;
            controls.interactable = false;
            if (fight) root.PlayAccent(accept, .72f);
            else root.DismissSound();
        }

        void OnDisable()
        {
            Canvas.preWillRenderCanvases -= Fit;
            decision = null;
        }

        void OnDestroy()
        {
            if (lightPass) Destroy(lightPass);
        }
    }
}

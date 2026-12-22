using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

namespace GameLab.UI
{
    // The clips show the default outfit. Only the first-time rewards are live UI.
    internal sealed class BagAwardView : MonoBehaviour
    {
        internal const string Folder = BagLook.Path + "Awards/";
        [SerializeField] internal RectTransform page;
        [SerializeField] internal RawImage picture;
        [SerializeField] internal VideoPlayer player;
        [SerializeField] internal AudioSource sound;
        [SerializeField] internal Button advance;
        [SerializeField] internal TMP_Text prompt;
        [SerializeField] internal CanvasGroup heading;
        [SerializeField] internal CanvasGroup[] medals = new CanvasGroup[3];
        [SerializeField] internal Image[] icons = new Image[3];
        [SerializeField] internal TMP_Text[] names = new TMP_Text[3];

        UiRoot root;
        Sprite[] charms;
        Sprite ring;
        Texture2D still;
        float wait, reveal, lastTime;
        int opened, pressed;
        bool finished, closing, ended;

        internal void Show(UiRoot owner, BagLook look, int[] fresh)
        {
            if (charms == null)
            {
                BagAdornment.LoadCharms(out charms, out ring);
                advance.onClick.AddListener(Advance);
                player.errorReceived += Failed;
                player.loopPointReached += Ended;
            }
            root = owner;
            opened = pressed = Time.frameCount;
            finished = ended = closing = false;
            wait = lastTime = 0;
            reveal = look.Grade switch { 0 => .28f, 1 => .68f, _ => 2.2f };
            var key = Folder + look.id;
            still = Resources.Load<Texture2D>(key + "_still");
            player.clip = root.reduceMotion ? null : Resources.Load<VideoClip>(key);
            sound.outputAudioMixerGroup = root.voice ? root.voice.outputAudioMixerGroup : null;
            sound.volume = root.muted ? 0 : Mathf.Clamp01(root.volume) * (root.style && root.style.sounds ? root.style.sounds.volume : 1);
            picture.texture = null;
            picture.color = Color.black;
            heading.gameObject.SetActive(fresh.Length > 0);
            for (int i = 0; i < medals.Length; i++)
            {
                medals[i].gameObject.SetActive(i < fresh.Length);
                if (i >= fresh.Length) continue;
                int slot = fresh[i];
                icons[i].sprite = charms[slot];
                names[i].text = BagLook.Trinkets[slot];
                ((RectTransform)medals[i].transform).anchoredPosition = new Vector2(446 + (i - (fresh.Length-1)*.5f)*259, -783);
            }
            prompt.text = "건너뛰기";
            Display(-1);
            root.OpenModal(gameObject, advance.gameObject, Advance);
            Fit();
            if (!player.clip) Reveal();
            else { player.SetTargetAudioSource(0,sound); player.Play(); }
        }

        void Fit()
        {
            var size = ((RectTransform)transform).rect.size;
            page.localScale = Vector3.one * Mathf.Min(size.x/1920, size.y/1080);
        }

        void OnRectTransformDimensionsChange()
        {
            if (page && isActiveAndEnabled) Fit();
        }

        void Display(float time)
        {
            heading.alpha = Mathf.InverseLerp(.66f,1.01f,time);
            for (int i=0; i<medals.Length; i++)
            {
                float age = Mathf.Max(0, time-.78f-.155f*i);
                medals[i].alpha = 1-Mathf.Pow(1-Mathf.Clamp01(age/.44f),4);
                icons[i].rectTransform.localEulerAngles = Vector3.forward *
                    ((i==0?-12:12)*Mathf.Sin(age*12)*Mathf.Exp(-2.75f*age));
            }
        }

        void Failed(VideoPlayer sender, string reason)
        {
            ended = true;
            Debug.LogWarning("가방 획득 연출을 정지 화면으로 표시합니다. " + reason, this);
        }

        void Ended(VideoPlayer sender) => ended = true;
        void Reveal()
        {
            finished = true;
            picture.texture = still;
            picture.color = Color.white;
            player.Stop();
            sound.Stop();
            Display(10);
            prompt.text = "확인";
            if (!still) closing = true;
        }

        void Advance()
        {
            if (closing || pressed == Time.frameCount || Time.frameCount <= opened+1 || root.IsBlocked) return;
            pressed = Time.frameCount;
            if (!finished) Reveal();
            else closing = true;
        }

        void Update()
        {
            if (!root || root.IsBlocked || root.NavigationScope && root.NavigationScope != transform) return;
            var keys = Keyboard.current;
            if (closing)
            {
                if (Time.frameCount <= pressed || Pointer.current?.press.isPressed == true ||
                    keys?.enterKey.isPressed == true || keys?.spaceKey.isPressed == true ||
                    keys?.escapeKey.isPressed == true || Gamepad.current?.buttonSouth.isPressed == true) return;
                root.CloseModal();
                return;
            }
            if (keys?.spaceKey.wasPressedThisFrame == true || keys?.escapeKey.wasPressedThisFrame == true ||
                keys?.enterKey.wasPressedThisFrame == true) Advance();
            if (finished) return;
            var elapsed = (float)player.time;
            if (elapsed > lastTime) { wait = 0; lastTime = elapsed; }
            else wait += Time.unscaledDeltaTime;
            if (root.reduceMotion || ended || wait > 3 || (player.isPrepared && elapsed >= player.length-.42))
            {
                Reveal();
                return;
            }
            if (player.texture && player.frame >= 0)
            {
                picture.color = Color.white;
                picture.texture = player.texture;
                Display(elapsed-reveal);
            }
        }

        void OnDisable()
        {
            if (!player) return;
            player.Stop();
            player.clip = null;
            picture.texture = null;
            still = null;
            sound.Stop();
        }

        void OnDestroy()
        {
            if (charms != null) foreach (var charm in charms) if (charm) Destroy(charm);
            if (ring) Destroy(ring);
        }
    }
}

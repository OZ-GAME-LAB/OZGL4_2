using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

namespace GameLab.UI
{
    // The film carries the set and legendary prologue. The folded bag acts on top of the set.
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
        TalkingBag actor;
        CanvasGroup body;
        BagAdornment rig;
        BagAcoustics voice;
        BagLook skin;
        TMP_Text line;
        int phrase;
        float zoom, hem, dialogueMix;
        float SoundLevel => root.muted ? 0 : Mathf.Clamp01(root.volume) *
            (root.style && root.style.sounds ? root.style.sounds.volume : 1);
        bool landed, replied, effectsStarted;
        const float ReplyAt = .94f;
        Sprite[] charms;
        Sprite ring;
        Texture2D still;
        float wait, reveal, lastTime, stepTime, fallbackTime;
        long requestedFrame;
        bool fallback, preparingBern;
        int opened, pressed;
        bool finished, closing, ended;
        internal bool Confirmed { get; private set; }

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
            Confirmed = finished = ended = closing = false;
            wait = lastTime = stepTime = fallbackTime = 0;
            requestedFrame = 0;
            fallback = false;
            reveal = look.id == "bern" ? 5.80f : look.Grade switch { 0 => .28f, 1 => .68f, _ => 2.2f };
            var key = Folder + look.id;
            still = Resources.Load<Texture2D>(key + "_still");
            // Stepping a paused video advances the image but never plays its audio.
            // Use the original effects on this source, or the embedded track for older clips.
            effectsStarted = false;
            sound.clip = root.reduceMotion ? null : Resources.Load<AudioClip>(key + "_sfx");
            player.audioOutputMode = sound.clip ? VideoAudioOutputMode.None : VideoAudioOutputMode.AudioSource;
            player.clip = root.reduceMotion ? null : Resources.Load<VideoClip>(key);
            sound.outputAudioMixerGroup = root.voice ? root.voice.outputAudioMixerGroup : null;
            dialogueMix = 1;
            sound.volume = SoundLevel;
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
            Dress(look);
            if (root.reduceMotion)
            {
                Reveal();
                root.PlayContact(root.Sounds?.awardClasp,.86f);
            }
            else if (!player.clip) Fallback();
            else if (look.id == "bern")
            {
                // Load the prologue before starting its clock. The effects follow the first decoded frame.
                preparingBern = true;
                player.timeUpdateMode = Time.captureDeltaTime > 0 && Time.timeScale > 0
                    ? VideoTimeUpdateMode.GameTime : VideoTimeUpdateMode.UnscaledGameTime;
                player.Prepare();
            }
            else
            {
                if (!sound.clip) player.SetTargetAudioSource(0, sound);
                player.Play();
            }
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
            Debug.LogWarning("가방 획득 배경 영상을 재생할 수 없습니다. " + reason, this);
        }

        void Ended(VideoPlayer sender) => ended = true;
        void Reveal()
        {
            finished = true;
            voice.StopReply();
            actor.face.target=null;
            PlaceBag(1);
            line.maxVisibleCharacters = int.MaxValue;
            picture.texture = still;
            picture.color = Color.white;
            player.Stop();
            sound.Stop();
            Display(10);
            prompt.text = "확인";
            // 정지 그림이 없어도 사용자가 확인할 때까지 유지한다.
        }

        void Advance()
        {
            if (closing || pressed == Time.frameCount || Time.frameCount <= opened+1 || root.IsBlocked) return;
            pressed = Time.frameCount;
            if (!finished) Reveal();
            else closing = true;
        }

        void LateUpdate()
        {
            if (root && sound) sound.volume = SoundLevel * dialogueMix;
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
                Confirmed = true;
                root.CloseModal();
                return;
            }
            if (keys?.spaceKey.wasPressedThisFrame == true || keys?.escapeKey.wasPressedThisFrame == true ||
                keys?.enterKey.wasPressedThisFrame == true) Advance();
            if (finished) return;
            if (root.reduceMotion) { Reveal(); return; }
            float dt = Time.frameCount == opened ? 0 : Mathf.Min(.1f,Time.unscaledDeltaTime);
            if (fallback)
            {
                fallbackTime += dt;
                if (fallbackTime >= 2.95f) Reveal();
                else Present(still, reveal + fallbackTime);
                return;
            }

            if (preparingBern && player.isPrepared && !ended)
            {
                preparingBern = false;
                // Keep the shared player's frame dropping policy so slow displays follow the soundtrack.
                player.Play();
                wait = 0;
                return;
            }

            var elapsed = (float)player.time;
            if (elapsed > lastTime) { wait = 0; lastTime = elapsed; }
            else wait += dt;
            bool decoded = player.texture && player.frame >= 0;
            // Prepared only means the stream is open. Frame zero can still be pending.
            float timeout = skin.id == "bern" ? (decoded ? 1.5f : 3f) : (player.isPrepared ? .65f : 3f);
            if (ended || wait > timeout ||
                (player.isPrepared && player.length > 0 && elapsed >= player.length-.12))
            {
                if (lastTime < reveal + 2.7f) Fallback();
                else Reveal();
                return;
            }
            if (!decoded) return;

            if (sound.clip && !effectsStarted)
            {
                effectsStarted = true;
                if (elapsed < sound.clip.length)
                {
                    sound.time = elapsed;
                    sound.Play();
                }
            }

            // Keep the original frame cadence between audio blocks. At low render rates
            // more than one video frame can be due in a single update.
            if (player.isPaused && player.canStep && player.frameRate > 0)
            {
                float period = 1f / player.frameRate;
                long shown = player.frame;
                if (requestedFrame < shown) requestedFrame = shown;
                stepTime += dt;
                if (sound.clip && sound.isPlaying && !sound.isVirtual)
                {
                    // StepForward queues work. Count requests still being decoded only once.
                    float pending = (requestedFrame - shown) * period;
                    float gap = sound.time - elapsed - pending;
                    if (Mathf.Abs(gap - stepTime) > .06f) stepTime = Mathf.Max(0, gap);
                }
                stepTime = Mathf.Min(stepTime, 5 * period);
                while (stepTime >= period)
                {
                    player.StepForward();
                    requestedFrame++;
                    stepTime -= period;
                }
            }
            else
            {
                stepTime = 0;
                requestedFrame = 0;
            }
            // The prologue includes the unlit armour. At frame 171 the live model takes its place.
            if(skin.id=="bern"&&player.frameRate>0)elapsed=player.frame/(float)player.frameRate;
            Present(player.texture,elapsed);
        }

        void Fallback()
        {
            if (!still) { Reveal(); return; }
            fallback = true;
            fallbackTime = Mathf.Max(0, lastTime - reveal);
            player.Stop();
            sound.Stop();
            Present(still, reveal + fallbackTime);
        }

        void Dress(BagLook look)
        {
            if (!actor)
            {
                var room=Resources.Load<BagRoomArt>(BagLook.Path+"Room").dressing;
                actor=room.CreateAwardBag(page);
                actor.transform.SetSiblingIndex(picture.transform.GetSiblingIndex()+1);
                body=actor.GetComponent<CanvasGroup>();
                if (!body) body=actor.gameObject.AddComponent<CanvasGroup>();
                body.interactable=body.blocksRaycasts=false;
                rig=actor.gameObject.AddComponent<BagAdornment>();
                rig.bag=actor;
                rig.root=root;
                rig.trinket=charms;
                rig.hoop=ring;
                rig.picked=_=>{}; // The fitting copy borrows its charms from this view.
                line=Instantiate(prompt,page,false);
                line.name="Reply";
                line.rectTransform.anchoredPosition=new Vector2(446,-552);
                line.rectTransform.sizeDelta=new Vector2(708,62);
                line.fontSize=31;
                line.color=new Color32(255,235,210,255);
            }

            skin=look;
            (zoom,hem)=BagRoom.AwardFit(look);
            landed=replied=false;
            body.alpha=0;
            actor.Configure(true,new Rect(0,0,290,65),"","","",true);
            actor.action.gameObject.SetActive(false);
            actor.face.ResetPose();
            rig.Mount(look,look.initial);
            if(look.id=="bern")rig.BernAward(0);
            voice=actor.GetComponent<BagAcoustics>();
            phrase=look.id switch { "oak"=>1, "cosmos"=>2, _=>0 };
            var words=look.quips[phrase];
            line.text=look.id is "release" or "survivor" ? words : "“"+words+"”";
            line.maxVisibleCharacters=0;
        }

        void Present(Texture frame, float elapsed)
        {
            picture.color=Color.white;
            picture.texture=frame;
            float t=elapsed-reveal;
            Display(t);
            if(t>=ReplyAt && !replied)
            {
                replied=true;
                actor.face.target=null;
                BagRoom.Reply(rig,phrase);
            }
            // Keep the text in place while the syllables appear.
            float speaking=Mathf.Clamp01((t-ReplyAt+.03f)/.88f);
            line.maxVisibleCharacters=Mathf.CeilToInt(line.text.Length*speaking);
            float duck=Mathf.SmoothStep(0,1,(t-ReplyAt+.2f)/.2f)*Mathf.SmoothStep(1,0,(t-ReplyAt-1.12f)/.38f);
            dialogueMix=1-.58f*duck;
            PlaceBag(t);
        }

        void PlaceBag(float t)
        {
            if(skin.id=="bern"){
                PlaceBern(t);
                return;
            }
            bool legend=skin.Articulated;
            float age=t-(legend ? .04f : skin.Grade==0 ? .30f : .38f);
            float f=finished ? 1 : legend ? Mathf.InverseLerp(-.08f,.18f,t) : Mathf.InverseLerp(-.49f,-.06f,age);
            body.alpha=Mathf.SmoothStep(0,1,f);
            if(f<=0) return;
            if(!landed && age>=0 && !finished)
            {
                landed=true;
                rig.Tug(-1.18f);
                if(!replied && heading.gameObject.activeSelf)actor.face.target=icons[0].rectTransform;
            }

            // Move the whole model only during its arrival. TalkingBag and BagAdornment
            // retain ownership of the leather, gaze, blink, breathing and swinging charms.
            float fall=legend || finished ? 0 : 1-Mathf.Clamp01((age+.49f)/.49f);
            float spring=Mathf.Max(age,0);
            float bounce=finished ? 0 : Mathf.Sin(spring*16)*Mathf.Exp(-5.8f*spring);
            float roll=6*fall+2.3f*bounce;
            float size=zoom*(1-(skin.Grade==1?.17f:0)*fall*fall);
            var model=(RectTransform)actor.transform;
            model.localScale=Vector3.one*size;
            model.localRotation=Quaternion.Euler(0,0,roll);
            var offset=model.localRotation*new Vector3(0,(hem-model.rect.yMax)*size);
            float y=(skin.Grade==0?215:126)*fall+26*Mathf.Abs(bounce);
            model.anchoredPosition=new Vector2(1291+offset.x,-816+y+offset.y);
        }

        void PlaceBern(float elapsed)
        {
            bool live=!finished&&!fallback;
            float clock=elapsed+2.20f;
            body.alpha=live&&clock<2.099f?0:1;
            rig.BernAward(live?Mathf.Max(0,clock):-1);
            if(body.alpha==0)return;

            static float Jump(float phase,float span,float height)
            {
                float u=Mathf.Clamp01(phase/span);
                return 4*height*u*(1-u);
            }
            static float Look(float t,float start,float peak,float end)
            {
                float u=Mathf.InverseLerp(start,peak,t)*(1-Mathf.InverseLerp(peak,end,t));
                return Mathf.SmoothStep(0,1,u);
            }

            float rise=0,tilt=0;
            if(live){
                rise=Jump(clock-2.055f,.64f,96)+Jump(clock-2.695f,.249f,13.2f);
                tilt=.73f*Look(clock,2.063f,2.374f,2.716f)-.44f*Look(clock,2.523f,2.75f,3.2f)
                    -.41f*Look(clock,3.11f,3.48f,3.9f)+.33f*Look(clock,3.79f,4.13f,4.52f)
                    -.94f*Look(clock,4.63f,5.27f,5.95f)+.6f*Look(clock,6.198f,6.654f,7.311f);
                if(!landed&&clock>=2.695f){landed=true;rig.Tug(-1.18f);}
            }
            var model=(RectTransform)actor.transform;
            model.localScale=Vector3.one*zoom;
            model.localRotation=Quaternion.Euler(0,0,-3.49f*tilt);
            Vector3 offset=model.localRotation*new Vector3(0,(hem-model.rect.yMax)*zoom);
            model.anchoredPosition=new Vector2(1291+17*tilt+offset.x,-816+rise+offset.y);
        }

        void OnDisable()
        {
            if (!player) return;
            if (actor) actor.face.target=null;
            if (voice) voice.StopReply();
            player.Stop();
            if (skin?.id == "bern") player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            preparingBern = false;
            player.clip = null;
            picture.texture = null;
            still = null;
            sound.Stop();
            sound.clip = null;
        }

        void OnDestroy()
        {
            if (charms != null) foreach (var charm in charms) if (charm) Destroy(charm);
            if (ring) Destroy(ring);
        }
    }
}

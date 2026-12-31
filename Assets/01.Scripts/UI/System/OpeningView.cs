using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Video;
using TMPro;
namespace GameLab.UI
{
    public sealed class OpeningView : MonoBehaviour, IPointerClickHandler
    {
        public VideoPlayer player;
        public RawImage frame;
        public UiControl close;
        public Button[] chapters;
        public RectTransform list;
        public Button closeList;
        readonly System.Collections.Generic.List<GameObject> hidden=new();
        public TMP_Text message;
        public bool Busy=>frame.gameObject.activeSelf||list.gameObject.activeSelf;
        public event System.Action Finished;
        public static readonly double[] Marks={0,6.6,11.6,16,20.6,25.2,30.8,37.8};
        public string Source{get;set;}
        public bool linked;
        RenderTexture texture;
        double seek;
        VideoClip opening;
        System.Action continuation;
        float stalled, stepTime;
        long lastFrame, requestedFrame;
        bool playing, paused, stepping;
        AudioSource soundtrack;
        const string MixPath="GameLab/Story/OpeningMix";
        void Awake(){
            opening=player.clip;
            player.playOnAwake=false;
            player.frameReady+=FirstFrame;
            player.errorReceived+=Error;
            player.prepareCompleted+=Prepared;
            player.loopPointReached+=Ended;
            close.Clicked+=_=>Ended(player);
            if(closeList)closeList.onClick.AddListener(ToggleList);
            for(int i=0;i<chapters.Length;i++){int ix=i;chapters[i].onClick.AddListener(()=>Play(Marks[ix]));}
        }
        public void ToggleList()
        {
            if(list.gameObject.activeSelf){HideList();return;}
            // Remove the opening logo and actions from the chapter area, including keyboard focus.
            foreach(var widget in GetComponentInParent<UiPanel>().widgets){
                var go=widget.anchor.gameObject;
                if(!go.activeSelf || !widget.control && widget.key!="logo_h1_0")continue;
                hidden.Add(go);
                go.SetActive(false);
            }
            list.SetAsLastSibling();
            list.gameObject.SetActive(true);
        }
        void HideList()
        {
            list.gameObject.SetActive(false);
            foreach(var go in hidden)if(go)go.SetActive(true);
            hidden.Clear();
        }
        public void Play(double at=0, System.Action onFinished=null)
        {
            Stop();
            continuation=onFinished;
            playing=true;
            seek=at;
            frame.transform.SetAsLastSibling();
            close.transform.SetAsLastSibling();
            frame.gameObject.SetActive(true);
            close.label.text=linked || continuation!=null ? "건너뛰기" : "닫기";

            if(!string.IsNullOrWhiteSpace(Source) && continuation==null){
                player.source=VideoSource.Url;
                player.url=Source;
            }else{
                if(!opening){Error(player,"Missing opening clip");return;}
                player.source=VideoSource.VideoClip;
                player.clip=opening;
            }
            texture=RenderTexture.GetTemporary(1920,1080,0,RenderTextureFormat.ARGB32);
            player.targetTexture=texture;
            player.renderMode=VideoRenderMode.RenderTexture;
            player.audioOutputMode=VideoAudioOutputMode.Direct;
            player.sendFrameReadyEvents=true;
            stalled=stepTime=0;
            lastFrame=requestedFrame=-1;
            player.Prepare();
        }

        void Prepared(VideoPlayer v)
        {
            if(!playing)return;
            if(seek>0)v.time=seek;
            if(v.audioTrackCount>0){
                var root=GetComponentInParent<UiRoot>();
                v.SetDirectAudioMute(0,root.muted || Application.isBatchMode);
                v.SetDirectAudioVolume(0,Mathf.Clamp01(root.volume));
            }
            v.Play();
        }

        void FirstFrame(VideoPlayer v,long frameIndex)
        {
            if(!playing)return;
            v.sendFrameReadyEvents=false;
            frame.texture=texture;
            frame.color=Color.white;
        }

        void Update()
        {
            if(!playing || paused)return;
            long shown=player.frame;
            if(shown!=lastFrame){lastFrame=shown;stalled=0;}
            else stalled+=Time.unscaledDeltaTime;
            if(stalled>8f){Error(player,"Opening timed out");return;}
            if(!player.isPrepared || shown<0 || player.clip!=opening || !opening)return;

            // 백그라운드에서 첫 프레임만 디코딩하고 멈추는 경우가 있다.
            // 이때만 원본 믹스를 따로 재생하고 이미 요청한 프레임은 중복해서 넘기지 않는다.
            if(!stepping){
                if(!player.isPaused || !player.canStep || stalled<.12f)return;
                if(!soundtrack){
                    soundtrack=player.gameObject.AddComponent<AudioSource>();
                    soundtrack.playOnAwake=false;
                    soundtrack.clip=Resources.Load<AudioClip>(MixPath);
                }
                if(!soundtrack.clip){Error(player,"Missing opening audio");return;}
                player.SetDirectAudioMute(0,true);
                var root=GetComponentInParent<UiRoot>();
                soundtrack.mute=root.muted || Application.isBatchMode;
                soundtrack.volume=Mathf.Clamp01(root.volume);
                stepTime=(float)player.time;
                soundtrack.time=stepTime;
                soundtrack.Play();
                requestedFrame=shown;
                stepping=true;
            }
            stepTime+=Time.unscaledDeltaTime;
            if(soundtrack.isPlaying && !soundtrack.isVirtual)stepTime=soundtrack.time;
            if(stepTime>=opening.length || shown+1>=(long)opening.frameCount){Ended(player);return;}
            if(!player.isPaused)return;
            long due=(long)(stepTime*opening.frameRate);
            requestedFrame=System.Math.Max(shown,requestedFrame);
            while(requestedFrame<due && requestedFrame<shown+5){
                player.StepForward();
                requestedFrame++;
            }
        }

        void Error(VideoPlayer v,string reason)
        {
            if(!playing)return;
            Debug.LogWarning("Opening: "+reason,this);
            if(continuation!=null){Ended(v);return;}
            paused=true;
            v.sendFrameReadyEvents=false;
            message.text="영상을 재생할 수 없습니다.";
            close.gameObject.SetActive(true);
        }

        public void OnPointerClick(PointerEventData data)
        {
            if(playing && data.button==PointerEventData.InputButton.Left)
                close.gameObject.SetActive(true);
        }

        public void Input(Keyboard k)
        {
            if(k==null)return;
            if(k.escapeKey.wasPressedThisFrame){
                if(list.gameObject.activeSelf)HideList();
                else if(!close.gameObject.activeSelf)close.gameObject.SetActive(true);
                else Ended(player);
                return;
            }
            if(continuation==null && k.spaceKey.wasPressedThisFrame && player.isPrepared){
                paused=!paused;
                if(stepping){
                    if(paused)soundtrack.Pause();else soundtrack.UnPause();
                }else if(paused)player.Pause();else player.Play();
            }
        }

        public void Stop()
        {
            playing=paused=stepping=false;
            if(soundtrack)soundtrack.Stop();
            continuation=null;
            player.sendFrameReadyEvents=false;
            player.Stop();
            player.targetTexture=null;
            frame.texture=null;
            frame.color=Color.black;
            if(texture){RenderTexture.ReleaseTemporary(texture);texture=null;}
            HideList();
            frame.gameObject.SetActive(false);
            close.gameObject.SetActive(false);
            message.text="";
        }

        void Ended(VideoPlayer v)
        {
            if(!playing)return;
            var next=continuation ?? (linked ? Finished : null);
            Stop();
            next?.Invoke();
        }
        void OnDisable()=>Stop();
    }
}

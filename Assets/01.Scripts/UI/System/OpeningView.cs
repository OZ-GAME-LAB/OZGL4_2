using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.Video;
using TMPro;
namespace GameLab.UI
{
    public sealed class OpeningView : MonoBehaviour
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
        public static readonly double[] Marks={0,4,13,20,29,36.5,49,58};
        public string Source{get;set;}
        public bool linked;
        RenderTexture texture;
        double seek;
        int session;
        void Awake(){
            player.playOnAwake=false;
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
        public void Play(double at=0){
            Stop();seek=at;session++;
            frame.transform.SetAsLastSibling();close.transform.SetAsLastSibling();
            frame.gameObject.SetActive(true);close.gameObject.SetActive(true);
            close.label.text=linked?"건너뛰기":"닫기";
            if(string.IsNullOrEmpty(Source)||!System.IO.File.Exists(Source)){
                message.text="오프닝 영상을 선택해 주세요.";return;
            }
            message.text="영상을 불러오는 중입니다.";
            texture=RenderTexture.GetTemporary(1920,1080,0,RenderTextureFormat.ARGB32);
            player.url=Source;player.targetTexture=texture;
            player.source=VideoSource.Url;player.renderMode=VideoRenderMode.RenderTexture;
            player.audioOutputMode=VideoAudioOutputMode.Direct;
            player.Prepare();
        }
        void Prepared(VideoPlayer v){
            if(session==0||!texture)return;
            message.text="";
            v.time=seek;frame.texture=texture;frame.color=Color.white;
            v.SetDirectAudioMute(0,GetComponentInParent<UiRoot>().muted||Application.isBatchMode);
            v.Play();
        }
        void Error(VideoPlayer v,string reason){if(session>0)message.text="영상을 재생할 수 없습니다.";}
        public void Input(Keyboard k){
            if(k==null)return;
            if(k.escapeKey.wasPressedThisFrame){if(list.gameObject.activeSelf)ToggleList();else Ended(player);return;}
            if(k.spaceKey.wasPressedThisFrame&&player.isPrepared){if(player.isPlaying)player.Pause();else player.Play();}
        }
        public void Stop(){
            session=0;player.Stop();player.targetTexture=null;frame.texture=null;frame.color=Color.black;
            if(texture){RenderTexture.ReleaseTemporary(texture);texture=null;}
            HideList();frame.gameObject.SetActive(false);close.gameObject.SetActive(false);message.text="";
        }
        void Ended(VideoPlayer v){Stop();if(linked)Finished?.Invoke();}
        void OnDisable()=>Stop();
    }
}

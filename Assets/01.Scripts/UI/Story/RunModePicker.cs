using System;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        RunModePicker picker;

        void ChooseMode()
        {
            if(!picker)picker=Instantiate(Resources.Load<RunModePicker>("GameLab/Story/ModePicker"),Root.popupLayer,false);
            picker.Show(ui,NewGame);
        }
    }

    public sealed class RunModePicker : MonoBehaviour
    {
        public Button story,endless,back;
        public CanvasGroup rows;
        UiRoot root;
        Action start;
        readonly GameObject[] titleButtons=new GameObject[5];
        int opened;
        float time;

        void Awake()
        {
            story.onClick.AddListener(()=>Select(true));
            back.onClick.AddListener(()=>Select(false));
            endless.interactable=false;
        }

        internal void Show(UiShowcase ui,Action play)
        {
            root=ui.root;
            if(root.HasModal || root.IsBlocked)return;
            var page=ui.currentPanel;
            if(page.TryGetComponent<UiEntrance>(out var intro))intro.Finish();
            for(int i=0;i<titleButtons.Length;i++){
                var target=i==4?ui.Run.DressingButton:page.Find("control_j-btn_"+i).anchor.gameObject;
                if(!target)continue;
                titleButtons[i]=target.activeSelf?target:null;
                target.SetActive(false);
            }
            start=play;
            opened=Time.frameCount;
            time=root.reduceMotion?1:0;
            Apply();
            root.OpenModal(gameObject,story.gameObject);
        }

        void Update()
        {
            if(time>=1)return;
            time=root.reduceMotion?1:Mathf.Clamp01(time+Time.unscaledDeltaTime*5.8f);
            Apply();
        }

        void Apply()
        {
            rows.alpha=1-Mathf.Pow(1-time,3);
            rows.transform.localPosition=new Vector3(0,12*(rows.alpha-1),0);
        }

        void Select(bool begin)
        {
            if(start==null || !root || !root.HasModal || root.IsBlocked || opened==Time.frameCount)return;
            var run=start;
            if(!begin){root.DismissModal();return;}
            root.PlayButton();
            root.CloseModal();
            run();
        }

        void OnDisable()
        {
            start=null;
            for(int i=0;i<titleButtons.Length;i++){
                if(titleButtons[i])titleButtons[i].SetActive(true);
                titleButtons[i]=null;
            }
        }
    }
}

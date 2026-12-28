using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 탭을 이동해도 편집 값은 유지하고, 적용할 때만 표시 설정을 저장한다.
    public sealed partial class GameOptions : MonoBehaviour
    {
        public UiControl[] tabs, switches;
        public GameObject[] pages;
        public UiControl cancel, apply;
        public AdventureRetire retirement;
        public Slider volume;
        public TMP_Text volumeText, ratio;
        // The brass switch still uses the original neutral button surface.
        public Sprite tabOff, enabledSprite, disabledSprite;
        UiShowcase ui;
        bool costs, tips, reduce;
        int active;
        internal bool ReduceOnPage => reduce;
        readonly System.Collections.Generic.HashSet<UiControl> toggled = new();
        internal bool SwitchedOn(UiControl control) => toggled.Contains(control);
        internal bool Changed => costs!=ui.root.ShowManaCosts || tips!=ui.root.BattleItemTips || reduce!=ui.root.reduceMotion;

        void Awake()
        {
            for (int i=0;i<tabs.Length;i++)
            {
                int index=i;
                tabs[i].Clicked+=_=>Tab(index);
            }
            switches[0].Clicked+=_=>{ costs=!costs; Paint(switches[0],costs); };
            switches[1].Clicked+=_=>{ tips=!tips; Paint(switches[1],tips); };
            switches[2].Clicked+=_=>ui.Handle("enable-fx");
            switches[3].Clicked+=_=>ui.Handle("screen");
            switches[4].Clicked+=_=>{ reduce=!reduce; Paint(switches[4],reduce); };
            cancel.Clicked+=_=>ui.Back();
            apply.Clicked+=_=>ui.Handle("apply");
            volume.onValueChanged.AddListener(v=>
            {
                if (!ui || ui.root.CapturesGameInput) return;
                ui.root.volume=Mathf.Round(v)*.01f;
                volumeText.text=Mathf.RoundToInt(v)+"%";
            });
        }

        internal void Bind(UiShowcase owner, bool first, bool fullscreen, string aspect)
        {
            ui=owner;
            foreach(var widget in ui.currentPanel.widgets)
            {
                if (widget.key is "background_scene_0" or "room_journey_0")continue;
                widget.anchor.gameObject.SetActive(false);
            }
            transform.SetAsLastSibling();
            if(first)
            {
                costs=ui.root.ShowManaCosts;
                tips=ui.root.BattleItemTips;
                reduce=ui.root.reduceMotion;
                Tab(ui.active.mode switch { "display"=>2, "keys"=>3, _=>0 });
            }
            Paint(switches[0],costs);
            Paint(switches[1],tips);
            Paint(switches[2],!ui.root.muted);
            Paint(switches[3],fullscreen);
            Paint(switches[4],reduce);
            volume.SetValueWithoutNotify(Mathf.RoundToInt(ui.root.volume*100));
            volumeText.text=Mathf.RoundToInt(volume.value)+"%";
            ratio.text=aspect;
        }

        void Paint(UiControl option, bool enabledNow)
        {
            if (enabledNow) toggled.Add(option);
            else toggled.Remove(option);
            option.label.text=enabledNow?"켜짐":"꺼짐";
            option.frame.sprite=enabledNow?enabledSprite:disabledSprite;
            option.Refresh();
        }

        internal void Tab(int index)
        {
            active=index;
            for (int i=0;i<pages.Length;i++)
            {
                bool selected=i==active;
                pages[i].SetActive(selected);
                tabs[i].selected=selected;
                tabs[i].Refresh();
            }
        }

        internal void ShowReturn(string text) => cancel.label.text=text;
        internal void Commit(bool remember) => ui.root.CommitOptions(costs,tips,reduce,remember);
    }
}

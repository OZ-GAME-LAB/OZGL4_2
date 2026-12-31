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
        [System.Serializable]
        public sealed class SpeedControl
        {
            public UiControl previous, next;
            public TMP_Text value;
            int[] steps;
            int index;
            internal int Percent => steps[index];

            internal void Bind(int[] choices, System.Action changed = null)
            {
                steps=choices;
                previous.Clicked+=_=>Move(-1,changed);
                next.Clicked+=_=>Move(1,changed);
            }

            void Move(int offset, System.Action changed)
            {
                Set(steps[Mathf.Clamp(index+offset,0,steps.Length-1)]);
                changed?.Invoke();
            }

            internal void Set(int percent)
            {
                index=Mathf.Max(0,System.Array.IndexOf(steps,percent));
                value.text=MotionSettings.Label(Percent);
                SetEnabled(previous,index>0);
                SetEnabled(next,index<steps.Length-1);
            }

            void SetEnabled(UiControl control, bool enabled)
            {
                control.button.interactable=enabled;
                // 화살표가 대체 글꼴로 그려져도 같은 밝기를 쓴다.
                string arrow=control==previous ? "‹" : "›";
                control.label.text=enabled ? arrow : "<alpha=#52>"+arrow;
                control.Refresh();
            }
        }

        public SpeedControl transitions, combat;
        public TMP_Text motionHint;
        [SerializeField] UiControl[] itemStyles;
        [SerializeField] TMP_Text styleHint;
        [SerializeField] BattleItemTip sample;
        [SerializeField] ItemData sampleBow;
        ItemTipStyle style;
        [SerializeField] UiControl positionPrevious, positionNext;
        [SerializeField] TMP_Text positionValue, positionHint;
        bool costs, tips, shake, atPointer;

        void Position(bool follow)
        {
            atPointer=follow;
            if (!positionValue || !positionHint) return;
            positionValue.text=follow?"마우스 위치":"고정 위치";
            positionHint.text=follow?"아이템과 몬스터 설명이 마우스를 따라갑니다.":
                "아이템은 가방 오른쪽에, 몬스터 설명은 화면 오른쪽 아래에 뜹니다.";
        }

        int active, preview=-1;
        readonly System.Collections.Generic.HashSet<UiControl> toggled = new();
        internal bool SwitchedOn(UiControl control) => toggled.Contains(control);
        internal bool Changed => atPointer!=ui.root.TooltipAtPointer || style!=ui.root.ItemStyle || costs!=ui.root.ShowManaCosts || tips!=ui.root.BattleItemTips ||
            shake!=ui.root.ScreenShake || transitions.Percent!=ui.root.TransitionPercent || combat.Percent!=ui.root.BattlePercent;

        void Hint() => motionHint.text=transitions.Percent switch
        {
            MotionSettings.Skip => "화면이 바로 바뀝니다. 가방 정리와 전투는 그대로입니다.",
            100 => "기본 속도로 재생합니다. 3.5배 다음은 생략입니다.",
            _ => "화면을 여닫는 속도입니다. 3.5배 다음은 생략입니다."
        };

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
            switches[4].Clicked+=_=>{ shake=!shake; Paint(switches[4],shake); };
            transitions.Bind(MotionSettings.Transitions,Hint);
            combat.Bind(MotionSettings.Combat);
            if (positionPrevious) positionPrevious.Clicked+=_=>Position(!atPointer);
            if (positionNext) positionNext.Clicked+=_=>Position(!atPointer);
            for(int i=0;i<itemStyles.Length;i++)
            {
                var choice=(ItemTipStyle)i;
                itemStyles[i].Clicked+=_=>ChooseStyle(choice);
                itemStyles[i].Pointed+=_=>Preview((int)choice);
            }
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
                Position(ui.root.TooltipAtPointer);
                preview=-1;
                ChooseStyle(ui.root.ItemStyle);
                shake=ui.root.ScreenShake;
                transitions.Set(ui.root.TransitionPercent);
                combat.Set(ui.root.BattlePercent);
                Hint();
                Tab(ui.active.mode switch { "display"=>2, "keys"=>3, _=>0 });
            }
            Paint(switches[0],costs);
            Paint(switches[1],tips);
            Paint(switches[2],!ui.root.muted);
            Paint(switches[3],fullscreen);
            Paint(switches[4],shake);
            volume.SetValueWithoutNotify(Mathf.RoundToInt(ui.root.volume*100));
            volumeText.text=Mathf.RoundToInt(volume.value)+"%";
            ShowResolution(Screen.width, Screen.height, aspect);
        }

        internal void Revert(bool fullscreen, string aspect)
        {
            int tab=active;
            Bind(ui,true,fullscreen,aspect);
            Tab(tab);
        }

        internal void ShowResolution(int width, int height, string aspect=null)
        {
            ratio.text="현재 화면 비율　"+(aspect ?? UiShowcase.Aspect())+"　"+width+" × "+height;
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
            if(index!=0 && preview>=0)Preview(-1);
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
        void ChooseStyle(ItemTipStyle choice)
        {
            style=choice;
            for(int i=0;i<itemStyles.Length;i++)
            {
                var control=itemStyles[i];
                control.selected=(int)style==i;
                control.frame.sprite=control.selected?enabledSprite:tabOff;
                control.Refresh();
            }
            Preview(preview);
        }

        static string StyleName(ItemTipStyle choice)=>choice switch
        {
            ItemTipStyle.A=>"기본형  ·  이름과 설명이 왼쪽에 맞춰집니다.",
            ItemTipStyle.B=>"메달형  ·  아이콘과 이름이 가운데에 놓입니다.",
            ItemTipStyle.D=>"책갈피형  ·  아이콘 옆에 설명이 나옵니다.",
            _=>"계산형  ·  기본값과 추가 효과, 합계를 나란히 보여 줍니다."
        };

        // 미리 보기는 적용하기 전까지 다른 화면의 툴팁에 영향을 주지 않는다.
        void Preview(int index)
        {
            if(index>=0 && (!ui || ui.root.CapturesGameInput))return;
            preview=index;
            styleHint.text=StyleName(index<0?style:(ItemTipStyle)index);
            sample.gameObject.SetActive(index>=0);
            if(index<0)return;
            var bow=new BagItem(0,sampleBow,Vector2Int.zero);
            sample.Inspect(ui.inventory.library.Present(bow,true),bow,(ItemTipStyle)index,bowCells:4);
        }

        void Update()
        {
            if(!ui || !pages[0].activeInHierarchy)return;
            if(!ui.root.CapturesGameInput)
            {
                if(preview>=0 && itemStyles[preview].Highlighted)return;
                for(int i=0;i<itemStyles.Length;i++)
                    if(itemStyles[i].Highlighted){Preview(i);return;}
            }
            if(preview>=0)Preview(-1);
        }

        internal void Commit(bool remember)
        {
            ui.root.ItemStyle=style;
            ui.root.TooltipAtPointer=atPointer;
            ui.root.CommitOptions(costs,tips,shake,transitions.Percent,combat.Percent,remember);
        }
    }
}

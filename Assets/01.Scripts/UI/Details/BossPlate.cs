using TMPro;
using UnityEngine;
using OZGL4.Monsters;

namespace GameLab.UI.Details
{
    // 체력의 아래쪽을 기준으로 예고만 접는다. 입력 판정과 셰이더도 같은 좌표를 읽는다.
    internal sealed class BossPlateRows
    {
        internal readonly BattleMarkStrip Marks;
        readonly UiWidget widget;
        readonly TMP_Text[] lines;
        readonly Material panel;
        static readonly int Readout = Shader.PropertyToID("_Readout"), Tracks = Shader.PropertyToID("_Tracks"),
            Signal = Shader.PropertyToID("_Signal"), Choice = Shader.PropertyToID("_Choice");
        float width, tab, name, track, pad, gauge, clock, symbol, intent, age = 1, focus = 1;
        float reveal = 1, from = 1;
        bool locked, small, chief, orb, selected, shown = true, started;
        internal float HpTop { get; private set; }
        internal float HpBottom => HpTop + track;
        internal bool HasGauge => gauge > 0;
        internal float Header => Mathf.Max(0,tab-2);
        internal float Height => widget.anchor.rect.height;
        internal bool Showing => shown && !orb;
        internal bool Compact => orb;

        internal BossPlateRows(UiWidget item, Material material, BattleMarkStrip template)
        {
            widget = item;
            panel = material;
            lines = item.texts;
            Marks = item.anchor.GetComponentInChildren<BattleMarkStrip>(true);
            if (!Marks) Marks = Object.Instantiate(template,item.anchor,false);
            Marks.gameObject.SetActive(false);
            item.anchor.localScale = Vector3.one;
            item.graphic.rectTransform.localScale = Vector3.one;
            for (int i=0; i<5; i++)
            {
                var t = lines[i];
                t.rectTransform.localScale = Vector3.one;
                t.textWrappingMode = TextWrappingModes.NoWrap;
                t.alignment = TextAlignmentOptions.Midline;
                t.fontStyle = FontStyles.Bold;
                t.margin = Vector4.zero;
                t.raycastTarget = false;
            }
        }

        static void Type(TMP_Text t, float size, float min)
        {
            t.fontSize = t.fontSizeMax = size;
            t.fontSizeMin = min;
            t.enableAutoSizing = min < size;
        }

        internal void Configure(bool boss, BossAlly ally, string label, bool unavailable, bool hideGauge = false)
        {
            locked = unavailable;
            chief = boss;
            small = ally != BossAlly.None;
            orb = ally == BossAlly.Fireball;
            bool echo = ally is BossAlly.BladeEcho or BossAlly.LanceEcho or BossAlly.GreatEcho or BossAlly.StaffEcho;
            width = orb ? 60 : small ? 132 : chief ? 170 : 152;
            tab = orb ? 0 : small ? 14 : 15;
            pad = orb ? 3 : small ? 4 : 5;
            track = small ? 12 : 14;
            gauge = orb || echo || hideGauge ? 0 : small ? 3 : 4;
            intent = orb ? 0 : small ? 17 : 19;
            Type(lines[4], small ? 12 : 13.5f, small ? 9 : 11);
            Type(lines[3], small ? 11.75f : 12.5f, 10);
            Type(lines[1], small ? 12.5f : 13.5f, 10);
            Type(lines[0], small ? 12.5f : 13.5f, 10.25f);
            Type(lines[2], small ? 13.5f : 14.5f, 11);
            lines[3].enabled = !orb;
            lines[3].text = label;
            lines[3].alignment = TextAlignmentOptions.MidlineLeft;
            lines[4].color = new Color32(255,243,221,255);
            name = Mathf.Min(width - 10, Mathf.Ceil(lines[3].GetPreferredValues(label).x) + (chief ? 34 : locked ? 33 : 29));
            float inset = chief ? 24 : locked ? 23 : 19;
            if (!orb) UiWidget.Place(lines[3].rectTransform,new Rect(inset,0,name-inset-4,tab));
            ApplyColor();
        }

        internal void Select(bool next)
        {
            if (selected == next) return;
            selected = next;
            focus = 0;
            ApplyColor();
        }

        void ApplyColor()
        {
            lines[3].color = selected ? new Color32(55,32,20,255) : new Color32(240,217,182,255);
            panel.SetVector(Choice, new Vector4(selected ? 1 : 0, focus, chief ? 1 : 0, locked ? 1 : 0));
        }

        internal void Caption(string timing, string action, string value, bool open)
        {
            // 줄이 접히는 도중에는 기존 예고가 아이콘과 같이 흐려진다.
            if (!open && started && !orb) { Reveal(false); return; }
            lines[1].text = timing;
            lines[0].text = action;
            lines[2].text = value;
            // 시점은 왼쪽 칸 중앙, 아이콘·행동·수치는 오른쪽 칸에 한 덩어리로 맞춘다.
            clock = timing.Length==0 ? 0 : small ? 46 : chief ? 54 : 52;
            if (timing.Length>3)
                clock = Mathf.Max(clock, Mathf.Min(small ? 58 : 64, Mathf.Ceil(lines[1].GetPreferredValues(timing).x)+10));

            float size = small ? 17 : 19;
            float number = value.Length==0 ? 0 : Mathf.Min(width*.37f, Mathf.Ceil(lines[2].GetPreferredValues(value).x)+1);
            float gap = number>0 ? 2 : 0;
            float verb = Mathf.Ceil(lines[0].GetPreferredValues(action).x)+1;
            // 긴 예고는 글자를 줄이기 전에 시점 칸의 여백을 먼저 쓴다.
            float available = width-size-gap-9;
            if (clock>0 && clock+verb+number>available)
            {
                float minClock = timing.Length>3 ? 47 : 36;
                clock = Mathf.Max(minClock,available-verb-number);
            }
            float room = available-clock;
            if (verb+number>room)
            {
                number = Mathf.Ceil(room*number/(verb+number));
                verb = room-number;
            }
            float group = size+1+verb+gap+number;
            float left = (width+clock-group)*.5f;
            symbol = left+size*.5f;

            // 이름표가 덮는 위쪽 2px를 피한다. 줄을 넓히는 데는 HP 위 여백만 쓴다.
            float top = Header+1.5f;
            UiWidget.Place(lines[1].rectTransform,new Rect(4,top,Mathf.Max(0,clock-6),intent));
            UiWidget.Place(lines[0].rectTransform,new Rect(left+size+1,top,verb,intent));
            UiWidget.Place(lines[2].rectTransform,new Rect(left+size+1+verb+gap,top,Mathf.Max(1,number),intent));
            Reveal(open);
        }

        internal void Reveal(bool open)
        {
            if (shown != open)
            {
                shown = open;
                from = reveal;
                age = 0;
            }
            if (!started || orb)
            {
                reveal = shown ? 1 : 0;
                age = 1;
            }
            started = true;
            Layout();
        }

        internal void Effects(int n, bool shortNames, bool numbered=false)
        {
            Marks.Arrange(width,Height,n,shortNames,numbered);
        }

        void Layout()
        {
            var action = reveal*intent;
            float gap = orb ? 4 : small ? 4 : 5;
            HpTop = Header + action + gap;
            float height = HpBottom + gap + (gauge>0 ? gauge+3 : 0);
            widget.anchor.sizeDelta = new Vector2(width,height);
            UiWidget.Place(widget.graphic.rectTransform,new Rect(0,0,width,height));
            UiWidget.Place(lines[4].rectTransform,new Rect(pad,HpTop,width-pad*2,track));
            for (int i=0; i<3; i++)
            {
                var line=lines[i];
                line.enabled=!orb && reveal>.54f && line.text.Length>0;
                line.alpha=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.54f,1,reveal));
                if (!line.enabled) continue;
                // 접히는 동안에도 예고 글자가 아이콘과 같은 중앙선을 따른다.
                var tr=line.rectTransform;
                tr.anchoredPosition=new Vector2(tr.anchoredPosition.x,-(Header+1.5f+action*.5f));
            }
            panel.SetVector(Readout,new Vector4(width,height,tab,name));
            panel.SetVector(Tracks,new Vector4(HpTop,track,pad,gauge));
            panel.SetVector(Signal,new Vector4(clock,symbol,small ? 17 : 19,orb ? 0 : action+2*reveal));
            Marks.Position(height);
        }

        internal void Tick(bool calm)
        {
            float step = Mathf.Min(.05f,Time.unscaledDeltaTime);
            if (age < 1)
            {
                age = calm ? 1 : Mathf.Min(1,age+step/(shown ? .205f : .16f));
                reveal = Mathf.SmoothStep(from,shown ? 1 : 0,age);
                Layout();
            }
            if (focus < 1)
            {
                focus = calm ? 1 : Mathf.Min(1,focus+step/.25f);
                ApplyColor();
            }
        }
    }
}

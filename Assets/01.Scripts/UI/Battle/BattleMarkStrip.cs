using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // BattleMarks의 고정 타일 순서. 예고 그림과 현재 효과가 같은 도상을 사용한다.
    internal enum BattleMark
    {
        Sword, Shield, Staff, Mana, Coin, Burn, Heal, Target,
        Mirror, Dizzy, Stun, Taunt, Broken, Defense, Lock, Seal,
        Heavy, Spear, Charge, Allies, Power, Weak, Bark, Vine,
        Flower, Wing, Burst, Drain, Egg, Orb, Stop, Unknown,
        Next, More, Kill, Heart, Escort, Stone, Thorns
    }

    public sealed class BattleMarkStrip : MonoBehaviour
    {
        [SerializeField] RawImage[] pictures;
        [SerializeField] TMP_Text[] captions;
        internal Texture Atlas => pictures[0].texture;
        internal RectTransform Frame => (RectTransform)transform;
        internal int Visible { get; private set; }
        internal bool Short { get; private set; }
        int focused = -1;
        readonly int[] known = new int[4];
        // 네 칸을 그대로 돌려 쓴다. 칸이 바뀌어도 같은 효과는 이전 위치에서 이어서 움직인다.
        struct Motion
        {
            internal int key;
            internal string label;
            internal float x, from, goal, slide, reveal, hover, flash, span;
            internal bool brief;
        }
        readonly Motion[] state = new Motion[4], previous = new Motion[4];
        readonly Graphic[] hits = new Graphic[4];
        UiRoot root;
        float extent, span, length, ownerWidth, top;
        bool moving, attached;
        bool Calm => !root || root.reduceMotion;
        RectTransform Cell(int i) => (RectTransform)pictures[i].transform.parent;

        void OnEnable()
        {
            root = GetComponentInParent<UiRoot>();
            for (int i=0; i<pictures.Length; i++)
                if (!hits[i]) hits[i] = Cell(i).GetComponent<Graphic>();
        }

        internal static Rect Tile(BattleMark mark)
        {
            int i = (int)mark;
            return new Rect(i % 8 * .125f, (4 - i / 8) * .2f, .125f, .2f);
        }

        internal void Arrange(float width, float height, int count, bool brief, bool numbered=false)
        {
            if (count==0 && !gameObject.activeSelf) { Visible=0; return; }
            if (count>0 && !gameObject.activeSelf) gameObject.SetActive(true);
            for (int i=0; i<state.Length; i++)
            {
                previous[i] = state[i];
                state[i] = default;
                known[i] = 0;
            }
            Short = brief;
            Visible = Mathf.Min(count,brief ? 3 : 4);
            if (focused>=Visible) focused=-1;
            if (Visible>0)
            {
                span = Mathf.Min(brief ? 64 : numbered ? 35 : 25,width/Visible);
                length = span*Visible;
            }
            ownerWidth = width;
            attached = height>0;
            if (!attached || Calm) extent=Visible>0 ? 1 : 0;
            Position(height);
            if (Visible==0) Retire();
        }

        // 칸의 실제 높이로 배치 영역을 서서히 넓혀 그림과 명패가 함께 움직이게 한다.
        internal void Position(float height)
        {
            top=height;
            if (!gameObject.activeSelf) return;
            float depth=23*Mathf.SmoothStep(0,1,extent);
            UiWidget.Place(Frame,new Rect((ownerWidth-length)*.5f,height+1,length,depth));
        }

        internal void Draw(int i, BattleMark mark, string caption)
        {
            int key=known[i]=(int)mark+1;
            float target=(i+.5f)*span-length*.5f;
            var m = new Motion { key=key, x=target, goal=target, slide=1, flash=1 };
            for (int j=0; j<previous.Length; j++)
            {
                if (previous[j].key!=key) continue;
                m=previous[j];
                previous[j]=default;
                if (m.goal!=target) { m.from=m.x; m.goal=target; m.slide=0; }
                if (caption!=m.label && !string.IsNullOrEmpty(caption)) m.flash=0;
                break;
            }
            if (Calm) { m.reveal=m.slide=m.flash=1; m.x=target; }
            else if (m.reveal==0)
            {
                // 방어에서 반사처럼 같은 자리를 바꾸면 두 문양을 겹치지 않는다.
                for (int j=0; j<previous.Length; j++)
                    if (previous[j].reveal>0 && Mathf.Abs(previous[j].x-target)<4)
                        m.reveal=-.65f*previous[j].reveal;
            }
            m.label=caption;
            m.span=span;
            m.brief=Short;
            state[i]=m;
            Paint(i,true);
            if (i==Visible-1) Retire();
        }

        // 누르거나 가리킬 수 있는 칸은 즉시 갱신한다. 사라지는 그림만 빈 칸에서 잠깐 남긴다.
        void Retire()
        {
            int free=Visible;
            if (!Calm)
                for (int j=0; j<previous.Length && free<state.Length; j++)
                {
                    if (previous[j].key==0 || previous[j].reveal<=0) continue;
                    state[free]=previous[j];
                    Paint(free++,false);
                }
            for (int i=free; i<state.Length; i++) Cell(i).gameObject.SetActive(false);
            if (Visible==0 && (Calm || free==0 && extent<=0)) gameObject.SetActive(false);
            else moving=true;
        }

        void Paint(int i, bool active)
        {
            var m=state[i];
            var mark=(BattleMark)(m.key-1);
            var cell=Cell(i);
            cell.gameObject.SetActive(true);
            if (hits[i]) hits[i].raycastTarget=active;
            UiWidget.Place(cell,new Rect((length-m.span)*.5f+m.x,0,m.span,23));
            var icon=pictures[i];
            bool more=mark==BattleMark.More;
            bool stock=(mark==BattleMark.Escort || mark==BattleMark.Thorns) && !m.brief && !string.IsNullOrEmpty(m.label);
            float size=m.brief ? 18 : stock ? 22 : mark<=BattleMark.Burn || mark==BattleMark.Heart ? 24 : 23;
            icon.enabled=!more;
            icon.uvRect=Tile(mark);
            UiWidget.Place(icon.rectTransform,new Rect(m.brief ? -1 : stock ? 0 : (m.span-size)*.5f,(23-size)*.5f,size,size));
            var label=captions[i];
            label.text=m.label ?? "";
            label.enabled=!string.IsNullOrEmpty(m.label);
            if (label.enabled)
            {
                float x=stock ? 20 : more ? 0 : 16;
                UiWidget.Place(label.rectTransform,new Rect(x,.5f,m.span-x,22));
            }
            Show(i);
        }

        internal int At(Vector2 local)
        {
            int hit=-1;
            float nearest=float.MaxValue;
            for (int i=0; i<Visible; i++)
            {
                var cell=Cell(i);
                var d=local-(Vector2)cell.localPosition;
                if (cell.rect.Contains(d) && Mathf.Abs(d.x)<nearest)
                {
                    hit=i;
                    nearest=Mathf.Abs(d.x);
                }
            }
            return hit;
        }

        void Show(int i)
        {
            var m=state[i];
            var icon=pictures[i];
            var caption=captions[i];
            float t=Mathf.SmoothStep(0,1,m.reveal);
            float focus=Mathf.SmoothStep(0,1,m.hover);
            float lift=Calm ? 0 : 2.5f*(1-t);
            float bump=Calm ? 0 : Mathf.Sin(Mathf.Max(0,m.reveal)*Mathf.PI);
            float scale=Calm ? 1 : .79f+.21f*t+.085f*bump+.09f*focus;
            Cell(i).anchoredPosition=new Vector2(length*.5f+m.x,-11.5f+lift);
            icon.rectTransform.localScale=Vector3.one*scale;
            icon.color=new Color(1,1,1,t);
            float flash=Calm ? 0 : Mathf.Sin(m.flash*Mathf.PI);
            caption.rectTransform.localScale=Vector3.one*((icon.enabled ? 1 : scale)+flash*.09f);
            Color ink = m.key==(int)BattleMark.Escort+1 ? new Color32(193,250,141,255) : new Color32(255,227,179,255);
            caption.color=Color.Lerp(ink,Color.white,Mathf.Max(focus,flash));
            caption.alpha=t;
        }

        internal void Highlight(int cell, bool calm)
        {
            if (focused==cell) return;
            focused=cell;
            moving=true;
            if (calm) Tick(true);
        }

        void LateUpdate()
        {
            if (moving) Tick(Calm);
        }

        void Tick(bool calm)
        {
            moving=false;
            float dt=calm ? 1 : Mathf.Min(.05f,Time.unscaledDeltaTime);
            float goal=Visible>0 ? 1 : 0;
            if (attached && extent!=goal)
            {
                extent=Mathf.MoveTowards(extent,goal,dt/(goal>0 ? .17f : .145f));
                Position(top);
                moving=extent!=goal;
            }
            for (int i=0; i<state.Length; i++)
            {
                ref var m=ref state[i];
                if (m.key==0) continue;
                float show=i<Visible ? 1 : 0;
                float to=focused==i ? 1 : 0;
                m.reveal=Mathf.MoveTowards(m.reveal,show,dt/(show>0 ? .17f : .11f));
                if (show==0 && m.reveal<=0)
                {
                    Cell(i).gameObject.SetActive(false);
                    m=default;
                    continue;
                }
                m.hover=Mathf.MoveTowards(m.hover,to,dt/.085f);
                m.flash=Mathf.MoveTowards(m.flash,1,dt/.17f);
                m.slide=Mathf.MoveTowards(m.slide,1,dt/.145f);
                m.x=Mathf.SmoothStep(m.from,m.goal,m.slide);
                Show(i);
                moving|=m.reveal!=show || m.hover!=to || m.slide<1 || m.flash<1;
            }
            if (!moving && Visible==0) gameObject.SetActive(false);
        }

        void OnDisable()
        {
            moving=false;
            focused=-1;
            extent=0;
            for (int i=0; i<known.Length; i++)
            {
                known[i]=0;
                state[i]=previous[i]=default;
            }
        }
    }
}

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 가방 좌표계의 경로와 배지. 발동 순서와 추첨은 전투 예측에서 결정
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BattleRelayView : MaskableGraphic
    {
        enum Part { Pipe, Option, Order, Chance, Border, Bend }

        readonly List<UIVertex> vertices=new();
        readonly List<TMP_Text> labels=new();
        readonly List<float> delays=new();
        Material ink;
        Vector2 origin,cell;
        float pitch,finish;
        bool settled;

        internal static BattleRelayView Attach(BagGrid grid,Material style)
        {
            var view=new GameObject("Relay preview",typeof(RectTransform),typeof(BattleRelayView)).GetComponent<BattleRelayView>();
            var box=view.rectTransform;
            box.SetParent(grid.content,false);
            box.anchorMin=Vector2.zero;
            box.anchorMax=Vector2.one;
            box.offsetMin=box.offsetMax=Vector2.zero;
            view.raycastTarget=view.maskable=false;
            view.ink=new Material(style);
            view.ink.EnableKeyword("BAG_RELAY");
            view.material=view.ink;
            return view;
        }

        internal void Begin(BagGrid grid,Vector2Int offset)
        {
            gameObject.SetActive(true);
            rectTransform.SetAsLastSibling();
            pitch=grid.Pitch;
            cell=grid.CellStep;
            origin=rectTransform.InverseTransformPoint(grid.CellCenter(offset));
            vertices.Clear();
            delays.Clear();
            finish=0;
            settled=false;
        }

        Vector2 At(Vector2Int pos)=>origin+new Vector2(pos.x*cell.x,-pos.y*cell.y);

        // UI 루트의 TEXCOORD1에 크기와 관 방향 전달
        void Quad(Part part,Vector2 center,Vector2 size,float delay,float variant=0,float start=0,Vector2 axis=default)
        {
            if(axis==default)axis=Vector2.right;
            var up=Vector2.Perpendicular(axis);
            var vertex=UIVertex.simpleVert;
            vertex.uv1=new Vector4(size.x,size.y,variant,start);
            void Add(float x,float y)
            {
                vertex.position=center+axis*x+up*y;
                vertex.uv0=new Vector4(x,y,(int)part,delay);
                vertices.Add(vertex);
            }
            var h=size*.5f;
            Add(-h.x,-h.y);Add(-h.x,h.y);Add(h.x,h.y);Add(h.x,-h.y);
            finish=Mathf.Max(finish,delay+.145f);
        }

        // internal void Connect(BagItem from,Vector2Int port,BagItem to,float delay,BagItem previous)
        // 앞 아이템의 exit 칸에서 다음 아이템의 port 칸까지 잇는다. incoming 은 앞 아이템으로 들어온 구간이다.
        internal void Connect(BagItem from,Vector2Int exit,Vector2Int port,BagItem to,float delay,(Vector2Int from,Vector2Int to)? previous)
        {
            // var a=At(from.Position);
            var a=At(exit);
            var b=At(port);
            var direction=(b-a).normalized;
            bool roll=from.Record.Effect==EffectKey.BladeWheel;
            // bool bend=from.Record.Effect==EffectKey.ElbowPipe;
            bool bend=ItemLinks.Bends(from);
            if(bend && previous!=null)
            {
                // var incoming=(a-At(previous.Position)).normalized;
                var incoming=(At(previous.Value.to)-At(previous.Value.from)).normalized;
                float side=Vector2.Dot(Vector2.Perpendicular(incoming),direction);
                Quad(Part.Bend,a,Vector2.one*(.57f*pitch),delay-.043f,side,0,incoming);
            }
            // float end=ItemLinks.IsPipe(to.Record.Effect)?(to.Record.Effect==EffectKey.ElbowPipe?-1:0):1;
            float end=ItemLinks.IsPipe(to.Record.Effect)?(ItemLinks.Bends(to)?-1:0):1;
            var extent=new Vector2((b-a).magnitude+.24f*pitch,.48f*pitch);
            Quad(roll?Part.Option:Part.Pipe,(a+b)*.5f,extent,delay,end,bend?.19f:previous==null||roll?.29f:0,direction);
        }

        // 남은 전류가 마지막 아이템에서 가방 벽까지 이어지는 선
        internal void Drain(ItemLinks.CurrentEnd path,float delay)
        {
            var a=At(path.last);
            var direction=new Vector2(path.step.x,-path.step.y);
            var b=At(path.end)+Vector2.Scale(direction,cell)*.5f;
            Quad(Part.Pipe,(a+b)*.5f,new Vector2((b-a).magnitude,.48f*pitch),delay,0,0,direction);
        }

        // internal void Mark(BagItem item,int ordinal,string caption,float delay,TMP_Text model,bool shared)
        // framed 가 false 이면 이미 테두리가 있는 아이템에 배지만 더한다.
        internal void Mark(BagItem item,int ordinal,string caption,float delay,TMP_Text model,bool shared,bool framed=true)
        {
            bool chance=ordinal==0;
            int count=0;
            var bottom=item.Position;
            var top=item.Position;
            foreach(var c in item.OccupiedCells())
            {
                if(count==0 || c.y>bottom.y || c.y==bottom.y && c.x>bottom.x)bottom=c;
                if(count==0 || c.y<top.y || c.y==top.y && c.x>top.x)top=c;
                count++;
            }
            // if(count==item.Size.x*item.Size.y && !(shared && chance))
            if(framed && count==item.Size.x*item.Size.y && !(shared && chance))
            {
                var end=item.Position+item.Size-Vector2Int.one;
                var bounds=Vector2.Scale(item.Size,cell)+Vector2.one*3;
                Quad(Part.Border,(At(item.Position)+At(end))*.5f,bounds,delay,chance?1:0);
            }
            if(!model)return;
            float px=Mathf.Clamp(pitch*.224f,11.9f,15.8f);
            float height=px*(chance?1.76f:1.92f);
            float width=chance?Mathf.Min(pitch-.8f,(caption.Length<4?2.68f:3.49f)*px):height;
            bool upper=shared && !chance;
            var p=At(upper?top:bottom);
            if(!chance)p.x+=(cell.x-width)*.5f-2;
            p.y+=(upper?1:-1)*((cell.y-height)*.5f-1.8f);
            var size=new Vector2(width,height);
            Quad(chance?Part.Chance:Part.Order,p,size,delay,chance?1:0);
            if(delays.Count==labels.Count)
            {
                var label=Instantiate(model,rectTransform,false);
                label.name="Relay mark";
                label.raycastTarget=false;
                label.enableAutoSizing=false;
                label.alignment=TextAlignmentOptions.Midline;
                label.fontStyle=FontStyles.Bold;
                label.margin=Vector4.zero;
                var rect=label.rectTransform;
                rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one*.5f;
                label.gameObject.SetActive(true);
                labels.Add(label);
            }
            var word=labels[delays.Count];
            word.enabled=true;
            word.rectTransform.localPosition=p;
            word.rectTransform.sizeDelta=size;
            word.fontSizeMax=word.fontSize=chance&&caption.Length>=5 || !chance&&ordinal>=10?px*.84f:px;
            word.color=chance?new Color32(255,222,158,255):new Color32(208,255,246,255);
            word.text=caption;
            delays.Add(delay);
        }

        internal void Show()
        {
            for(int i=delays.Count;i<labels.Count;i++)labels[i].enabled=false;
            SetVerticesDirty();
        }

        internal void Reveal(float age,bool reduced)
        {
            if(settled)return;
            settled=reduced || age>=finish;
            if(settled)age=finish;
            ink.SetVector("_PulseSpec",new Vector4(age,pitch,0,0));
            for(int i=0;i<delays.Count;i++)
                labels[i].alpha=Mathf.SmoothStep(0,1,(age-delays[i]-.024f)/.084f);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            foreach(var vertex in vertices)mesh.AddVert(vertex);
            for(int i=0;i<vertices.Count;i+=4)
            {
                mesh.AddTriangle(i,i+1,i+2);
                mesh.AddTriangle(i,i+2,i+3);
            }
        }

        protected override void OnDestroy()
        {
            if(ink)Destroy(ink);
            base.OnDestroy();
        }
    }
}

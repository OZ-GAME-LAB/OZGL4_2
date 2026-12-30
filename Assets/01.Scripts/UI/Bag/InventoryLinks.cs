using System.Collections.Generic;
using static GameLab.UI.Details.Inlay;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // One non-interactive overlay in the scroll content. The desk owns the link rules.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class InventoryLinks : MaskableGraphic
    {
        public const float Duration = .86f;
        const float EndInset=5.7f;
        readonly List<(Vector2 center, Vector2 dir, bool distant, bool spent)> marks = new();
        readonly List<(Vector2 from,Vector2 to)> threads=new();
        readonly List<(Vector2 center,Vector2 size)> rangeCells=new();
        readonly List<(Vector2 center, Vector2 side, float distance)> ribbon = new();
        readonly List<(Vector2 from, Vector2 to, Vector2 sideA, Vector2 sideB, float start, float end, bool linked)> edges = new();
        readonly Dictionary<Vector2Int, Vector2Int> boundary = new();
        readonly List<Vector2> path = new();
        readonly List<Vector2> rises = new();
        readonly List<(Vector2 center,Vector2 halfSize,float delay,bool opening)> pulses = new();
        float pulseTime;
        const float PulseDuration=.48f;
        public int PulseCount => pulses.Count;
        float progress, scale;
        public int MarkerCount => marks.Count;
        public int RisingCount => Sweeping ? rises.Count : 0;
        public Vector2 FirstContact => marks[0].center;
        public bool Sweeping => marks.Count > 0 && progress < 1;

        internal static InventoryLinks Attach(BagGrid grid,Material style)
        {
            var layer=new GameObject("Battle links",typeof(RectTransform),typeof(InventoryLinks)).GetComponent<InventoryLinks>();
            var box=layer.rectTransform;
            box.SetParent(grid.content,false);
            box.anchorMin=Vector2.zero;
            box.anchorMax=Vector2.one;
            box.offsetMin=box.offsetMax=Vector2.zero;
            layer.material=style;
            layer.raycastTarget=false;
            layer.enabled=false;
            return layer;
        }

        public void Display(BagGrid grid, BagItem focus, bool reduceMotion, bool activated=false)
            => Draw(grid,focus,reduceMotion,activated,null);

        internal void Preview(BagGrid grid,BagItem focus,bool reduceMotion,List<BagItem> spent)
            => Draw(grid,focus,reduceMotion,false,spent);

        void Draw(BagGrid grid,BagItem focus,bool reduceMotion,bool activated,List<BagItem> spent)
        {
            var previous = marks.Count;
            threads.Clear();
            rangeCells.Clear();
            var oldCenter = previous > 0 ? marks[0].center : Vector2.zero;
            marks.Clear();
            edges.Clear();
            rises.Clear();
            if (focus != null)
            {
                var pitch = grid.CellStep;
                scale = Mathf.Min(1, grid.Pitch / BagGrid.MaxPitch);
                BagItemView current = null;
                foreach (var v in grid.Items)
                    if (v.gameObject.activeSelf && v.entry.source == focus) { current = v; break; }
                if (current)
                {
                    // 도달할 수 있는 칸과 이번에 실제로 연계되는 장비를 구분한다.
                    if(focus.Record.category==ItemCategory.Gem && focus.Record.id>=13015)
                        for(int i=0;i<grid.Count;i++){
                            var cell=grid.OpenCell(i);
                            if(ItemLinks.GemRange(focus.Record.id,cell-current.entry.position))
                                rangeCells.Add((rectTransform.InverseTransformPoint(grid.CellCenter(cell)),pitch));
                        }
                    foreach (var v in grid.Items)
                    {
                        if (!v.gameObject.activeSelf || v==current) continue;
                        bool used=spent!=null && spent.Contains(v.entry.source);
                        if (!v.Linked && !used) continue;
                        bool outgoing=focus.Record.category==ItemCategory.Gem || focus.Record.category==ItemCategory.Support;
                        Connect(outgoing?current:v,outgoing?v:current,pitch,spent!=null,used);
                        if (activated && !reduceMotion)
                        {
                            var gear=outgoing?v:current;
                            if(!ItemLinks.Equipment(gear.entry.source))continue;
                            if (gear==current && rises.Count>0) continue;
                            var box=gear.frame.rectTransform;
                            var shape=gear.entry.source.Record;
                            int column=shape.width-1;
                            while(column>0 && !shape.IsOccupied(column,0)) column--;
                            Vector2 point=box.rect.max-new Vector2((shape.width-1-column)*pitch.x+13.2f*scale,15.6f*scale);
                            rises.Add(rectTransform.InverseTransformPoint(box.TransformPoint(point)));
                        }
                    }
                }
            }
            enabled = marks.Count > 0 || pulses.Count > 0 || rangeCells.Count>0;
            if (marks.Count==0 && rangeCells.Count==0) { if(enabled)SetVerticesDirty(); return; }
            rectTransform.SetAsLastSibling();
            // Hover, click and refresh may all report the same connection.
            if (activated || previous != marks.Count || marks.Count>0 && oldCenter != marks[0].center) progress = 0;
            if (reduceMotion || edges.Count==0) progress = 1;
            SetVerticesDirty();
        }

        void Connect(BagItemView gem, BagItemView gear, Vector2 pitch,bool preview,bool used)
        {
            var source = gem.entry.source;
            var target = gear.entry.source;
            var offset = Vector2Int.zero;
            int best = int.MaxValue;
            foreach (var cell in target.OccupiedCells())
            {
                var delta = cell - source.Position;
                if(source.Record.id==13015){
                    if(Mathf.Abs(delta.x)!=1 || Mathf.Abs(delta.y)!=1)continue;
                }else if (delta.x != 0 && delta.y != 0) continue;
                if (source.Record.id is 13016 or 13019 && !ItemLinks.GemRange(source.Record.id,delta))continue;
                if (source.Record.effectKey == "RowBlockBonus" && delta.y != 0 ||
                    source.Record.effectKey == "ColumnAttackBonus" && delta.x != 0) continue;
                // A gem in the crook of an L still gives just one bonus.
                int score = 2 * delta.sqrMagnitude + (delta.y == 0 ? 0 : 1);
                if (score >= best) continue;
                offset = delta;
                best = score;
            }
            if (offset == Vector2Int.zero) return;
            var box = gem.frame.rectTransform;
            var center = (Vector2)rectTransform.InverseTransformPoint(box.TransformPoint(box.rect.center));
            var deltaUI = new Vector2(offset.x, -offset.y);
            var dir = deltaUI.normalized;
            bool far = offset.sqrMagnitude > 1;
            float inset = (offset.x==0?pitch.y:pitch.x) * .5f - (far ? EndInset * scale : 0);
            var start = center + dir * inset;
            var end = far ? center + deltaUI * pitch - dir * inset : start;
            bool first = edges.Count == 0;
            float contactRange=preview ? EndInset*scale+.1f : 0;
            AddMark(start,dir,far,used,contactRange);
            if (far) AddMark(end,-dir,true,used,contactRange);
            if (used) return;
            if(preview && far && (source.Record.id is 13015 or 13016 or 13019 || source.Record.Effect is EffectKey.RowBlockBonus or EffectKey.ColumnAttackBonus))
            {
                float padding=(offset.x==0?pitch.y:pitch.x)*.5f-4;
                threads.Add((center+dir*padding,center+deltaUI*pitch-dir*padding));
            }
            if (first || gem.Linked) Trace(gem, start, pitch);
            if (first || gear.Linked) Trace(gear, end, pitch);
        }

        void AddMark(Vector2 center,Vector2 dir,bool far,bool spent,float range)
        {
            // 같은 칸 경계에 겹친 표시 중 발동 가능, 인접 순으로 우선
            for(int i=0;i<marks.Count;i++)
            {
                var old=marks[i];
                if((old.center-center).sqrMagnitude>range*range)continue;
                bool replace=old.spent!=spent?old.spent:old.distant && !far;
                if(replace)marks[i]=(center,dir,far,spent);
                return;
            }
            marks.Add((center,dir,far,spent));
        }

        // Walk exposed edges clockwise. Internal seams are never part of the path.
        void Trace(BagItemView view, Vector2 contact, Vector2 pitch)
        {
            boundary.Clear();
            path.Clear();
            var item = view.entry.source;
            var record = item.Record;
            var first = Vector2Int.zero;
            for (int y = 0; y < record.height; y++)
            for (int x = 0; x < record.width; x++)
            {
                if (!record.IsOccupied(x, y)) continue;
                var a = new Vector2Int(x, y);
                var b = a + Vector2Int.right;
                var c = b + Vector2Int.up;
                var d = a + Vector2Int.up;
                if (boundary.Count == 0) first = a;
                if (!record.IsOccupied(x, y-1)) boundary[a] = b;
                if (!record.IsOccupied(x+1, y)) boundary[b] = c;
                if (!record.IsOccupied(x, y+1)) boundary[c] = d;
                if (!record.IsOccupied(x-1, y)) boundary[d] = a;
            }
            var box = view.frame.rectTransform;
            var origin = (Vector2)rectTransform.InverseTransformPoint(box.TransformPoint(
                new Vector2(box.rect.xMin - BagGrid.ItemInset, box.rect.yMax + BagGrid.ItemInset)));
            var p = first;
            int nearest = 0;
            float best = float.MaxValue;
            for (int i = 0; i < boundary.Count; i++)
            {
                if (!boundary.TryGetValue(p, out var next)) return;
                var vertex = origin + new Vector2(p.x, -p.y) * pitch;
                var mid = vertex + new Vector2(next.x-p.x, p.y-next.y) * (pitch * .5f);
                float dist = (mid - contact).sqrMagnitude;
                if (dist < best) { best = dist; nearest = i; }
                path.Add(vertex);
                p = next;
                if (p == first) break;
            }
            int n = path.Count;
            if (n < 4 || p != first) return;
            Vector2 Inset(int i)
            {
                Vector2 tangent = (path[(i+1)%n] - path[(i+n-1)%n]) / pitch;
                var normal = new Vector2(Mathf.Sign(tangent.y), -Mathf.Sign(tangent.x));
                if (Mathf.Abs(tangent.y) < .5f) normal.x = 0;
                if (Mathf.Abs(tangent.x) < .5f) normal.y = 0;
                return path[i] + normal * (BagGrid.ItemInset + 1.68f * scale);
            }
            // Round each turn and use the same cross-section on both sides of a seam.
            ribbon.Clear();
            float length = 0, phase = 0;
            void Add(Vector2 center, Vector2 normal)
            {
                if (ribbon.Count > 0) length += Vector2.Distance(ribbon[ribbon.Count-1].center, center);
                ribbon.Add((center, normal * (3.9f * scale), length));
            }
            float radius = 5.76f * scale;
            for (int i = 0; i < n; i++)
            {
                Vector2 vertex = Inset(i);
                Vector2 incoming = (vertex - Inset((i+n-1)%n)).normalized;
                Vector2 outgoing = (Inset((i+1)%n) - vertex).normalized;
                if (incoming == outgoing) Add(vertex, Vector2.Perpendicular(incoming));
                else
                {
                    Vector2 pivot = vertex + (outgoing - incoming) * radius;
                    for (int j = 0; j <= 3; j++)
                    {
                        float t = j / 3f;
                        var point = pivot + Vector2.Lerp(-outgoing, incoming, t).normalized * radius;
                        Add(point, Vector2.Perpendicular(Vector2.Lerp(incoming, outgoing, t).normalized));
                    }
                }
                if (i == nearest)
                {
                    var end = ribbon[ribbon.Count-1].center;
                    phase = length + Vector2.Dot(contact-end, outgoing);
                }
            }
            Add(ribbon[0].center, ribbon[0].side.normalized);
            for (int i = 1; i < ribbon.Count; i++)
            {
                var a = ribbon[i-1];
                var b = ribbon[i];
                edges.Add((a.center, b.center, a.side, b.side,
                    (a.distance-phase)/length, (b.distance-phase)/length, view.Linked));
            }
        }

        public void Pulse(RectTransform tile,Vector2 pitch,float delay,bool opening)
        {
            Vector2 center=rectTransform.InverseTransformPoint(tile.TransformPoint(tile.rect.center));
            pulses.Add((center,pitch*.5f,delay,opening));
            enabled=true;
            rectTransform.SetAsLastSibling();
            SetVerticesDirty();
        }
        public void ClearPulses()
        {
            if(pulses.Count==0)return;
            pulses.Clear();
            pulseTime=0;
            enabled=marks.Count>0 || rangeCells.Count>0;
            if(enabled)SetVerticesDirty();
        }
        void Update() => Advance(Time.unscaledDeltaTime);

        public void Advance(float delta)
        {
            if (delta <= 0 || (!Sweeping && pulses.Count==0)) return;
            if(Sweeping)progress = Mathf.Min(1, progress + delta / Duration);
            if(pulses.Count>0){
                pulseTime+=delta;
                if(pulseTime>=pulses[pulses.Count-1].delay+PulseDuration)ClearPulses();
            }
            SetVerticesDirty();
        }

        internal System.Action<VertexHelper> DrawPath;
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (DrawPath != null) { DrawPath(mesh); return; }
            void Quad(Vector2 a, Vector2 b, Vector2 sideA, Vector2 sideB, float u, float v, float kind,float time=-1)
            {
                if(time<0)time=progress;
                int i = mesh.currentVertCount;
                mesh.AddVert(a-sideA, color, new Vector4(u,-1,time,kind));
                mesh.AddVert(a+sideA, color, new Vector4(u, 1,time,kind));
                mesh.AddVert(b+sideB, color, new Vector4(v, 1,time,kind));
                mesh.AddVert(b-sideB, color, new Vector4(v,-1,time,kind));
                mesh.AddTriangle(i,i+1,i+2);
                mesh.AddTriangle(i,i+2,i+3);
            }
            foreach(var cell in rangeCells){
                Vector2 extent=cell.size*.5f-Vector2.one*5f;
                float leg=Mathf.Min(extent.x,extent.y)*.56f;
                for(int i=0;i<4;i++){
                    var along=i==0?Vector2.up:i==1?Vector2.right:i==2?Vector2.down:Vector2.left;
                    var left=Vector2.Perpendicular(along);
                    Vector2 corner=cell.center+Vector2.Scale(extent,along+left);
                    var across=left*8.6f;
                    Quad(corner,corner-along*leg,across,across,0,1,7,1);
                    across=along*8.6f;
                    Quad(corner,corner-left*leg,across,across,0,1,7,1);
                }
            }
            foreach(var p in pulses){
                float t=(pulseTime-p.delay)/PulseDuration;
                if(t<0 || t>=1)continue;
                var half=Vector2.right*p.halfSize.x;
                var side=Vector2.up*p.halfSize.y;
                Quad(p.center-half,p.center+half,side,side,-1,1,p.opening?5:6,t);
            }
            if (Sweeping){
                foreach (var e in edges)
                    Quad(e.from, e.to, e.sideA, e.sideB, e.start, e.end, e.linked ? 2 : 3);
                foreach(var point in rises)
                {
                    var center=point+Vector2.up*((Mathf.SmoothStep(0,1,progress)*10.8f-4.8f)*scale);
                    var half=Vector2.right*(19.2f*scale);
                    var side=Vector2.Perpendicular(half);
                    Quad(center-half,center+half,side,side,-1,1,4);
                }
            }
            foreach(var line in threads)
            {
                var side=Vector2.Perpendicular((line.to-line.from).normalized)*8f;
                Quad(line.from,line.to,side,side,0,1,7);
            }
            foreach (var m in marks)
            {
                var reach = m.dir * (38.4f*scale);
                var side = Vector2.Perpendicular(reach);
                Quad(m.center-reach, m.center+reach, side, side, -1, 1, m.spent ? 8 : m.distant ? 1 : 0);
            }
        }
    }
}

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        // 연결 효과와 같은 가방 좌표와 머티리얼을 사용한다. 판정은 ItemLinks의 실제 경로만 읽는다.
        void WindBowPath(InventoryDesk desk)
        {
            InventoryLinks line = null;
            var labels = new List<TMPro.TMP_Text>();
            var points = new List<Vector2>();
            var steps = new List<int>();
            float pitch = 0, elapsed = 0, span = 0, opacity = 1;
            int count = 0;
            bool landing = false;

            void Draw(VertexHelper mesh)
            {
                // 셰이더가 사용하는 한 칸은 68단위다. 실제 피치가 달라져도 숫자와 금속 테를 함께 맞춘다.
                float lead = span > 0 && elapsed < span
                    ? Mathf.Lerp(-.22f, points.Count + .25f, elapsed / span) : points.Count + 4;
                Color32 ink = Fade(Color.white, opacity);
                void Stamp(Vector2 center, Vector2 x, Vector2 y, float index, float kind)
                {
                    int v = mesh.currentVertCount;
                    float phase = lead - index;
                    mesh.AddVert(center-x-y, ink, new Vector4(-34, -34, phase, kind));
                    mesh.AddVert(center-x+y, ink, new Vector4(-34,  34, phase, kind));
                    mesh.AddVert(center+x+y, ink, new Vector4( 34,  34, phase, kind));
                    mesh.AddVert(center+x-y, ink, new Vector4( 34, -34, phase, kind));
                    mesh.AddTriangle(v,v+1,v+2);
                    mesh.AddTriangle(v,v+2,v+3);
                }
                Vector2 right = Vector2.right * (.5f * pitch), up = Vector2.up * (.5f * pitch);
                if (count == 0)
                {
                    Stamp(points[0], right, up, 0, 6);
                    return;
                }
                // 바탕, 진행 방향, 숫자판 순으로 쌓아 화살이 숫자를 가로지르지 않는다.
                for (int i = 1; i < points.Count; i++)
                    if (steps[i] > 0) Stamp(points[i], right, up, i, steps[i] == count ? 1 : 0);
                for (int i = 1; i < points.Count; i++)
                {
                    var a = points[i-1];
                    var b = points[i];
                    if (i == 1) a = Vector2.Lerp(a, b, .26f);
                    var x = (b - a) * .5f;
                    bool through = steps[i] == 0 || i > 1 && steps[i-1] == 0;
                    Stamp((a+b)*.5f, x, Vector2.Perpendicular(x), i-.5f, through ? 3 : 2);
                }
                for (int i = 1; i < points.Count; i++)
                    if (steps[i] > 0) Stamp(points[i], right, up, i, steps[i] == count ? 5 : 4);
            }

            void Hide()
            {
                if (line) line.gameObject.SetActive(false);
                landing = false;
            }

            desk.BowGuide = (path, original, partner, placed) =>
            {
                if (path.step == Vector2Int.zero) { Hide(); return; }
                var grid = desk.Show.Bag.grid;
                if (!line)
                {
                    var alloy = new Material(desk.links.material);
                    materials.Add(alloy);
                    alloy.EnableKeyword("BAG_WIND");
                    alloy.SetFloat("_BowTint", 1.00f);
                    line = InventoryLinks.Attach(grid, alloy);
                    line.name = "Wind bow path";
                    line.rectTransform.SetParent(desk.links.transform, false);
                    line.DrawPath = Draw;
                    line.enabled = true;
                }
                var box = line.rectTransform;
                var area = grid.content.rect.size;
                Center(box, 0, 0, area.x, area.y);
                desk.links.transform.SetAsLastSibling();
                line.gameObject.SetActive(true);
                pitch = grid.Pitch;
                points.Clear();
                steps.Clear();
                count = 0;
                for (int i = 0; i <= path.length; i++)
                {
                    var cell = path.CellAt(i);
                    Vector2 at = box.InverseTransformPoint(grid.CellCenter(cell));
                    points.Add(at);
                    bool free = i > 0 && ItemLinks.ShotOccupant(desk.Model, cell, original, partner) == null;
                    steps.Add(free ? ++count : 0);
                    if (!free && (i != 0 || path.open != 0)) continue;
                    int slot = Mathf.Max(0, count - 1);
                    if (slot == labels.Count) labels.Add(Text(box, "Bow distance", desk.feedback, 48, 34, 18, Pearl));
                    var label = labels[slot];
                    Set(label, true);
                    bool end = count == path.open;
                    Center(label, at.x, at.y, pitch * (end ? .56f : .357f), pitch * .42f);
                    Fit(label, Mathf.Min(20, pitch * (end ? .248f : .257f)), Mathf.Min(12, pitch * .19f));
                    label.alignment = TMPro.TextAlignmentOptions.Midline;
                    label.color = count == 0 ? new Color32(246, 194, 149, 255) :
                        end ? new Color32(255, 224, 162, 255) : new Color32(213, 249, 229, 255);
                    label.text = end ? $"{count}칸" : count.ToString();
                }
                for (int i = Mathf.Max(1,count); i < labels.Count; i++) Set(labels[i], false);
                landing = placed;
                elapsed = 0;
                opacity = 1;
                span = Calm || original != null ? 0 : placed ? .63f : .43f;
                line.SetVerticesDirty();
            };
            Listen(desk, opened =>
            {
                if (!line || !line.gameObject.activeSelf) return;
                bool animating = elapsed < span;
                elapsed += Time.unscaledDeltaTime;
                if (Calm) span = 0;
                if (animating) line.SetVerticesDirty();
                // 활에 마우스를 올리면 한 번만 빛이 흐르고, 포인터가 머무는 동안 경로와 칸 수는 계속 보인다.
                if (!landing || elapsed < 1.29f) return;
                if (desk.HoldingBow) { landing = false; return; }
                if (Calm || elapsed >= 1.65f) { Hide(); return; }
                opacity = 1 - Ease(Part(elapsed, 1.29f, 1.65f));
                foreach (var label in labels) label.alpha = opacity;
                line.SetVerticesDirty();
            }, Hide);
        }
    }
}

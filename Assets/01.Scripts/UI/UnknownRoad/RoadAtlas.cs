using Dungeon;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 사건 전용 뷰포트. 본편 지도와 같은 종이, 경로, 핀을 쓰고 입력이나 실제 위치는 넘겨받지 않는다.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RoadAtlas : MaskableGraphic
    {
        public Image pin;
        public RectTransform marker;
        RunMap layout;
        public Vector2 Focus { get; private set; }
        RoadEncounter encounter;
        int choice;
        float ink = 1, strike;
        bool reduced;

        internal void Draw(RunSession run, RoadEncounter e, int preview, bool still)
        {
            if (!layout) layout = GetComponentInChildren<RunMap>(true);
            encounter = e;
            reduced = still;
            choice = preview;
            ink = 1;
            strike = 0;
            pin.gameObject.SetActive(false);
            Focus = layout.ShowSign(run, e, preview);
            marker.anchoredPosition = new Vector2(Focus.x, -Focus.y);
            marker.localScale = Vector3.one;
            marker.gameObject.SetActive(preview >= 0);
            SetVerticesDirty();
        }

        internal void Press(float rise, float hit, float reach)
        {
            strike = hit;
            ink = reach;
            layout.PressSign(rise, hit);
            marker.localScale = Vector3.one * (1 + hit * .55f);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (layout && encounter != null)
                layout.PaintSign(mesh, encounter, choice, ink, strike, reduced);
        }
    }

    public sealed partial class RunMap
    {
        // 프리팹 안의 별도 RunMap은 Update와 이동을 끄고 좌표 계산과 핀 풀만 사용한다.
        // 아직 연결하지 않은 칸은 그리기 목록에만 넣는다. 실제 Next는 길 확정 때 한 번만 바뀐다.
        Pin signPin;

        internal Vector2 ShowSign(RunSession run, RoadEncounter e, int preview)
        {
            var source = run.routes;
            map = run.map;
            gate = source.gate;
            root = source.GetComponentInParent<UiRoot>(true);
            symbols = source.symbols;
            pinTemplate = source.pinTemplate;
            mapHalfWidth = source.mapHalfWidth;
            reduce = true;
            laidOut = null;
            selected = preview >= 0 ? e.target : null;
            topY = Target(e.node.Floor + 1) - 129;
            paperOrigin = paper.rectTransform.InverseTransformPoint(rectTransform.position);
            paper.Follow(topY / Limit, 1);
            LayoutLanes();
            // 최외곽에 생길 길도 미리 열 너비에 반영해 도장을 찍는 순간 지도가 밀리지 않게 한다.
            if (e.newBranch && !e.done)
            {
                int lo = e.target.Lane, hi = lo;
                foreach (var row in e.map.Floors)
                    foreach (var n in row) { lo = Mathf.Min(lo, n.Lane); hi = Mathf.Max(hi, n.Lane); }
                laneCenter = (lo + hi) * .5f;
                laneGap = Mathf.Min(Lane, mapHalfWidth * 2 / Mathf.Max(1, hi - lo));
                pinScale = Mathf.Clamp(laneGap / 260, .7f, 1);
            }
            int index = 0;
            foreach (var row in e.map.Floors)
                foreach (var n in row)
                    if (Mathf.Abs(n.Floor - e.node.Floor) <= 2) Place(n);
            if (e.newBranch && !e.done) Place(e.target);
            for (int i = index; i < pins.Count; i++) pins[i].control.gameObject.SetActive(false);
            var center = rectTransform.parent as RectTransform;
            Vector2 pos = center.anchoredPosition + Point(e.target);
            return new Vector2(pos.x, -pos.y);

            void Place(MapNode n)
            {
                if (Mathf.Abs(Row(n.Floor)) >= rectTransform.rect.height * .5f) return;
                var p = index == pins.Count ? CreatePin() : pins[index];
                index++;
                Bind(p, n);
                bool target = n == e.target;
                bool ghost = target && e.newBranch && preview < 0;
                bool focus = target && preview >= 0;
                if (target) signPin = p;
                p.available = target || e.node.Next.Contains(n);
                p.control.button.interactable = p.available;
                p.control.Refresh();
                p.group.blocksRaycasts = false;
                p.rect.anchoredPosition = Point(n);
                float scale = p.available ? .94f : p.here ? .93f : .82f;
                float zoom = focus ? 1.05f : p.here ? .93f : p.available ? .89f : .79f;
                p.rect.localScale = Vector3.one * (scale * pinScale);
                p.badge.rectTransform.sizeDelta = Vector2.one * (104 * zoom / scale);
                p.badge.enabled = !ghost;
                if (p.available || p.here) p.badge.color = Color.white;
                if (focus)
                {
                    var type = preview == 1 ? NodeType.Rest : NodeType.Shop;
                    p.badge.sprite = symbols[(int)type];
                    p.label.text = $"{n.Floor}층  {NameOf(type)}";
                }
                else if (ghost) p.label.text = "새 갈림길";
                p.label.color = target ? new Color32(255, 218, 142, 255) :
                    p.here ? new Color32(172, 255, 238, 255) : Color.white;
                float caption = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(73, 113, Row(n.Floor) + rectTransform.rect.height * .5f));
                p.label.alpha = caption;
                var c = p.strip.color;
                c.a = caption;
                p.strip.color = c;
                p.group.alpha = Edge(Row(n.Floor)) * (p.here || p.available ? 1 : n.Visited ? .9f : .8f);
            }
        }

        internal void PressSign(float rise, float hit)
        {
            signPin.group.alpha = 1 - rise * .84f;
            signPin.rect.localScale = Vector3.one * (.94f * pinScale * (1 - hit * .115f));
        }

        internal void PaintSign(VertexHelper mesh, RoadEncounter e, int choice, float ink, float hit, bool still)
        {
            var target = e.target;
            bool ghost = e.newBranch && choice < 0;
            foreach (var row in e.map.Floors)
            foreach (var a in row)
            {
                if (Mathf.Abs(a.Floor - e.node.Floor) > 3) continue;
                foreach (var b in a.Next)
                {
                    if (a == e.node && b == target || a == target && e.newBranch) continue;
                    if (a == e.node) Stroke(a, b, false, 1, false);
                    else Path(mesh, Point(a), a, b);
                }
            }
            if (!ghost)
            {
                Stroke(e.node, target, choice >= 0, ink, true);
                if (e.newBranch)
                    foreach (var exit in target.Next) Stroke(target, exit, false, ink, false);
            }
            foreach (var p in pins)
            {
                if (!p.control.gameObject.activeSelf) continue;
                var at = p.rect.anchoredPosition;
                float r = p.rect.localScale.x * p.badge.rectTransform.rect.width * .49f;
                bool mark = p == signPin;
                if (mark && ghost)
                {
                    RunMapInk.Disc(mesh, at, r + 4, Ink);
                    RunMapInk.Disc(mesh, at, r, new Color32(103, 60, 28, 246));
                    for (int i = 0; i < 24; i++)
                    {
                        float angle = i * Mathf.PI / 12;
                        var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                        RunMapInk.Lozenge(mesh, at + dir * (r - 4), Vector2.Perpendicular(dir), 3, 1.6f, Rim);
                    }
                    RunMapInk.Line(mesh, at - Vector2.right * 14, at + Vector2.right * 14, 3, Rim);
                    RunMapInk.Line(mesh, at - Vector2.up * 14, at + Vector2.up * 14, 3, Rim);
                    continue;
                }
                Stamp(mesh, at, r, p.available, p.here, mark && (choice >= 0 || !e.newBranch));
                if (mark && hit > 0) RunMapInk.Disc(mesh, at, r + 22, Fade(Gold, hit * .7f), 0);
            }

            void Stroke(MapNode from, MapNode to, bool gold, float reach, bool backward)
            {
                Vector2 a = Point(from), delta = Point(to) - a;
                float bend = Mathf.Clamp(-.117f * delta.x, -31, 31) + 11 * Mathf.Sin(to.Floor + to.Lane * 5);
                Vector2 At(float t) => a + delta * t + Vector2.right * (Mathf.Sin(Mathf.PI * 2 * t) * bend * .53f);
                int count = Mathf.CeilToInt(delta.magnitude / (gold ? 10 : 15));
                bool moving = reach < 1 && !still;
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)count;
                    float distance = backward ? 1 - t : t;
                    float strength = moving ? Mathf.SmoothStep(0, 1, (reach - distance + .07f) / .09f) : 1;
                    Vector2 p = At(t), q = At((i + (gold ? 1 : .54f)) / count);
                    float alpha = (from == e.node ? .95f : .5f) * (.18f + .82f * strength);
                    RunMapInk.Line(mesh, p, q, gold ? 9 : from == e.node ? 5 : 3.5f, Fade(Ink, alpha));
                    if (gold) RunMapInk.Line(mesh, p, q, 4, Fade(Gold, strength));
                    if (!moving || distance > reach || reach - distance > .34f) continue;
                    float tail = 1 - (reach - distance) / .34f;
                    RunMapInk.Line(mesh, p, At((i + 1f) / count), 6, Fade(Rim, tail * (1 - reach)));
                }
                if (!moving || reach < .03f) return;
                var head = At(backward ? 1 - reach : reach);
                float a1 = Mathf.Sin(reach * Mathf.PI);
                RunMapInk.Disc(mesh, head, 27, Fade(Gold, a1), 0, 26);
                RunMapInk.Disc(mesh, head, 6, Fade(Color.white, a1), .38f, 18);
                RunMapInk.Lozenge(mesh, head, Vector2.up, 18 * a1, 1.7f, Rim);
            }
        }
    }
}

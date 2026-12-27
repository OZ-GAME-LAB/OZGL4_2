using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 가방이 가리키는 한 곳만 밝힌다. 실제 입력은 아래의 적, 장비, 턴 종료 버튼이 받는다.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class LessonFocus : MaskableGraphic
    {
        public StoryPlate tagPlate;
        public TMP_Text caption;
        internal RectTransform Subject { get; private set; }
        internal Details.LessonLight Light { get; set; }
        readonly Vector3[] corners = new Vector3[4];
        Rect hole, speech;
        Vector2 side;
        public void PointAt(RectTransform target, string text, Vector2 direction, RectTransform bubble)
        {
            Subject = target;
            if (!target || !target.gameObject.activeInHierarchy)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);
            target.GetWorldCorners(corners);
            Vector2 lo = rectTransform.InverseTransformPoint(corners[0]);
            Vector2 hi = rectTransform.InverseTransformPoint(corners[2]);
            var rect = Rect.MinMaxRect(lo.x - 6, lo.y - 6, hi.x + 6, hi.y + 6);
            Rect dialogue = default;
            if (bubble && bubble.gameObject.activeInHierarchy)
            {
                bubble.GetWorldCorners(corners);
                Vector2 a = rectTransform.InverseTransformPoint(corners[0]);
                Vector2 b = rectTransform.InverseTransformPoint(corners[2]);
                dialogue = Rect.MinMaxRect(a.x, a.y, b.x, b.y);
            }
            if (caption.text == text && hole == rect && speech == dialogue && side == direction) return;
            if (caption.text != text)
            {
                caption.text = text;
                tagPlate.rectTransform.sizeDelta = new Vector2(Mathf.Ceil(caption.preferredWidth) + 48, 44);
            }
            hole = rect;
            speech = dialogue;
            side = direction;
            var half = tagPlate.rectTransform.sizeDelta * .5f;
            var area = rectTransform.rect;
            if (side == Vector2.up && hole.yMax + 88 > area.yMax) side = Vector2.left;
            var center = hole.center + Vector2.Scale(side, hole.size * .5f + half + Vector2.one * 34);
            center.x = Mathf.Clamp(center.x, area.xMin + half.x + 10, area.xMax - half.x - 10);
            center.y = Mathf.Clamp(center.y, area.yMin + half.y + 10, area.yMax - half.y - 10);
            tagPlate.rectTransform.localPosition = center;
            SetVerticesDirty();
        }

        // 말풍선의 배경과 글씨는 밝게 유지하고 주변에서만 차츰 어둡게 한다.
        static float Axis(int n, float lo, float hi, float a, float b) => n switch
        {
            0 => lo,
            1 => Mathf.Clamp(a - 40, lo, hi),
            2 => Mathf.Clamp(a, lo, hi),
            3 => Mathf.Clamp(b, lo, hi),
            4 => Mathf.Clamp(b + 40, lo, hi),
            _ => hi
        };

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (Light?.Render(mesh) == true) return;
            if (hole.width <= 0 || hole.height <= 0) return;
            var area = rectTransform.rect;
            var shade = new Color32(9, 7, 14, 110);
            void Surround(float left, float bottom, float right, float top)
            {
                if (right <= left || top <= bottom) return;
                for (int y=0; y<6; y++)
                for (int x=0; x<6; x++)
                {
                    float px = Axis(x, left, right, speech.xMin, speech.xMax);
                    float py = Axis(y, bottom, top, speech.yMin, speech.yMax);
                    var ink = shade;
                    if (speech.width > 0)
                    {
                        float dx = Mathf.Max(speech.xMin-px, px-speech.xMax);
                        float dy = Mathf.Max(speech.yMin-py, py-speech.yMax);
                        ink.a = (byte)(shade.a * Mathf.Clamp01(Mathf.Max(dx, dy) / 40));
                    }
                    int i = mesh.currentVertCount;
                    mesh.AddVert(new Vector2(px, py), ink, Vector2.zero);
                    if (x == 0 || y == 0) continue;
                    mesh.AddTriangle(i-7, i-1, i);
                    mesh.AddTriangle(i-7, i, i-6);
                }
            }
            Surround(area.xMin, area.yMin, area.xMax, hole.yMin);
            Surround(area.xMin, hole.yMax, area.xMax, area.yMax);
            Surround(area.xMin, hole.yMin, hole.xMin, hole.yMax);
            Surround(hole.xMax, hole.yMin, area.xMax, hole.yMax);

            // 하나의 얇은 선을 둥근 모서리까지 이어 그리고 양쪽 끝 한 픽셀만 부드럽게 처리한다.
            var line = new Color32(255, 231, 175, 255);
            var clear = new Color32(line.r, line.g, line.b, 0);
            var half = hole.size * .5f;
            float radius = Mathf.Min(12, Mathf.Min(half.x, half.y));
            int first = mesh.currentVertCount;
            int previous = -1;
            void Join(int a, int b)
            {
                for (int j=0; j<3; j++)
                {
                    mesh.AddTriangle(a+j, b+j, b+j+1);
                    mesh.AddTriangle(a+j, b+j+1, a+j+1);
                }
            }
            for (int corner=0; corner<4; corner++)
            {
                var sign = new Vector2(corner==0 || corner==3 ? 1 : -1, corner<2 ? 1 : -1);
                var pivot = hole.center + Vector2.Scale(sign, half - Vector2.one * radius);
                for (int k=0; k<=10; k++)
                {
                    float angle = (corner*10+k) * (Mathf.PI/20);
                    var n = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    var p = pivot + n * radius;
                    int i = mesh.currentVertCount;
                    mesh.AddVert(p - n*1.6f, clear, Vector2.zero);
                    mesh.AddVert(p - n*.8f, line, Vector2.zero);
                    mesh.AddVert(p + n*.8f, line, Vector2.zero);
                    mesh.AddVert(p + n*1.6f, clear, Vector2.zero);
                    if (previous >= 0) Join(previous, i);
                    previous = i;
                }
            }
            Join(previous, first);

            var tip = hole.center + Vector2.Scale(half, side) + side * 10;
            var wing = Vector2.Perpendicular(side) * 9;
            int start = mesh.currentVertCount;
            mesh.AddVert(tip, line, Vector2.zero);
            mesh.AddVert(tip + side * 12 + wing, line, Vector2.zero);
            mesh.AddVert(tip + side * 12 - wing, line, Vector2.zero);
            mesh.AddTriangle(start, start+1, start+2);
        }
    }
}

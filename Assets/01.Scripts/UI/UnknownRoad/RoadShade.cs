using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RoadShade : MaskableGraphic
    {
        public Color start, end;
        public bool vertical, radial;

        void Bloom(VertexHelper vh, Rect r)
        {
            // 빛의 가장자리가 어두운 배경에 자연스럽게 섞이도록 바깥쪽에서 투명도를 더 낮춘다.
            const int steps = 40, bands = 8;
            for (int j = 0; j <= bands; j++)
            {
                float u = j / (float)bands;
                Color tint = start;
                tint.a *= (1 - u) * (1 - u);
                for (int i = 0; i < steps; i++)
                {
                    float a = i * Mathf.PI * 2 / steps;
                    vh.AddVert(r.center + new Vector2(Mathf.Cos(a) * r.width, Mathf.Sin(a) * r.height) * (.5f * u), tint, Vector2.zero);
                    if (j == 0) continue;
                    int k = j * steps + i, next = j * steps + (i + 1) % steps;
                    vh.AddTriangle(k - steps, k, next);
                    vh.AddTriangle(k - steps, next, next - steps);
                }
            }
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            if (radial) { Bloom(vh, r); return; }
            vh.AddVert(new Vector2(r.xMin, r.yMax), start, Vector2.zero);
            vh.AddVert(new Vector2(r.xMax, r.yMax), vertical ? start : end, Vector2.zero);
            vh.AddVert(new Vector2(r.xMax, r.yMin), end, Vector2.zero);
            vh.AddVert(new Vector2(r.xMin, r.yMin), vertical ? end : start, Vector2.zero);
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(0, 2, 3);
        }
    }
}

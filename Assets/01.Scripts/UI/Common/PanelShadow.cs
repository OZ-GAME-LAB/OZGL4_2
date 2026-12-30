using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // A single untextured mesh follows the panel's bounds, including when its layout resizes.
    public sealed class PanelShadow : MaskableGraphic
    {
        [Min(1)] public float reach = 126;
        static readonly float[] Stops = { -8, 0, 6, 13, 24, 38, 54, 75, 95, 110, 126 };

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            const int segments = 10, ring = 4 * (segments + 1);
            const float radius = 11;
            var rect = rectTransform.rect;
            float x = rect.width * .5f - reach - radius, y = rect.height * .5f - reach - radius;
            if (x <= 0 || y <= 0 || reach <= 0) return;
            for (int band = 0; band < Stops.Length; band++)
            {
                float distance = Stops[band] * (reach / 126);
                float t = Mathf.Clamp01(distance / reach);
                var tone = color;
                tone.a *= (1 - Mathf.SmoothStep(0, 1, t)) * (1 - .32f * (1 - Mathf.Exp(-7 * t)));
                for (int q = 0; q < 4; q++)
                {
                    var corner = rect.center + new Vector2(q == 0 || q == 3 ? x : -x, q < 2 ? y : -y);
                    for (int n = 0; n <= segments; n++)
                    {
                        float angle = (q + n / (float)segments) * Mathf.PI * .5f;
                        var normal = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                        mesh.AddVert(corner + normal * (radius + distance), tone, Vector2.zero);
                    }
                }
                if (band == 0)
                {
                    for (int n = 1; n < ring - 1; n++) mesh.AddTriangle(0, n + 1, n);
                    continue;
                }
                int start = (band - 1) * ring;
                for (int n = 0; n < ring; n++)
                {
                    int left = start + n, right = start + (n + 1) % ring;
                    mesh.AddTriangle(left, right, right + ring);
                    mesh.AddTriangle(left, right + ring, left + ring);
                }
            }
        }
    }
}

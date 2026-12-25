using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 단색 띠와 초상화 쿼드의 끝부분만 투명하게
    [DisallowMultipleComponent]
    public sealed class EdgeFeather : BaseMeshEffect
    {
        public bool vertical;
        [Tooltip("그림의 네 가장자리와 모서리를 함께 흐리게 처리합니다.")]
        public bool vignette;
        [Range(0,1)] public float start, end;
        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || mesh.currentVertCount != 4 || (!vignette && start + end <= 0)) return;
            var a = UIVertex.simpleVert;
            var b = a;
            mesh.PopulateUIVertex(ref a, 0);
            mesh.PopulateUIVertex(ref b, 2);
            mesh.Clear();
            if (vignette)
            {
                // 사각형의 직선 경계를 남기지 않고 중앙은 원본 색을 유지한다.
                const int columns = 36, rows = 22;
                for (int j = 0; j <= rows; j++)
                for (int i = 0; i <= columns; i++)
                {
                    float u = i / (float)columns, v = j / (float)rows;
                    float x = 2 * u - 1, y = 2 * v - 1;
                    float edge = x*x*x*x + y*y*y*y;
                    int k = mesh.currentVertCount;
                    Add(u, v, 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.24f, .95f, edge)));
                    if (i == 0 || j == 0) continue;
                    mesh.AddTriangle(k - columns - 2, k - 1, k);
                    mesh.AddTriangle(k - columns - 2, k, k - columns - 1);
                }
                return;
            }
            float left = Mathf.Clamp01(start), right = Mathf.Max(left, 1 - end);
            Pair(0, left > 0 ? 0 : 1);
            if (left > 0) Pair(left, 1);
            if (right > left && right < 1) Pair(right, 1);
            Pair(1, right < 1 ? 0 : 1);

            void Pair(float t, float alpha)
            {
                int k = mesh.currentVertCount;
                Add(vertical ? 0 : t, vertical ? t : 0, alpha);
                Add(vertical ? 1 : t, vertical ? t : 1, alpha);
                if (k == 0) return;
                if (vertical)
                {
                    mesh.AddTriangle(k-2,k,k+1);
                    mesh.AddTriangle(k-2,k+1,k-1);
                }
                else
                {
                    mesh.AddTriangle(k-2,k-1,k+1);
                    mesh.AddTriangle(k-2,k+1,k);
                }
            }
            void Add(float x, float y, float alpha)
            {
                var p = a;
                var c = p.color;
                c.a = (byte)Mathf.RoundToInt(c.a * alpha);
                p.color = c;
                p.position.x = Mathf.LerpUnclamped(a.position.x,b.position.x,x);
                p.position.y = Mathf.LerpUnclamped(a.position.y,b.position.y,y);
                p.uv0.x = Mathf.LerpUnclamped(a.uv0.x,b.uv0.x,x);
                p.uv0.y = Mathf.LerpUnclamped(a.uv0.y,b.uv0.y,y);
                mesh.AddVert(p);
            }
        }
    }
}

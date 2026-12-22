using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 단색 띠와 초상화 쿼드의 끝부분만 투명하게
    [DisallowMultipleComponent]
    public sealed class EdgeFeather : BaseMeshEffect
    {
        public bool vertical;
        [Range(0,1)] public float start, end;
        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || mesh.currentVertCount != 4 || start + end <= 0) return;
            var a = UIVertex.simpleVert;
            var b = a;
            mesh.PopulateUIVertex(ref a, 0);
            mesh.PopulateUIVertex(ref b, 2);
            mesh.Clear();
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

using UnityEngine;
using System;
using System.Collections.Generic;
using U = UnityEngine.Object;

namespace OZGL4.Monsters
{
    internal abstract class BladeParticles : IDisposable
    {
        protected readonly Mesh mesh = new Mesh
        {
            name = "Sword particles"
        };
        protected readonly MeshRenderer mr;
        protected readonly List<Vector3> pos = new(), normal = new();
        protected readonly List<Vector4> uv = new();
        protected readonly List<Vector2> spans = new();
        protected readonly List<Color> cols = new();
        protected readonly List<int>[] groups;
        protected BladeParticles(Material[] mats)
        {
            var go = new GameObject("Blade particles", typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            mesh.MarkDynamic();
            mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            groups = new List<int>[mats.Length];
            for (int k = 0; k < mats.Length; k++)
                groups[k] = new List<int>();
            mr.sharedMaterials = mats;
            mr.enabled = false;
        }

        public void Dispose()
        {
            // 12/26 전찬우 · 씬 전환 때 검기가 기사보다 먼저 해제돼도 남은 메시는 정리한다. AI 검토 시 사용자에게 공유.
            // U.Destroy(mr.gameObject);
            // U.Destroy(mesh);
            if (mr) U.Destroy(mr.gameObject);
            if (mesh) U.Destroy(mesh);
        }

        // 12/26 전찬우 · 기사 비활성화 시 이미 사라진 검기를 다시 끄지 않는다. AI 검토 시 사용자에게 공유.
        // public virtual void Hide() => mr.enabled = false;
        public virtual void Hide()
        {
            if (mr) mr.enabled = false;
        }

        protected void Clear()
        {
            pos.Clear();
            normal.Clear();
            uv.Clear();
            cols.Clear();
            spans.Clear();
            foreach (var l in groups)
                l.Clear();
        }

        protected void Flush()
        {
            mesh.Clear();
            mesh.SetVertices(pos);
            mesh.SetNormals(normal);
            mesh.SetColors(cols);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, spans);
            mesh.subMeshCount = groups.Length;
            for (int i = 0; i < groups.Length; i++)
                mesh.SetTriangles(groups[i], i, false);
            mesh.RecalculateBounds();
            mr.enabled = pos.Count > 0;
        }

        protected void V(Vector3 p, Vector3 n, float x, float y, float expand, float w, Color c, float opacity)
        {
            pos.Add(p);
            normal.Add(n);
            cols.Add(new Color(c.r, c.g, c.b, opacity));
            uv.Add(new Vector4(x, y, expand, w));
        }

        protected void Q(int k)
        {
            int a = pos.Count - 4;
            var list = groups[k];
            list.Add(a);
            list.Add(a + 1);
            list.Add(a + 2);
            list.Add(a + 2);
            list.Add(a + 1);
            list.Add(a + 3);
        }

        protected void Strip(int k, Vector3 a, Vector3 b, float width, Color tint, float power, int style = 0, float u = 0, float end = 1)
        {
            if (power < .0001f || width < .0001f)
                return;
            var n = (b - a).normalized;
            V(a, n, u, 0, -width * .5f, style, tint, power);
            V(a, n, u, 1, width * .5f, style, tint, power);
            V(b, n, end, 0, -width * .5f, style, tint, power);
            V(b, n, end, 1, width * .5f, style, tint, power);
            Q(k);
            spans.Add(Vector2.zero);
            spans.Add(Vector2.zero);
            spans.Add(Vector2.right);
            spans.Add(Vector2.right);
        }

        protected void Mist(Vector3 p, float width, Color c, float amp) => Strip(0, p - Vector3.up * width * .5f, p + Vector3.up * width * .5f, width, c, amp, 3);
        protected static float R(float x) => Mathf.Repeat(Mathf.Sin(x * 73.23f + 335f) * 2518f, 1);
    }
}

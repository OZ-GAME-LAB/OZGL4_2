using UnityEngine;
using System;
using System.Collections.Generic;
using U = UnityEngine.Object;

namespace OZGL4.Monsters
{
    sealed class DrawSlash : IDisposable
    {
        readonly Mesh mesh = new Mesh
        {
            name = "Short ink wake"
        };
        readonly MeshRenderer mr;
        readonly List<Vector3> p = new(256), norm = new(256);
        readonly List<Vector4> uv = new(256);
        readonly List<Vector2> opacity = new(256);
        readonly List<int> tris = new(720);
        readonly MonsterSpeedProfile knight;
        readonly Vector3[] point, root;
        readonly Vector2[] envelope;
        int previous = -1;
        public DrawSlash(KnightRegalia data, MonsterSpeedProfile owner)
        {
            knight = owner;
            envelope = data.envelope;
            root = new Vector3[envelope.Length];
            point = new Vector3[envelope.Length];
            var go = new GameObject("Sable | Sweep", typeof(MeshRenderer), typeof(MeshFilter));
            mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            mesh.MarkDynamic();
            mr.sharedMaterial = data.wake;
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

        public void Hide()
        {
            // 12/26 전찬우 · 씬 종료 순서에 따라 검기나 기사가 먼저 없어질 수 있다. AI 검토 시 사용자에게 공유.
            // mr.enabled = false;
            if (mr) mr.enabled = false;
            previous = -1;
            // knight.SetBlade(0);
            if (knight) knight.SetBlade(0);
        }

        void V(Vector3 pos, Vector3 tangent, float x, float y, float half, float style, float amount, float clock)
        {
            p.Add(pos);
            norm.Add(tangent);
            uv.Add(new Vector4(x, y, half, style));
            opacity.Add(new Vector2(amount, clock));
        }

        void Quad()
        {
            int b = p.Count - 4;
            tris.Add(b);
            tris.Add(b + 1);
            tris.Add(b + 2);
            tris.Add(b + 2);
            tris.Add(b + 1);
            tris.Add(b + 3);
        }

        static Vector3 Sample(Vector3[] values, float time, int n)
        {
            if (n < 2)
                return values[n];
            time = Mathf.Max(1, time);
            int a = Mathf.Min((int)time, n - 1);
            float t = time - a;
            Vector3 x = values[a - 1], y = values[a], z = values[a + 1], w = a + 2 <= n ? values[a + 2] : 3 * (z - y) + x;
            return y + .5f * t * ((z - x) + t * (2 * x - 5 * y + 4 * z - w + t * (3 * y - 3 * z + w - x)));
        }

        void Mist(Vector3 start, Vector3 end, float width, float alpha, float time, int mode = 1)
        {
            var axis = (end - start).normalized;
            for (int j = 0; j < 4; j++)
                V(j < 2 ? start : end, axis, j / 2, j % 2, width * (j % 2 - .5f), mode, alpha, time);
            Quad();
        }

        public bool Show(int frame, Vector3 grip, Vector3 tip)
        {
            mr.enabled = false;
            if (frame < 0 || frame >= envelope.Length)
                return false;
            // 빠른 베기에서 건너뛴 키는 직전 자세와 지금 자세 사이를 보간한다.
            if (previous < 0 || frame < previous)
            {
                for (int j = 0; j < frame; j++)
                {
                    root[j] = grip;
                    point[j] = tip;
                }
            }
            else
                for (int j = previous + 1; j < frame; j++)
                {
                    float u = (float)(j - previous) / (frame - previous);
                    root[j] = Vector3.Lerp(root[previous], grip, u);
                    point[j] = Vector3.Lerp(point[previous], tip, u);
                }

            previous = frame;
            root[frame] = grip;
            point[frame] = tip;
            if (Mathf.Max(envelope[frame].x, envelope[frame].y) < .0001f)
            {
                knight.SetBlade(0);
                return false;
            }

            p.Clear();
            norm.Clear();
            uv.Clear();
            opacity.Clear();
            tris.Clear();
            float fade = envelope[frame].x, clock = frame * .24f, cover = envelope[frame].y;
            var axis = (tip - grip).normalized;
            var prop = Vector3.Cross(axis, Vector3.up).normalized;
            var vertical = Vector3.Cross(prop, axis).normalized;
            float len = Vector3.Distance(grip, tip);
            knight.SetBlade(cover * .385f, Vector3.Distance(knight.Emitter, tip) + .38f);
            // A narrow core at the blade, two low-density veils, and ragged wisps following the cutting edge.
            Mist(grip - axis * .064f, tip + axis * .12f, .192f, cover * .54f, clock, 4);
            Mist(tip + axis * .17f, grip - axis * .11f, .432f, cover * .57f, clock, 1);
            Mist(grip - axis * .09f, tip + axis * .15f, .54f, cover * .46f, clock + 3.1f, 3);
            for (int i = 0; i < 10; i++)
            {
                float z = Mathf.Repeat(.618034f * i + .027f * frame, 1);
                float a = i * 2.4f + clock * .5f;
                Vector3 cross = prop * Mathf.Cos(a) + vertical * Mathf.Sin(a);
                var at = Vector3.Lerp(grip, tip, z) + cross * (.064f + .044f * Mathf.Sin(i * 3 + clock));
                float f = Mathf.Sin(z * Mathf.PI);
                Mist(at - axis * .14f, at + axis * (.17f + .29f * f) + cross * (.096f + .035f * f) + Vector3.up * .10f, .114f + .06f * f, .51f * cover * f, clock + i, 3);
            }

            // Connect the guard and tip of the actual blade along the sampled swing.
            float span = 1.93f + 1.56f * fade;
            const int segments = 32;
            Vector3 At(float t, float reach)
            {
                var a = Sample(root, t, frame);
                var b = Sample(point, t, frame);
                return a + (b - a).normalized * len * reach;
            }

            for (int j = 0; j <= segments; j++)
            {
                float u = j / (float)segments, t = frame - span * (1 - u);
                float h = 1 - u;
                var a = At(t, -.024f + .185f * h * h);
                var b = At(t, 1.037f + .024f * h);
                V(a, axis, u, 0, 0, 0, .595f * fade, clock);
                V(b, axis, u, 1, 0, 0, .595f * fade, clock);
                if (j > 0)
                    Quad();
            }

            for (int layer = 0; layer < 7; layer++)
            {
                float reach = .05f + .155f * layer + .044f * Mathf.Sin(2.2f * layer);
                float width = layer == 6 ? .088f : layer == 0 ? .042f : layer % 2 == 0 ? .057f : .029f;
                float length = .57f + .064f * layer + .136f * Mathf.Sin(13.7f * layer);
                for (int j = 0; j <= segments; j++)
                {
                    float u = j / (float)segments, t = frame - span * length * (1 - u);
                    float pos = reach + .085f * (1 - u) * Mathf.Sin(9 * u + layer + clock);
                    Vector3 c = At(t, pos), tangent = (At(Mathf.Min(t + .015f, frame), pos) - At(t - .015f, pos)).normalized;
                    float half = width * .5f * Mathf.Sqrt(1 - (1 - u) * (1 - u)) * fade;
                    float op = (layer == 6 ? .61f : .315f) * fade * Mathf.Sqrt(u);
                    V(c, tangent, u, 0, -half, 2, op, clock);
                    V(c, tangent, u, 1, half, 2, op, clock);
                    if (j > 0)
                        Quad();
                }
            }

            mesh.Clear();
            mesh.SetVertices(p);
            mesh.SetNormals(norm);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, opacity);
            mesh.SetTriangles(tris, 0, true);
            mr.enabled = true;
            return true;
        }
    }
}

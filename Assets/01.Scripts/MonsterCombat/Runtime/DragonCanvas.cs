using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using U = UnityEngine.Object;

namespace OZGL4.Monsters
{
    // One dynamic, world-space mesh per active effect. No dependency on a package or editor.
    internal abstract class DragonCanvas : IDisposable
    {
        protected readonly List<Vector3> pos = new();
        protected readonly List<int> tri = new();
        protected readonly List<Color> col = new();
        protected readonly List<Vector4> uv = new();
        protected readonly Material mat;
        protected readonly Light lamp;
        protected static readonly Vector3 up = Vector3.up;
        protected Camera lens;
        readonly Mesh mesh;
        readonly MeshRenderer draw;
        readonly GameObject root;

        protected DragonCanvas(Transform parent, DragonVfx library, Shader shader)
        {
            root = new GameObject(shader.name);
            root.transform.SetParent(parent, true);
            mat = new Material(shader);
            mat.SetTexture("_Warp", library.warp);
            mat.SetTexture("_Cloud", library.cloud);
            mat.SetTexture("_Fiber", library.fiber);
            mat.SetTexture("_Flake", library.flake);
            mesh = new Mesh { name = "Dragon particles" };
            mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            draw = root.AddComponent<MeshRenderer>();
            draw.sharedMaterial = mat;
            draw.shadowCastingMode = ShadowCastingMode.Off;
            draw.receiveShadows = false;
            var anchor = new GameObject("Emission");
            anchor.transform.SetParent(root.transform, false);
            lamp = anchor.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.shadows = LightShadows.None;
            Hide();
        }

        public void Hide()
        {
            if (draw) draw.enabled = false;
            if (lamp) lamp.enabled = false;
        }

        protected void BeginFrame(Camera camera)
        {
            Hide();
            pos.Clear();
            tri.Clear();
            col.Clear();
            uv.Clear();
            lens = camera;
        }

        protected static float S(float a, float b, float t) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));

        protected static float R(int k)
        {
            unchecked
            {
                uint x = (uint)k + 217;
                x ^= x << 13;
                x ^= x >> 17;
                x ^= x << 5;
                x *= 2654435761u;
                return (x & 65535) / 65535f;
            }
        }

        protected void Sprite(Vector3 p, Vector3 d, float size, float radius, Color color, float a, float kind, float seed)
        {
            if (a < .002f || size <= 0 || radius <= 0) return;
            var v = Vector3.ProjectOnPlane(d, lens.transform.forward).normalized;
            if (v.sqrMagnitude < .1f) v = lens.transform.right;
            var w = Vector3.Cross(lens.transform.forward, v) * radius;
            v *= size;
            int i = pos.Count;
            pos.Add(p - v - w);
            pos.Add(p + v - w);
            pos.Add(p + v + w);
            pos.Add(p - v + w);
            color.a = a;
            for (int j = 0; j < 4; j++)
            {
                col.Add(color);
                uv.Add(new Vector4(j == 1 || j == 2 ? 1 : -1, j < 2 ? -1 : 1, kind, seed));
            }
            tri.Add(i);
            tri.Add(i + 1);
            tri.Add(i + 2);
            tri.Add(i);
            tri.Add(i + 2);
            tri.Add(i + 3);
        }

        protected void Flush()
        {
            if (pos.Count == 0) return;
            // Vertices use the combat camera's world space, even under a scaled stage.
            if (!root.transform.localToWorldMatrix.isIdentity)
            {
                var inv = root.transform.worldToLocalMatrix;
                for (int i = 0; i < pos.Count; i++) pos[i] = inv.MultiplyPoint3x4(pos[i]);
            }
            mesh.Clear();
            mesh.SetVertices(pos);
            mesh.SetColors(col);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tri, 0);
            draw.enabled = true;
        }

        public void Dispose()
        {
            U.Destroy(root);
            U.Destroy(mesh);
            U.Destroy(mat);
        }
    }
}

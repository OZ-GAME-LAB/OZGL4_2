using System.Collections.Generic;
using UnityEngine.Rendering;
using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace GameLab.UI
{
    internal sealed partial class BossMatter
    {
        // One depth-writing batch. All shapes live in world space, including their back faces.
        internal enum Surface { Wood, Mirror, Scale, Stone, Fire, Eclipse, Vein, Leaf, Magma, Gilt, Amber, Plasma, Bast, Scar, Petal }
        readonly Camera camera;
        readonly Terrain floor;
        readonly Material material;
        readonly Mesh body = new() { name = "Boss | Carved armour and debris" };
        readonly List<Vector3> points = new(4096);
        readonly List<Vector3> normals = new(4096);
        readonly List<Vector4> grain = new(4096);
        readonly List<Color> pigments = new(4096);
        readonly List<int> triangles = new(18432);
        static readonly int Seconds = Shader.PropertyToID("_Seconds");
        readonly Vector3[] circle = new Vector3[9];
        readonly Rig main;
        Rig escort;
        float now;

        internal BossMatter(Camera view, Terrain ground, Transform boss, bool dragon)
        {
            camera = view;
            floor = ground;
            main = new Rig(boss, dragon);
            var surface = Resources.Load<Material>("GameLab/Boss/Carved");
            if (surface && surface.shader && surface.shader.isSupported)
                material = new Material(surface) { hideFlags = HideFlags.HideAndDontSave };
            if (dragon) FindScales(boss);
            else FindTimber(boss);
            body.MarkDynamic();
            for (int i = 0; i <= 8; i++)
                circle[i] = new Vector3(Cos(i * PI * .25f), Sin(i * PI * .25f), 0);
        }

        internal void Dispose()
        {
            ApplySap(Vector4.zero);
            ApplyDrake(Vector4.zero);
            Object.Destroy(body);
            if (material) CoreUtils.Destroy(material);
        }

        internal void Begin(float t, bool hidden)
        {
            now = t;
            resin = default;
            drake = default;
            points.Clear();
            normals.Clear();
            grain.Clear();
            pigments.Clear();
            triangles.Clear();
            if (hidden) bursts.Clear();
            else Drift();
        }

        internal void Draw()
        {
            ApplySap(resin);
            ApplyDrake(drake);
            if (body.vertexCount != 0) body.Clear();
            if (!material || triangles.Count == 0) return;
            body.SetVertices(points);
            body.SetNormals(normals);
            body.SetUVs(0, grain);
            body.SetColors(pigments);
            body.SetTriangles(triangles, 0);
            material.SetFloat(Seconds, now);
            var draw = new RenderParams(material) { camera = camera, shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false, lightProbeUsage = LightProbeUsage.Off };
            Graphics.RenderMesh(draw, body, 0, Matrix4x4.identity);
        }

        static float Noise(float seed) => Repeat(Sin(seed * 45.367f + 1.379f) * 3694.51f, 1);
        static Vector3 Radial(float angle) => new(Cos(angle), 0, Sin(angle));
        static Vector3 Unit(Vector3 v, Vector3 fallback) => v.sqrMagnitude < .000001f ? fallback : v.normalized;

        Vector3 Ground(Vector3 at)
        {
            at.y = floor.transform.position.y + floor.SampleHeight(at);
            return at;
        }
        void Vertex(Vector3 p, Vector3 n, float u, float v, Surface kind, float seed, Color dye)
        {
            points.Add(p);
            normals.Add(n);
            grain.Add(new Vector4(u, v, (float)kind, seed));
            pigments.Add(dye);
        }

        void Tri(int a, int b, int c)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        void Stitch(int steps)
        {
            int start = points.Count - (steps + 1) * 2;
            for (int i = start; i < start + steps; i++)
            {
                int j = i + 1 + steps;
                Tri(i, j, i + 1);
                Tri(j, j + 1, i + 1);
            }
        }

        // Transport the cross section through bends without rotating it toward the camera.
        void Section(Vector3 center, Vector3 tangent, ref Vector3 axis, float width, float depth,
            float progress, Surface kind, float seed, Color dye)
        {
            var dir = Unit(tangent, up);
            var y = Cross(dir, axis);
            if (y.sqrMagnitude < .00001f) y = Cross(dir, Abs(dir.y) < .94f ? up : right);
            y.Normalize();
            axis = Cross(y, dir);
            float inverse = width / Max(.0001f, depth);
            for (int i = 0; i <= 8; i++)
            {
                float a = circle[i].x, b = circle[i].y;
                var n = (axis * a + y * (b * inverse)).normalized;
                float bevel = kind == Surface.Mirror && i % 2 == 1 ? .78f : 1;
                if (kind == Surface.Wood)
                    bevel *= 1 + .124f * Sin(3 * a - seed + 7 * progress) + .086f * Sin(b * 8 + seed - 9 * progress);
                var q = center + (axis * (a * width) + y * (b * depth)) * bevel;
                Vertex(q, n, i / 8f, progress, kind, seed, dye);
            }
            if (progress > 0) Stitch(8);
        }

        // A two-ended, tapered solid with a swept ridge. The axis controls its widest face.
        internal void Carve(Vector3 start, Vector3 bow, Vector3 end, Vector3 axis, float width, float depth,
            Surface kind, float seed, Color dye, int steps = 5)
        {
            if (width < .001f || depth < .0001f || points.Count > 64000) return;
            var d = bow - start;
            var bend = end - bow - d;
            for (int i = 0; i <= steps; i++)
            {
                float f = i / (float)steps;
                float taper = i == 0 || i == steps ? 0 : Sqrt(f) * (1 - f) * 2.59f;
                if (kind == Surface.Wood) taper *= 1 + .12f * Sin(seed + f * 14);
                Section(start + (d * 2 + bend * f) * f, d + bend * f, ref axis,
                    width * taper, depth * taper, f, kind, seed, dye);
            }
        }

        void Strand(Vector3 start, Vector3 bow, Vector3 end, float radius, Color dye, float seed)
        {
            Carve(start, bow, end, right, radius, radius, Surface.Vein, seed, dye, 8);
        }

        void Orb(Vector3 at, float radius, Quaternion rotation, Surface kind, Color dye, float seed, int lat = 10)
        {
            if (radius < .003f || points.Count > 64000) return;
            int lon = lat * 2;
            for (int y = 0; y <= lat; y++)
            {
                float v = y / (float)lat;
                float r = Sin(v * PI), height = -Cos(v * PI);
                for (int x = 0; x <= lon; x++)
                {
                    float u = x / (float)lon;
                    var point = Radial(u * 2 * PI) * r + up * height;
                    float jitter = 1;
                    if (kind == Surface.Magma)
                    {
                        jitter += .089f * Sin(point.x * 6 + point.y * 4 - seed * 3) +
                            .054f * Cos(point.z * 5 - point.y * 7 + seed) +
                            .106f * (Noise((x % lon) * 7.15f + y + seed) - .5f) * r;
                    }
                    var n = rotation * point;
                    Vertex(at + n * (radius * jitter), n, u, v, kind, seed, dye);
                }
                if (y != 0) Stitch(lon);
            }
        }
    }
}

using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    // 검 손잡이와 칼끝이 지나간 자리를 월드 좌표에 남긴다. 궤적은 회전과 함께 따라 돌지 않는다.
    [DisallowMultipleComponent, RequireComponent(typeof(MeshRenderer), typeof(MeshFilter))]
    public sealed class BernRibbon : MonoBehaviour
    {
        struct Mark
        {
            internal Vector3 basePoint, length;
            internal float at;
        }

        const int Memory = 36, Segments = 48;
        readonly Mark[] samples = new Mark[Memory];
        readonly Vector3[] points = new Vector3[(Segments + 1) * 2];
        readonly Vector2[] coordinates = new Vector2[(Segments + 1) * 2];
        readonly int[] indices = new int[Segments * 6];
        MaterialPropertyBlock settings;
        MeshRenderer strip;
        Mesh mesh;
        int count;
        float time, energy, span;
        Vector3 previous;

        void Awake()
        {
            strip = GetComponent<MeshRenderer>();
            strip.enabled = false;
            settings = new MaterialPropertyBlock();
            mesh = new Mesh { name = "Bern · edge in flight" };
            mesh.MarkDynamic();
            for (int i = 0; i < Segments; i++)
            {
                int a = i * 2, index = i * 6;
                indices[index] = a;
                indices[index + 1] = a + 2;
                indices[index + 2] = a + 1;
                indices[index + 3] = a + 1;
                indices[index + 4] = a + 2;
                indices[index + 5] = a + 3;
            }
            mesh.vertices = points;
            mesh.uv = coordinates;
            mesh.triangles = indices;
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        void OnDisable() => Clear();

        void OnDestroy()
        {
            if (mesh) Destroy(mesh);
        }

        internal void Clear()
        {
            if (strip) strip.enabled = false;
            count = 0;
            energy = time = 0;
        }

        internal void Stroke(float step, Vector3 root, Vector3 edge, float life, float strength, float flame)
        {
            if (!mesh || step <= 0) return;
            time += step;
            while (count > 0 && time - samples[count - 1].at > span) count--;
            if (strength > .008f && (count == 0 || (edge - previous).sqrMagnitude > .0003f))
            {
                if (count > 0 && (edge - previous).sqrMagnitude > 24f) count = 0;
                span = Max(.04f, life);
                int last = Min(Memory - 1, count);
                for (int i = last; i > 0; i--) samples[i] = samples[i - 1];
                samples[0] = new Mark { basePoint = root, length = edge - root, at = time };
                count = last + 1;
                previous = edge;
                energy = Max(energy, strength);
            }
            if (count < 2)
            {
                strip.enabled = false;
                energy = strength;
                return;
            }
            float tail = samples[count - 1].at;
            float head = samples[0].at;
            float delay = Clamp01((time - head) / span);
            energy = Max(strength, energy - step * 1.32f);
            float opacity = energy * (1 - delay * delay) * SmoothStep(0, 1, (head - tail) / .049f);
            strip.enabled = opacity > .003f;
            if (!strip.enabled) return;
            var inward = transform.worldToLocalMatrix;
            int j = 0;
            for (int section = 0; section <= Segments; section++)
            {
                float u = (float)section / Segments, stamp = Lerp(head, tail, u);
                while (j + 2 < count && samples[j + 1].at > stamp) j++;
                var a = samples[Max(0, j - 1)];
                var b = samples[j];
                var c = samples[j + 1];
                var d = samples[Min(count - 1, j + 2)];
                float s = InverseLerp(b.at, c.at, stamp);
                Vector3 origin = Curve(a.basePoint, b.basePoint, c.basePoint, d.basePoint, s);
                Vector3 angle = Curve(a.length, b.length, c.length, d.length, s);
                Vector3 along = angle.normalized * Lerp(b.length.magnitude, c.length.magnitude, s);
                int n = section * 2;
                points[n] = inward.MultiplyPoint3x4(origin);
                points[n + 1] = inward.MultiplyPoint3x4(origin + along * 1.096f);
                float fade = Lerp(delay, 1, u);
                coordinates[n] = new Vector2(0, fade);
                coordinates[n + 1] = new Vector2(1, fade);
            }
            mesh.SetVertices(points, 0, points.Length, MeshUpdateFlags.DontRecalculateBounds);
            mesh.SetUVs(0, coordinates);
            mesh.RecalculateBounds();
            BernInk.Write(strip, settings, time, opacity, fire: flame);
        }

        static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            Vector3 inner = 2 * a - 5 * b + 4 * c - d;
            Vector3 outer = -a + 3 * (b - c) + d;
            return b + .5f * t * ((c - a) + t * (inner + t * outer));
        }
    }
}

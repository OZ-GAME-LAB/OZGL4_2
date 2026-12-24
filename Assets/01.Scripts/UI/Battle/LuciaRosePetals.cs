using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameLab.UI
{
    // 타격 하나에 메시 하나를 재사용한다. 꽃송이와 떨어지는 꽃잎은 같은 재질로 그린다.
    internal sealed class LuciaRosePetals
    {
        const int BloomCount = 10;
        const int Grid = 5;
        const int MaxPetals = BloomCount + 13;
        const int Vertices = MaxPetals * (Grid + 1) * (Grid + 1);

        readonly Mesh mesh;
        readonly MeshRenderer renderer;
        readonly List<Vector3> points = new(Vertices);
        readonly List<Vector4> uv = new(Vertices);
        readonly List<Color32> colors = new(Vertices);
        readonly List<int> indices = new(MaxPetals * Grid * Grid * 6);

        Matrix4x4 toLocal;
        Vector3 origin, normal, up, axis, side;
        float started, pixel, phase;
        int ticked;
        bool playing, dive, arrow, orb;

        public LuciaRosePetals(Transform parent, Material material)
        {
            var node = new GameObject("Lucia petals") { layer = parent.gameObject.layer };
            node.transform.SetParent(parent, false);
            mesh = new Mesh { name = "Rose petals" };
            mesh.MarkDynamic();
            node.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = node.AddComponent<MeshRenderer>();
            renderer.enabled = false;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.sharedMaterial = material;
        }

        public void Dispose() => Object.Destroy(mesh);

        public void Hide()
        {
            playing = false;
            renderer.enabled = false;
        }

        public void Show(Camera view, Vector3 point, ImpactPath path, int sequence)
        {
            if (!view) { Hide(); return; }
            var tr = view.transform;
            normal = -tr.forward;
            up = tr.up;
            pixel = view.orthographic ? view.orthographicSize / 540f :
                Vector3.Dot(point - tr.position, tr.forward) * Mathf.Tan(.5f * view.fieldOfView * Mathf.Deg2Rad) / 540f;
            // 월드 좌표로 만드는 장미와 꽃잎은 부모의 크기와 무관하므로 여기서 한 번만 줄인다.
            pixel *= LuciaContact.ImpactScale;
            origin = point + normal * (pixel * 13);
            dive = path == ImpactPath.Dive;
            arrow = path == ImpactPath.Shot;
            orb = path == ImpactPath.Magic;
            axis = (dive ? tr.right * .33f - up : tr.right * .69f + up * .67f).normalized;
            side = Vector3.Cross(axis, normal);
            phase = .63f * sequence + (orb ? .1782f : arrow ? .3702f : .1302f);
            toLocal = renderer.transform.worldToLocalMatrix;
            started = Time.time;
            ticked = -1;
            playing = true;
            Tick();
        }

        static float Ease(float t) => Mathf.SmoothStep(0f, 1f, t);
        static float Noise(int i, float key) => Mathf.Repeat(Mathf.Sin(31.83f * i + key * 72.335f) * 634.22f, 1);

        public void Tick()
        {
            if (!playing || ticked == Time.frameCount) return;
            ticked = Time.frameCount;
            float elapsed = Time.time - started + .009f;
            if (elapsed >= .72f) { Hide(); return; }
            points.Clear();
            uv.Clear();
            colors.Clear();
            indices.Clear();

            // 1080p 기준의 화면 거리로 계산한다. 바깥 꽃잎을 먼저 그려 안쪽 주름을 살린다.
            int loose = orb ? 13 : arrow ? 9 : 10;
            for (int i = BloomCount + loose - 1; i >= 0; i--)
                Petal(i, elapsed);

            renderer.enabled = points.Count != 0;
            if (!renderer.enabled) return;
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
        }

        void Petal(int i, float elapsed)
        {
            bool free = i >= BloomCount;
            float n = Noise(i + 1, 8.02f), m = Noise(i + 3, .82f), h = Noise(i + 5, 5.73f);
            float k = i / (BloomCount - 1f);
            float delay = free ? .017f + m * .089f : (orb ? .035f : .018f) + k * .012f;
            float life = free ? .358f + h * .248f : (orb ? .136f : .105f) + k * .042f;
            float t = (elapsed - delay) / life;
            if (t <= 0 || t >= 1) return;

            float launch = 1 - Mathf.Pow(1 - t, 3.6f);
            float alpha = Ease(t * (free ? 12 : 6.3f)) * Ease((1 - t) * (free ? 2.2f : 2.35f));
            float angle = i * 2.39996f + .26f * m + phase;
            float height, span, rotation, tilt, bank;
            Vector3 offset;

            if (free)
            {
                float path = angle;
                if (!orb)
                {
                    path = (h * 2 - 1) * (dive ? 1.34f : arrow ? .86f : 1.04f);
                    if (i % 4 == 2) path += Mathf.PI;
                }
                path += launch * (.58f + 1.04f * m) * (orb ? 1 : .34f);
                var shaft = axis * Mathf.Cos(path) + side * Mathf.Sin(path);
                var sweep = Vector3.Cross(shaft, normal);
                float reach = (43 + n * 93) * launch * (orb ? .9f : 1);
                offset = shaft * reach + sweep * ((m - .5f) * 34 * Mathf.Sin(t * 5)) +
                    normal * ((m - .52f) * 46 * launch + 5);
                offset += up * ((dive ? -.13f : .52f) * reach * (1 - t) - t * t * (52 + 44 * m));
                height = (4.5f + h * 3.9f) * (.74f + launch * .26f) * (1 - .42f * t * t);
                span = height * (.48f + .18f * n);
                rotation = angle + t * (n > .5f ? 1 : -1) * (2.3f + h * 5.6f);
                tilt = Mathf.Sin(4.3f * n + t * (7 + m * 8)) * 1.17f;
                bank = Mathf.Cos(angle + t * 6.7f) * .77f;
                alpha *= .76f + .19f * n;
            }
            else
            {
                float bud = orb ? .56f : arrow ? .43f : .45f;
                float open = Ease(t * 3.6f);
                float release = t * t * t * t;
                angle += .55f * launch + .69f * release + n * .12f;
                float radius = ((2 + k * 12.5f) * open + release * (k * 24 + m * 11)) * bud;
                var shaft = axis * Mathf.Cos(angle) + side * Mathf.Sin(angle);
                offset = shaft * radius + normal * (4 * (1 - k)) +
                    axis * (t * t * (dive ? 9 : 4)) - up * (4 + 8 * t);
                offset -= up * (Vector3.Dot(offset, up) * (orb ? .12f : .23f));
                height = (5.1f + k * 6.7f) * (.54f + .46f * open) * bud;
                span = height * (.75f + .2f * m);
                rotation = angle + .77f - .42f * k - 1.42f * release;
                tilt = .62f * (1 - open) + .53f * Mathf.Sin(angle);
                bank = -.86f + k * .55f + release * (m - .34f);
                alpha *= orb ? .84f : .75f;
            }

            var vertical = axis * Mathf.Cos(rotation) + side * Mathf.Sin(rotation);
            var horizontal = Vector3.Cross(normal, vertical);
            var dx = horizontal * Mathf.Cos(tilt) + normal * Mathf.Sin(tilt);
            var dy = vertical * Mathf.Cos(bank) + Vector3.Cross(vertical, dx) * Mathf.Sin(bank);
            Silk(origin + pixel * offset, dx, dy, span * pixel, height * pixel, 6.28f * n + t * 5.12f,
                .56f + .44f * Mathf.Cos(rotation + .53f), alpha);
        }

        // 월드 좌표를 메시 기준으로 바꿔 불티의 회전과 배율이 꽃잎에 두 번 적용되지 않게 한다.
        void Silk(Vector3 point, Vector3 dx, Vector3 dy, float width, float height, float turn, float shine, float alpha)
        {
            int first = points.Count;
            var face = Vector3.Cross(dx, dy).normalized;
            var center = toLocal.MultiplyPoint3x4(point);
            var across = toLocal.MultiplyVector(dx * width);
            var stem = toLocal.MultiplyVector(dy * height);
            var bend = toLocal.MultiplyVector(face * height);
            float light = .54f + .44f * Mathf.Sin(turn * .65f);
            float facing = Mathf.Abs(Vector3.Dot(face, normal));
            float glint = Mathf.Clamp01((.36f + .68f * shine) * (.52f + .58f * Mathf.Cos(turn * 1.57f)));
            var tint = (Color32)new Color(.32f + facing * .58f, glint, light, alpha);
            for (int row = 0; row <= Grid; row++)
            {
                float y = -.22f + 1.55f * row / Grid;
                for (int col = 0; col <= Grid; col++)
                {
                    float x = -1.26f + 2.52f * col / Grid;
                    float curl = x * x * .216f + .18f * (.54f - y) * (.54f - y) - .12f * x * y - .07f * Mathf.Sin(x * 4) * y;
                    points.Add(center + across * x + stem * (y - .51f) + bend * curl);
                    uv.Add(new Vector4(x, y, Mathf.Clamp01(1 - x * x + .13f * x), 0));
                    colors.Add(tint);
                    if (row == 0 || col == 0) continue;
                    int a = first + row * (Grid + 1) + col;
                    indices.Add(a - Grid - 2); indices.Add(a - 1); indices.Add(a - Grid - 1);
                    indices.Add(a - Grid - 1); indices.Add(a - 1); indices.Add(a);
                }
            }
        }
    }
}

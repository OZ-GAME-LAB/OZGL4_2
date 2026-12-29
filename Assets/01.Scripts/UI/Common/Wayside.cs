using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace GameLab.UI
{
    // The loading page and the small arena invitation keep their original graphics,
    // aspect fitting, edge feather, stencil and raycast behaviour.
    [DisallowMultipleComponent, RequireComponent(typeof(Graphic))]
    public sealed class Wayside : MonoBehaviour
    {
        [SerializeField] Material painting;
        [SerializeField] Material frame;

        static readonly int Clock = Shader.PropertyToID("_Seconds");
        static readonly int Surface = Shader.PropertyToID("_Surface");
        static readonly int Presentation = Shader.PropertyToID("_Presentation");

        Graphic view;
        UiRoot root;
        Material previous, paint, display;
        CommandBuffer render;
        Mesh layers;
        RenderTexture surface;
        bool ring, active;
        float time;

        // 대진표의 첫 초대장과 지도는 같은 원화, 메시, 셰이더를 쓴다.
        internal Texture2D RingArt => painting ? painting.mainTexture as Texture2D : null;

        internal void UseRing(Wayside source)
        {
            if (enabled && painting == source.painting && frame == source.frame) return;
            painting = source.painting;
            frame = source.frame;
            if (!enabled) enabled = true;
            else if (isActiveAndEnabled) Reconcile();
        }

        void OnEnable()
        {
            view = GetComponent<Graphic>();
            root = GetComponentInParent<UiRoot>();
            ring = view is Image || view is RunMapVista;
            Reconcile();
        }

        void OnDisable() => Release();

        bool Visible => painting && frame && view.mainTexture == painting.mainTexture &&
                        !(root && root.reduceMotion);

        void Reconcile()
        {
            Release();
            active = Visible;
            if (!active || !painting.shader.isSupported || !frame.shader.isSupported) return;
            previous = view.material;
            try
            {
                paint = new Material(painting) { hideFlags = HideFlags.DontSave };
                display = new Material(frame) { hideFlags = HideFlags.DontSave };
                layers = BuildMesh(ring);
                // The arena graphic is 536 x 302 at 1080p. Supersample to retain the
                // grille, stitches and sparks without allocating a full-size scene.
                int unit = ring ? 64 : 120;
                bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear &&
                              SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf);
                surface = new RenderTexture(16 * unit, 9 * unit, 0,
                    linear ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32,
                    linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB)
                {
                    name = "Illustration · " + painting.name, hideFlags = HideFlags.DontSave,
                    filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
                };
                if (!surface.Create()) { Release(); return; }
                render = new CommandBuffer { name = surface.name };
                render.SetRenderTarget(surface);
                render.DrawMesh(layers, Matrix4x4.identity, paint, 0, 0);
                time = 0;
                Paint();
                display.SetTexture(Surface, surface);
                display.SetFloat(Presentation, ring ? 2 : 1);
                view.material = display;
            }
            catch { Release(); throw; }
        }

        void Release()
        {
            if (view && display && view.material == display) view.material = previous;
            render?.Release();
            if (surface) { surface.Release(); Destroy(surface); }
            if (layers) Destroy(layers);
            if (paint) Destroy(paint);
            if (display) Destroy(display);
            render = null;
            surface = null;
            layers = null;
            display = paint = null;
        }

        void LateUpdate()
        {
            if (Visible != active) Reconcile();
            if (!surface) return;
            if (view is RunMapVista && (view.canvasRenderer.cull || !view.canvas || !view.canvas.isActiveAndEnabled ||
                view.canvasRenderer.GetInheritedAlpha() <= .001f || root && (root.IsBlocked || root.HasModal))) return;
            if (!surface.IsCreated() && !surface.Create()) { Release(); return; }
            float step = Time.captureDeltaTime > 0 ? Time.captureDeltaTime : Time.unscaledDeltaTime;
            time += Mathf.Min(.05f, step);
            Paint();
        }

        void Paint()
        {
            paint.SetFloat(Clock, time);
            Graphics.ExecuteCommandBuffer(render);
        }

        static Mesh BuildMesh(bool arena)
        {
            var vertices = new List<Vector3>(7100);
            var indices = new List<int>(37900);
            void Patch(int id, int columns = 1, int rows = 1)
            {
                for (int y = 0; y <= rows; y++)
                for (int x = 0; x <= columns; x++)
                {
                    int i = vertices.Count;
                    vertices.Add(new Vector3(x / (float)columns, y / (float)rows, id));
                    if (x == 0 || y == 0) continue;
                    indices.Add(i - columns - 2); indices.Add(i - columns - 1); indices.Add(i);
                    indices.Add(i); indices.Add(i - 1); indices.Add(i - columns - 2);
                }
            }
            Patch(0);
            if (arena)
            {
                Patch(1); Patch(2);                             // shafts and floor heat
                Patch(3, 27, 8); Patch(4, 29, 7);              // spectators at the back
                Patch(5, 22, 17); Patch(6, 14, 28);
                Patch(7, 24, 41);                              // three hanging standards
                for (int id = 20; id < 30; id++) Patch(id);    // brazier flames
                for (int id = 30; id < 40; id++) Patch(id);    // pools of light
                Patch(8, 24, 7); Patch(9, 19, 7);              // smoke
                for (int id = 100; id < 143; id++) Patch(id);  // embers
                for (int id = 11; id <= 14; id++) Patch(id, 26, 27);
                Patch(10, 49, 20);                            // banner on the near rail
                Patch(15); Patch(16);                          // stones in front of the crowd
                for (int id = 143; id < 156; id++) Patch(id);
            }
            else
            {
                for (int id = 46; id < 57; id++) Patch(id);
                Patch(57, 76, 2); Patch(58); Patch(59);
                Patch(40, 39, 6); Patch(41, 39, 6);
                Patch(1);                                      // beams behind the aqueduct
                Patch(2);                                      // stone arches
                Patch(42, 39, 6); Patch(43, 39, 6);
                Patch(3); Patch(4);                            // spring, reflected light
                Patch(6); Patch(5, 8, 8);                      // drifting leaf and its wake
                Patch(45, 29, 17); Patch(44, 49, 23);
                for (int id = 60; id < 80; id++) Patch(id);
                for (int id = 80; id < 87; id++) Patch(id, 7, 7);
            }
            var mesh = new Mesh { name = arena ? "Arena stands" : "Moonlit pass", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices, 0);
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}

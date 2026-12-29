// Generated for one illustration at a time. The host owns the artwork, shader and material.
// This class only owns its mesh, instance, render texture and command buffer. Use on the main thread.
using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameLab.Illustrations
{
    public sealed class LiveIllustration : IDisposable
    {
        private Mesh geometry;
        private (RenderTexture Surface, Func<double, bool, bool, bool, bool> Tick, Action Release) live;
        private bool closed;
        public string SceneId { get; private set; }
        public string Profile { get; private set; }
        public RenderTexture Surface => closed ? null : live.Surface;

        private LiveIllustration() {}

        // Use the original painting and its normalized UV rectangle. Keep the original UI as a fallback.
        public static LiveIllustration Open(string id, Material template, Texture painting, Rect crop, bool economy = false)
        {
            if (!painting || crop.width <= 0 || crop.height <= 0 || !(crop.xMin >= 0 && crop.yMin >= 0 &&
                crop.xMax <= 1.00001f && crop.yMax <= 1.00001f))
                throw new ArgumentException("Invalid painting or UV rectangle");
            if (!template || !template.shader || !template.shader.isSupported ||
                template.shader.name != "Hidden/GameLab/Illustration/" + id)
                throw new ArgumentException("Expected the verified shader and material for " + id);
            switch (id)
            {
                case "Summit":
                {
                    CheckTexture(template, "_Back");
                    CheckTexture(template, "_Cut");
                    CheckTexture(template, "_Breeze");
                    int[] patches = { 0, 116, 64, 1, 1, 1, 2, 1, 1, 3, 15, 5, 4, 13, 4, 5, 13, 4, 6, 34, 35, 7, 18, 15, 8, 1, 1, 9, 1, 1, 10, 72, 35, 11, 54, 89, 12, 32, 41, 13, 1, 1, 14, 1, 1, 15, 9, 11, 16, 1, 1, 17, 20, 19, 18, 25, 9, 19, 24, 7, 20, 1, 1, 21, 55, 36, 22, 47, 32, 30, 1, 1, 31, 1, 1, 32, 1, 1, 33, 1, 1, 34, 1, 1, 35, 1, 1, 36, 1, 1, 37, 1, 1, 38, 1, 1, 39, 1, 1, 40, 1, 1, 41, 1, 1, 42, 1, 1, 43, 1, 1, 44, 1, 1, 45, 1, 1, 46, 1, 1, 47, 1, 1, 48, 1, 1, 49, 1, 1, 50, 1, 1, 51, 1, 1, 52, 1, 1, 53, 1, 1, 54, 1, 1, 55, 1, 1, 56, 1, 1, 57, 1, 1, 58, 1, 1, 59, 1, 1, 60, 1, 1, 61, 1, 1, 62, 1, 1, 63, 1, 1, 64, 1, 1, 65, 1, 1, 66, 1, 1, 67, 1, 1, 70, 4, 3, 71, 4, 3, 72, 4, 3, 73, 4, 3, 74, 4, 3, 75, 4, 3 };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "lite8", 1920, 1080, 30, false, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "native8", 1920, 1080, 60, false, false);
                }
                case "Loaf":
                {
                    CheckTexture(template, "_Back");
                    CheckTexture(template, "_Cut");
                    int[] patches = { 0, 1, 1, 1, 1, 1, 2, 1, 1, 3, 8, 19, 4, 101, 74, 5, 84, 12, 6, 84, 24, 7, 84, 21, 8, 92, 16, 9, 1, 1, 10, 1, 1, 11, 1, 1, 12, 1, 1, 13, 1, 1, 14, 1, 1, 15, 57, 42, 16, 18, 12, 17, 17, 15, 18, 1, 1, 19, 1, 1, 20, 1, 1, 21, 1, 1, 22, 1, 1, 23, 1, 1, 24, 1, 1, 25, 1, 1, 26, 1, 1, 27, 1, 1, 28, 1, 1, 29, 1, 1, 30, 1, 1, 31, 1, 1, 32, 1, 1, 33, 1, 1, 34, 1, 1, 35, 1, 1, 36, 1, 1, 37, 1, 1, 38, 1, 1, 39, 1, 1, 40, 1, 1, 41, 1, 1, 42, 1, 1 };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "lite8", 1920, 1080, 30, false, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "native8", 1920, 1080, 60, false, false);
                }
                case "Linen":
                {
                    CheckTexture(template, "_Back");
                    CheckTexture(template, "_Cut");
                    int[] patches = { 0, 1, 1, 1, 1, 1, 2, 1, 1, 3, 1, 1, 4, 1, 1, 5, 1, 1, 6, 8, 24, 7, 8, 26, 8, 8, 22, 9, 1, 1, 10, 92, 25, 11, 5, 29, 12, 5, 27, 13, 1, 1, 14, 1, 1, 15, 19, 31, 16, 1, 1, 17, 1, 1, 18, 1, 1, 19, 1, 1, 20, 1, 1, 21, 1, 1, 22, 1, 1, 23, 1, 1, 24, 1, 1, 25, 1, 1, 26, 1, 1, 27, 1, 1, 28, 1, 1, 29, 1, 1, 30, 1, 1, 31, 1, 1, 32, 1, 1, 33, 1, 1, 34, 1, 1, 35, 1, 1, 36, 1, 1, 37, 1, 1, 38, 1, 1, 39, 1, 1, 40, 1, 1, 41, 1, 1, 42, 1, 1, 43, 1, 1, 44, 1, 1, 45, 1, 1, 46, 1, 1, 47, 1, 1, 48, 1, 1, 49, 1, 1, 50, 1, 1, 51, 1, 1, 52, 1, 1, 53, 1, 1, 54, 1, 1, 55, 1, 1, 56, 1, 1, 57, 1, 1, 58, 1, 1, 59, 1, 1, 60, 1, 1, 61, 1, 1, 62, 1, 1, 63, 1, 1, 64, 1, 1, 65, 1, 1, 66, 1, 1, 67, 1, 1, 68, 1, 1 };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "lite8", 1920, 1080, 30, false, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "native8", 1920, 1080, 60, false, false);
                }
                case "Predator":
                {
                    CheckTexture(template, "_Back");
                    CheckTexture(template, "_Cut");
                    int[] patches = { 0, 110, 78, 1, 1, 1, 2, 34, 18, 3, 64, 16, 4, 70, 17, 5, 74, 7, 6, 76, 22, 7, 76, 16, 8, 9, 22, 9, 12, 30, 10, 1, 1, 11, 1, 1, 12, 1, 1, 20, 1, 1, 21, 1, 1, 22, 1, 1, 23, 1, 1, 24, 1, 1, 25, 1, 1, 26, 1, 1, 27, 1, 1, 28, 1, 1, 29, 1, 1, 30, 1, 1, 31, 1, 1, 32, 1, 1, 33, 1, 1, 34, 1, 1, 35, 1, 1, 36, 1, 1, 37, 1, 1, 38, 1, 1, 39, 1, 1, 40, 1, 1, 41, 1, 1, 42, 1, 1, 43, 1, 1, 44, 1, 1 };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "lite8", 1920, 1080, 30, false, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "native8", 1920, 1080, 60, false, false);
                }
                case "Quill":
                {
                    CheckTexture(template, "_Back");
                    CheckTexture(template, "_Cut");
                    CheckTexture(template, "_Ink");
                    CheckTexture(template, "_Moves");
                    int[] patches = { 0, 60, 38, 1, 17, 17, 2, 1, 1, 3, 1, 1, 4, 1, 1, 5, 1, 1, 6, 1, 1, 7, 1, 1, 8, 1, 1, 9, 1, 1, 10, 32, 12, 11, 1, 1, 12, 78, 42, 13, 57, 40, 14, 1, 1, 15, 80, 58, 16, 1, 1, 17, 1, 1, 18, 1, 1, 20, 1, 1, 21, 1, 1, 22, 1, 1, 23, 1, 1, 24, 1, 1, 25, 1, 1, 26, 1, 1, 27, 1, 1, 28, 1, 1, 29, 1, 1, 30, 1, 1, 31, 1, 1, 32, 1, 1, 33, 1, 1, 34, 1, 1, 35, 1, 1, 36, 1, 1, 37, 1, 1, 38, 1, 1, 39, 1, 1, 40, 1, 1, 41, 1, 1, 42, 1, 1, 43, 1, 1, 44, 1, 1, 45, 1, 1, 46, 1, 1, 47, 1, 1, 48, 1, 1, 49, 1, 1, 50, 1, 1, 51, 1, 1, 52, 1, 1 };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "lite8", 1920, 1080, 30, false, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "native8", 1920, 1080, 60, false, false);
                }
                default: throw new ArgumentOutOfRangeException(nameof(id));
            }
        }

        private static void CheckTexture(Material source, string property)
        {
            if (!source.HasProperty(property) || !source.GetTexture(property))
                throw new ArgumentException("Missing illustration texture " + property);
        }

        private static LiveIllustration Prepare(string id, Material template, Texture painting, Rect crop,
            float period, int[] patches, string profile, int width, int height, int rate, bool hdr, bool reduce)
        {
            var view = new LiveIllustration {SceneId = id, Profile = profile};
            try
            {
                view.geometry = CreateMesh(patches, reduce);
                view.live = OpenIllustration(view.geometry, template, width, height, period, rate, hdr, painting, crop);
                return view;
            }
            catch
            {
                view.Dispose();
                throw;
            }
        }

        // Returns the original-image signal (null) when inactive. Bind the texture and unit UV only
        // when the returned reference has changed. Advance on a monotonic, unscaled clock.
        public RenderTexture Frame(double now, bool visible, bool reduceMotion, bool force = false)
        {
            if (closed) return null;
            if (double.IsNaN(now) || double.IsInfinity(now)) throw new ArgumentOutOfRangeException(nameof(now));
            live.Tick(now, visible, reduceMotion, force);
            return visible && !reduceMotion ? live.Surface : null;
        }

        public void Dispose()
        {
            if (closed) return;
            closed = true;
            try { live.Release?.Invoke(); }
            finally
            {
                live = default;
                if (geometry)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(geometry);
                    else UnityEngine.Object.DestroyImmediate(geometry);
                }
                geometry = null;
            }
        }

        private static Mesh CreateMesh(int[] patches, bool reduce)
        {
            int count = 0, indexCount = 0;
            for (int k = 0; k < patches.Length; k += 3)
            {
                for (int a = k + 1; a <= k + 2; a++)
                    if (reduce && patches[a] >= 8) patches[a] = (patches[a] * 3 + 4) / 5;
                int x = patches[k + 1], y = patches[k + 2];
                count += (x + 1) * (y + 1);
                indexCount += 6 * x * y;
            }
            if (count > 65534 && !SystemInfo.supports32bitsIndexBuffer)
                throw new NotSupportedException("Use the original painting on this device");
            var vertices = new Vector3[count];
            var indices = new int[indexCount];
            int v = 0, t = 0;
            for (int k = 0; k < patches.Length; k += 3)
            {
                int id = patches[k], dx = patches[k + 1], dy = patches[k + 2];
                for (int y = 0; y <= dy; y++) for (int x = 0; x <= dx; x++)
                {
                    int i = v++;
                    vertices[i] = new Vector3(x / (float)dx, y / (float)dy, id);
                    if (x == 0 || y == 0) continue;
                    indices[t++] = i - dx - 2;
                    indices[t++] = i - dx - 1;
                    indices[t++] = i;
                    indices[t++] = i;
                    indices[t++] = i - 1;
                    indices[t++] = i - dx - 2;
                }
            }
            var mesh = new Mesh {hideFlags = HideFlags.HideAndDontSave, name = "Illustration patches"};
            try
            {
                mesh.indexFormat = count > 65534 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.SetVertices(vertices);
                mesh.SetTriangles(indices, 0, false);
                mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4096);
                mesh.UploadMeshData(true);
                return mesh;
            }
            catch
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(mesh);
                else UnityEngine.Object.DestroyImmediate(mesh);
                throw;
            }
        }

        // Place this method inside the owner of one visible illustration.
        // The owner keeps the mesh alive, binds Surface only while active and restores the original image before Release.
        // Tick takes monotonic seconds, visible, reduced motion, force refresh. Set start and end on the main thread.
        static (UnityEngine.RenderTexture Surface, System.Func<double,bool,bool,bool,bool> Tick, System.Action Release)
        OpenIllustration(UnityEngine.Mesh geometry, UnityEngine.Material source,
                         int width, int height, float seconds, int rate, bool hdr,
                         UnityEngine.Texture original = null, UnityEngine.Rect? crop = null)
        {
            if (!geometry || !source || !source.shader || !source.shader.isSupported ||
                width < 1 || height < 1 || seconds <= 0 || rate < 1)
                throw new System.ArgumentException("Invalid illustration surface");
            var format = hdr ? UnityEngine.RenderTextureFormat.ARGBHalf : UnityEngine.RenderTextureFormat.ARGB32;
            if (!UnityEngine.SystemInfo.SupportsRenderTextureFormat(format))
                throw new System.NotSupportedException("Use the original illustration on this device");
            var space = hdr ? UnityEngine.RenderTextureReadWrite.Linear : UnityEngine.RenderTextureReadWrite.sRGB;
            var surface = new UnityEngine.RenderTexture(width, height, 0, format, space)
            {
                hideFlags = UnityEngine.HideFlags.HideAndDontSave, name = "Illustration surface",
                wrapMode = UnityEngine.TextureWrapMode.Clamp, filterMode = UnityEngine.FilterMode.Bilinear,
                useMipMap = false, autoGenerateMips = false, antiAliasing = 1
            };
            var instance = new UnityEngine.Material(source) { hideFlags = UnityEngine.HideFlags.HideAndDontSave };
            var command = new UnityEngine.Rendering.CommandBuffer { name = "Draw active illustration" };
            int time = UnityEngine.Shader.PropertyToID("_Seconds");
            bool disposed = false, resume = true;
            double previous = 0, cursor = 0, next = 0;
            double interval = 1.0 / rate;
            void Release()
            {
                if (disposed) return;
                disposed = true;
                command.Release();
                if (surface) surface.Release();
                if (UnityEngine.Application.isPlaying)
                {
                    if (surface) UnityEngine.Object.Destroy(surface);
                    if (instance) UnityEngine.Object.Destroy(instance);
                }
                else
                {
                    if (surface) UnityEngine.Object.DestroyImmediate(surface);
                    if (instance) UnityEngine.Object.DestroyImmediate(instance);
                }
            }
            void Prepare()
            {
                if (!surface.IsCreated() && !surface.Create()) throw new System.InvalidOperationException("Could not allocate illustration surface");
                command.Clear();
                command.SetRenderTarget(surface);
                command.ClearRenderTarget(false, true, UnityEngine.Color.clear);
                command.DrawMesh(geometry, UnityEngine.Matrix4x4.identity, instance, 0, 0);
            }
            try
            {
                instance.SetFloat("_Period", seconds);
                if (original)
                {
                    var rect = crop ?? new UnityEngine.Rect(0, 0, 1, 1);
                    instance.SetTexture("_Source", original);
                    instance.SetVector("_Tile", new UnityEngine.Vector4(rect.x, rect.y, rect.width, rect.height));
                    instance.SetVector("_InspectView", UnityEngine.Vector4.zero);
                }
                Prepare();
            }
            catch { Release(); throw; }
            bool Tick(double now, bool visible, bool reduceMotion, bool force)
            {
                if (disposed || !geometry || !instance || !surface) return false;
                if (!visible || reduceMotion) { resume = true; return false; }
                bool lost = !surface.IsCreated();
                if (lost) Prepare();
                if (resume || now < previous)
                {
                    next = now;
                    previous = now;
                    resume = false;
                }
                cursor = (cursor + System.Math.Min(now - previous, .125)) % seconds;
                previous = now;
                if (!lost && !force && now + 1e-7 < next) return false;
                if (now + 1e-7 >= next)
                    next += interval * (1 + System.Math.Floor((now + 1e-7 - next) / interval));
                instance.SetFloat(time, (float)cursor);
                UnityEngine.Graphics.ExecuteCommandBuffer(command);
                return true;
            }
            return (surface, Tick, Release);
        }
    }
}

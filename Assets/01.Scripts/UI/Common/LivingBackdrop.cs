using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 원본이 같은 화면에서만 동작한다. 배경을 공유하는 다른 사건은 RawImage를 그대로 쓴다.
    [DisallowMultipleComponent, RequireComponent(typeof(RawImage))]
    public sealed class LivingBackdrop : MonoBehaviour
    {
        [SerializeField] Material[] paintings;
        [SerializeField] CanvasGroup visibility;

        enum Scene { Crossroads, Astrolabe, MoonPool, Waiting }
        static readonly int Motion = Shader.PropertyToID("_Motion");
        static readonly int Look = Shader.PropertyToID("_Look");
        static readonly int Action = Shader.PropertyToID("_Action");

        static readonly int Lamps = Shader.PropertyToID("_Lamps");
        static readonly int Lift = Shader.PropertyToID("_Lift");
        RoadView.Pick[] lanterns;
        Vector4 glow;

        RawImage image;
        Texture original;
        UiRoot root;
        Scene scene;
        Material brush;
        RenderTexture canvas;
        Mesh relief;
        CommandBuffer draw;
        Vector2 gaze;
        bool reduced;
        float time, lastInput, eventTime, strength, focus, eventX;

        void OnEnable()
        {
            image = GetComponent<RawImage>();
            root = GetComponentInParent<UiRoot>();
            Bind();
        }

        void OnDisable() => Release();

        void Bind()
        {
            Release();
            original = image.texture;
            reduced = root && root.reduceMotion;
            if (!original || !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGB32)) return;
            foreach (var painting in paintings)
            {
                if (!painting || painting.mainTexture != original || !painting.shader.isSupported) continue;
                try
                {
                    scene = (Scene)painting.GetInt("_Scene");
                    // 모션을 줄여도 갈림길의 검과 깃발은 같은 자리에 둔다. 첫 프레임만 그린다.
                    if (reduced && scene != Scene.Crossroads) continue;
                    brush = new Material(painting) { hideFlags = HideFlags.DontSave };
                    relief = BuildMesh(scene);
                    // Small alphas in lantern falloff quantize visibly on 8-bit blend targets.
                    bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear &&
                                  SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf);
                    canvas = new RenderTexture(1920, 1080, 0,
                        linear ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32,
                        linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB)
                    {
                        name = "Illustration · " + original.name, hideFlags = HideFlags.DontSave,
                        filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
                    };
                    if (!canvas.Create()) { Release(); return; }
                    draw = new CommandBuffer { name = canvas.name };
                    draw.SetRenderTarget(canvas);
                    draw.DrawMesh(relief, Matrix4x4.identity, brush, 0, 0);
                    LightSpill(draw, canvas, brush);
                    if (scene == Scene.MoonPool)
                    {
                        lanterns = GetComponentInParent<RoadView>()?.lamps;
                        glow = Vector4.zero;
                    }
                    time = focus = strength = 0;
                    lastInput = eventTime = -100;
                    eventX = 1100;
                    gaze = scene == Scene.Waiting ? new Vector2(1214, 340) : new Vector2(862, 336);
                    Paint(0);
                    image.texture = canvas;
                }
                catch { Release(); throw; }
                return;
            }
        }

        static readonly int Highlights = Shader.PropertyToID("_LivingHighlights");
        static readonly int Diffusion = Shader.PropertyToID("_LivingDiffusion");

        static void LightSpill(CommandBuffer cmd, RenderTexture target, Material mat)
        {
            cmd.GetTemporaryRT(Highlights, target.width / 4, target.height / 4, 0, FilterMode.Bilinear,
                target.format, RenderTextureReadWrite.Linear);
            cmd.GetTemporaryRT(Diffusion, target.width / 8, target.height / 8, 0, FilterMode.Bilinear,
                target.format, RenderTextureReadWrite.Linear);
            cmd.Blit(target, Highlights, mat, 1);
            cmd.Blit(Highlights, Diffusion, mat, 2);
            cmd.Blit(Diffusion, target, mat, 3);
            cmd.ReleaseTemporaryRT(Diffusion);
            cmd.ReleaseTemporaryRT(Highlights);
        }

        void Release()
        {
            if (image && canvas && image.texture == canvas) image.texture = original;
            draw?.Release();
            draw = null;
            if (canvas) { canvas.Release(); Destroy(canvas); }
            if (relief) Destroy(relief);
            if (brush) Destroy(brush);
            brush = null;
            canvas = null;
            relief = null;
            lanterns = null;
        }

        // 결과나 확률은 읽지 않는다. 실제 선택과 동전 착지 시점에만 빛과 물결을 보낸다.
        internal void Respond(float x, float amount)
        {
            if (!brush) return;
            eventX = Mathf.Clamp(x * (1672f / 1920), 740, 1400);
            eventTime = time;
            strength = amount;
        }

        void LateUpdate()
        {
            if (reduced != (root && root.reduceMotion) || image.texture != (canvas ? (Texture)canvas : original)) Bind();
            if (!brush || visibility && visibility.alpha <= 0 || root && root.IsBlocked) return;
            if (!canvas.IsCreated())
            {
                if (!canvas.Create()) { Release(); return; }
                if (reduced) Paint(0);
            }
            if (reduced) return;
            float step = Time.captureDeltaTime > 0 ? Time.captureDeltaTime : Time.unscaledDeltaTime;
            Paint(Mathf.Min(.05f, step));
        }

        bool Track(out Vector2 point)
        {
            point = default;
            var pointer = Pointer.current;
            if (pointer == null) return false;
            var display = image.canvas;
            var camera = display && display.renderMode != RenderMode.ScreenSpaceOverlay ? display.worldCamera : null;
            var rect = image.rectTransform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, pointer.position.ReadValue(), camera, out var p)
                || !rect.rect.Contains(p)) return false;
            if (pointer.delta.ReadValue().sqrMagnitude > .01f || pointer.press.wasPressedThisFrame) lastInput = time;
            if (time - lastInput > 3.1f) return false;
            point = Rect.PointToNormalized(rect.rect, p);
            point.y = 1 - point.y;
            if (scene == Scene.Waiting && pointer.press.wasPressedThisFrame &&
                point.x > .58f && point.x < .85f && point.y > .23f && point.y < .78f)
                Respond(0, 1);
            return true;
        }

        static float Blink(float distance) => Mathf.SmoothStep(0, 1,
            Mathf.Clamp01(1.18f - Mathf.Abs(distance) * (distance < 0 ? 12 : 6.1f)));

        void Paint(float step)
        {
            time += step;
            float age = time - eventTime;
            float cycle = time % 14.67f;
            float blink = Mathf.Max(Blink(cycle - 2.62f), Blink(cycle - 11.93f));
            blink = Mathf.Max(blink, Mathf.Max(Blink(cycle - 7.32f), .77f * Blink(cycle - 7.69f)));
            if (scene == Scene.Waiting || scene == Scene.Crossroads)
            {
                Vector2 cursor = default;
                bool tracking = step > 0 && Track(out cursor);
                bool left = cycle > .58f && cycle < 3.95f || cycle > 6.31f && cycle < 9.26f || cycle > 12.14f;
                var target = gaze;
                if (scene == Scene.Waiting)
                {
                    // 발소리 쪽을 흘겨보다 마우스를 따라간다. 기울어진 눈매를 따라 시선을 옮긴다.
                    float dx = tracking ? Mathf.Clamp((cursor.x - .71f) * 3.9f, -1, 1) : left ? -.91f : .65f;
                    float dy = tracking ? Mathf.Clamp((cursor.y - .39f) * 3, -1, 1) : left ? -.41f : -.69f;
                    float hold = age < 2 ? Mathf.Sin(age * 3.7f) * Mathf.Exp(-age * 1.8f) : 0;
                    target.x = 1192 + dx * 39 + 2.2f * Mathf.Sin(time * 2.32f) - hold * 28;
                    target.y = 363 - (target.x - 1192) * .39f + dy * 13 + Mathf.Sin(3.5f * time) * 1.1f;
                    blink = Mathf.Max(blink, Blink(age - .115f));
                }
                else
                {
                    float side = tracking ? Mathf.Clamp((cursor.x - .5f) * 4, -1, 1) : 0;
                    focus = Mathf.Lerp(focus, side, 1 - Mathf.Exp(-step * 3.6f));
                    target.x = 853 + 9.1f * (tracking ? side : left ? -.89f : 1);
                    target.y = 336.2f + (tracking ? (cursor.y - .5f) * 4 : .56f * Mathf.Sin(time * 2.2f));
                }
                gaze = Vector2.Lerp(gaze, target, 1 - Mathf.Exp(-step * 13));
            }
            if (lanterns != null)
            {
                // Only reflect what is already visible. No roll state enters the painting.
                Vector4 lift = Vector4.zero;
                for (int i = 0; i < Mathf.Min(lanterns.Length, 4); i++)
                {
                    var lamp = lanterns[i];
                    if (lamp == null || !lamp.art || !lamp.button) continue;
                    lift[i] = lamp.art.rectTransform.anchoredPosition.y * (941f / 1080);
                    float target = lamp.light && lamp.light.enabled ? 1 : lamp.button.interactable ? .52f : 0;
                    glow[i] = Mathf.MoveTowards(glow[i], target, step * 2.9f);
                }
                brush.SetVector(Lamps, glow);
                brush.SetVector(Lift, lift);
            }
            float pulse = age < 5 ? Mathf.Sin(Mathf.Min(1, age * 6) * 1.57f) * Mathf.Exp(-age * 1.67f) * strength : 0;
            brush.SetVector(Motion, new Vector4(time, focus, pulse, blink));
            brush.SetVector(Look, new Vector4(gaze.x, gaze.y, 0, 0));
            brush.SetVector(Action, new Vector4(age, eventX, strength, 0));
            Graphics.ExecuteCommandBuffer(draw);
        }

        // 각 조각의 UV와 번호를 한 번 올리고, 매 프레임 GPU에서 관절과 원근을 계산한다.
        static Mesh BuildMesh(Scene scene)
        {
            var vertices = new List<Vector3>(scene == Scene.Crossroads ? 11000 : 6200);
            var indices = new List<int>(vertices.Capacity * 6);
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
            switch (scene)
            {
                case Scene.Crossroads:
                    // Sky and branching discharge, behind the castle and its flag.
                    Patch(1);
                    for (int i = 2; i < 7; i++) Patch(i, 1, i == 2 ? 87 : 43);
                    Patch(25); Patch(7, 21, 42);
                    // The rooted oak, two branch joints and the foremost cluster.
                    Patch(8, 59, 39);
                    for (int i = 9; i < 12; i++) Patch(i, 32, 11);
                    for (int i = 40; i <= 43; i++) Patch(i);
                    Patch(12, 32, 23); Patch(23, 16, 9);
                    // Feet, shield, sword behind the fingers, arm, hair, backpack and tassel.
                    Patch(13, 24, 50);
                    Patch(14, 10, 24); Patch(24); Patch(15, 10, 25);
                    Patch(16, 32, 24); Patch(17, 17, 19); Patch(18, 6, 15);
                    Patch(19, 32, 5); Patch(20, 32, 5);
                    Patch(21); Patch(22);
                    for (int i = 200; i < 208; i++) Patch(i, 6, 5);
                    break;
                case Scene.Astrolabe:
                    Patch(1);                                      // shaft under the canopy
                    Patch(2, 44, 14);
                    for (int i = 3; i <= 5; i++) Patch(i, 4, 17); // suspended lamps
                    for (int i = 40; i <= 43; i++) Patch(i);
                    Patch(6);
                    for (int i = 7; i <= 9; i++) Patch(i, 80, 4); // brass, far side
                    for (int i = 10; i < 16; i++) Patch(i, 1, 2); // twelve gemstone facets
                    for (int i = 16; i <= 18; i++) Patch(i, 80, 4);
                    for (int i = 19; i <= 28; i++) Patch(i);
                    for (int i = 29; i <= 31; i++) Patch(i, 1, 21);
                    break;
                case Scene.MoonPool:
                    Patch(1);                                      // lunar disc
                    for (int i = 2; i <= 4; i++) Patch(i, 26, 5); // wisps cross the moon
                    Patch(5, 49, 18); Patch(6, 35, 13); Patch(7, 37, 12);
                    Patch(8);                                      // surface and reflections
                    for (int i = 9; i < 13; i++) Patch(i);         // light behind each lamp
                    for (int i = 13; i < 23; i++) Patch(i);
                    for (int i = 23; i < 29; i++) Patch(i);
                    for (int i = 40; i <= 49; i++) Patch(i);
                    break;
                case Scene.Waiting:
                    // The traveller recedes into the forest. The pool of light remains.
                    Patch(19); Patch(1); Patch(2); Patch(18);
                    Patch(3, 10, 35); Patch(4, 10, 35); Patch(5, 27, 33);
                    for (int i = 6; i <= 9; i++) Patch(i);
                    Patch(10); Patch(40);
                    Patch(11, 37, 9); Patch(12, 37, 9);
                    Patch(13, 47, 58); Patch(14); Patch(15); Patch(16);
                    Patch(17);                                     // near wheel occludes the bag
                    break;
            }
            for (int i = 100; i < 135; i++) Patch(i);
            var mesh = new Mesh { name = "Illustration relief", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices, 0);
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}

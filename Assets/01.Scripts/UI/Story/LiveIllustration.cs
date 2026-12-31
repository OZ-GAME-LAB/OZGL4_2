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
                case "Zenith":
                {
                    CheckTexture(template, "_Behind");
                    CheckTexture(template, "_Maple");
                    CheckTexture(template, "_StencilArt");
                    int[] patches = { 0, 1, 1, 1, 1, 1, 2, 1, 1, 3, 1, 1, 4, 1, 1, 5, 28, 16, 6, 56, 20, 7, 40, 18, 8, 27, 14, 9, 1, 1, 10, 1, 1, 11, 48, 1, 12, 48, 1, 13, 48, 1, 14, 1, 1, 15, 1, 1, 16, 1, 1, 17, 1, 1, 18, 1, 1, 19, 1, 1, 20, 1, 1, 21, 1, 1, 22, 1, 1, 23, 1, 1, 24, 1, 1, 25, 1, 1, 26, 1, 1, 27, 20, 26, 28, 84, 4, 29, 84, 4, 30, 1, 1, 31, 1, 1, 32, 84, 4, 33, 84, 4, 34, 1, 1, 35, 1, 1, 36, 1, 1, 37, 1, 1, 38, 1, 1, 39, 1, 1, 40, 7, 19, 41, 7, 19, 42, 7, 19, 43, 7, 19, 44, 7, 19, 45, 1, 1, 46, 1, 1, 47, 1, 1, 48, 1, 1, 49, 1, 1, 50, 1, 1, 51, 1, 1, 52, 27, 9, 53, 31, 10, 54, 22, 8, 55, 1, 1, 56, 26, 50, 57, 44, 17, 58, 61, 33, 59, 35, 21, 60, 32, 20, 61, 6, 4, 62, 6, 4, 63, 6, 4, 64, 6, 4, 65, 6, 4, 66, 6, 4, 67, 6, 4, 68, 6, 4, 69, 6, 4, 70, 6, 4, 71, 6, 4, 72, 6, 4, 73, 6, 4, 74, 1, 1, 75, 1, 1, 76, 1, 1, 77, 1, 1, 78, 1, 1, 79, 1, 1, 80, 1, 1, 81, 1, 1, 82, 1, 1, 83, 1, 1, 84, 1, 1, 85, 1, 1, 86, 1, 1, 87, 1, 1, 88, 1, 1, 89, 1, 1, 90, 1, 1, 91, 1, 1, 92, 1, 1, 93, 1, 1, 94, 1, 1, 95, 1, 1 };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "lite8", 1920, 1080, 30, false, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "native8", 1920, 1080, 60, false, false);
                }
                case "Starlight":
                {
                    CheckTexture(template, "_Behind");
                    CheckTexture(template, "_StencilArt");
                    int[] patches = { 0, 1, 1, 1, 1, 1, 2, 1, 1, 3, 1, 1, 4, 1, 1, 5, 1, 1, 6, 1, 1, 7, 1, 1, 8, 1, 1, 9, 1, 1, 10, 1, 1, 11, 1, 1, 12, 1, 1, 13, 1, 1, 14, 1, 1, 15, 1, 1, 16, 1, 1, 17, 1, 1, 18, 23, 2, 19, 1, 1, 20, 23, 2, 21, 1, 1, 22, 1, 1, 23, 1, 1, 24, 1, 1, 25, 1, 1, 26, 1, 1, 27, 1, 1, 28, 1, 1, 29, 1, 1, 30, 1, 1, 31, 1, 1, 32, 1, 1, 33, 1, 1, 34, 1, 1, 35, 15, 12, 36, 15, 12, 37, 15, 12, 38, 95, 48, 39, 20, 18, 40, 17, 16, 45, 1, 1, 46, 1, 1, 47, 1, 1, 48, 1, 1, 49, 1, 1, 50, 1, 1, 51, 1, 1, 52, 1, 1, 53, 1, 1, 54, 1, 1, 55, 1, 1, 56, 1, 1, 57, 1, 1, 58, 1, 1, 59, 1, 1, 60, 1, 1, 61, 1, 1, 62, 1, 1, 63, 1, 1, 64, 1, 1, 65, 1, 1, 66, 1, 1 };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "lite8", 1920, 1080, 30, false, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "native8", 1920, 1080, 60, false, false);
                }
                case "Afterglow":
                {
                    CheckTexture(template, "_Behind");
                    CheckTexture(template, "_Moth");
                    CheckTexture(template, "_Cut");
                    CheckTexture(template, "_Fold");
                    int[] patches =
                    {
                        0, 1, 1, 1, 1, 1,
                        2, 21, 25, 3, 17, 29,
                        4, 1, 1, 5, 1, 1,
                        6, 1, 1, 7, 1, 1,
                        8, 31, 27, 9, 32, 29,
                        10, 1, 1, 60, 1, 1, 61, 1, 1, 62, 1, 1, 63, 1, 1, 64, 1, 1, 65, 1, 1, 66, 1, 1, 67, 1, 1, 68, 1, 1, 69, 1, 1, 70, 1, 1, 71, 1, 1, 72, 1, 1, 73, 1, 1, 74, 1, 1, 75, 1, 1, 76, 1, 1, 77, 1, 1, 78, 1, 1, 79, 1, 1, 80, 1, 1, 81, 1, 1, 82, 1, 1, 83, 1, 1, 84, 1, 1, 85, 1, 1, 86, 1, 1, 87, 1, 1, 88, 1, 1, 89, 1, 1, 90, 1, 1, 91, 1, 1, 92, 1, 1, 93, 1, 1, 94, 1, 1,
                        11, 1, 1, 12, 1, 1, 13, 1, 1,
                        14, 18, 32, 15, 1, 1,
                        16, 1, 1, 17, 1, 1,
                        20, 35, 3, 21, 35, 3, 22, 35, 3, 23, 35, 3,
                        24, 35, 4, 25, 35, 4, 26, 35, 4, 27, 35, 4, 28, 1, 1,
                        31, 1, 1, 32, 1, 1,
                        33, 18, 20, 34, 18, 20, 35, 8, 12,
                        96, 1, 1, 97, 1, 1, 98, 1, 1, 99, 1, 1, 100, 1, 1, 101, 1, 1, 102, 1, 1, 103, 1, 1, 104, 1, 1, 105, 1, 1, 106, 1, 1, 107, 1, 1, 108, 1, 1, 109, 1, 1, 110, 1, 1, 111, 1, 1, 112, 1, 1, 113, 1, 1,
                    };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "lite8", 1920, 1080, 30, false, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "native8", 1920, 1080, 60, false, false);
                }
                case "Stitch":
                {
                    CheckTexture(template, "_Behind");
                    CheckTexture(template, "_StencilArt");
                    CheckTexture(template, "_Rest");
                    CheckTexture(template, "_Bench");
                    int[] patches =
                    {
                        0, 1, 1, 1, 1, 1, 2, 1, 1,
                        3, 28, 24, 4, 5, 9, 5, 5, 9, 6, 5, 9, 7, 5, 9, 8, 5, 9, 9, 5, 9, 10, 1, 1, 11, 1, 1, 12, 1, 1, 13, 1, 1, 14, 1, 1, 15, 1, 1, 16, 1, 1, 17, 1, 1, 18, 1, 1, 19, 1, 1,
                        20, 14, 22, 21, 1, 1, 22, 1, 1,
                        23, 1, 1, 24, 1, 1, 25, 1, 1,
                        68, 1, 1, 69, 1, 1,
                        70, 1, 1, 71, 9, 26, 72, 1, 1,
                        73, 1, 1, 74, 1, 1,
                        26, 42, 3, 27, 42, 3, 28, 42, 3, 29, 42, 3, 30, 42, 3, 31, 42, 3, 32, 42, 3, 33, 42, 3, 34, 42, 3, 35, 42, 3, 36, 42, 3, 37, 42, 3,
                        38, 1, 1, 39, 1, 1, 40, 1, 1,
                        75, 12, 3, 76, 12, 3, 77, 12, 3, 78, 12, 3, 79, 1, 1,
                        44, 92, 4, 45, 92, 4, 46, 1, 1,
                        80, 41, 6, 81, 1, 1,
                        41, 1, 1, 42, 1, 1, 43, 1, 1, 50, 1, 1, 51, 1, 1, 52, 1, 1, 53, 1, 1, 54, 1, 1, 55, 1, 1, 56, 1, 1, 57, 1, 1, 58, 1, 1, 59, 1, 1, 60, 1, 1, 61, 1, 1, 62, 1, 1, 63, 1, 1, 64, 1, 1, 65, 1, 1, 66, 1, 1, 67, 1, 1,
                    };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "lite8", 1920, 1080, 30, false, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "native8", 1920, 1080, 60, false, false);
                }
                case "Vigil":
                {
                    CheckTexture(template, "_Behind");
                    CheckTexture(template, "_Joints");
                    CheckTexture(template, "_Breath");
                    CheckTexture(template, "_Mist");
                    int[] patches =
                    {
                        0, 1, 1, 1, 1, 1, 2, 21, 7, 3, 1, 1,
                        10, 21, 36, 11, 25, 64,
                        4, 9, 13, 5, 9, 13, 6, 1, 1,
                        7, 32, 10, 8, 26, 9,
                        12, 34, 40, 13, 32, 48,
                        14, 21, 31, 15, 17, 25, 16, 23, 26,
                        17, 41, 38, 18, 17, 35,
                        19, 46, 52, 20, 31, 36, 21, 34, 26, 22, 31, 20,
                        23, 29, 24, 24, 34, 29, 25, 29, 29, 26, 17, 24,
                        27, 3, 11, 28, 22, 18,
                        30, 1, 1, 31, 29, 39, 32, 28, 48, 33, 26, 42, 34, 19, 44, 29, 30, 18, 35, 1, 1,
                        36, 4, 20, 37, 1, 1, 38, 1, 1, 39, 1, 1,
                        40, 1, 1, 41, 1, 1, 42, 1, 1, 43, 1, 1, 44, 1, 1, 45, 1, 1, 46, 1, 1, 47, 1, 1, 48, 1, 1, 49, 1, 1, 50, 1, 1, 51, 1, 1, 52, 1, 1, 53, 1, 1, 54, 1, 1, 55, 1, 1, 56, 1, 1, 57, 1, 1, 58, 1, 1, 59, 1, 1, 60, 1, 1, 61, 1, 1, 62, 1, 1, 63, 1, 1, 64, 1, 1, 65, 1, 1, 66, 1, 1, 67, 1, 1, 68, 1, 1, 69, 1, 1, 70, 1, 1, 71, 1, 1,
                        72, 48, 8, 73, 1, 1, 74, 1, 1, 75, 1, 1, 76, 1, 1, 77, 1, 1, 78, 1, 1, 79, 1, 1, 80, 1, 1, 81, 1, 1, 82, 1, 1, 83, 1, 1, 84, 1, 1, 85, 1, 1, 86, 1, 1, 87, 1, 1,
                    };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "lite8", 1920, 1080, 30, false, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "native8", 1920, 1080, 60, false, false);
                }
                case "Leather":
                {
                    CheckTexture(template, "_Behind");
                    CheckTexture(template, "_StencilArt");
                    int[] patches = { 0, 1, 1, 1, 1, 1, 2, 1, 1, 3, 28, 24, 4, 5, 9, 5, 5, 9, 6, 5, 9, 7, 5, 9, 8, 5, 9, 9, 5, 9, 10, 1, 1, 11, 1, 1, 12, 1, 1, 13, 1, 1, 14, 1, 1, 15, 1, 1, 16, 1, 1, 17, 1, 1, 18, 1, 1, 19, 1, 1, 20, 14, 22, 21, 1, 1, 22, 1, 1, 23, 1, 1, 24, 1, 1, 25, 1, 1, 44, 86, 4, 45, 86, 4, 46, 1, 1, 26, 42, 3, 27, 42, 3, 28, 42, 3, 29, 42, 3, 30, 42, 3, 31, 42, 3, 32, 42, 3, 33, 42, 3, 34, 42, 3, 35, 42, 3, 36, 42, 3, 37, 42, 3, 38, 1, 1, 39, 1, 1, 40, 1, 1, 41, 1, 1, 42, 1, 1, 43, 1, 1, 50, 1, 1, 51, 1, 1, 52, 1, 1, 53, 1, 1, 54, 1, 1, 55, 1, 1, 56, 1, 1, 57, 1, 1, 58, 1, 1, 59, 1, 1, 60, 1, 1, 61, 1, 1, 62, 1, 1, 63, 1, 1, 64, 1, 1, 65, 1, 1, 66, 1, 1, 67, 1, 1 };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "lite8", 1920, 1080, 30, false, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "native8", 1920, 1080, 60, false, false);
                }
                case "Orrery":
                {
                    CheckTexture(template, "_Behind");
                    CheckTexture(template, "_StencilArt");
                    int[] patches = { 0, 1, 1, 1, 1, 1, 2, 1, 1, 3, 40, 16, 4, 44, 15, 5, 108, 4, 6, 108, 4, 7, 108, 4, 8, 108, 4, 9, 1, 1, 10, 1, 1, 11, 108, 4, 12, 108, 4, 13, 108, 4, 14, 108, 4, 15, 1, 1, 16, 1, 1, 17, 1, 1, 18, 1, 1, 19, 1, 1, 20, 1, 1, 21, 1, 1, 22, 1, 1, 23, 1, 1, 24, 76, 91, 25, 1, 1, 26, 12, 35, 27, 1, 1, 28, 9, 42, 29, 1, 1, 30, 1, 1, 31, 1, 1, 32, 1, 1, 33, 1, 1, 34, 1, 1, 35, 1, 1, 36, 1, 1, 40, 1, 1, 41, 1, 1, 42, 1, 1, 43, 1, 1, 44, 1, 1, 45, 1, 1, 46, 1, 1, 47, 1, 1, 48, 1, 1, 49, 1, 1, 50, 1, 1, 51, 1, 1, 52, 1, 1, 53, 1, 1, 54, 1, 1, 55, 1, 1, 56, 1, 1, 57, 1, 1, 58, 1, 1, 59, 1, 1 };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "lite8", 1920, 1080, 30, false, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "native8", 1920, 1080, 60, false, false);
                }
                case "Supper":
                {
                    CheckTexture(template, "_Behind");
                    CheckTexture(template, "_StencilArt");
                    int[] patches = { 0, 1, 1, 1, 1, 1, 2, 1, 1, 3, 20, 14, 4, 4, 9, 5, 4, 9, 6, 4, 9, 7, 4, 9, 8, 4, 9, 9, 4, 9, 10, 1, 1, 11, 1, 1, 12, 1, 1, 13, 1, 1, 14, 4, 38, 15, 4, 38, 16, 4, 38, 17, 4, 38, 20, 1, 1, 21, 1, 1, 22, 1, 1, 23, 1, 1, 24, 1, 1, 25, 1, 1, 26, 1, 1, 27, 1, 1, 28, 1, 1, 29, 1, 1, 30, 1, 1, 31, 1, 1, 32, 1, 1, 33, 1, 1, 34, 1, 1, 35, 1, 1, 36, 1, 1, 37, 1, 1, 38, 1, 1, 39, 1, 1, 40, 1, 1, 41, 1, 1, 42, 1, 1, 43, 1, 1, 44, 1, 1, 45, 1, 1, 46, 1, 1, 47, 1, 1, 48, 1, 1 };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "lite8", 1920, 1080, 30, false, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "native8", 1920, 1080, 60, false, false);
                }
                case "Brocade":
                {
                    CheckTexture(template, "_Behind");
                    CheckTexture(template, "_StencilArt");
                    int[] patches = { 0, 1, 1, 1, 1, 1, 2, 1, 1, 3, 1, 1, 4, 1, 1, 5, 46, 65, 6, 1, 1, 7, 1, 1, 8, 1, 1, 9, 1, 1, 10, 1, 1, 11, 1, 1, 12, 1, 1, 16, 1, 1, 17, 1, 1, 18, 1, 1, 19, 1, 1, 20, 1, 1, 21, 1, 1, 22, 1, 1, 23, 1, 1, 24, 1, 1, 25, 1, 1, 26, 1, 1, 27, 1, 1, 28, 1, 1, 29, 1, 1, 30, 1, 1, 31, 1, 1, 32, 1, 1, 33, 1, 1, 34, 1, 1 };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "lite8", 1920, 1080, 30, false, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "native8", 1920, 1080, 60, false, false);
                }
                case "Balance":
                {
                    CheckTexture(template, "_Behind");
                    CheckTexture(template, "_StencilArt");
                    int[] patches = { 0, 1, 1, 1, 1, 1, 2, 1, 1, 3, 1, 1, 4, 1, 1, 5, 1, 1, 6, 1, 1, 7, 1, 1, 8, 1, 1, 9, 1, 1, 10, 1, 1, 11, 1, 1, 12, 1, 1, 13, 1, 1, 14, 1, 1, 15, 1, 1 };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "lite8", 1920, 1080, 30, false, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "native8", 1920, 1080, 60, false, false);
                }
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
                case "FinalBoss":
                {
                    CheckTexture(template, "_AshSky");
                    CheckTexture(template, "_Breath");
                    CheckTexture(template, "_Mist");
                    int[] patches = { 0, 32, 18, 10, 66, 64, 11, 62, 64, 20, 108, 92, 21, 53, 35, 22, 1, 1, 23, 1, 1, 30, 1, 1, 31, 74, 12, 32, 80, 20, 33, 78, 22, 34, 46, 8, 35, 43, 8, 100, 1, 1, 101, 1, 1, 102, 1, 1, 103, 1, 1, 104, 1, 1, 105, 1, 1, 106, 1, 1, 107, 1, 1, 108, 1, 1, 109, 1, 1, 110, 1, 1, 111, 1, 1, 112, 1, 1, 113, 1, 1, 114, 1, 1, 115, 1, 1, 116, 1, 1, 117, 1, 1, 118, 1, 1, 119, 1, 1, 120, 1, 1, 121, 1, 1, 122, 1, 1, 123, 1, 1, 124, 1, 1, 125, 1, 1, 126, 1, 1, 127, 1, 1, 128, 1, 1, 129, 1, 1, 130, 1, 1, 131, 1, 1, 132, 1, 1, 133, 1, 1, 134, 1, 1, 50, 1, 1, 60, 43, 7, 61, 47, 7, 51, 1, 1, 52, 1, 1, 53, 1, 1, 54, 1, 1, 55, 1, 1 };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "balanced16", 864, 480, 60, true, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "quality16", 1080, 600, 60, true, true);
                }
                case "Fight":
                {
                    CheckTexture(template, "_Woods");
                    CheckTexture(template, "_Ranger");
                    CheckTexture(template, "_Pike");
                    CheckTexture(template, "_Gill");
                    CheckTexture(template, "_Arm");
                    CheckTexture(template, "_Blade");
                    int[] patches = { 0, 1, 1, 1, 1, 1, 2, 1, 1, 3, 1, 1, 4, 1, 1, 10, 3, 2, 11, 3, 2, 12, 3, 2, 13, 3, 2, 14, 90, 96, 20, 1, 1, 30, 154, 84, 40, 146, 112, 50, 1, 1, 60, 1, 1, 61, 1, 1, 62, 1, 1, 63, 1, 1, 64, 1, 1, 65, 1, 1, 66, 1, 1, 67, 1, 1, 68, 1, 1, 69, 1, 1, 70, 1, 1, 71, 1, 1, 72, 1, 1, 73, 1, 1, 74, 1, 1, 75, 1, 1, 76, 1, 1, 77, 1, 1, 78, 1, 1, 79, 1, 1, 80, 1, 1, 81, 1, 1, 82, 1, 1, 83, 1, 1, 84, 1, 1, 85, 1, 1, 86, 1, 1 };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "balanced16", 864, 480, 60, true, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "quality16", 1080, 600, 60, true, true);
                }
                case "Random":
                {
                    CheckTexture(template, "_Valley");
                    CheckTexture(template, "_Corvid");
                    CheckTexture(template, "_Turning");
                    CheckTexture(template, "_Autumn");
                    int[] patches = { 0, 1, 1, 1, 1, 1, 10, 5, 3, 11, 5, 3, 12, 5, 3, 13, 5, 3, 14, 5, 3, 20, 1, 1, 21, 1, 1, 30, 24, 16, 31, 6, 4, 32, 16, 24, 33, 4, 3, 34, 6, 5, 35, 28, 18, 36, 10, 14, 40, 32, 12, 41, 32, 12, 50, 7, 4, 51, 7, 4, 52, 7, 4, 53, 7, 4, 54, 7, 4, 55, 7, 4, 56, 7, 4 };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "balancedFull16", 864, 480, 60, true, false)
                                   : Prepare(id, template, painting, crop, 12f, patches, "full", 1080, 600, 60, true, false);
                }
                case "Rest":
                {
                    CheckTexture(template, "_Plate");
                    CheckTexture(template, "_Kettle");
                    CheckTexture(template, "_Details");
                    int[] patches = { 0, 153, 99, 1, 1, 1, 10, 8, 22, 11, 8, 22, 12, 8, 22, 13, 8, 22, 14, 8, 22, 20, 12, 32, 21, 12, 32, 22, 12, 32, 23, 12, 32, 24, 12, 32, 25, 9, 30, 26, 9, 30, 4, 1, 4, 3, 1, 1, 15, 8, 24, 16, 8, 24, 17, 8, 24, 18, 8, 24, 2, 1, 1, 19, 6, 12, 30, 1, 1, 31, 1, 1, 32, 1, 1, 33, 1, 1, 34, 1, 1, 35, 1, 1, 36, 1, 1, 37, 1, 1, 38, 1, 1, 39, 1, 1, 40, 1, 1, 41, 1, 1, 42, 1, 1, 43, 1, 1, 44, 1, 1, 45, 1, 1, 46, 1, 1, 47, 1, 1, 60, 4, 3, 61, 4, 3, 62, 4, 3, 63, 4, 3, 64, 4, 3, 65, 4, 3 };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "balanced16", 864, 480, 60, true, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "quality16", 1080, 600, 60, true, true);
                }
                case "Shop":
                {
                    CheckTexture(template, "_Stall");
                    CheckTexture(template, "_Keeper");
                    CheckTexture(template, "_Moth");
                    int[] patches = { 0, 1, 1, 1, 113, 105, 2, 18, 28, 3, 17, 33, 4, 146, 42, 5, 47, 45, 6, 49, 52, 7, 1, 1, 8, 1, 1, 10, 1, 1, 11, 1, 1, 12, 1, 1, 13, 1, 1, 14, 1, 1, 15, 1, 1, 16, 1, 1, 17, 1, 1, 18, 1, 1, 19, 1, 1, 20, 1, 1, 9, 20, 8 };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "balanced16", 864, 480, 60, true, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "quality16", 1080, 600, 60, true, true);
                }
                case "MidBoss":
                {
                    CheckTexture(template, "_Forest");
                    CheckTexture(template, "_Litter");
                    CheckTexture(template, "_Powder");
                    int[] patches = { 0, 1, 1, 2, 52, 21, 3, 46, 24, 4, 51, 67, 5, 69, 83, 6, 54, 43, 7, 1, 1, 8, 1, 1, 9, 1, 1, 10, 101, 119, 20, 12, 7, 21, 12, 7, 22, 12, 7, 23, 12, 7, 24, 12, 7, 30, 1, 1, 31, 1, 1, 32, 1, 1, 33, 1, 1, 34, 1, 1, 35, 1, 1, 36, 1, 1, 37, 1, 1, 38, 1, 1, 39, 1, 1, 40, 1, 1, 41, 1, 1, 42, 1, 1, 43, 1, 1, 60, 4, 4, 61, 4, 4, 62, 4, 4, 63, 4, 4, 64, 4, 4, 65, 4, 4, 66, 4, 4, 67, 4, 4, 68, 4, 4, 11, 1, 1, 12, 1, 1, 13, 39, 50, 14, 19, 31, 15, 39, 45, 16, 62, 24, 72, 4, 4, 73, 4, 4, 74, 4, 4, 75, 4, 4, 76, 4, 4, 77, 4, 4 };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "balanced16", 864, 480, 60, true, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "quality16", 1080, 600, 60, true, true);
                }
                case "Elite":
                {
                    CheckTexture(template, "_Summits");
                    CheckTexture(template, "_Maple");
                    int[] patches = { 0, 1, 1, 1, 1, 1, 40, 4, 4, 41, 4, 4, 42, 4, 4, 43, 4, 4, 44, 4, 4, 2, 69, 72, 3, 81, 34, 4, 73, 44, 5, 73, 45, 6, 86, 69, 7, 44, 32, 8, 1, 1, 9, 1, 1, 10, 1, 1, 11, 44, 37, 12, 25, 46, 50, 4, 4, 51, 4, 4, 52, 4, 4, 53, 4, 4, 54, 4, 4, 55, 4, 4, 15, 1, 1 };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "balanced16", 864, 480, 60, true, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "quality16", 1080, 600, 60, true, true);
                }
                case "Adventurer":
                {
                    CheckTexture(template, "_Joints");
                    int[] patches = { 1, 55, 55, 2, 31, 67, 3, 19, 32, 4, 36, 37, 5, 49, 41, 6, 43, 38, 7, 16, 24, 8, 3, 7, 9, 28, 31, 10, 31, 28, 11, 34, 34, 12, 23, 34, 13, 23, 14, 14, 3, 4, 30, 1, 1, 31, 1, 1, 32, 1, 1, 33, 1, 1, 60, 1, 1, 61, 1, 1, 62, 1, 1, 63, 1, 1, 64, 1, 1, 65, 1, 1, 66, 1, 1, 67, 1, 1, 68, 1, 1 };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "balanced16", 819, 1229, 60, true, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "quality16", 1024, 1536, 60, true, true);
                }
                case "Clockwork":
                {
                    CheckTexture(template, "_Joints");
                    int[] patches = { 1, 57, 72, 2, 42, 46, 3, 20, 34, 4, 38, 40, 5, 24, 21, 6, 20, 19, 7, 9, 16, 8, 7, 12, 9, 23, 19, 10, 12, 12, 11, 14, 29, 12, 43, 34, 13, 8, 11, 14, 32, 29, 15, 39, 35, 16, 17, 21, 17, 10, 18, 30, 1, 1, 31, 1, 1, 32, 1, 1, 33, 1, 1, 60, 1, 1, 61, 1, 1, 62, 1, 1, 63, 1, 1, 64, 1, 1, 65, 1, 1, 66, 1, 1, 67, 1, 1, 68, 1, 1 };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "balanced16", 819, 1229, 60, true, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "quality16", 1024, 1536, 60, true, true);
                }
                case "Spellblade":
                {
                    CheckTexture(template, "_Joints");
                    int[] patches = { 1, 1, 1, 2, 19, 26, 3, 60, 88, 4, 32, 52, 5, 46, 53, 6, 20, 30, 7, 1, 1, 8, 46, 55, 9, 54, 43, 10, 65, 59, 11, 36, 40, 12, 23, 20, 13, 38, 42, 14, 10, 12, 16, 8, 18, 17, 8, 17, 15, 41, 62, 20, 1, 1, 21, 5, 64, 22, 5, 64, 23, 5, 64, 24, 5, 64, 25, 5, 64, 26, 1, 1, 27, 96, 3, 28, 96, 3, 29, 96, 3, 30, 1, 1, 40, 1, 1, 41, 1, 1, 42, 1, 1, 43, 1, 1, 44, 1, 1, 45, 1, 1, 46, 1, 1, 47, 1, 1, 48, 1, 1, 49, 1, 1, 50, 1, 1, 51, 1, 1, 52, 1, 1, 53, 1, 1, 54, 1, 1, 55, 1, 1, 56, 1, 1, 57, 1, 1, 58, 1, 1, 59, 1, 1, 60, 1, 1, 61, 1, 1, 62, 1, 1, 63, 1, 1, 64, 1, 1, 65, 1, 1, 66, 1, 1, 67, 1, 1, 68, 1, 1, 69, 1, 1, 70, 1, 1, 71, 1, 1, 72, 1, 1, 73, 1, 1, 80, 1, 1, 81, 1, 1, 82, 1, 1, 83, 1, 1, 84, 1, 1, 85, 1, 1, 86, 1, 1, 87, 1, 1, 88, 1, 1, 89, 1, 1, 90, 1, 1, 91, 1, 1, 92, 1, 1, 93, 1, 1, 94, 1, 1 };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "balanced16", 819, 1229, 60, true, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "quality16", 1024, 1536, 60, true, true);
                }
                case "Lucia":
                {
                    CheckTexture(template, "_Joints");
                    int[] patches = { 1, 35, 54, 2, 59, 60, 3, 48, 55, 4, 33, 64, 5, 34, 43, 6, 37, 48, 7, 22, 30, 8, 7, 37, 9, 14, 22, 10, 38, 52, 11, 26, 44, 12, 36, 26, 13, 42, 35, 14, 36, 23, 15, 30, 38, 16, 45, 42, 17, 24, 27, 18, 19, 25, 19, 21, 29, 20, 7, 26, 21, 36, 40, 30, 1, 1, 31, 1, 1, 32, 1, 1, 33, 1, 1, 34, 1, 1, 35, 1, 1, 36, 1, 1, 37, 1, 1, 38, 1, 1, 39, 1, 1, 40, 1, 1, 41, 1, 1, 42, 1, 1, 43, 1, 1, 44, 1, 1, 45, 1, 1, 46, 1, 1, 47, 1, 1, 60, 1, 1, 61, 1, 1, 62, 1, 1, 63, 1, 1, 64, 1, 1, 65, 1, 1, 66, 1, 1, 67, 1, 1, 68, 1, 1 };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "balanced16", 819, 1229, 60, true, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "quality16", 1024, 1536, 60, true, true);
                }
                case "Berserker":
                {
                    CheckTexture(template, "_Joints");
                    int[] patches = { 1, 35, 51, 2, 52, 43, 3, 39, 57, 4, 39, 61, 5, 22, 38, 6, 24, 43, 7, 14, 21, 8, 3, 3, 9, 4, 6, 10, 35, 37, 11, 21, 22, 12, 50, 29, 13, 15, 22, 14, 10, 11, 15, 22, 14, 16, 23, 14, 17, 12, 16, 18, 27, 23, 19, 37, 25, 30, 1, 1, 31, 1, 1, 32, 1, 1, 33, 1, 1, 60, 1, 1, 61, 1, 1, 62, 1, 1, 63, 1, 1, 64, 1, 1, 65, 1, 1, 66, 1, 1, 67, 1, 1, 68, 1, 1 };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "balanced16", 819, 1229, 60, true, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "quality16", 1024, 1536, 60, true, true);
                }
                case "Whip":
                {
                    CheckTexture(template, "_Joints");
                    int[] patches =
                    {
                        1, 72, 55,
                        2, 41, 42,
                        3, 30, 72,
                        4, 44, 38,
                        5, 33, 30,
                        6, 36, 20,
                        7, 22, 23,
                        8, 17, 47,
                        9, 27, 26,
                        10, 37, 56,
                        11, 76, 46,
                        12, 4, 5, 13, 4, 5, 14, 4, 5, 15, 4, 5, 16, 4, 5, 17, 4, 5, 18, 4, 5, 19, 4, 5,
                        30, 1, 1, 31, 1, 1,
                        32, 1, 1, 33, 1, 1, 34, 1, 1, 35, 1, 1, 36, 1, 1,
                    };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "balanced16", 819, 1229, 60, true, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "quality16", 1024, 1536, 60, true, true);
                }
                case "Kunoichi":
                {
                    CheckTexture(template, "_Joints");
                    int[] patches = { 1, 63, 70, 2, 49, 24, 3, 61, 32, 4, 33, 55, 5, 28, 31, 6, 34, 36, 7, 39, 54, 8, 30, 36, 9, 28, 14, 10, 17, 32, 11, 4, 6, 12, 16, 19, 13, 24, 42, 14, 4, 6, 15, 30, 14, 16, 16, 18, 17, 33, 26, 18, 33, 31, 19, 35, 34, 30, 1, 1, 31, 1, 1, 32, 1, 1, 60, 1, 1, 61, 1, 1, 62, 1, 1, 63, 1, 1, 64, 1, 1, 65, 1, 1, 66, 1, 1, 67, 1, 1, 68, 1, 1, 69, 1, 1, 70, 1, 1, 71, 1, 1 };
                    return economy ? Prepare(id, template, painting, crop, 12f, patches, "balanced16", 819, 1229, 60, true, true)
                                   : Prepare(id, template, painting, crop, 12f, patches, "quality16", 1024, 1536, 60, true, true);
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

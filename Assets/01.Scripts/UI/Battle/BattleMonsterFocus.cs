using Unity.Burst;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace GameLab.UI
{
    internal sealed class BattleMonsterFocus : ScriptableRenderPass
    {
        readonly Material ink;
        readonly Mesh pose = new() { name = "Battle pointer surface" };
        Camera view;
        BattleHud.Anchor[] targets;
        SkinnedMeshRenderer[][] bodies;
        MeshRenderer[][] ornaments;
        CapsuleCollider[] shapes;
        int active = -1;
        internal bool Hovered(int index) => active >= 0 && targets[active].id == index;
        float opacity;

        internal BattleMonsterFocus(Shader shader)
        {
            ink = CoreUtils.CreateEngineMaterial(shader);
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
        }

        internal void Bind(Camera camera, BattleHud.Anchor[] actors)
        {
            Clear();
            view = camera;
            targets = actors;
            bodies = new SkinnedMeshRenderer[actors?.Length ?? 0][];
            ornaments = new MeshRenderer[bodies.Length][];
            shapes = new CapsuleCollider[bodies.Length];
            bool escort = bodies.Length > 1 && actors[1].feet &&
                actors[1].feet.TryGetComponent<OZGL4.Monsters.BossCompanion>(out _);
            for (int i = 0; i < bodies.Length; i++)
            {
                var feet = actors[i].feet;
                bool companion = feet && feet.TryGetComponent<OZGL4.Monsters.BossCompanion>(out _);
                bodies[i] = feet ? feet.GetComponentsInChildren<SkinnedMeshRenderer>(escort || companion) :
                    System.Array.Empty<SkinnedMeshRenderer>();
                if (!companion) continue;
                // 외곽선 패스는 원본 셰이더의 투명도를 읽지 않는다. 마법진과 잔광은 빼고 금속만 그린다.
                if (feet.TryGetComponent<OZGL4.Monsters.BernRelic>(out var relic) &&
                    relic.steel is MeshRenderer weapon)
                    ornaments[i] = relic.shield is MeshRenderer guard
                        ? new[] { weapon, guard } : new[] { weapon };
                else
                    ornaments[i] = feet.GetComponentsInChildren<MeshRenderer>(true);
                if (bodies[i].Length == 0) feet.TryGetComponent(out shapes[i]);
            }
        }

        internal void Release()
        {
            Clear();
            CoreUtils.Destroy(ink);
            Object.Destroy(pose);
        }

        internal void Clear()
        {
            if (active < 0) return;
            RenderPipelineManager.beginCameraRendering -= Draw;
            active = -1;
            opacity = 0;
        }

        static bool Visible(SkinnedMeshRenderer skin) =>
            skin && skin.enabled && skin.gameObject.activeInHierarchy && !skin.forceRenderingOff && skin.sharedMesh;

        int Hit(Vector2 position)
        {
            if (!view || !view.pixelRect.Contains(position)) return -1;
            var ray = view.ScreenPointToRay(position);
            float nearest = view.farClipPlane;
            int hit = -1;
            for (int i = 0; i < bodies.Length; i++)
            {
                if (!targets[i].isTargetable || !targets[i].feet) continue;
                if (shapes[i] && shapes[i].Raycast(ray, out var touch, nearest))
                {
                    nearest = touch.distance;
                    hit = i;
                }
                foreach (var skin in bodies[i])
                {
                    if (!Visible(skin) || !skin.bounds.IntersectRay(ray, out float entry) || entry >= nearest) continue;
                    skin.BakeMesh(pose, true);
                    var inverse = skin.worldToLocalMatrix;
                    float distance = MonsterSurface.Intersect(pose, inverse.MultiplyPoint3x4(ray.origin),
                        inverse.MultiplyVector(ray.direction), nearest);
                    if (distance >= nearest) continue;
                    nearest = distance;
                    hit = i;
                }
            }
            return hit;
        }

        internal int Point(Vector2 position)
        {
            int next = Hit(position);
            if (active >= 0 && (!targets[active].isTargetable || !targets[active].feet)) Clear();
            if (next >= 0 && next != active)
            {
                if (active < 0) RenderPipelineManager.beginCameraRendering += Draw;
                active = next;
                opacity = 0;
            }
            if (active < 0) return -1;
            opacity = Mathf.MoveTowards(opacity, next >= 0 ? 1f : 0f, Time.unscaledDeltaTime / .06f);
            if (opacity <= 0) Clear();
            else ink.SetFloat(Strength, opacity);
            return next < 0 ? -1 : targets[next].id;
        }

        static readonly int Strength = Shader.PropertyToID("_Strength");

        void Draw(ScriptableRenderContext context, Camera camera)
        {
            if (camera == view && active >= 0 && targets[active].isTargetable)
                camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(this);
        }

        sealed class Silhouette
        {
            public SkinnedMeshRenderer[] parts;
            public MeshRenderer[] props;
            public Material material;
        }

        sealed class Border
        {
            public TextureHandle source;
            public Material material;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            if (active < 0) return;
            var camera = frame.Get<UniversalResourceData>();
            var desc = graph.GetTextureDesc(camera.activeColorTexture);
            desc.name = "Monster silhouette";
            desc.format = UnityEngine.Experimental.Rendering.GraphicsFormat.R8_UNorm;
            desc.clearBuffer = true;
            desc.clearColor = Color.clear;
            var mask = graph.CreateTexture(desc);

            // 현재 자세의 모든 파츠를 합쳐 갑옷·무기 사이의 내부 경계 제외
            using (var pass = graph.AddRasterRenderPass<Silhouette>("Monster silhouette", out var data))
            {
                data.parts = bodies[active];
                data.props = ornaments[active];
                data.material = ink;
                pass.SetRenderAttachment(mask, 0);
                pass.SetRenderAttachmentDepth(camera.activeDepthTexture, AccessFlags.Read);
                pass.SetRenderFunc(static (Silhouette draw, RasterGraphContext ctx) =>
                {
                    if (draw.props != null)
                        foreach (var prop in draw.props)
                            if (prop && prop.isVisible && prop.enabled && prop.gameObject.activeInHierarchy)
                                ctx.cmd.DrawRenderer(prop, draw.material, 0, 0);
                    foreach (var part in draw.parts)
                    {
                        if (!Visible(part)) continue;
                        int count = part.sharedMesh.subMeshCount;
                        for (int i = 0; i < count; i++)
                            ctx.cmd.DrawRenderer(part, draw.material, i, 0);
                    }
                });
            }
            using (var pass = graph.AddRasterRenderPass<Border>("Monster outline", out var data))
            {
                data.source = mask;
                data.material = ink;
                pass.UseTexture(mask);
                pass.SetRenderAttachment(camera.activeColorTexture, 0, AccessFlags.ReadWrite);
                pass.SetRenderFunc(static (Border draw, RasterGraphContext ctx) =>
                    Blitter.BlitTexture(ctx.cmd, draw.source, new Vector4(1, 1, 0, 0), draw.material, 1));
            }
        }
    }

    [BurstCompile]
    internal static class MonsterSurface
    {
        public static float Intersect(Mesh mesh, Vector3 origin, Vector3 direction, float nearest)
        {
            using var read = Mesh.AcquireReadOnlyMeshData(mesh);
            var data = read[0];
            using var vertices = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            data.GetVertices(vertices);
            for (int i = 0; i < data.subMeshCount; i++)
            {
                var sub = data.GetSubMesh(i);
                if (sub.topology != MeshTopology.Triangles) continue;
                using var indices = new NativeArray<int>(sub.indexCount, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
                data.GetIndices(indices, i);
                nearest = Trace(vertices, indices, origin, direction, nearest);
            }
            return nearest;
        }

        // 로컬 광선의 길이를 유지해 모델 배율과 관계없이 같은 거리 단위로 비교
        [BurstCompile]
        static float Trace(in NativeArray<Vector3> points, in NativeArray<int> indices,
            in float3 origin, in float3 direction, float nearest)
        {
            for (int i = 0; i < indices.Length; i += 3)
            {
                float3 a = points[indices[i]];
                float3 ab = (float3)points[indices[i + 1]] - a;
                float3 ac = (float3)points[indices[i + 2]] - a;
                float3 p = math.cross(direction, ac);
                float det = math.dot(ab, p);
                if (math.abs(det) < 1e-10f) continue;
                float3 s = origin - a;
                float u = math.dot(s, p) / det;
                if (u < 0 || u > 1) continue;
                float3 q = math.cross(s, ab);
                float v = math.dot(direction, q) / det;
                if (v < 0 || u + v > 1) continue;
                float t = math.dot(ac, q) / det;
                if (t > 0 && t < nearest) nearest = t;
            }
            return nearest;
        }
    }
}

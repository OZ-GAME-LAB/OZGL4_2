using System;
using OZGL4.Monsters;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GameLab.UI
{
    // 공용 섬광은 CombatBurst가 맡는다. 여기서는 바닥에 떨어지는 재질별 조각만 한 메시로 그린다.
    internal sealed class ContactDebris : IDisposable
    {
        const int Capacity = 9;
        readonly DebrisBurst[] bursts = new DebrisBurst[Capacity];
        readonly int[] variations = new int[12];
        readonly Vector3[] vertices = new Vector3[Capacity * DebrisBurst.VertexLimit];
        readonly Color[] colors = new Color[Capacity * DebrisBurst.VertexLimit];
        readonly Vector2[] uv;
        readonly int[] indices;
        readonly Camera camera;
        readonly ChaTierView stage;
        readonly Func<Vector3, float> groundAt;
        readonly Mesh mesh;
        readonly MeshRenderer renderer;
        bool active;

#if UNITY_EDITOR
        // 다른 연출과 전후를 비교할 때만 사용한다. 씬 재진입은 유지하고 다음 플레이에서 원복한다.
        static bool original;
        internal static void UseOriginalForCurrentPlay() => original = Application.isPlaying;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetPreview() => original = false;
#endif

        internal static ContactDebris Create(Transform owner, Camera camera, ChaTierView stage, CombatBurst source)
        {
#if UNITY_EDITOR
            if (original) return null;
#endif
            if (!owner || !camera || !source) return null;
            // 기본 프리팹과 FEEL 프리팹에 이미 연결된 파편 머티리얼을 공유한다.
            foreach (var system in source.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                var material = system.sharedMaterial;
                if (material && material.shader && material.shader.name == "GameLab/Combat/Sparks"
                    && Mathf.Approximately(material.GetFloat("_Shape"), 2))
                    return new ContactDebris(owner, camera, stage, material, system.gameObject.layer);
            }
            return null;
        }

        ContactDebris(Transform owner, Camera camera, ChaTierView stage, Material chip, int layer)
        {
            this.camera = camera;
            this.stage = stage;
            if (stage) groundAt = stage.GroundAt;
            uv = new Vector2[vertices.Length];
            indices = new int[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                indices[i] = i;
                uv[i] = new Vector2(.5f, .618f);
            }
            for (int i = 0; i < bursts.Length; i++) bursts[i] = new DebrisBurst(vertices, colors);

            var root = new GameObject("Contact debris") { layer = layer };
            root.transform.SetParent(owner, true);
            mesh = new Mesh { name = "Contact fragments" };
            mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = root.AddComponent<MeshRenderer>();
            renderer.enabled = false;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.allowOcclusionWhenDynamic = false;
            renderer.sharedMaterial = chip;
            var properties = new MaterialPropertyBlock();
            properties.SetFloat("_Intensity", 1);
            renderer.SetPropertyBlock(properties);
        }

        static Color Accent(int adventurer, Color tint) => adventurer switch
        {
            1 => new Color(.96f, .56f, .175f),
            3 => new Color(.43f, .62f, .98f),
            4 => new Color(.79f, .098f, .32f),
            5 => new Color(.94f, .083f, .036f),
            _ => ImpactPalette.Contact(adventurer, tint, false)
        };

        internal void Emit(MonsterUnit unit, string surface, Vector3 point, bool primary, bool heavy,
            ImpactResult result, int adventurer, Color tint, bool landed = false)
        {
            if (!camera || !renderer || !unit) return;
            var view = camera.transform;
            float depth = Vector3.Dot(point - view.position, view.forward);
            if (depth <= camera.nearClipPlane) return;
            if (surface == null && unit.TryGetComponent<TreantGrowth>(out _)) surface = "Bark";
            var kind = surface switch
            {
                "Metal" => DebrisKind.Metal,
                "Bark" => DebrisKind.Bark,
                "Scales" => DebrisKind.Scale,
                _ => DebrisKind.Water
            };

            float now = Time.time;
            int rank = result != ImpactResult.Normal ? 2 : heavy ? 1 : 0;
            DebrisBurst free = null;
            DebrisBurst previous = null;
            foreach (var burst in bursts)
            {
                if (!burst.Alive(now)) free ??= burst;
                else if (kind == DebrisKind.Water && burst.HasBlood && burst.Target == unit)
                    previous = burst;
            }
            // 사용 중인 조각을 도중에 끊지 않는다. 연타 때는 같은 적의 핏자국을 겹치지 않는다.
            if (free == null) return;
            if (previous != null && primary)
            {
                if (result is ImpactResult.Kill or ImpactResult.BossKill) previous.Fade(now);
                else primary = false;
            }

            int slot = 3 * (int)kind + rank;
            int seed = unchecked(17 + (int)kind * 6 + rank * 19 + 131 * variations[slot]++);
            float pixel = (camera.orthographic ? 1f : depth) / (540f * camera.projectionMatrix.m11);
            var sample = stage && stage.ground ? groundAt : null;
            float floor = sample != null ? sample(point) : unit.transform.position.y;
            free.Start(unit, now, kind, primary, rank, unit.Grade == MonsterGrade.FinalBoss,
                seed, point, floor, sample, view.right, view.up, -view.forward, pixel, Accent(adventurer, tint), landed);
            active = true;
        }

        internal void Draw(bool visible)
        {
            if (!active || !renderer || !mesh) return;
            float now = Time.time;
            int count = 0;
            active = false;
            foreach (var burst in bursts)
            {
                if (!visible || !burst.Alive(now))
                {
                    burst.Clear();
                    continue;
                }
                active = true;
                count = burst.Append(count, now, Time.deltaTime);
            }
            if (count == 0)
            {
                if (renderer.enabled)
                {
                    renderer.enabled = false;
                    mesh.Clear(false);
                }
                return;
            }

            // 궤적은 월드 좌표를 유지한다. 전투 루트가 움직여도 바닥 흔적은 끌려가지 않는다.
            var inverse = renderer.transform.worldToLocalMatrix;
            if (!inverse.isIdentity)
                for (int i = 0; i < count; i++) vertices[i] = inverse.MultiplyPoint3x4(vertices[i]);
            mesh.Clear(false);
            mesh.SetVertices(vertices, 0, count);
            mesh.SetUVs(0, uv, 0, count);
            mesh.SetColors(colors, 0, count);
            mesh.SetIndices(indices, 0, count, MeshTopology.Triangles, 0);
            renderer.enabled = true;
        }

        public void Dispose()
        {
            if (renderer)
            {
                renderer.enabled = false;
                Object.Destroy(renderer.gameObject);
            }
            if (mesh) Object.Destroy(mesh);
        }
    }
}

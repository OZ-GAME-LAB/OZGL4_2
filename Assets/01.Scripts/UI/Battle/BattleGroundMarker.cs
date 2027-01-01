using OZGL4.Monsters;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameLab.UI
{
    // 선택한 발밑의 지형을 따라가는 월드 좌표 메시
    internal sealed class BattleGroundMarker
    {
        const int Steps = 20, Row = Steps + 1;
        readonly Vector3[] vertices = new Vector3[Row * Row];
        readonly Mesh mesh = new() { name = "Target footprint" };
        readonly Material ink;
        static readonly int Onset = Shader.PropertyToID("_Onset");
        Terrain floor;
        Transform unit, facing;
        FishmanMotion fish;
        TreantGrowth tree;
        OZGL4.Monsters.Knights.KnightRole knight;
        Vector3 last;
        Vector2 offset;
        // 카메라 구도용 MonsterLook.radius와 분리한다. 모든 선택 원은 같은 월드 반지름으로 지형에 투영한다.
        internal const float Radius = .72f;
        const float Spacing = Radius * 2.4f / Steps;

        public BattleGroundMarker(Shader shader)
        {
            ink = CoreUtils.CreateEngineMaterial(shader);
            var uv = new Vector2[vertices.Length];
            var faces = new int[Steps * Steps * 6];
            int n = 0;
            for (int z = 0; z <= Steps; z++)
            for (int x = 0; x <= Steps; x++)
            {
                int i = z * Row + x;
                uv[i] = new Vector2(x, z) / Steps;
                if (z == Steps || x == Steps) continue;
                faces[n++] = i; faces[n++] = i + Row; faces[n++] = i + 1;
                faces[n++] = i + 1; faces[n++] = i + Row; faces[n++] = i + Row + 1;
            }
            mesh.MarkDynamic();
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = faces;
        }

        public void Bind(Terrain terrain, BattleStageSet.MonsterLook profile)
        {
            floor = terrain;
            offset = profile.offset;
            Reset();
        }

        OZGL4.Monsters.BossCompanion companion;
        public void Reset()
        {
            unit = facing = null;
            companion = null;
            tree = null;
            fish = null;
            knight = null;
        }

        public void Draw(Camera view, Transform feet)
        {
            if (!view || !floor || !feet.gameObject.activeInHierarchy) return;
            bool changed = unit != feet;
            if (changed)
            {
                unit = feet;
                feet.TryGetComponent(out companion);
                feet.TryGetComponent(out fish);
                feet.TryGetComponent(out tree);
                feet.TryGetComponent(out knight);
                facing = feet.TryGetComponent<MonsterAppearance>(out var body) && body.Facing ? body.Facing : feet;
                ink.SetFloat(Onset, Time.time);
            }
            if (!facing) return;
            UpdateFootprint(changed);
            var draw = new RenderParams(ink) { camera = view, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
            Graphics.RenderMesh(draw, mesh, 0, Matrix4x4.identity);
        }

        // 공격 연출도 선택 원의 실제 중심과 경사를 쓴다. 표적이 바뀐 뒤에는 새 원을 따라가지 않는다.
        internal bool TryFootprint(Transform target, out Vector3 center, out Vector2 slope)
        {
            center = default;
            slope = default;
            if (!target || target != unit || !facing || !floor) return false;
            UpdateFootprint(false);
            const int mid = Row * Row / 2, reach = Steps / 4;
            center = vertices[mid];
            var dx = vertices[mid + reach] - vertices[mid - reach];
            var dz = vertices[mid + reach * Row] - vertices[mid - reach * Row];
            if (dx.x > .001f && dz.z > .001f) slope = new Vector2(dx.y / dx.x, dz.y / dz.z);
            return true;
        }

        void UpdateFootprint(bool changed)
        {
            // 접지 기준이 따로 있는 종족에는 층 공통 오프셋을 중복 적용하지 않는다.
            var center = tree ? tree.StanceCenter : companion ? facing.position :
                fish ? fish.StanceCenter :
                knight && knight.Actor != null ? knight.Actor.StanceCenter :
                facing.position + facing.rotation * new Vector3(offset.x, 0, offset.y);
            center.y = 0;
            if (changed || (center - last).sqrMagnitude > .0001f) Conform(center);
        }

        void Conform(Vector3 center)
        {
            last = center;
            float baseY = floor.transform.position.y + .035f;
            for (int z = 0; z < Row; z++)
            for (int x = 0; x < Row; x++)
            {
                var p = center + new Vector3(x - Steps / 2, 0, z - Steps / 2) * Spacing;
                p.y = baseY + floor.SampleHeight(p);
                vertices[z * Row + x] = p;
            }
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
        }

        public void Release()
        {
            Object.Destroy(mesh);
            CoreUtils.Destroy(ink);
        }
    }
}

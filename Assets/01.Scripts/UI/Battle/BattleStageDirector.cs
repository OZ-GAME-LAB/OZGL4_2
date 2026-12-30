using GameLab.Scenery;
using GameLab.Tools.StageMapSlicer;
using OZGL4.BattleCore;
using OZGL4.Monsters;
using UnityEngine;
using UnityEngine.Pool;
using GraphicsSettings = UnityEngine.Rendering.GraphicsSettings;
using UnityEngine.Rendering.Universal;

namespace GameLab.UI
{
    // 전투 시작 시 명패와 모델 바인딩보다 먼저 배치
    [DefaultExecutionOrder(-150)]
    [RequireComponent(typeof(BattleDemo), typeof(ChaTierView))]
    public sealed class BattleStageDirector : MonoBehaviour
    {
        public BattleStageSet stages;
        public ChaGroupCatalog catalog;
        public StageLightingSettings initial;
        public Camera view;
        public BattleHud hud;
        public Light fillLight, rimLight;
        BattleDemo demo;
        ChaTierView actors;
        StageLightingSettings active;
        BattleStageSet.Layout layout;
        BattleStageSet.MonsterLook look;
        float framing, lift;
        MaterialPropertyBlock metal;
        static readonly int Smoothness = Shader.PropertyToID("_Smoothness");
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
#if UNITY_EDITOR
        BattleStageTuner tuner;
#endif

        void Awake()
        {
            demo = GetComponent<BattleDemo>();
            actors = GetComponent<ChaTierView>();
            active = initial;
            layout = stages.regular[0];
        }

        void OnEnable()
        {
            demo.BattleStarted += Begin;
            demo.Finished += End;
        }

        void OnDisable()
        {
            demo.BattleStarted -= Begin;
            demo.Finished -= End;
            End(false);
        }

        void End(bool _)
        {
            if (fillLight) fillLight.enabled = false;
            if (rimLight) rimLight.enabled = false;
        }

        void Begin(BattleController battle)
        {
            var setup = battle.Setup;
            (look, framing, lift) = setup.Grade switch
            {
                // 큰 적은 덜 당기고, 중간 보스는 명패 아래로 머리가 보이도록 시선을 높인다.
                MonsterGrade.MidBoss => (stages.midBossLook, .70f, .78f),
                MonsterGrade.FinalBoss => (stages.finalBossLook, .50f, 0f),
                _ when setup.Round >= catalog.tierThreeStart => (stages.tierThree, 1f, 0f),
                _ when setup.Round >= catalog.tierTwoStart => (stages.tierTwo, .82f, 0f),
                _ => (stages.tierOne, 1f, 0f)
            };
            // 배경·지형에 보조광이 번지지 않도록 렌더링 레이어 분리
            uint layer = (uint)fillLight.renderingLayerMask;
            bool isolated = GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp &&
                            urp.useRenderingLayers && layer != 0 && (layer & 1u) == 0 &&
                            layer == (uint)rimLight.renderingLayerMask;
            fillLight.intensity = look.fill;
            rimLight.intensity = look.rim;
            fillLight.enabled = rimLight.enabled = isolated && demo.Stage.Spawned.Count > 0;
            using var pool = ListPool<SkinnedMeshRenderer>.Get(out var skins);
            foreach (var spawn in demo.Stage.Spawned)
            {
                if (!spawn.Instance || !spawn.Instance.TryGetComponent<MonsterAppearance>(out var model)) continue;
                if (spawn.Unit && spawn.Unit.KnightFight != null) continue;
                model.MeasureSoles = true;
                spawn.Instance.transform.localScale *= look.scale;
                if (!isolated) continue;
                spawn.Instance.GetComponentsInChildren(true, skins);
                foreach (var skin in skins)
                {
                    skin.renderingLayerMask |= layer;
                    if (!stages.darkArmor || skin.sharedMaterial != stages.darkArmor) continue;
                    // 흑기사 갑옷만 보정. 방패와 공용 원본은 유지
                    metal ??= new MaterialPropertyBlock();
                    skin.GetPropertyBlock(metal);
                    float gain = stages.armorBrightness;
                    var color = stages.darkArmor.GetColor(BaseColor).linear;
                    metal.SetVector(BaseColor, new Vector4(color.r * gain, color.g * gain, color.b * gain, color.a));
                    metal.SetFloat(Smoothness, stages.armorSmoothness);
                    skin.SetPropertyBlock(metal);
                }
            }
            // 투기장 연전과 F3 미리보기는 일반 전투의 배경 순서를 소모하지 않는다.
            if (TryGetComponent<ArenaRun>(out var arena) && arena.Running)
            {
                var ring = stages.arena;
                Place(ring != null && ring.prefab ? ring : stages.For(setup.Round));
                return;
            }
            Place(TryGetComponent<BattleSceneryBinding>(out var binding) && binding.enabled
                ? BattleBackdrops.Choose(stages, binding.map, setup.Grade, setup.Round)
                : stages.For(setup.Round));
        }

        void Place(BattleStageSet.Layout next)
        {
#if UNITY_EDITOR
            if (tuner) tuner.ResetLayout();
#endif
            if (next != layout)
            {
                active.gameObject.SetActive(false);
                Destroy(active.gameObject);
                active = Instantiate(next.prefab, next.origin, Quaternion.identity);
                layout = next;
            }
            var terrain = active.GetComponentInChildren<Terrain>();
            actors.ground = terrain.transform;
            hud.SetGround(terrain, stages.groundMarker, look);
            // 기본 구도를 잡은 다음 발밑 반경에 따른 여유 거리를 더한다.
            float extra = Mathf.Clamp(look.radius - .85f, 0, 1.5f);
            bool ring = layout == stages.arena;
            var shift = new Vector2(0f, ring ? .76f : .30f);
            var frame = layout.ForBattle(framing, lift, shift, demo.Stage.Spawned.Count);
#if UNITY_EDITOR
            if (demo.FourSeatPractice || demo.FiveSeatPractice)
            {
                var middle = (frame.trio[0] + frame.trio[1] + frame.trio[2]) * (Mathf.Lerp(1f, .70f, framing) / 3f) +
                    layout.Offset(shift.x, shift.y);
                // M06만 기존 세 자리와 같은 중심에서 양쪽으로 펼친다.
                var half = layout.Offset(1.03f, -.42f);
                if (demo.FiveSeatPractice)
                {
                    frame.trio = new[] { middle-4*half, middle-2*half, middle, middle+2*half, middle+4*half };
                    frame.range += 2f;
                }
                else frame.trio = new[] { middle - 3*half, middle - half, middle + half, middle + 3*half };
            }
#endif
            // 투기장의 낮은 시점에서도 보스 머리 위에 명패가 들어갈 자리를 둔다.
            if (ring && demo.Battle.Setup.Grade is MonsterGrade.MidBoss or MonsterGrade.FinalBoss)
                frame.rise += .65f;
            frame.range += extra * 1.64f;
            frame.Frame(view, frame.range);

            Vector3 Point(Vector2 at, float height)
            {
                var position = new Vector3(at.x, 0, at.y);
                position.y = terrain.transform.position.y + terrain.SampleHeight(position) + height;
                return position;
            }

            var player = actors.player;
            // player.position = Point(layout.player, .85f);
            // 12/18 신영준 수정 플레이어 공중에 뜸 버그 수정
            // player.position = Point(layout.player + layout.Offset(-.4f, -.44f) * extra, .85f);
            // 12/20 전찬우 · 맵별 시작 위치 복구, 플레이어 발 기준 접지 · AI 검토 시 사용자에게 공유
            float footOffset = player.TryGetComponent<PlayerBattlePresenter>(out _) ? .02f : .85f;
            player.position = Point(frame.player + frame.Offset(-.4f, -.44f) * extra, footOffset);
            var group = demo.Stage.Spawned;
            var center = Vector3.zero;
            for (int i = 0; i < group.Count; i++)
            {
                // var position = Point(layout.Slot(group.Count, i), .88f);
                var spread = group.Count switch
                {
                    1 => layout.Offset(.57f, .48f),
                    2 => layout.Offset((i - .5f) * .86f, .6f),
                    _ => layout.Offset((i - 1) * .5f, .5f)
                };
                var position = Point(frame.Slot(group.Count, i) + spread * extra, .88f);
                group[i].Instance.transform.parent.position = position;
                center += position;
            }
            if (group.Count > 0)
                player.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(center / group.Count - player.position, Vector3.up));
#if UNITY_EDITOR
            if (!tuner) tuner = gameObject.AddComponent<BattleStageTuner>();
            // tuner.Bind(this, layout, terrain, player);
            tuner.Bind(this, frame, terrain, player, stages.IndexOf(layout));
#endif
        }
#if UNITY_EDITOR
        internal void Preview(int index)
        {
            if (demo.Battle == null || !demo.Battle.CanAct) return;
            Place(stages.Preview(index));
            var ground = actors.ground.GetComponent<Terrain>();
            foreach (var spawn in demo.Stage.Spawned)
            {
                if (!spawn.Instance || !spawn.Instance.activeInHierarchy ||
                    !spawn.Instance.TryGetComponent<MonsterAppearance>(out var model)) continue;
                model.SetGround(ground.transform.position.y + ground.SampleHeight(spawn.Instance.transform.position));
                model.Face(actors.player.position);
            }
            hud.InvalidateSilhouettes();
        }
#endif
    }
}

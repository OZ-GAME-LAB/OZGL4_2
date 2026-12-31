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
        StageLightingSettings returnStage;
        BattleStageSet.Layout returnLayout;
        BernKnight knight;
        BattleStageSet.Layout layout;
        BattleStageSet.MonsterLook look;
        float framing, lift;
        MaterialPropertyBlock metal;
        static readonly int Smoothness = Shader.PropertyToID("_Smoothness");
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
#if UNITY_EDITOR
        BattleStageTuner tuner;
#endif
        float trialFov, trialAspect, trialRange;
        Vector3 trialPivot;
        Quaternion trialRotation;

        // 테스트 전투와 베른의 폐예배당은 좁은 화면에서도 무기 끝까지 들어오게 한다.
        void FrameTrial()
        {
            trialAspect = view.aspect;
            const float reference = 16f / 9f;
            view.fieldOfView = trialAspect > 0 && trialAspect < reference
                ? Camera.HorizontalToVerticalFieldOfView(
                    Camera.VerticalToHorizontalFieldOfView(trialFov, reference), trialAspect)
                : trialFov;
            // 세로가 길거나 양옆이 넓으면 지형 바깥이 보인다. 전투 중심은 두고 위에서 조금 더 내려다본다.
            float tilt = Mathf.Max(.814f * (view.fieldOfView - trialFov),
                3.34f * Mathf.InverseLerp(1.89f, 2.34f, trialAspect));
            PoseTrial(Mathf.Min(tilt, 10));
        }

        void PoseTrial(float tilt)
        {
            var facing = trialRotation * Quaternion.Euler(tilt, 0, 0);
            view.transform.SetPositionAndRotation(trialPivot - facing * Vector3.forward * trialRange, facing);
        }

        void Update()
        {
            if (trialFov <= 0 || !view) return;
            if (!demo.IsTrial && !knight) ResetFraming();
            else if (!Mathf.Approximately(trialAspect, view.aspect)) FrameTrial();
        }

        void ResetFraming()
        {
            if (trialFov > 0 && view)
            {
                view.fieldOfView = trialFov;
                PoseTrial(0);
            }
            trialFov = 0;
        }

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
            if (returnStage) RestoreSanctuary();
            if (fillLight) fillLight.enabled = false;
            if (rimLight) rimLight.enabled = false;
        }

        void Begin(BattleController battle)
        {
            var setup = battle.Setup;
            RestoreSanctuary();
            if (demo.Stage.Spawned.Count == 1 && demo.Stage.Spawned[0].MonsterId == BernPattern.Id &&
                demo.Stage.Spawned[0].Unit)
                demo.Stage.Spawned[0].Unit.TryGetComponent(out knight);
            (look, framing, lift) = setup.Grade switch
            {
                // 큰 적은 덜 당기고, 중간 보스는 명패 아래로 머리가 보이도록 시선을 높인다.
                MonsterGrade.MidBoss => (stages.midBossLook, .70f, .78f),
                MonsterGrade.FinalBoss => (stages.finalBossLook, .50f, 0f),
                _ when setup.Round >= catalog.tierThreeStart => (stages.tierThree, 1f, 0f),
                _ when setup.Round >= catalog.tierTwoStart => (stages.tierTwo, .82f, 0f),
                _ => (stages.tierOne, 1f, 0f)
            };
            if (knight)
            {
                look.scale = 1.29f;
                look.fill = 1.54f;
                look.rim = 2.13f;
                look.radius = 1.13f;
                look.offset = Vector2.zero;
            }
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
                // 단풍과 풀잎에는 캐릭터 전용 테두리 조명을 얹지 않는다.
                var canopy = spawn.Instance.TryGetComponent<TreantGrowth>(out var tree) ? tree.leaves : null;
                foreach (var skin in skins)
                {
                    if (skin == canopy) continue;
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
            if (demo.IsTrial || knight)
            {
                if (knight && knight.sanctuary)
                {
                    // 같은 폐예배당을 쓰는 일반 전투의 조명과 배치를 그대로 보관한다.
                    returnStage = active;
                    returnLayout = layout;
                    Place(stages.regular[2].WithPrefab(knight.sanctuary));
                    if (active.TryGetComponent<BernChapel>(out var chapel))
                        chapel.Enter(knight, actors.player, hud.GetComponentInParent<UiRoot>(true));
                }
                else Place(stages.For(5));
                return;
            }
            Place(TryGetComponent<BattleSceneryBinding>(out var binding) && binding.enabled
                ? BattleBackdrops.Choose(stages, binding.map, setup.Grade, setup.Round)
                : stages.For(setup.Round));
        }

        internal void RestoreSanctuary()
        {
            knight = null;
            if (!returnStage) return;
            ResetFraming();
            if (active && active != returnStage)
            {
                active.gameObject.SetActive(false);
                Destroy(active.gameObject);
            }
            (active, layout) = (returnStage, returnLayout);
            returnStage = null;
            returnLayout = null;
            active.gameObject.SetActive(true);
            actors.ground = active.GetComponentInChildren<Terrain>().transform;
            if (fillLight) fillLight.enabled = false;
            if (rimLight) rimLight.enabled = false;
        }

        void Place(BattleStageSet.Layout next)
        {
#if UNITY_EDITOR
            if (tuner) tuner.ResetLayout();
#endif
            if (next != layout)
            {
                active.gameObject.SetActive(false);
                if (active != returnStage) Destroy(active.gameObject);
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
            // 가장 큰 손날과 높이 든 수액 팔 위로도 이름과 행동이 한 줄에 들어가도록 한다.
            if (demo.IsTrial || knight)
            {
                frame.rise += .65f;
                frame.range += .56f;
                if (demo.Stage.Spawned.Count == 3) frame.pan += .57f;
            }
            if (knight)
            {
                frame.rise -= .41f;
                frame.pan -= .36f;
            }
            frame.range += extra * 1.64f;
            frame.Frame(view, frame.range);
            trialFov = demo.IsTrial || knight ? frame.fov : 0;
            if (trialFov > 0)
            {
                trialRotation = view.transform.rotation;
                trialRange = frame.range;
                trialPivot = view.transform.position + view.transform.forward * trialRange;
                FrameTrial();
            }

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
                var spot = frame.Slot(group.Count, i) + spread * extra;
                if (demo.IsTrial && group.Count > 1)
                {
                    float lane = i - .5f * (group.Count - 1);
                    spot += frame.Offset(lane * (group.Count == 2 ? .39f : .05f), lane * .20f);
                }
                var position = Point(spot, .88f);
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

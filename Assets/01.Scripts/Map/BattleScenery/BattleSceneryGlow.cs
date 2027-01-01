using GameLab.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GameLab.Scenery
{
    [DisallowMultipleComponent, AddComponentMenu("")]
    public sealed class BattleSceneryGlow : MonoBehaviour
    {
        const uint SceneryLayer = 1u << 5;
        static readonly int Age = Shader.PropertyToID("_Age");
        static readonly int Level = Shader.PropertyToID("_Level");
        static readonly int Seconds = Shader.PropertyToID("_Seconds");

        BattleSceneryAtmosphere data;
        BattleSceneryFire fire;
        UiRoot ui;
        MeshRenderer surface;
        MaterialPropertyBlock properties;
        Light[] lamps;
        Terrain ground;
        MeshRenderer[] receivers;
        bool litGround;
        bool quiet;
        float elapsed;

        internal static void Place(BattleSceneryDetails stage, Camera view, UiRoot ui)
        {
            if (!stage.clip || !view) return;
            var data = Resources.Load<BattleSceneryAtmosphere>(
                BattleScenerySettings.Folder + "Atmosphere/" + stage.clip.name);
            if (!data || data.source != stage.clip) return;

            var group = new GameObject("Scenery light");
            group.SetActive(false);
            group.transform.SetParent(stage.transform, false);
            group.transform.localPosition = -data.origin;
            var glow = group.AddComponent<BattleSceneryGlow>();
            glow.data = data;
            glow.ui = ui;
            glow.Prepare(stage, view.transform);
            group.SetActive(true);
        }

        void Prepare(BattleSceneryDetails stage, Transform view)
        {
            properties = new MaterialPropertyBlock();
            var pipeline = UniversalRenderPipeline.asset;
            // 렌더링 레이어를 끈 환경에서 캐릭터까지 비추지 않게 한다.
            if (pipeline && pipeline.useRenderingLayers)
            {
                ground = stage.GetComponentInChildren<Terrain>();
                receivers = stage.GetComponentsInChildren<MeshRenderer>(true);
                var sky = Lamp("Reflected light", LightType.Directional, data.vigil
                    ? new Color(.151f, .444f, 1f) : new Color(1f, .378f, .176f));
                sky.transform.localRotation = data.direction;
                sky.intensity = data.reflection;
                lamps = new Light[data.lamps.Length];
                var color = data.vigil ? new Color(.232f, .627f, 1f) : new Color(1f, .267f, .087f);
                for (int i = 0; i < lamps.Length; i++)
                {
                    var bulb = Lamp("Bounce", LightType.Point, color);
                    bulb.transform.localPosition = data.lamps[i].position;
                    bulb.range = data.lamps[i].range;
                    lamps[i] = bulb;
                }
            }

            if (data.vigil)
            {
                foreach (var candle in data.candles) PlaceCandle(candle);
            }
            else fire = new BattleSceneryFire(data, view);

            gameObject.AddComponent<MeshFilter>().sharedMesh = data.vigil ? data.vigil : fire.Mesh;
            surface = gameObject.AddComponent<MeshRenderer>();
            surface.sharedMaterials = data.materials;
            surface.shadowCastingMode = ShadowCastingMode.Off;
            surface.receiveShadows = false;
            surface.lightProbeUsage = LightProbeUsage.Off;
            surface.reflectionProbeUsage = ReflectionProbeUsage.Off;
            surface.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        Light Lamp(string label, LightType type, Color color)
        {
            var light = new GameObject(label).AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.type = type;
            light.shadows = LightShadows.None;
            light.color = color;
            light.gameObject.AddComponent<UniversalAdditionalLightData>().renderingLayers = SceneryLayer;
            return light;
        }

        void PlaceCandle(BattleSceneryAtmosphere.Candle candle)
        {
            var wax = new GameObject("Vigil");
            wax.transform.SetParent(transform, false);
            wax.transform.SetLocalPositionAndRotation(candle.position, candle.rotation);
            wax.transform.localScale = Vector3.one * candle.scale;
            wax.AddComponent<MeshFilter>().sharedMesh = candle.mesh;
            var renderer = wax.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = candle.materials;
            renderer.renderingLayerMask |= SceneryLayer;
            var material = renderer.sharedMaterial;
            int tint = Shader.PropertyToID(material.HasProperty("_BaseColor") ? "_BaseColor" : "_Color");
            if (!material.HasProperty(tint)) return;
            properties.SetColor(tint, material.GetColor(tint) * new Color(.756f, .806f, .879f, 1f));
            renderer.SetPropertyBlock(properties);
            properties.Clear();
        }

        // 베른 전투에서 직전 전장을 잠시 감췄다가 다시 켜는 경우에도 원래 레이어를 보존한다.
        void OnEnable()
        {
            if (!data) return;
            if (receivers != null)
            {
                for (int i = 0; i < receivers.Length; i++)
                {
                    var item = receivers[i];
                    if (!item || (item.renderingLayerMask & SceneryLayer) != 0) receivers[i] = null;
                    else item.renderingLayerMask |= SceneryLayer;
                }
                litGround = ground && (ground.renderingLayerMask & SceneryLayer) == 0;
                if (litGround) ground.renderingLayerMask |= SceneryLayer;
            }
            Draw(elapsed, ui && ui.reduceMotion);
        }

        void OnDisable()
        {
            if (receivers == null) return;
            foreach (var item in receivers)
                if (item) item.renderingLayerMask &= ~SceneryLayer;
            if (litGround && ground) ground.renderingLayerMask &= ~SceneryLayer;
        }

        void Update()
        {
            bool still = ui && ui.reduceMotion;
            if (quiet == still && (still || Time.deltaTime <= 0f)) return;
            if (!still) elapsed += Time.deltaTime;
            Draw(elapsed, still);
        }

        void Draw(float time, bool still)
        {
            float t = still ? (data.vigil ? 2.406f : 1.43f) : time;
            if (lamps != null)
            {
                for (int i = 0; i < lamps.Length; i++)
                {
                    var lamp = data.lamps[i];
                    float k = lamp.phase;
                    float pulse;
                    if (data.vigil)
                        pulse = still ? 1f : 1f + .033f * Mathf.Sin(t * 5.6f + k) + .052f * Mathf.Sin(t * 3.3f + .47f * k);
                    else
                        pulse = (1f + .108f * Mathf.Sin(t * 4.7f + k) + .06f * Mathf.Sin(t * 9.31f - k * 1.52f)
                                 + .087f * Mathf.Sin(t * 2.03f + 2f * k)) * (still ? .64f : 1f);
                    lamps[i].intensity = lamp.power * pulse;
                }
            }

            if (data.vigil)
            {
                properties.SetFloat(Age, t);
                surface.SetPropertyBlock(properties);
                // 세 번째 서브메시만 떠오르는 입자다. 동작 줄이기에서는 불빛과 반사만 남긴다.
                if (still)
                {
                    properties.SetFloat(Level, 0f);
                    surface.SetPropertyBlock(properties, 2);
                    properties.Clear();
                }
                else if (quiet) surface.SetPropertyBlock(null, 2);
            }
            else
            {
                fire.Draw(t, still);
                properties.SetFloat(Seconds, t * .79f);
                surface.SetPropertyBlock(properties);
            }
            quiet = still;
        }

        void OnDestroy()
        {
            if (fire != null) Destroy(fire.Mesh);
        }
    }
}

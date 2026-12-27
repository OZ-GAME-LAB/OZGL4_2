using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GameLab.Scenery
{
    [PreferBinarySerialization]
    public sealed class BattleSceneryLayout : ScriptableObject
    {
        [System.Serializable]
        public struct Part
        {
            public Mesh mesh;
            public Material material;
            public bool castsShadow;
            public bool usesDepth;
        }

        public TerrainData source;
        public Part[] parts;

        internal GameObject Place(Terrain terrain)
        {
            // 맵별로 미리 묶은 메시만 그린다. 원본 프리팹의 충돌체와 스크립트는 생성하지 않는다.
            var group = new GameObject("Battle Scenery");
            group.transform.SetParent(terrain.transform, false);
            var pipeline = UniversalRenderPipeline.asset;
            foreach (var part in parts)
            {
                if (!part.mesh || !part.material || (part.usesDepth && (!pipeline || !pipeline.supportsCameraDepthTexture)))
                    continue;
                var item = new GameObject(part.mesh.name) { layer = terrain.gameObject.layer };
                item.transform.SetParent(group.transform, false);
                item.AddComponent<MeshFilter>().sharedMesh = part.mesh;
                var surface = item.AddComponent<MeshRenderer>();
                surface.sharedMaterial = part.material;
                surface.shadowCastingMode = part.castsShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
                surface.lightProbeUsage = LightProbeUsage.Off;
                surface.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            }
            return group;
        }
    }
}

using GameLab.Tools.StageMapSlicer;
using UnityEngine;

namespace GameLab.UI
{
    public sealed class BattleStageSet : ScriptableObject
    {
        [System.Serializable]
        public class Layout
        {
            public StageLightingSettings prefab;
            public Vector3 origin;
            public float pitch, yaw, range, fov, rise, pan;
            public Vector2 player, solo;
            public Vector2[] pair, trio;

            // 전투 기준점에 대한 XZ 위치
            public Vector2 Slot(int count, int index) =>
                count == 1 ? solo : count == 2 ? pair[index] : trio[index];

            public Vector2 Offset(float x,float z)
            {
                var at = Quaternion.Euler(0, yaw, 0) * new Vector3(x, 0, z);
                return new Vector2(at.x, at.z);
            }

            public void Frame(Camera camera, float distance)
            {
                var rotation = Quaternion.Euler(pitch, yaw, 0);
                var pivot = Vector3.up * rise + rotation * (Vector3.right * pan);
                // camera.transform.SetPositionAndRotation(pivot - rotation * Vector3.forward * range, rotation);
                camera.transform.SetPositionAndRotation(pivot - rotation * Vector3.forward * distance, rotation);
                camera.fieldOfView = fov;
            }
        }

        [System.Serializable]
        public struct MonsterLook
        {
            [Min(.01f)] public float scale;
            [Min(0)] public float fill, rim;
            [Min(.1f)] public float radius;
            public Vector2 offset;
        }

        public Layout[] regular;
        public Layout arena;
        public Shader groundMarker;
        public MonsterLook tierOne, tierTwo, tierThree, midBossLook, finalBossLook;
        public Material darkArmor;
        [Range(0, 1)] public float armorSmoothness;
        [Min(0)] public float armorBrightness;

        public Layout For(int round) => regular[Mathf.Max(round - 1, 0) % regular.Length];

#if UNITY_EDITOR
        public Layout[] previewOnly;
        public int PreviewCount => regular.Length + previewOnly.Length;
        public Layout Preview(int index) => index < regular.Length ? regular[index] : previewOnly[index - regular.Length];
        public int IndexOf(Layout layout)
        {
            int index = System.Array.IndexOf(regular, layout);
            return index >= 0 ? index : regular.Length + System.Array.IndexOf(previewOnly, layout);
        }
#endif
    }
}

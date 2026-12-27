using GameLab.Scenery;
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

            internal Layout WithPrefab(StageLightingSettings replacement)
            {
                var copy = (Layout)MemberwiseClone();
                copy.prefab = replacement;
                return copy;
            }

            // 원본은 맵 전환과 F3 선택에 사용한다. 배치 보정은 매번 원본에서 한 번만 계산한다.
            internal Layout ForBattle(float amount, float lift, Vector2 shift, int count)
            {
                var frame = (Layout)MemberwiseClone();
                float gap = Mathf.Lerp(1f, .70f, amount);
                frame.pitch = pitch - 6f * amount + 1f;
                frame.range = range * Mathf.Lerp(1f, .76f, amount);
                frame.pan = pan * gap - .63f * amount;
                frame.rise = rise * gap + lift;
                frame.player = player * gap;
                frame.solo = solo * gap;

                // 맵의 대열 중심을 기준으로 카메라에 가까운 쪽까지 같은 간격으로 펼친다.
                // 큰 적에 필요한 추가 간격은 배치할 때 발밑 반경에 따라 더한다.
                if (count == 2)
                {
                    var center = (pair[0] + pair[1]) * (.5f * gap) + Offset(shift.x, shift.y);
                    var step = Offset(1.46f, -.76f);
                    frame.pair = new[] { center - step, center + step };
                }
                else if (count == 3)
                {
                    var center = (trio[0] + trio[1] + trio[2]) * (gap / 3f) + Offset(shift.x, shift.y);
                    var step = Offset(2.70f, -1.08f);
                    // 원근 때문에 넓어 보이는 오른쪽 간격을 가운데 몬스터로 조금 보정한다.
                    frame.trio = new[] { center - step, center + Offset(.10f, .06f), center + step };
                }
                return frame;
            }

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
        int StockCount => regular.Length + previewOnly.Length;
        public int PreviewCount => StockCount + (regular.Length == 5 && BattleScenerySettings.Enabled
            ? BattleBackdrops.AdditionalCount : 0);

        public Layout Preview(int index)
        {
            if (index < regular.Length) return regular[index];
            if (index < StockCount) return previewOnly[index - regular.Length];
            return BattleBackdrops.Preview(this, index - StockCount);
        }

        public int IndexOf(Layout layout)
        {
            int index = System.Array.IndexOf(regular, layout);
            if (index >= 0) return index;
            index = System.Array.IndexOf(previewOnly, layout);
            if (index >= 0) return regular.Length + index;
            index = BattleBackdrops.IndexOf(layout.prefab);
            return index >= 0 ? StockCount + index : regular.Length - 1;
        }
#endif
    }
}

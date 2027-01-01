using System;
using UnityEngine;

namespace GameLab.Scenery
{
    // 물결, 깃발과 빛의 움직임은 각 지형에 맞춰 미리 계산한다. 같은 맵의 인스턴스끼리 원본을 공유한다.
    [PreferBinarySerialization]
    public sealed class BattleSceneryClip : ScriptableObject
    {
        [Serializable]
        public struct Track
        {
            // 정점별로 실제 움직이는 범위만 저장한다. 변하지 않는 채널은 원본 메시를 그대로 쓴다.
            public Vector3[] origin, step;
            public byte[] positions;
            public Vector2[] fade;
            public byte[] opacity;
            public Color[] colors;
            public Vector3[] normals;
        }

        public int frames;
        public float duration;
        public Track[] surfaces;
        public Vector3[] offsets;
        public Quaternion[] rotations;
        public float[] intensity;
        public Color[] emission;
        public float[] flux;
    }
}

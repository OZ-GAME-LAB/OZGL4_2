using System;
using UnityEngine;

namespace GameLab.Scenery
{
    // 맵 슬라이스별로 미리 계산한 광원과 지면 흔적. 위치는 전투 기준점에서 잰다.
    [PreferBinarySerialization]
    public sealed class BattleSceneryAtmosphere : ScriptableObject
    {
        public BattleSceneryClip source;
        public Vector3 origin;
        public Quaternion direction;
        public float reflection;
        public Lamp[] lamps;
        public Material[] materials;

        [Serializable]
        public struct Lamp
        {
            public Vector3 position;
            public float range, power, phase;
        }

        // 영혼기사. 기존 심지 높이에 맞춘 불꽃·잔광·입자·바닥 빛을 한 메시에 담는다.
        public Mesh vigil;
        public Candle[] candles;

        [Serializable]
        public struct Candle
        {
            public Vector3 position;
            public Quaternion rotation;
            public float scale;
            public Mesh mesh;
            public Material[] materials;
        }

        // 드래곤. 지형 샘플링은 제작할 때 끝내고 전투에서는 불씨와 연기만 움직인다.
        public Hearth[] fires;
        public Plume[] plumes;
        public Cinder[] cinders;
        public Scorch[] marks;
        public Crack[] cracks;
        public Shard[] shards;

        [Serializable]
        public struct Hearth
        {
            public Vector3 position, along;
            public float span, rise, heat, smoke, drift, trail, seed;
        }

        [Serializable]
        public struct Plume
        {
            public Vector3 position;
            public float rise, width, lean, density, shimmer, depth, seed;
        }

        [Serializable]
        public struct Cinder
        {
            public Vector3 a, b;
            public float width, phase;
        }

        [Serializable]
        public struct Scorch
        {
            public Vector3 position, x, y;
            public float seed, crust, hot;
        }

        [Serializable]
        public struct Crack
        {
            public Vector3 left, right, nextLeft, nextRight;
            public Color color, nextColor;
            public float u, nextU, seed;
        }

        [Serializable]
        public struct Shard
        {
            public Vector3 a, b, c, d, high;
            public float heat, seed;
        }
    }
}

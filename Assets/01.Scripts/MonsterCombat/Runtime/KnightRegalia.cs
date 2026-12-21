using System;
using UnityEngine;

namespace OZGL4.Monsters
{
    // 모델이나 슬롯 번호가 아닌 프리팹이 외형, 소켓과 연출을 선택한다.
    [PreferBinarySerialization]
    public sealed class KnightRegalia : ScriptableObject
    {
        [Serializable]
        public struct Piece
        {
            public string socket;
            public Mesh mesh;
            public Material[] materials;
            public Vector3 point, scale;
            public Quaternion rotation;
        }

        public Piece[] pieces;
        public Color tint;
        public string[] hidden;
        public Vector3 bladeTip, mouth;
        public Quaternion collar;
        public float scale;
        public Mesh helm;
        public Material[] rim;
        public Material fire;
        public Vector3[] recoil, clothForce, drape;
        public int[] clothIndices;
        public int stride;
        public Material[] embers, seal;
        public Material wake;
        public Shader coating;
        public Vector2[] envelope;
        public Vector4[] charge;
    }
}

using UnityEngine;

namespace OZGL4.Monsters
{
    public sealed class AllyTurnMotion : ScriptableObject
    {
        public enum Rig
        {
            Fishman,
            Dragon,
            Knight
        }

        public Rig rig;
        // Blender에서 베이크한 몸통 회전 비율, 시선 회전 비율, 무게 이동 거리.
        public Vector3[] samples;
    }
}

using System;
using UnityEngine;

namespace OZGL4.Monsters.Knights
{
    // 이 순서는 기사 리그로 옮긴 60 Hz 동작과 일치한다. 베른의 전투 객체나 패턴은 참조하지 않는다.
    public enum KnightPose
    {
        Palisade, HighGuard, Gravestone, Lantern, Charged,
        Thrust, Intercept, ShieldRush, Slice, Cross, Flurry,
        Lift, Short, Cleave, Spark, Benediction, Falter,
        StaggerSpear, StaggerSword, StaggerGreatsword, StaggerStaff
    }

    [PreferBinarySerialization]
    public sealed class KnightArsenal : ScriptableObject
    {
        [Serializable]
        public sealed class Take
        {
            public KnightPose pose;
            public int[] contacts;
            public float reach;
            public Vector3[] hips, stride;
            public Quaternion[] joints;
            public int End => hips.Length-1;
        }

        [Serializable]
        public struct Implement
        {
            public Mesh mesh;
            public Material surface;
            public float tip;
        }

        // 원본 갑주 메시의 윤곽을 결정하는 정점 번호. 그리는 메시와 지면을 검사하는 점을 분리한다.
        [Serializable]
        public sealed class ContactShell
        {
            public Mesh source;
            public Vector3 centre;
            public int[] support;
        }

        public ContactShell[] shells;
        // 캐릭터 메시의 정점·재질·뼈대는 복제하지 않는다. 같은 면을 어느 조각에 붙일지 기록한다.
        [Serializable]
        public sealed class Segment
        {
            public int[] vertices, triangles, support;
        }

        [Serializable]
        public sealed class Pattern
        {
            public string skin;
            public int count, indices;
            public Segment[] pieces;
        }

        public Pattern[] patterns;

        public int[] bones;
        public Take[] takes;
        public Implement spear, greatsword, staff;
        public Material heart, wisps;
        public Mesh motes;
        // 베른의 손에 든 장검과 공격 효과 원본. 보스 프리팹과 전투 로직은 불러오지 않는다.
        public Implement sword;
        public Mesh panel, blade, spray, braid;
        public Material trail, sheen, strike, sparks, comet, spiral;
        public AudioClip thrust, cut, backhand, bash, heave, split, cast, ignite, mend, solace, stop, clang, wane, catchSoul;
        public AudioClip rush, shield, stab, metal, cleft, sear, fracture;
        // 발 디딤과 갑옷 잔향은 기사끼리만 공유한다.
        public AudioClip spurStep, softLanding, ironLanding, greaveLanding, slip;
        public AudioClip rising, riseImpact, downswing, returnImpact;
        public AudioClip lightMail, hollowMail, deepMail, drawSoul;
        public AudioClip finishThrust, drain;
        public AudioClip shortImpact, drainImpact;
        public Take this[KnightPose pose] => takes[(int)pose];
    }
}

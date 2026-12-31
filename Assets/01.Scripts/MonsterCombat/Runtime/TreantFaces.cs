using UnityEngine;

namespace OZGL4.Monsters
{
    // 원본의 체형 슬라이더와 뼈대를 유지한 채 일곱 얼굴을 한 스킨에 보관한다.
    // 프리팹은 해당 얼굴 키만 켠다. 전투 중에는 메시를 복제하거나 교체하지 않는다.
    [PreferBinarySerialization]
    public sealed class TreantFaces : ScriptableObject
    {
        public Mesh source;
        public Mesh skin;
        public TreantRole[] variants;
    }
}

using OZGL4.Monsters;
using UnitType = global::OZGL4.Monsters.MonsterType;
using UnityEngine;

namespace OZGL4.MonsterTest
{
    public sealed class MonsterTestCube : MonoBehaviour
    {
        [SerializeField] private MonsterKind kind = MonsterKind.Physical;
        [SerializeField, Min(1)] private int maxHp = 26;
        [SerializeField, Min(1)] private int attackDamage = 8;
        [SerializeField] private GameObject cube = null;
        [SerializeField] private BoxCollider hitbox = null;
        [SerializeField] private MonsterUnit unit = null;

        internal Bounds HitBounds => hitbox.bounds;
        internal Vector3 HitCenter => hitbox.transform.TransformPoint(hitbox.center);

        public MonsterState CreateState()
        {
            if (unit == null && !TryGetComponent(out unit))
                return new MonsterState(kind, maxHp, attackDamage);

            MonsterKind runtimeKind = unit.Type switch
            {
                UnitType.Magic => MonsterKind.Magic,
                UnitType.Support => MonsterKind.Support,
                _ => MonsterKind.Physical
            };
            unit.Health.Reset();
            return new MonsterState(runtimeKind, unit.Health, unit.AttackDamage);
        }

        public bool TryHit(Ray ray, out RaycastHit hit) => hitbox.Raycast(ray, out hit, 100f);

        public void SetAlive(bool alive) => cube.SetActive(alive);
    }
}

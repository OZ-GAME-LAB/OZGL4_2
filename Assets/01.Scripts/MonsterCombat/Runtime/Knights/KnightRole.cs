using System;
using UnityEngine;
using OZGL4.Monsters.Knights.Visual;

namespace OZGL4.Monsters.Knights
{
    [DisallowMultipleComponent, RequireComponent(typeof(MonsterUnit))]
    public sealed class KnightRole : MonoBehaviour
    {
        [SerializeField] int monsterId;
        [SerializeField] KnightVisualBank bank;
        [SerializeField] KnightProfile profile;

        public int MonsterId => monsterId;
        public KnightSpec Spec => KnightRoster.Find(monsterId);
        public KnightVisualBank Bank => bank;
        public int ProfileId => profile?.id ?? 0;
        public NativeActor Actor { get; private set; }
        bool released;

        // Spawn, initialize HP, set the final transform, activate, then bind once.
        // No AI, controller, player or damage events are installed by this component.
        public NativeActor BindVisual(Camera camera, Func<Vector3,float> floor = null)
        {
            if (!Application.isPlaying || !gameObject.activeInHierarchy || !camera || released)
                throw new InvalidOperationException("활성 전투 인스턴스와 전장 카메라가 필요합니다.");
            if (Actor != null) return Actor;
            if (!bank || bank.source == null || ProfileId != Spec.Id % 100 ||
                GetComponent<MonsterAppearance>().enabled || GetComponent<KnightVeil>().enabled)
                throw new InvalidOperationException("기사 역할 또는 포즈 드라이버 설정 오류 " + monsterId);
            Actor = new NativeActor(new Studio(bank.source,camera,transform,floor),profile.Copy(),gameObject);
            Actor.sceneTravel = true;
            Actor.Frame(0);
            return Actor;
        }

        // Call on permanent removal, before the spawner destroys the object. Never on Body -> Soul.
        public void ReleaseVisual()
        {
            if (released) return;
            released = true;
            Actor?.Dispose();
            Actor = null;
        }
        void OnDestroy() => ReleaseVisual();
    }
}

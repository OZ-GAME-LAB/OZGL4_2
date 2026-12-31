using UnityEngine;
using UnityEngine.Events;

namespace GameLab.UI
{
    // 선택 프리팹에서는 FEEL의 MMF_Player가 각 입자계를 실행한다.
    public sealed class CombatBurst : MonoBehaviour
    {
        [SerializeField] ParticleSystem[] layers;
        [SerializeField] Transform floor;
        [SerializeField] Light flash;
        [SerializeField] MeshFilter shards;
        [SerializeField] UnityEvent onStrike;

        float litAt, peak, duration;

        CombatShards glints;
        LuciaRosePetals petals;

        internal void Trace(PlayerAnimation actor, PlayerAttackMotion motion, UiRoot ui, Camera view, AttackStyle style, Color tint)
            => glints?.Trace(actor, motion, ui, view, style, tint);

        internal void PreparePetals(Material material)
        {
            petals ??= new LuciaRosePetals(transform, material);
        }

        void Awake()
        {
            if (shards) glints = new CombatShards(shards);
        }

        void OnDestroy()
        {
            petals?.Dispose();
            glints?.Dispose();
        }

        internal void Strike(Vector3 point, Vector3 direction, float ground, Color tint, float scale,
            Camera view, int adventurer, ImpactPath path, bool authored, int sequence, ImpactResult result, ImpactContact contact)
        {
            // 같은 공격이 이어져도 불티의 부채꼴이 조금씩 돌아가게 한다.
            float spin = Mathf.Repeat(Time.frameCount * 137.508f, 66) - 33;
            Quaternion aim = Quaternion.LookRotation(direction + Vector3.up * .37f);
            transform.SetPositionAndRotation(point, aim * Quaternion.AngleAxis(spin, Vector3.forward));
            bool lucia = adventurer == LuciaActor.Number;
            if (adventurer == 1 && (glints == null || !view)) authored = false;
            // 결과별 잔광이 보이도록 중심부와 장미는 일반 타격 크기로 유지한다.
            if (result != ImpactResult.Normal) scale = Mathf.Min(scale, 1f);
            float spread = lucia && path == ImpactPath.Magic ? scale * LuciaContact.Spread : scale;
            float impactScale = lucia ? LuciaContact.ImpactScale : 1f;
            float radius = spread * impactScale;
            transform.localScale = Vector3.one * radius;
            floor.SetPositionAndRotation(new Vector3(point.x, ground + .015f, point.z), Quaternion.identity);
            bool golden = adventurer == 1 && authored && result == ImpactResult.Normal &&
                path != ImpactPath.Riposte && contact is not (ImpactContact.Block or ImpactContact.Resist);
            Color sparks = golden ? new Color32(255, 155, 37, 255) : ImpactPalette.Contact(adventurer, tint, false);
            foreach (var system in layers)
            {
                system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = system.main;
                main.startColor = sparks;
                // 직접 명중한 기술은 전용 타격광을 사용한다. 풀을 재사용할 때 공통 발광도 복구한다.
                if (system == layers[0])
                {
                    var emission = system.emission;
                    emission.enabled = !authored;
                }
            }

            // 연출에서 소모한 난수가 다음 적의 행동이나 아이템 추첨을 바꾸지 않도록 격리한다.
            var random = Random.state;
            try
            {
                Random.InitState(unchecked(Time.frameCount * 137 + point.GetHashCode()));
                glints?.Show(view, direction, ground, spread, adventurer, tint, path, result, contact);
                if (onStrike.GetPersistentEventCount() > 0) onStrike.Invoke();
                else foreach (var system in layers) system.Play(false);
            }
            finally { Random.state = random; }

            if (lucia) petals?.Show(view, point, path, sequence);
            else petals?.Hide();

            if (!flash) return;
            litAt = Time.time;
            duration = .084f + .042f * scale;
            peak = (authored ? 2.2f : 3.2f) * scale;
            flash.transform.position = point - direction * (.19f * impactScale) + Vector3.up * (.14f * impactScale);
            flash.color = golden ? new Color(1, .53f, .102f) : adventurer is 2 or 5
                ? Color.Lerp(ImpactPalette.Contact(adventurer, Color.white, true), Color.white, .13f)
                : Color.Lerp(tint, Color.white, .18f);
            flash.range = 2.56f * radius;
            flash.intensity = peak;
            flash.enabled = true;
        }

        void LateUpdate()
        {
            glints?.Tick();
            petals?.Tick();
            if (!flash || !flash.enabled) return;
            float light = 1f - Mathf.Clamp01((Time.time - litAt) / duration);
            flash.intensity = peak * light * light * light;
            if (light <= 0) flash.enabled = false;
        }
    }
}

using System;
using System.Collections;
using UnityEngine;
using Step = OZGL4.Monsters.MonsterActionResolver.Step;

namespace OZGL4.Monsters
{
    // 호출자가 턴을 시작하고, 이 컴포넌트가 개별 적중과 복귀까지 순서대로 처리한다.
    [DisallowMultipleComponent]
    public sealed class MonsterMotion : MonoBehaviour
    {
        [SerializeField, Min(.01f)] float travelSeconds = .78f;
        [SerializeField, Min(0)] float contactSeconds = .15f;
        [SerializeField, Min(.01f)] float returnSeconds = .55f;
        Transform visual;
        Vector3 home;
        GameObject projectile;
        Material material;
        int generation;
        public bool Busy { get; private set; }

        public IEnumerator PlayTurn(MonsterEncounter encounter, Collider target, Action refresh = null)
        {
            if (encounter == null) throw new ArgumentNullException(nameof(encounter));
            return Animate(encounter.Next, target, () => encounter.Finished, step =>
            {
                encounter.Impact(step);
                refresh?.Invoke();
            });
        }

        internal IEnumerator Animate(Func<Step> next, Collider target, Func<bool> finished, Action<Step> impact)
        {
            if (Busy || !isActiveAndEnabled || !target || next == null)
                throw new InvalidOperationException("적 턴 모션을 시작할 수 없습니다.");
            int token = ++generation;
            Busy = true;
            try
            {
                while (token == generation && target && next() is { } step)
                {
                    yield return Play(step, target, finished, token);
                    if (token != generation || !target) yield break;
                    impact(step);
                    yield return new WaitForSeconds(contactSeconds);
                    if (token != generation) yield break;
                    if (projectile) projectile.SetActive(false);
                    if (visual)
                    {
                        var end = visual.localPosition;
                        for (float t = 0; token == generation && visual && t < 1; t += Time.deltaTime / returnSeconds)
                        {
                            visual.localPosition = Vector3.Lerp(end, home, Mathf.SmoothStep(0, 1, t));
                            yield return null;
                        }
                    }
                    if (token == generation) Restore();
                }
            }
            finally
            {
                if (token == generation) Cancel();
            }
        }

        IEnumerator Play(Step step, Collider target, Func<bool> finished, int token)
        {
            var unit = step.Actor.Unit;
            if (!unit || unit.IsDead) yield break;
            var body = unit.GetComponentInChildren<Collider>();
            if (!body) throw new InvalidOperationException($"{unit.name} 공격 콜라이더 누락");
            bool reach = step.Strike || step.Action.key == MonsterActionKey.StealGold;
            bool cast = (reach && unit.Type == MonsterType.Magic) || step.Action.key == MonsterActionKey.ManaBurn;
            // 루트와 HPPoint는 제자리에 두고 모델과 모델의 콜라이더만 움직인다.
            var start = unit.ProjectileOrigin(body.bounds.center);
            var offset = Vector3.zero;
            if (cast) ShowProjectile(start);
            else
            {
                var model = unit.VisualRoot ? unit.VisualRoot : body.transform;
                if (model == unit.transform || !model.IsChildOf(unit.transform))
                    throw new InvalidOperationException($"{unit.name} 하위 모델이 필요합니다.");
                visual = model;
                home = model.localPosition;
                offset = reach ? ContactOffset(body, target) : Vector3.up * .36f;
                offset = model.parent.InverseTransformVector(offset);
            }
            for (float t = 0; ; t += Time.deltaTime / travelSeconds)
            {
                if (token != generation || !unit || unit.IsDead || !target || finished()) yield break;
                if (cast) projectile.transform.position = Vector3.Lerp(start, target.bounds.center, t);
                else visual.localPosition = home + offset * Mathf.SmoothStep(0, 1, t);
                if (t >= 1) yield break;
                yield return null;
            }
        }

        static Vector3 ContactOffset(Collider body, Collider target)
        {
            Vector3 delta = target.bounds.center - body.bounds.center;
            delta.y = 0;
            float near = 0, far = 1;
            for (int i = 0; i < 15; i++)
            {
                float t = (near + far) * .5f;
                if (Physics.ComputePenetration(body, body.transform.position + delta * t, body.transform.rotation,
                    target, target.transform.position, target.transform.rotation, out _, out _)) far = t;
                else near = t;
            }
            if (far < 1) return delta * far;
            var bounds = body.bounds.extents + target.bounds.extents;
            float span = Mathf.Max(Mathf.Abs(delta.x) / bounds.x, Mathf.Abs(delta.z) / bounds.z);
            return span > 1 ? delta * (1 - 1 / span) : Vector3.zero;
        }

        void ShowProjectile(Vector3 position)
        {
            if (!projectile)
            {
                projectile = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                projectile.name = "Monster Projectile";
                projectile.GetComponent<Collider>().enabled = false;
                projectile.transform.localScale = Vector3.one * .48f;
                material = projectile.GetComponent<Renderer>().material;
                material.color = new Color(.74f, .08f, 1);
            }
            projectile.transform.position = position;
            projectile.SetActive(true);
        }

        void Restore()
        {
            if (visual) visual.localPosition = home;
            visual = null;
            if (projectile) projectile.SetActive(false);
        }

        public void Cancel()
        {
            generation++;
            Restore();
            Busy = false;
        }

        void OnDisable() => Cancel();
        void OnDestroy()
        {
            if (projectile) Destroy(projectile);
            if (material) Destroy(material);
        }
    }
}

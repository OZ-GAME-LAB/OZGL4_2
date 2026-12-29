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
        MonsterAppearance look;
        Vector3 home;
        float travel;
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
                    bool reach = step.Strike || step.Action.key == MonsterActionKey.StealGold;
                    yield return Play(step.Actor.Unit, step.Action.key, reach, target, finished, token);
                    if (token != generation || !target) yield break;
                    impact(step);
                    yield return Recover(token, false);
                    if (token == generation) Restore();
                }
            }
            finally
            {
                if (token == generation) Cancel();
            }
        }

        // 복제 씬의 코어가 처리한 공격을 재생한다. 이 경로는 전투 상태를 변경하지 않는다.
        // 12/18 전찬우 수정 · 근접 접촉 및 투사체 도착 프레임 전달
        // 후속 AI 인계 · 이 파일 검토 시 사용자에게 변경 내용과 이유 안내
        // internal IEnumerator ShowStrike(MonsterUnit unit, Collider target)
        internal IEnumerator ShowStrike(MonsterUnit unit, Collider target, Action onContact = null, float speed = 1f)
        {
            if (Busy || !target || !unit || unit.IsDead) yield break;
            int token = ++generation;
            Busy = true;
            try
            {
                // yield return Play(unit, MonsterActionKey.Attack, true, target, () => false, token, true);
                yield return Play(unit, MonsterActionKey.Attack, true, target, () => false, token, true, onContact, speed);
                // 12/26 전찬우 · 기본 돌진도 반격 피격 후 복귀한다. AI 검토 시 사용자에게 공유.
                // 12/26 전찬우 · 기본 공격도 무기를 거둔 뒤 복귀 이동만 기다리도록 아래로 이동. AI 검토 시 사용자에게 공유.
                // while (token==generation && look && look.HoldingRiposte && !look.Dying) yield return null;
                if (token == generation) yield return Recover(token, true, speed);
            }
            finally
            {
                if (token == generation) Cancel();
            }
        }

        IEnumerator Recover(int token, bool presentation, float speed = 1f)
        {
            if (!presentation) yield return new WaitForSeconds(contactSeconds);
            if (token != generation) yield break;
            if (projectile && projectile.activeSelf)
            {
                if (presentation) yield return null;
                if (token != generation) yield break;
                projectile.SetActive(false);
            }
            if (look && !visual)
            {
                float start = travel + (presentation ? Time.deltaTime : contactSeconds);
                for (float t = start; token == generation && look && t < look.FollowThrough; t += Time.deltaTime * GameLab.UI.BattlePace.After(speed, t - travel))
                {
                    if (presentation && look.Reacting) yield break;
                    look.Return(t, 0);
                    yield return null;
                }
            }
            if (!visual) yield break;
            var end = visual.localPosition;
            float duration = look ? travel + look.FollowThrough : returnSeconds;
            for (float t = presentation ? Time.deltaTime : 0; token == generation && visual && t < duration; t += Time.deltaTime * GameLab.UI.BattlePace.After(speed, t))
            {
                if (presentation && (!look || look.Dying)) yield break;
                // 12/26 전찬우 · 공격 클립은 끝까지 재생하고 남은 반격 동안에는 그 자리에서 대기한다. AI 검토 시 사용자에게 공유.
                if (presentation && look.HoldingRiposte && t >= look.FollowThrough)
                {
                    look.FinishAction();
                    while (token == generation && visual && look && !look.Dying && look.HoldingRiposte)
                        yield return null;
                    if (token != generation || !visual || !look || look.Dying) yield break;
                }
                float fraction = look
                    ? look.Return(t, travel) : Mathf.SmoothStep(0, 1, t / duration);
                visual.localPosition = Vector3.Lerp(end, home, fraction);
                yield return null;
            }
        }

        IEnumerator Play(MonsterUnit unit, MonsterActionKey action, bool reach, Collider target,
            // 12/18 전찬우 수정 · 연출 전용 적중 알림
            // Func<bool> finished, int token, bool presentation = false)
            Func<bool> finished, int token, bool presentation = false, Action onContact = null, float speed = 1f)
        {
            if (!unit || unit.IsDead) yield break;
            var body = unit.GetComponentInChildren<Collider>();
            if (!body) throw new InvalidOperationException($"{unit.name} 공격 콜라이더 누락");
            bool cast = (reach && unit.Type == MonsterType.Magic) || action == MonsterActionKey.ManaBurn;
            // 루트와 HPPoint는 제자리에 두고 모델과 모델의 콜라이더만 움직인다.
            if (reach || cast)
            {
                look = unit.GetComponent<MonsterAppearance>();
                if (look)
                {
                    look.SetCharging(false);
                    look.Face(target.transform.position);
                }
            }
            if (action == MonsterActionKey.ChargeHeavyAttack && !reach)
            {
                unit.GetComponent<MonsterAppearance>()?.SetCharging(true);
                yield return new WaitForSeconds(MonsterAppearance.ChargePoseTime);
                yield break;
            }
            var start = unit.ProjectileOrigin(body.bounds.center);
            var offset = Vector3.zero;
            travel = 0;
            if (cast)
            {
                if (look)
                {
                    for (float t = 0; t < look.Windup; t += Time.deltaTime * GameLab.UI.BattlePace.Before(speed, look.Windup - t, Time.deltaTime))
                    {
                        if (token != generation || !unit || unit.IsDead || !target || finished()) yield break;
                        look.AttackAt(t);
                        yield return null;
                    }
                    start = unit.ProjectileOrigin(body.bounds.center);
                }
                ShowProjectile(start);
                travel = travelSeconds * .5f;
            }
            else
            {
                var model = unit.VisualRoot ? unit.VisualRoot : body.transform;
                if (model == unit.transform || !model.IsChildOf(unit.transform))
                    throw new InvalidOperationException($"{unit.name} 하위 모델이 필요합니다.");
                visual = model;
                home = model.localPosition;
                offset = reach ? ContactOffset(body, target) : Vector3.up * .36f;
                if (look)
                {
                    offset = look.LimitApproach(body.bounds, target.bounds, offset);
                    travel = look.TravelTime(offset.magnitude);
                }
                offset = model.parent.InverseTransformVector(offset);
            }
            var destination = target.bounds.center;
            if (presentation && cast)
            {
                var surface = target.ClosestPoint(start);
                destination = surface + (start - surface).normalized * (projectile.transform.lossyScale.x * .5f);
            }
            float duration = !look ? travelSeconds : cast ? travel : travel + look.Windup;
            for (float t = 0; ; t += Time.deltaTime *
                (cast ? 1 : GameLab.UI.BattlePace.Before(speed, duration - t, Time.deltaTime)))
            {
                if (token != generation || !unit || unit.IsDead || !target || finished()) yield break;
                if (cast)
                {
                    if (look) look.Return(t, 0);
                    projectile.transform.position = Vector3.Lerp(start, presentation ? destination : target.bounds.center, t / duration);
                }
                else
                {
                    float fraction = look ? look.Advance(t, travel) : Mathf.SmoothStep(0, 1, t / duration);
                    visual.localPosition = home + offset * fraction;
                }
                // 12/18 전찬우 수정 · 복귀 시작 전 마지막 접근 프레임
                // if (t >= duration) yield break;
                if (t >= duration)
                {
                    onContact?.Invoke();
                    yield break;
                }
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
            if (look) look.FinishAction();
            look = null;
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

using System.Collections;
using System.Collections.Generic;
using OZGL4.BattleCore;
using UnityEngine;

namespace OZGL4.Monsters
{
    // 복제 씬에서 외형과 연출만 관리한다. 전투 상태는 변경하지 않는다.
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(BattleDemo))]
    public sealed class ChaTierView : MonoBehaviour
    {
        public Transform player, ground;
        readonly Queue<(MonsterUnit unit, MonsterActionKey action, MonsterUnit recipient)> attacks = new();
        readonly Dictionary<MonsterUnit, (FishmanHands hands, ChaRoleMotion role)> models = new();
        readonly List<GameObject> defeats = new();
        ChaSpellView spells;
        MonsterMotion motion;
        Collider target;
        Coroutine playback;
        BattleDemo demo;
        BattleController current;

        void OnEnable()
        {
            demo = GetComponent<BattleDemo>();
            spells ??= new ChaSpellView(transform, models.Keys);
            if (!motion) motion = gameObject.AddComponent<MonsterMotion>();
            if (player) target = player.GetComponentInChildren<Collider>(true);
            demo.BattleStarted += Bind;
            if (demo.Battle != null) Bind(demo.Battle);
        }

        void OnDisable()
        {
            demo.BattleStarted -= Bind;
            Unbind();
        }

        void Unbind()
        {
            if (current != null)
            {
                current.EnemyActed -= ShowAttack;
                current.EnemyDied -= ShowDefeat;
            }
            foreach (var visual in defeats)
                if (visual) Destroy(visual);
            defeats.Clear();
            current = null;
            foreach (var unit in models.Keys)
                if (unit) unit.PresentationRequested -= QueueAction;
            spells?.Cancel();
            models.Clear();
            if (playback != null) StopCoroutine(playback);
            playback = null;
            attacks.Clear();
            if (motion) motion.Cancel();
        }

        void Bind(BattleController battle)
        {
            Unbind();
            if (!ground) return;
            current = battle;
            foreach (var enemy in battle.Enemies)
            {
                var unit = demo.Stage.GetUnit(enemy.Slot);
                if (!unit || !unit.TryGetComponent<MonsterAppearance>(out var view)) continue;
                view.SetGround(ground.position.y);
                var hands = view.TwoHandCast ? FishmanHands.Bind(view.Model) : null;
                var role = view.HasRoleMotion ? new ChaRoleMotion(view, unit.Type, view.Model) : null;
                models[unit] = (hands, role);
                unit.PresentationRequested += QueueAction;
                if (player) view.Face(player.position);
            }
            battle.EnemyActed += ShowAttack;
            battle.EnemyDied += ShowDefeat;
        }

        void ShowDefeat(int slot)
        {
            var unit = demo.Stage.GetUnit(slot);
            if (!unit || !models.ContainsKey(unit) || !unit.TryGetComponent<MonsterAppearance>(out var view)) return;
            var visual = view.PlayDefeatVisual(transform, ground.position.y);
            if (visual) defeats.Add(visual);
        }

        // 코어가 피해 계산을 끝낸 뒤 발생하는 이벤트다. 연출에서 피해를 호출하지 않는다.
        void ShowAttack(EnemyTurnStep step)
        {
            var unit = demo.Stage.GetUnit(step.Slot);
            if (step.PlayerDamage <= 0 || !target || !unit || unit.IsDead) return;
            QueueAction(unit, MonsterActionKey.Attack, null);
        }

        void QueueAction(MonsterUnit unit, MonsterActionKey action, MonsterUnit recipient)
        {
            attacks.Enqueue((unit, action, recipient));
            playback ??= StartCoroutine(PlayAttacks());
        }

        // 대기 모션이 평가된 뒤에만 시전 자세를 얹는다.
        void LateUpdate() => spells?.Tick();
        void OnDestroy() => spells?.Dispose();

        IEnumerator PlayAttacks()
        {
            yield return null;
            while (attacks.Count > 0)
            {
                var (unit, action, recipient) = attacks.Dequeue();
                if (!unit || !unit.TryGetComponent<MonsterAppearance>(out var view)) continue;
                while (unit && !unit.IsDead && view && view.Reacting) yield return null;
                if (!unit || unit.IsDead || !view || !view.isActiveAndEnabled) continue;
                if (!models.TryGetValue(unit, out var model)) continue;
                var (hands, role) = model;
                if (role == null && action == MonsterActionKey.Attack && (unit.Type != MonsterType.Magic || hands == null))
                    yield return motion.ShowStrike(unit, target);
                else
                    yield return spells.Play(unit, view, hands, action, recipient, target, role);
            }
            playback = null;
        }
    }
}

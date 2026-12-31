using System;
using System.Collections.Generic;
using UnityEngine;
using OZGL4.BattleCore;

namespace OZGL4.Monsters
{
    public sealed partial class MonsterEncounter
    {
        internal BossTurn Boss => battle.Boss;
        internal int FirstPatternHit => battle.FirstPatternHit;
#if UNITY_EDITOR
        // Apply only on this encounter's next eligible draw. A cutscene does not own the roll.
        internal bool CompareClassic { get; set; }
        internal void Rehearse(BossMove move)
        {
            if (bern != null && move.IsBern()) bern.Rehearsal = move;
            else patterns[0].Rehearse(move);
        }
#endif
        internal ChaTierView Actors { get; set; }
        internal MonsterUnit UnitAt(int index) => (uint)index < (uint)slots.Length ? slots[index].Unit : null;
        internal int UnitCount => slots.Length;
        internal EnemySpec Companion(int index)
        {
            var row = slots[index].Source.Record;
            return new EnemySpec(index, row.id, row.displayName, row.hp, row.attack);
        }

        // 망루의 창이 투창을 마치기 전에 집결의 장검이 같은 칸에 들어올 수 있다.
        // 전투 대상은 즉시 바꾸되, 이미 대기 중인 타격과 소멸 동작은 이전 무기가 마친다.
        List<BossCompanion> departing;
        void ReleaseDeparted(bool closing)
        {
            if (departing == null) return;
            for (int i = departing.Count - 1; i >= 0; --i)
            {
                var arm = departing[i];
                if (!closing && arm && arm.FinishingArm) continue;
                if (arm) ReleaseCompanion(arm.GetComponent<MonsterUnit>());
                departing.RemoveAt(i);
            }
        }

        // The original roster stays in MonsterSpawner. Only the battle gets new target slots.
        void PrepareBoss(bool interrupted = false)
        {
#if UNITY_EDITOR
            if (CompareClassic) return;
#endif
            ReleaseDeparted(false);
            BossTurn turn;
            if (bern != null)
                turn = bern.Prepare(Round, slots[0].Unit, battle.Conditions[0], Boss, interrupted);
            else
            {
                if (patterns is not { Length: 1 } || !patterns[0].SecondPhase ||
                    slots[0].Source.Record.id is not (23001 or 24001)) return;
                turn = patterns[0].Prepare(Round, battle.Conditions[0]);
            }
            battle.Boss = turn;
            // After the regular refill, before the lantern refund. Both eggs share the cost.
            turn.HatchCost(receiver.Player);
            int size = turn.Bern ? turn.Wave > 0 ? 5 : turn.HasTargets ? 2 : 1 :
                turn.Middle != BossAlly.None ? 4 : turn.HasTargets ? 3 : 1;
            int n = Math.Max(slots.Length, size);
            if (n == 1) return;
            for (int i = 1; i < n; i++)
            {
                var role = turn.Role(i);
                var old = UnitAt(i);
                if (role == BossAlly.None)
                {
                    if (old && !old.IsDead) old.Health.Retire();
                    continue;
                }
                if (old && !old.IsDead && role != BossAlly.Fireball &&
                    (!turn.Bern || turn.KeepsArm(i)) && slots[i].Source.Record.id == Id(role)) continue;
                var actor = CreateCompanion(role, i);
                if (old)
                {
                    if (turn.Hatched && old.TryGetComponent<BossCompanion>(out var egg))
                        actor.Unit.GetComponent<BossCompanion>().InheritShell(egg);
                    old.BattleAttached = false;
                    old.Health.Retire();
                    if (turn.Bern && Actors && Application.isPlaying &&
                        old.TryGetComponent<BossCompanion>(out var arm) && arm.FinishingArm)
                        (departing ??= new List<BossCompanion>(1)).Add(arm);
                    else ReleaseCompanion(old);
                }
                if (i == slots.Length) Array.Resize(ref slots, i + 1);
                slots[i] = actor;
                battle.SetCompanion(i, actor);
            }
        }

        static int Id(BossAlly role) => 900000 + (int)role;

        MonsterTurnPlanner CreateCompanion(BossAlly role, int slot)
        {
            int power = BossTurn.Attack(role);
            var row = new MonsterRecord
            {
                id = Id(role), displayName = role.Name(), type = global::MonsterType.Physical,
                grade = MonsterGrade.Normal, hp = BossTurn.Health(role),
                attack = power > 0 ? power : 4,
                physicalTaken = 100, magicTaken = 100, chaosTaken = 100,
                actions = new[] { new MonsterActionWeight(1, 100) }
            };
            static bool Lookup(int id, out MonsterActionRecord action)
            {
                action = new MonsterActionRecord
                {
                    id = id, key = MonsterActionKey.Attack, value = 100,
                    target = MonsterActionTarget.Player, displayName = "공격"
                };
                return id == 1;
            }
            var owner = slots[0].Unit;
            // The egg already supplies the collider, HP anchor and monster components.
            // Fireballs borrow only that rig. Their visible meshes belong to the field.
            var rig = role == BossAlly.Fireball ? BossAlly.FireEgg : role;
            var prefab = role.IsArm() ? owner.GetComponent<BernKnight>().Spirit(role) :
                Resources.Load<MonsterUnit>("GameLab/Companions/" + rig);
            if (!prefab) throw new InvalidOperationException($"보스 소환 프리팹 누락 · {role}");
            var unit = UnityEngine.Object.Instantiate(prefab, owner.transform.parent, false);
            try
            {
                unit.name = row.displayName;
                var source = new MonsterActionSource(row, unit, Lookup);
                var actor = new MonsterTurnPlanner(unit, source) { ScriptedIntent = _ => source.Attack };
                actor.Plan(Round, null);
                unit.BattleAttached = true;
                unit.GetComponent<BossCompanion>().Place(owner, slot, role, Round, Actors);
                return actor;
            }
            catch
            {
                ReleaseCompanion(unit);
                throw;
            }
        }

        static void ReleaseCompanion(MonsterUnit unit)
        {
            if (!unit) return;
            unit.gameObject.SetActive(false);
            if (Application.isPlaying) UnityEngine.Object.Destroy(unit.gameObject);
            else UnityEngine.Object.DestroyImmediate(unit.gameObject);
        }

        internal void Dismiss()
        {
            if (Boss == null) return;
            for (int i = 1; i < slots.Length; i++)
            {
                var unit = slots[i].Unit;
                if (unit && !unit.IsDead) unit.Health.Retire();
            }
        }

        internal int Ward(int slot, BossTurn turn, MonsterCondition main) =>
            Math.Max(slots[slot].Guard, turn?.Ward(slot, main) ?? 0);

        internal int FixedLoss(int amount) => slots[0].Unit.TakeDamage(amount);
    }
}

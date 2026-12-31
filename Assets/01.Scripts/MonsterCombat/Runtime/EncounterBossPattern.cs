using System;
using System.Collections.Generic;
using Key = MonsterActionKey;

namespace OZGL4.Monsters
{
    public sealed partial class MonsterEncounter
    {
        internal bool IsSecondPhase(int slot) =>
            slot == 0 && bern?.SecondPhase == true ||
            patterns != null && (uint)slot < (uint)patterns.Length && patterns[slot]?.SecondPhase == true;
    }

    // 한 전투에서 각 보스가 실제로 끝낸 행동만 기억한다.
    internal sealed class EncounterBossPattern
    {
        readonly MonsterTurnPlanner actor;
        readonly PlayerStatus player;
        readonly BossRhythm memory;
        readonly Func<float> roll;
        bool forced;
        internal bool SecondPhase => memory.SecondPhase;
        BossMovePicker moves;

        internal BossTurn Prepare(int round, MonsterCondition state)
        {
            moves ??= new BossMovePicker(actor.Source.Record.grade == MonsterGrade.FinalBoss);
            return moves.Prepare(actor, round, state, memory, player.MaxMp, roll);
        }

#if UNITY_EDITOR
        internal void Rehearse(BossMove move)
        {
            moves ??= new BossMovePicker(actor.Source.Record.grade == MonsterGrade.FinalBoss);
            moves.Rehearsal = move;
        }
#endif

        internal static EncounterBossPattern Attach(MonsterTurnPlanner slot, DataManager db, PlayerStatus player)
        {
            var row = slot.Source.Record;
            if (row.grade is not (MonsterGrade.MidBoss or MonsterGrade.FinalBoss))
                return null;
            var keys = new Dictionary<int, Key>();
            bool attack = false, defend = false;
            foreach (var link in row.actions)
            {
                if (!db.TryGetMonsterAction(link.actionId, out var action))
                    return null;
                if (action.key is not (Key.Attack or Key.Defend or Key.HeavyAttack or Key.SelfBuff or Key.ReflectBuff))
                    return null; // Changed DB contract. Keep its original weighted draw.
                if (link.weight > 0 && action.key == Key.Attack)
                    attack = true;
                if (link.weight > 0 && action.key == Key.Defend)
                    defend = true;
                if (!keys.TryAdd(link.actionId, action.key))
                    return null;
            }
            if (!attack || !defend)
                return null;
            return new EncounterBossPattern(slot, player, new BossRhythm(row, keys));
        }

        EncounterBossPattern(MonsterTurnPlanner actor, PlayerStatus player, BossRhythm memory)
        {
            this.actor = actor;
            this.player = player;
            this.memory = memory;
            roll = () => UnityEngine.Random.value;
            actor.ScriptedIntent = Choose;
        }

        MonsterActionRecord Choose(int round)
        {
            if (moves?.Current is { } turn)
            {
                memory.SupportingAttack = turn.ExtraStrike;
                memory.AfterBreath = turn.Breath;
            }
            var key = memory.Choose(round, actor.Unit.CurrentHp, actor.Guard, actor.PowerTurns,
                actor.ReflectTurns, actor.ItemUses, forced, roll, null, player.MaxMp, actor.HideIn);
            return actor.Source.ByKey(key);
        }

        internal void Observe(int round, bool skipped, bool forced)
        {
            if (actor.Unit.IsDead)
                return;
            this.forced = forced;
            memory.Complete(round, actor.Intent.key, skipped, !skipped && actor.Unit.ResolvedActionBlocked);
        }
    }
}

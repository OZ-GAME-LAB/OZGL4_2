using System;
using Key = MonsterActionKey;
using static OZGL4.Monsters.BossMove;

namespace OZGL4.Monsters
{
    internal sealed class BossMovePicker
    {
        readonly bool dragon;
        readonly BossMove[] candidates = new BossMove[4];
        int count, seen;
        bool rested = true, summoned;
        BossMove last;
        internal BossTurn Current { get; private set; }

        internal BossMovePicker(bool dragon) => this.dragon = dragon;

        // Runs once, after the base draw. A special occupies the chosen action's slot.
        internal BossTurn Prepare(MonsterTurnPlanner actor, int round, MonsterCondition condition,
            BossRhythm rhythm, int maxMana, Func<float> roll)
        {
            if (Current?.Round == round) return Current;
            // This picker runs only on second-phase turns. Retire an unspent first-phase buff
            // before the new intent is exposed, even on a forced rest or a skipped turn.
            if (dragon) actor.ClearReflection();
            BossMove chosen = Pick(actor, rhythm, maxMana, roll);
#if UNITY_EDITOR
            if (Rehearsal != None)
            {
                chosen = Rehearsal;
                Rehearsal = None;
            }
#endif
            Current = new BossTurn(chosen, round, condition.Stagger, Current, Dungeon.RunMode.EnemyScale);
            summoned |= Current.Spawns;
            rested = !Current.ReplacesAction;
            if (!rested)
            {
                seen |= 1 << (int)chosen;
                last = chosen;
            }
            return Current;
        }

#if UNITY_EDITOR
        internal BossMove Rehearsal { get; set; }
#endif

        BossMove Pick(MonsterTurnPlanner actor, BossRhythm rhythm, int maxMana, Func<float> roll)
        {
            if (!dragon && actor.HideIn == 0) return Fog;
            if (Current is { Move: Slam, Delivered: true }) return Quake;
            var key = actor.Intent.key;
            if (dragon && key == Key.ReflectBuff) return Mirror;
            if (dragon && Current?.Breath == true) return Heat;
            if (!rested) return None;
            bool near = dragon && actor.ItemUses + Math.Max(1, maxMana) >= actor.Source.Record.specialValue;
            bool pressure = Current?.ExtraStrike == true;
            count = 0;
            switch (key)
            {
                case Key.Attack:
                    if (dragon) Add(Wing);
                    else
                    {
                        if (!pressure || actor.SelfPower == 0) Add(Roots);
                        Add(Drain);
                        if (rhythm.Allows(Key.Defend)) Add(Bark);
                    }
                    break;
                case Key.HeavyAttack when !near && !pressure:
                    if (dragon)
                    {
                        Add(Dive);
                        // Ash can still be guarding even after the attacking hatchling died.
                        if (Current?.Alive(2) != true || Current.Right is not (BossAlly.Ash or BossAlly.AshEgg))
                            Add(Rain);
                        Add(Eclipse);
                        if (!summoned && actor.SelfPower == 0) Add(Altar);
                    }
                    else
                    {
                        Add(Pitch);
                        if (actor.HideIn != 1) Add(Slam);
                    }
                    break;
                case Key.Defend or Key.SelfBuff when !summoned && !near:
                    if (dragon) Add(Nest);
                    else
                    {
                        Add(Grove);
                        Add(Sap);
                    }
                    break;
            }
            if (count == 0) return None;
            if (count == 1) return candidates[0];
            int remaining = 0;
            for (int i = 0; i < count; i++)
                if ((seen & (1 << (int)candidates[i])) == 0) candidates[remaining++] = candidates[i];
            if (remaining == 0)
                for (int i = 0; i < count; i++)
                    if (candidates[i] != last) candidates[remaining++] = candidates[i];
            return candidates[remaining == 1 ? 0 : Math.Min(remaining - 1, (int)(roll() * remaining))];
        }

        void Add(BossMove move) => candidates[count++] = move;
    }
}

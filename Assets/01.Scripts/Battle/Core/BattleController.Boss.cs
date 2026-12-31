using OZGL4.Monsters;

namespace OZGL4.BattleCore
{
    public sealed partial class BattleController
    {
        internal MonsterEncounter Encounter => (enemySide as EncounterEnemySide)?.ItemTarget;
        internal bool IsCompanion(int slot) => slot >= Setup.Enemies.Count && slot < enemies.Count;

        // Only append or replace between rounds. EnemyState identity is the input generation:
        // an attack committed against an egg must not retarget the new hatchling.
        void SyncCompanions()
        {
            var source = Encounter;
            if (source?.Boss == null) return;
            if (source.Boss.Move == BossMove.Grove) Pack?.BindVine(source.Boss);
            for (int i = 1; i < source.UnitCount; i++)
            {
                var spec = source.Companion(i);
                if (i == enemies.Count) enemies.Add(new EnemyState(spec));
                else if (enemies[i].MonsterId != spec.MonsterId || source.Boss.Role(i) == BossAlly.Fireball ||
                    source.Boss.Bern && source.Boss.Alive(i) && !source.Boss.KeepsArm(i))
                    enemies[i] = new EnemyState(spec);
                enemies[i].SetHp(source.UnitAt(i).CurrentHp);
            }
        }

        // Tell the presentation which result came from a companion, even when
        // several items and a blast resolve inside the same equipment step.
        internal BossAlly RewardSource { get; private set; }
        internal int BlastRoots { get; private set; }

        internal void CollectCompanions(int meleeSlot = 0)
        {
            var source = Encounter;
            if (source?.Boss is not { HasTargets: true } turn || player.IsDead) return;
            int dead = 0;
            for (int i = 1; i < enemies.Count; i++)
                if (enemies[i].IsDead) dead |= 1 << i;
            if (turn.Move == BossMove.Rain)
            {
                int recoil;
                BlastRoots = turn.RainMask & (dead >> 1);
                try
                {
                    RewardSource = BossAlly.Fireball;
                    recoil = turn.Detonate(dead, meleeSlot, (slot, blast) =>
                    {
                        ItemDamage(slot, source.UnitAt(slot).TakeDamage(blast));
                        return enemies[slot].IsDead;
                    });
                }
                finally
                {
                    BlastRoots = 0;
                    RewardSource = BossAlly.None;
                }
                if (recoil > 0) player.TakeDamage(recoil);
                return;
            }
            var (hurt, heal, block, stagger) = turn.Collect(dead);
            try
            {
                if (block > 0)
                {
                    RewardSource = BossAlly.Scale;
                    ItemBlock(block);
                }
                if (heal > 0)
                {
                    RewardSource = BossAlly.Flower;
                    ItemHeal(heal);
                }
                if (stagger > 0 && !enemies[0].IsDead) source.Condition(0).AddStagger(stagger);
                if (hurt > 0 && !enemies[0].IsDead)
                {
                    RewardSource = turn.Move == BossMove.Altar ? BossAlly.Flame : BossAlly.Spines;
                    ItemDamage(0, source.FixedLoss(hurt));
                }
            }
            finally { RewardSource = BossAlly.None; }
        }

        void ReportDeath(int slot)
        {
            if (IsCompanion(slot)) return;
            if (Knights == null || Knights.Fight.State(slot).Credited && creditedSlots.Add(slot))
                EnemyDied?.Invoke(slot);
        }
    }
}

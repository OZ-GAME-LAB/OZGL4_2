using System;
using OZGL4.Monsters;

namespace OZGL4.BattleCore
{
    public sealed partial class BattlePack
    {
        BossTurn CurrentBoss => projection == null ? enemies.Boss : projection.Turn;

        internal BagItem RootGear => CurrentBoss is { Move: BossMove.Roots, Cut: false } turn ? turn.FirstGear : null;

        internal const string VineHint = "가시묘목을 처치하면 덩굴이 풀립니다.";
        internal bool IsBound(BagItem item) => item != null && item == CurrentBoss?.BoundItem;

        internal void BindVine(BossTurn turn)
        {
            // Never disturb the combat RNG or search by type if two copies share the same icon.
            int eligible = 0;
            foreach (var item in bag.Items)
                if (Available(item)) eligible++;
            if (eligible == 0) return;
            int chosen = (turn.Round - 1) % eligible;
            foreach (var item in bag.Items)
                if (Available(item) && chosen-- == 0)
                {
                    turn.BindVine(item);
                    break;
                }

            // 덩굴이 묶을 후보인지 확인한다. 봉인할 수 있는 아이템만 고르고, 회복약이 없는 비상 주머니는 뺀다.
            static bool Available(BagItem item) =>
                // item.Record.category != ItemCategory.Weapon && ItemLinks.CanUse(item.Record) &&
                ItemLinks.CanBind(item.Record) &&
                (item.Record.Effect != EffectKey.RemedyPouch || item.Bottles > 0 && item.HealPerBottle > 0);
        }

        bool HasGuard(int slot) => projection == null ? enemies.Guarded(slot) :
            enemies.Ward(slot, projection.Turn, Condition(0)) > 0;

        internal static bool Adjacent(int slot, int other, bool companions)
        {
            if (!companions) return Math.Abs(slot - other) == 1;
            return slot == 0 && other is 1 or 2 || other == 0 && slot is 1 or 2;
        }

        void CommitBossStep(BagItem item, int slot, int blockBefore)
        {
            var turn = CurrentBoss;
            if (turn == null) return;
            bool direct = slot == 0 && (ItemLinks.Direct(item) || item.Record.Effect == EffectKey.Pierce);
            turn.Used(item, direct, (projection?.Block ?? actor.CurrentBlock) > blockBefore);
            if (!turn.HasTargets) return;
            int melee = turn.Move == BossMove.Rain && slot > 0 && ItemLinks.Direct(item) &&
                item.Data.AttackStyle == AttackStyle.Melee ? slot : 0;
            if (projection == null)
            {
                battle.CollectCompanions(melee);
                return;
            }
            if (projection.Hp <= 0) return;
            int dead = 0;
            for (int i = 1; i < projection.Targets.Count; i++)
                if (projection.Targets[i].Hp <= 0) dead |= 1 << i;
            if (turn.Move == BossMove.Rain)
            {
                int recoil = turn.Detonate(dead, melee, (index, blast) =>
                {
                    var target = projection.Targets[index];
                    target.Hit(blast, false);
                    return target.Hp <= 0;
                });
                ProjectRecoil(recoil);
                return;
            }
            var (hurt, heal, block, stagger) = turn.Collect(dead);
            projection.Block += block;
            if (heal > 0) projection.Hp = Math.Min(actor.MaxHp, projection.Hp + heal);
            if (stagger > 0 && Alive(0)) Condition(0).AddStagger(stagger);
            if (hurt > 0 && Alive(0)) projection.Targets[0].Hit(hurt, false);
        }
    }
}

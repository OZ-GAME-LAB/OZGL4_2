using System;
using Key = MonsterActionKey;
using static OZGL4.Monsters.BossMove;

namespace OZGL4.Monsters
{
    public sealed partial class MonsterActionResolver
    {
        internal BossTurn Boss { get; set; }
        internal PlayerStatus Hero { get; set; }
        int part, eclipseHits;
        int? finalMana;

        internal void CaptureMana()
        {
            if (Boss?.Move == Eclipse || Boss?.Bern == true) finalMana = Hero.CurrentMp;
        }

        internal void SetCompanion(int index, MonsterTurnPlanner actor)
        {
            if (index == slots.Length)
            {
                Array.Resize(ref slots, index + 1);
                Array.Resize(ref Conditions, index + 1);
            }
            else slots[index].Unit.Defeated -= OnDeath;
            slots[index] = actor;
            Conditions[index] = new MonsterCondition();
            actor.Unit.Defeated += OnDeath;
        }

        bool Hide(int index) => slots[index].HideIn == 0 && Boss?.Revealed != true;

        Step BossStep(int index, MonsterTurnPlanner actor)
        {
            if (Boss.Bern) return BernStep(index, actor);
            var role = Boss.Role(index);
            if (index != 0 && (!Boss.Alive(index) || Boss.Sleeps(index, Conditions[0]) ||
                role is BossAlly.Fireball or BossAlly.FireEgg or BossAlly.AshEgg or BossAlly.Flame or BossAlly.Scale)) return null;
            if (Boss.Move == Rain && Boss.Rain == 0) return null;
            int hit = index == cursor ? part : 0;
            var action = actor.Intent;
            bool strike = index == 0 ? Boss.Move is not (Grove or Sap or Nest or Mirror) :
                BossTurn.Attack(role) > 0;
            action.key = strike ? index == 0 && Boss.Move is Altar or Slam or Dive ? Key.HeavyAttack : Key.Attack :
                role == BossAlly.Flower ? Key.Heal :
                role == BossAlly.Ash ? Key.Defend : Key.SelfBuff;
            action.displayName = index == 0 ? Boss.Move.Name() : role.Name();
            int mana = finalMana ?? Hero.CurrentMp;
            // 예고는 총 피해량이고 개별 전투 기록은 이 타격 하나의 위력이다.
            if (index == 0 && Boss.Move == Eclipse)
                action.value = hit == 0 ? Math.Min(1, MovePower(Boss, 0, 0, mana, Conditions[0],
                    Conditions[0], FirstStrikeReduction, true)) : 1;
            else action.value = Boss.Raw(index, hit, Conditions[0], mana, Hero.MaxMp);
            return new Step(actor, action, strike ? -1 : 0, false, Boss.Move, role, hit, mana,
                Boss.Rain, Boss.RainMask);
        }

        internal int FirstPatternHit => Boss?.Move is Pitch or Dive or Drain
            ? MovePower(Boss, 0, 0, Hero.CurrentMp, Conditions[0], Conditions[0], FirstStrikeReduction, true) : 0;

        int MovePower(BossTurn turn, int slot, int hit, int mp, MonsterCondition main,
            MonsterCondition status, int cover, bool first)
        {
            int raw = turn.Raw(slot, hit, main, mp, Hero.MaxMp);
            // 일식은 비어 있는 마나 한 칸당 최대 10타다. 이전 턴의 공격 강화로 타수가 늘지 않는다.
            if (slot == 0 && turn.Move != Eclipse)
                raw = effects.Damage(raw, 100, slots[0].SelfPower);
            int amount = first ? status.Attack(raw) : Math.Max(0, raw - status.Weakness);
            return AfterCover(amount, cover);
        }

        // Deflection spends HP immediately. A surviving caster takes the hit in the return
        // motion, instead of playing its full hit animation before the throw even begins.
        static int Deflect(MonsterUnit unit, int amount)
        {
            if (unit.ItemHit != null || unit.CurrentHp <= amount)
                return -unit.TakeDamage(amount);
            try
            {
                unit.ItemHit = AbsorbReaction;
                return -unit.TakeDamage(amount);
            }
            finally { unit.ItemHit = null; }
            static void AbsorbReaction(MonsterAppearance _) { }
        }

        // A second impact gets its own ticket. Ripostes, death and block are resolved in between.
        bool ApplyMove(Step step, int slot, MonsterCondition condition)
        {
            var actor = step.Actor;
            var main = slots[0];
            int loss = 0;
            if (step.Strike)
            {
                bool beam = slot == 0 && Boss.Move == Eclipse;
                // 약화와 첫 타격 감소를 광선 전체에 한 번 적용하고 방어도와 체력은 한 칸씩 깎는다.
                int strike = beam && step.Part > 0 ? 1 : MovePower(Boss, slot, step.Part,
                    finalMana ?? Hero.CurrentMp, Conditions[0], condition, FirstStrikeReduction, step.Part == 0);
                if (beam && step.Part == 0)
                {
                    eclipseHits = strike;
                    strike = Math.Min(1, strike);
                }
                if (strike > 0) FirstStrikeReduction = condition.DrainReduction = 0;
                int before = Hero.CurrentBlock;
                loss = player.TakeHit(strike);
                bool blocked = strike > 0 && before >= strike && loss == 0;
                step.FullyBlocked = blocked;
                step.Disrupted = Boss.Broken(Conditions[0]);
                if (slot == 0)
                {
                    switch (Boss.Move)
                    {
                        case Pitch when step.Part == 0 && blocked:
                            step.BossHpChange = Deflect(main.Unit, 12);
                            break;
                        case Drain:
                            if (blocked) step.BossHpChange = Deflect(main.Unit, 6);
                            else if (loss > 0) step.BossHpChange = main.Unit.Health.Heal(Math.Min(10, loss));
                            break;
                        case Slam:
                            Boss.Delivered = !Boss.Broken(condition);
                            break;
                        case Altar:
                            Boss.Breath = true;
                            if (step.Part + 1 == Boss.Parts && Boss.Alive(2))
                            {
                                main.Guard = Math.Max(main.Guard, 50);
                                main.GuardUntil = Round + 1;
                            }
                            break;
                    }
                    if (!Hero.IsDead && !main.Unit.IsDead && step.Part + 1 < (beam ? eclipseHits : Boss.Parts) &&
                        !(Boss.Move == Dive && blocked))
                    {
                        cursor = 0;
                        part = step.Part + 1;
                    }
                }
            }
            // Each sapling strikes on its own ticket and still performs its support effect.
            if (step.Ally is BossAlly.Bud or BossAlly.Flower && !main.Unit.IsDead)
                step.BossHpChange = main.Unit.Health.Heal(Boss.Bloom ? 8 : 4);
            else if (step.Ally is BossAlly.Shell or BossAlly.Ash)
                Boss.NextShield = BossTurn.Protection(step.Ally);
            Log?.Invoke(step.Strike ? $"{step.Action.displayName} 피해 {loss}" : step.Action.displayName);
            return true;
        }

        // Shared by the live intent and the equipment forecast. No roll, buff or cover is consumed.
        internal int ProjectBoss(BossTurn turn, int requested, BattleCore.BattlePack.Outcome preview = null)
        {
            if (turn.Bern) return ProjectBern(turn, requested, preview);
            int cover = FirstStrikeReduction, total = 0;
            var main = preview?.Targets[0].Condition ?? Conditions[0];
            if (requested <= 0 && turn.Hidden && !main.SkipAction || (preview?.Targets[0].Hp ?? slots[0].Unit.CurrentHp) <= 0)
                return 0;
            int block = preview?.Block ?? Hero.CurrentBlock;
            int mp = preview?.Mp ?? finalMana ?? Hero.CurrentMp;
            int hp = preview?.Targets[0].Hp ?? slots[0].Unit.CurrentHp;
            for (int i = cursor; i < slots.Length; i++)
            {
                if (i == 0 && turn.Hidden || turn.Role(i) == BossAlly.Fireball) continue;
                var actor = slots[i];
                var status = preview?.Targets[i].Condition ?? Conditions[i];
                if (status.SkipAction || actor.Interrupted || (preview?.Targets[i].Hp ?? actor.Unit.CurrentHp) <= 0 ||
                    turn.Sleeps(i, main)) continue;
                bool custom = i != 0 || turn.ReplacesAction;
                if (!custom && actor.Intent.key is not (Key.Attack or Key.HeavyAttack)) continue;
                if (i == 0 && cursor == 0 && part > 0 && turn.Move == Eclipse)
                {
                    int remaining = Math.Max(0, eclipseHits - part);
                    if (requested == 0) return remaining;
                    total += remaining;
                    block = Math.Max(0, block - remaining);
                    continue;
                }
                int count = i == 0 && custom ? turn.Parts : 1;
                int damage = 0;
                for (int h = i == cursor ? part : 0; h < count; h++)
                {
                    int amount = custom
                        ? MovePower(turn, i, h, mp, main, status, cover, h == 0)
                        : AfterCover(status.Attack(effects.Damage(actor.Unit.AttackDamage, actor.Intent.value, actor.SelfPower)), cover);
                    if (amount > 0) cover = 0;
                    damage += amount;
                    bool blocked = amount > 0 && block >= amount;
                    block = Math.Max(0, block - amount);
                    if (i == 0 && blocked && h == 0)
                    {
                        if (turn.Move == Dive) break;
                        if (turn.Move == Pitch && hp <= 12 || turn.Move == Drain && hp <= 6)
                            return requested <= 0 ? damage : 0;
                    }
                }
                if (requested == i) return damage;
                total += damage;
            }
            return requested < 0 ? total : 0;
        }
    }
}

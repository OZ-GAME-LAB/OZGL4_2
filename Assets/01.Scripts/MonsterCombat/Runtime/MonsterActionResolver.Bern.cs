using System;
using Key = MonsterActionKey;

namespace OZGL4.Monsters
{
    public sealed partial class MonsterActionResolver
    {
        Step BernStep(int slot, MonsterTurnPlanner actor)
        {
            if (Conditions[0].SkipAction || slot != 0 && !Boss.Alive(slot)) return null;
            if (slot == 0 && Boss.Move == BossMove.Rally) return null;
            int hit = slot == cursor ? part : 0;
            int mana = finalMana ?? Hero.CurrentMp;
            var contact = Boss.Contact(slot, hit, Conditions[0], mana);
            if (slot != 0 && contact.Blow == BernBlow.Wait) return null;
            var action = actor.Intent;
            action.key = contact.Healing ? Key.Heal : contact.Power == 0 ? Key.SelfBuff :
                contact.Heavy ? Key.HeavyAttack : Key.Attack;
            action.value = contact.Power;
            action.displayName = slot == 0 ? Boss.Move.Name() : Boss.Role(slot).Name();
            return new Step(actor, action, contact.Healing ? 0 : -1, false, Boss.Move, Boss.Role(slot), hit, mana)
            {
                Blow = contact.Blow
            };
        }

        int BernPower(int slot, int raw, MonsterCondition status, int cover, bool first)
        {
            if (slot == 0) raw = effects.Damage(raw, 100, slots[0].SelfPower);
            return AfterCover(first ? status.Attack(raw) : Math.Max(0, raw - status.Weakness), cover);
        }

        bool ResolveBern(Step step, int slot, MonsterCondition condition)
        {
            if (step.Blow == BernBlow.Restore)
            {
                step.BossHpChange = slots[0].Unit.Health.Heal(step.Action.value);
                Log?.Invoke($"{step.Action.displayName} · 베른 체력 +{step.BossHpChange}");
                return true;
            }
            if (!step.Strike) return true;
            int power = BernPower(slot, step.Action.value, condition, FirstStrikeReduction, step.Part == 0);
            if (power > 0) FirstStrikeReduction = condition.DrainReduction = 0;
            bool covered = Hero.CurrentBlock >= power;
            int loss = player.TakeHit(power);
            step.FullyBlocked = covered && loss == 0;
            step.Disrupted = step.Blow is BernBlow.Rumble or BernBlow.Thrust && slot == 0;
            int next = Boss.Following(slot, step.Part, step.FullyBlocked);
            if (next >= 0 && !Hero.IsDead && !slots[0].Unit.IsDead && !step.Actor.Unit.IsDead)
            {
                cursor = slot;
                part = next;
            }
            Log?.Invoke($"{step.Action.displayName} 피해 {loss}");
            return true;
        }

        // 총 피해량과 개별 명패에 같은 방어도 순서를 적용한다. 마우스를 올려 둔 장비는 사본만 읽는다.
        int ProjectBern(BossTurn turn, int requested, BattleCore.BattlePack.Outcome preview)
        {
            var main = preview?.Targets[0].Condition ?? Conditions[0];
            bool Survives(int slot, MonsterCondition condition)
            {
                int hp = preview?.Targets[slot].Hp ?? slots[slot].Unit.CurrentHp;
                // 적 턴에 마나를 기록하는 시점에는 화상 처리가 끝나 있다.
                return (finalMana.HasValue ? hp : turn.AfterBurn(slot, hp, condition)) > 0;
            }
            if (main.SkipAction || !Survives(0, main)) return 0;
            int cover = FirstStrikeReduction, total = 0;
            int block = preview?.Block ?? Hero.CurrentBlock;
            int mp = preview?.Mp ?? finalMana ?? Hero.CurrentMp;
            for (int i = cursor; i < slots.Length; i++)
            {
                if (i != 0 && !turn.Alive(i)) continue;
                var status = preview?.Targets[i].Condition ?? Conditions[i];
                if (status.SkipAction || slots[i].Interrupted || i > 0 && !Survives(i, status)) continue;
                int damage = 0, hit = i == cursor ? part : 0;
                while (hit >= 0)
                {
                    var contact = turn.Contact(i, hit, main, mp);
                    if (contact.Healing || contact.Power == 0) break;
                    int amount = BernPower(i, contact.Power, status, cover, hit == 0);
                    if (amount > 0) cover = 0;
                    damage += amount;
                    hit = turn.Following(i, hit, block >= amount);
                    block = Math.Max(0, block - amount);
                }
                if (requested == i) return damage;
                total += damage;
            }
            return requested < 0 ? total : 0;
        }
    }
}

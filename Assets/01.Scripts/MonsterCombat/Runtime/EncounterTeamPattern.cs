using System;
using Key = MonsterActionKey;

namespace OZGL4.Monsters
{
    // 팀 전투의 한 턴만 평가한다. DB와 실행 순서, 이미 예고한 행동은 바꾸지 않는다.
    internal sealed class EncounterTeamPattern
    {
        // 로컬 편성 시험에서 정한 상대 보정치. 원본 가중치, 스탯과 효과는 DB 값이다.
        const int Base = 100, Repeat = 50, Third = 15, Cover = 150, SoloAttack = 85;
        const int RecentBurn = 20, UsefulHeal = 120, SmallHeal = 50;
        const int HealWindow = 3, CheckHealingFrom = 9, MinHeals = 2;
        const double TwoHits = .72, BoostedHits = .35, AfterInterrupt = .45, AfterVolley = .25;
        const double MultipleGuards = .50, BurnAndTaunt = .20, AllSkills = .55;
        const int MaxSlots = 3, WeightScale = 1_000_000;

        sealed class Member
        {
            internal readonly MonsterTurnPlanner Actor;
            internal readonly int Slot;
            internal readonly MonsterActionRecord[] Menu;
            internal readonly MonsterActionWeight[] Choices;
            internal readonly int[] Scores;
            internal readonly double[] Totals;
            internal readonly bool CanTaunt;
            internal int LastRound, Streak;
            internal Key Last;
            internal float Roll;
            internal MonsterActionRecord Pick;

            internal Member(MonsterTurnPlanner actor, int slot)
            {
                Actor = actor;
                Slot = slot;
                var links = actor.Source.Record.actions;
                Menu = Array.ConvertAll(links, link => actor.Source.ById(link.actionId));
                Choices = (MonsterActionWeight[])links.Clone();
                Scores = new int[links.Length];
                Totals = new double[links.Length];
                CanTaunt = actor.Source.Has(Key.Taunt);
            }

            internal bool Wounded => Actor.Unit.CurrentHp <= Actor.Unit.MaxHp / 2;
            internal bool ActedBefore(int round) => LastRound > 0 && LastRound == round - 1;
        }

        struct Plan
        {
            internal int Hits, Guards, Skills;
            internal bool Taunt, Burn, Heal, Charge, Steal, Boost;

            internal bool Allows(Key key) => key switch
            {
                Key.Taunt or Key.ChargeHeavyAttack => !Taunt && !Charge,
                Key.ManaBurn => !Burn,
                Key.Heal => !Heal,
                Key.StealGold => !Steal,
                Key.DamageTakenUp or Key.AllyDamageUp => !Boost,
                _ => true
            };

            internal void Add(Key key)
            {
                switch (key)
                {
                    case Key.Attack: case Key.HeavyAttack: Hits++; return;
                    case Key.Defend: Guards++; return;
                    case Key.Taunt: Taunt = true; break;
                    case Key.ManaBurn: Burn = true; break;
                    case Key.Heal: Heal = true; break;
                    case Key.ChargeHeavyAttack: Charge = true; break;
                    case Key.StealGold: Steal = true; break;
                    case Key.DamageTakenUp: case Key.AllyDamageUp: Boost = true; break;
                }
                Skills++;
            }
        }

        readonly MonsterActionResolver battle;
        readonly Member[] members, drawing;
        readonly int[] hp = new int[HealWindow];
        readonly bool[] healed = new bool[HealWindow];
        int round, count, alive, wounded, missing, lastBurn, burnStreak;
        int blockPower, blockVulnerability;
        bool restHeal, recentVolley;

        internal static EncounterTeamPattern Create(MonsterTurnPlanner[] slots, MonsterActionResolver battle)
        {
            // 공격과 방어 중 하나를 뽑을 수 없는 특수 편성은 원래 추첨 경로를 쓴다.
            if (slots.Length > MaxSlots) return null;
            foreach (var slot in slots)
            {
                if (slot.Unit.Grade is not (MonsterGrade.Normal or MonsterGrade.Elite)) return null;
                bool attack = false, guard = false;
                foreach (var link in slot.Source.Record.actions)
                {
                    if (link.weight <= 0) continue;
                    var key = slot.Source.ById(link.actionId).key;
                    attack |= key == Key.Attack;
                    guard |= key == Key.Defend;
                }
                if (!attack || !guard) return null;
            }
            return new EncounterTeamPattern(slots, battle);
        }

        EncounterTeamPattern(MonsterTurnPlanner[] slots, MonsterActionResolver battle)
        {
            this.battle = battle;
            members = new Member[slots.Length];
            for (int i = 0; i < slots.Length; i++) members[i] = new Member(slots[i], i);
            drawing = new Member[slots.Length];
        }

        internal void Reset()
        {
            foreach (var m in members) m.LastRound = m.Streak = 0;
            blockPower = blockVulnerability = lastBurn = burnStreak = 0;
            Array.Clear(hp, 0, hp.Length);
            Array.Clear(healed, 0, healed.Length);
        }

        internal void Interrupt(Key key)
        {
            if (key == Key.AllyDamageUp) blockPower = round + 1;
            if (key == Key.DamageTakenUp) blockVulnerability = round + 1;
        }

        // 실제 적중한 행동만 기록한다. 차단, 그로기, 사망으로 취소된 예고는 세지 않는다.
        internal void Observe(int slot, Key action)
        {
            var m = members[slot];
            m.Streak = m.ActedBefore(round) && m.Last == action ? m.Streak + 1 : 1;
            m.Last = action;
            m.LastRound = round;
            if (action == Key.Heal) healed[round % HealWindow] = true;
            if (action != Key.ManaBurn) return;
            burnStreak = lastBurn == round - 1 ? burnStreak + 1 : 1;
            lastBurn = round;
        }

        internal void Prepare(int nextRound)
        {
            round = nextRound;
            count = alive = wounded = missing = 0;
            var plan = new Plan { Boost = battle.Power > 0 || battle.Vulnerability > 0 };
            int hits = 0, totalHp = 0;
            foreach (var m in members)
            {
                if (m.ActedBefore(round) && m.Last is Key.Attack or Key.HeavyAttack) hits++;
                var s = m.Actor;
                if (s.Unit.IsDead) continue;
                alive++;
                totalHp += s.Unit.CurrentHp;
                missing = Math.Max(missing, s.Unit.MaxHp - s.Unit.CurrentHp);
                if (m.Wounded) wounded++;
                if (s.NeedsDraw(round))
                {
                    m.Roll = UnityEngine.Random.value;
                    drawing[count++] = m;
                }
                else
                {
                    s.Plan(round, null);
                    plan.Add(s.Released ? Key.HeavyAttack : s.Intent.key);
                }
            }
            recentVolley = hits >= 2;
            CheckHealing(totalHp);
            for (int i = 0; i < count; i++) ScoreActions(drawing[i]);

            // 앞 슬롯의 선택이 나머지 행동을 막지 않도록 가능한 뒷자리 조합의 점수를 합산한다.
            for (int i = 0; i < count; i++)
            {
                var m = drawing[i];
                if (!TryPick(i, plan))
                {
                    // 모든 조합이 무효라면 저장한 난수로 원본 DB를 한 번씩만 읽는다.
                    for (int j = 0; j < count; j++)
                    {
                        var original = drawing[j];
                        original.Actor.Plan(round, null, original.Actor.Source.Pick(original.Roll));
                    }
                    return;
                }
                plan.Add(m.Pick.key);
            }
            for (int i = 0; i < count; i++)
                drawing[i].Actor.Plan(round, null, drawing[i].Pick);
        }

        void CheckHealing(int totalHp)
        {
            int index = round % HealWindow, uses = 0;
            foreach (bool active in healed) if (active) uses++;
            restHeal = round >= CheckHealingFrom && uses >= MinHeals && hp[index] <= totalHp;
            hp[index] = totalHp;
            healed[index] = false;
        }

        void ScoreActions(Member m)
        {
            var actions = m.Actor.Source.Record.actions;
            for (int i = 0; i < actions.Length; i++)
            {
                var action = m.Menu[i];
                int repeat = !m.ActedBefore(round) || m.Last != action.key ? Base :
                    m.Streak >= 2 ? Third : Repeat;
                m.Scores[i] = actions[i].weight * repeat * Factor(m, action) / Base;
            }
        }

        int Factor(Member m, MonsterActionRecord action)
        {
            switch (action.key)
            {
                case Key.Taunt:
                    if (alive == 1 || battle.Taunt >= 0) return 0;
                    return wounded > (m.Wounded ? 1 : 0) ? Cover : Base;
                case Key.ManaBurn:
                    if (lastBurn == 0 || lastBurn != round - 1) return Base;
                    return burnStreak >= 2 ? 0 : RecentBurn;
                case Key.Heal:
                    if (restHeal || missing == 0) return 0;
                    return missing >= action.value ? UsefulHeal : SmallHeal;
                case Key.AllyDamageUp:
                    return alive > 1 && blockPower != round && battle.CanTarget(m.Slot) ? Base : 0;
                case Key.DamageTakenUp:
                    return blockVulnerability != round && battle.CanTarget(m.Slot) ? Base : 0;
                case Key.Attack: return alive == 1 && m.CanTaunt ? SoloAttack : Base;
                default: return Base;
            }
        }

        bool TryPick(int index, Plan plan)
        {
            var m = drawing[index];
            double max = 0;
            for (int i = 0; i < m.Menu.Length; i++)
            {
                m.Totals[i] = Contribution(index, i, plan);
                max = Math.Max(max, m.Totals[i]);
            }
            if (max <= 0) return false;
            // 같은 비율로 정규화한 복사본만 DB의 기존 추첨기에 넘긴다.
            for (int i = 0; i < m.Menu.Length; i++)
            {
                double score = m.Totals[i];
                m.Choices[i].weight = score > 0 ? Math.Max(1, (int)Math.Round(score / max * WeightScale)) : 0;
            }
            var row = m.Actor.Source.Record;
            row.actions = m.Choices;
            m.Pick = m.Actor.Source.ById(row.PickActionId(m.Roll));
            return true;
        }

        double Contribution(int index, int action, Plan plan)
        {
            var m = drawing[index];
            int weight = m.Scores[action];
            var key = m.Menu[action].key;
            if (weight <= 0 || !plan.Allows(key)) return 0;
            plan.Add(key);
            if (++index == count) return weight * TeamScore(plan);
            double total = 0;
            for (int i = 0; i < drawing[index].Menu.Length; i++)
                total += Contribution(index, i, plan);
            return weight * total;
        }

        double TeamScore(Plan plan)
        {
            if (plan.Hits >= MaxSlots || alive > 1 && plan.Guards == alive) return 0;
            double score = 1;
            if (plan.Hits >= 2)
            {
                score = plan.Boost ? BoostedHits : TwoHits;
                if (blockPower == round || blockVulnerability == round) score *= AfterInterrupt;
                if (recentVolley) score *= AfterVolley;
            }
            if (plan.Guards > 1) score *= MultipleGuards;
            if (plan.Burn && plan.Taunt) score *= BurnAndTaunt;
            if (plan.Skills == MaxSlots) score *= AllSkills;
            return score;
        }
    }
}

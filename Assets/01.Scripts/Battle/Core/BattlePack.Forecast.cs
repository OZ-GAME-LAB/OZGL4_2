using System;
using System.Collections.Generic;
using System.Linq;
using OZGL4.Monsters;

namespace OZGL4.BattleCore
{
    // 12/19 전찬우 · 아이템 사용 결과 예측, 적 턴 진행 제외 · AI 확인 시 사용자에게 변경 안내
    public sealed partial class BattlePack
    {
        public sealed class UseForecast
        {
            public readonly int TargetSlot;
            public readonly Plan Plan;
            public readonly IReadOnlyList<Outcome> Outcomes;

            internal UseForecast(int targetSlot, Plan plan, Outcome[] outcomes)
            {
                TargetSlot = targetSlot;
                Plan = plan;
                Outcomes = outcomes;
            }
        }

        public sealed class TargetForecast
        {
            public readonly int Before;
            public MonsterCondition Condition { get; internal set; }
            public int Hp { get; private set; }
            public int Damage => Before - Hp;
            public int Direct { get; private set; }
            public int Extra => Damage - Direct;

            internal TargetForecast(int hp, MonsterCondition condition)
            {
                Before = Hp = hp;
                Condition = condition.Copy();
            }

            internal int Hit(int power, bool direct)
            {
                int damage = Math.Clamp(power, 0, Hp);
                Hp -= damage;
                if (direct) Direct += damage;
                return damage;
            }
        }

        public readonly struct StepForecast
        {
            // 12/19 전찬우 · 룰렛 발동 위치와 추첨 무기 구분 · AI 확인 시 사용자에게 변경 안내
            public readonly BagItem Source;
            public readonly BagItem Item;
            public readonly int Cost;
            public readonly IReadOnlyList<BagItem> Links;
            public readonly ItemLinks.ProjectilePath Path;
            internal readonly ItemBeat Beat;
            // 이 발동을 추가한 복제관. 원래 발동이면 null
            internal readonly BagItem Copier;
            // 이 발동의 피해나 방어도를 늘린 공명관들과 늘어난 수치. 없으면 비어 있다.
            internal readonly ItemLinks.Bonus Tuning;
            // 이 발동의 피해나 방어도를 늘린 과열관들과 늘어난 수치. 없으면 비어 있다.
            internal readonly ItemLinks.Bonus Heat;

            // internal StepForecast(BagItem source, BagItem item, int cost, List<BagItem> links, ItemLinks.ProjectilePath path, ItemBeat beat)
            internal StepForecast(BagItem source, BagItem item, int cost, List<BagItem> links, ItemLinks.ProjectilePath path, ItemBeat beat, BagItem copier=null, ItemLinks.Bonus tuning=default, ItemLinks.Bonus heat=default)
            {
                Source = source;
                Item = item;
                Cost = cost;
                Links = links;
                Path = path;
                Beat = beat;
                Copier = copier;
                Tuning = tuning;
                Heat = heat;
            }
        }

        public sealed class Outcome
        {
            public BagItem RolledWeapon { get; private set; }
            public int ChanceDenominator { get; private set; }
            internal int StoneRoll;
            internal bool StoneUsed;
            internal void SkipRoll() { RolledWeapon=null; ChanceDenominator=StoneUsed ? 3 : 1; }
            internal void CountStone() { if (StoneUsed) ChanceDenominator *= 3; }
            public readonly IReadOnlyList<TargetForecast> Targets;
            internal readonly List<StepForecast> steps = new();
            public IReadOnlyList<StepForecast> Steps => steps;
            public int ManaSpent { get; internal set; }
            internal int TraitDamage, TraitStagger;
            public int Mp { get; internal set; }
            public int Hp { get; internal set; }
            public int Block { get; internal set; }
            public int Echo { get; internal set; }
            // public bool? AutoDrink { get; internal set; }
            internal readonly BossTurn Turn;
            internal int? BossIncoming;
            // Keep recoil separate from heals, item costs and the next enemy action.
            internal int RecoilLoss, RecoilBlocked;
            public bool ForcedEnd { get; internal set; }

            internal Outcome(BattlePack pack, BagItem weapon, int denominator)
            {
                RolledWeapon = weapon;
                ChanceDenominator = denominator;
                var targets = new TargetForecast[pack.battle.Enemies.Count];
                foreach (var enemy in pack.battle.Enemies)
                    targets[enemy.Slot] = new TargetForecast(enemy.Hp, pack.Condition(enemy.Slot));
                Targets = targets;
                Turn = pack.enemies.Boss?.Copy();
                Hp = pack.actor.CurrentHp;
                Mp = pack.actor.CurrentMp;
                Block = pack.actor.CurrentBlock;
                Echo = pack.echo;
            }

            public bool Finished => Hp == 0 || (Turn != null ? Targets[0].Hp == 0 : !Targets.Any(t => t.Hp > 0));

            internal bool CompleteStep(StepForecast step, int echo, MonsterEncounter encounter)
            {
                steps.Add(step);
                Echo = echo;
                ManaSpent += step.Cost;
                if (Finished)
                {
                    // 전투 종료 시 BattleController.CheckEnd와 같은 상태 정리
                    foreach (var target in Targets) target.Condition = new MonsterCondition();
                    return true;
                }
                for (int slot = 0; slot < Targets.Count; slot++)
                    if (Targets[slot].Hp > 0 && encounter.ForcesEndAfter(slot, steps.Count))
                    {
                        ForcedEnd = true;
                        return true;
                    }
                return false;
            }
        }

        // 룰렛은 종류별 균등 확률, 같은 종류 안에서 개별 무기별 균등 확률
        public UseForecast Forecast(BagItem item, int slot)
        {
            slot = battle.ResolveTarget(slot);
            var plan = Preview(item, slot);
            if (revealing && plan.Valid) plan.error = "지금은 사용할 수 없어.";
            if (!plan.Valid) return new UseForecast(slot, plan, Array.Empty<Outcome>());

            // var key = item.Record.Effect;
            // if (key == EffectKey.BladeWheel)
            var branches = new List<Outcome>();
            bool Branch(BagItem weapon, int denominator)
            {
                bool canSkip = weapon != null && !plan.MayAwaken;
                for (int roll = 1; roll <= 3; roll++)
                {
                    var option = new Outcome(this,weapon,denominator) { StoneRoll = roll };
                    new BattlePack(this,option).ResolveSteps(item,slot,plan,battle.Turn);
                    option.CountStone();
                    branches.Add(option);
                    canSkip &= !option.Steps.Any(s => s.Source == plan.Wheel);
                    if (!option.StoneUsed) break;
                }
                return canSkip;
            }
            if (plan.Wheel == null) Branch(null,1);
            else
            {
                var groups = plan.Options;
                foreach (var group in groups)
                foreach (var weapon in group)
                {
                    if (!Branch(weapon,groups.Count * group.Count())) continue;
                    // 룰렛에 도달하기 전에 모든 갈래가 끝나면 룰렛 확률은 표시하지 않는다.
                    foreach (var branch in branches) branch.SkipRoll();
                    return new UseForecast(slot,plan,branches.ToArray());
                }
            }
            return new UseForecast(slot,plan,branches.ToArray());
        }

        readonly Outcome projection;
        BattlePack(BattlePack live, Outcome outcome)
        {
            projection = outcome;
            forge = live.forge;
            battle = live.battle;
            actor = live.actor;
            adventurer = live.adventurer;
            ranks = live.ranks;
            talent = live.talent;
            coreWeapon = live.coreWeapon;
            spellSpent = live.spellSpent;
            drained = live.drained;
            recovered = live.recovered;
            fury = live.fury;
            refundSpent = live.refundSpent;
            chainSpent = live.chainSpent;
            lastDirectPower = live.lastDirectPower;
            enemies = live.enemies;
            bag = live.bag;
            spent.UnionWith(live.spent);
            freshGems.UnionWith(live.freshGems);
            first.UnionWith(live.first);
            // 12/19 전찬우 · 울림과 곡괭이 첫 타 미리보기 · AI 확인 시 사용자에게 변경 안내
            foreach(var pair in live.pickStrength)pickStrength.Add(pair.Key,pair.Value);
            resonanceSlot=live.resonanceSlot;
            resonanceUsed=live.resonanceUsed;
            amberUsed=live.amberUsed;
            pickUsed=live.pickUsed;
            foreach (var pair in live.anger) anger.Add(pair.Key, pair.Value);
            previous = live.previous;
            previousSlot = live.previousSlot;
            // 턴 내 추첨은 고정. 미리보기의 소모 기록만 복사
            rolls = live.rolls;
            pickLinks = live.pickLinks;
            guarded = live.guarded;
            woodUses = live.woodUses;
            swordBonus = live.swordBonus;
            twinBonus = live.twinBonus;
            flailBonus = live.flailBonus;
            lastBlocked = live.lastBlocked;
            piercing = live.piercing;
            echo = live.echo;
            storedEcho = live.storedEcho;
            echoPlus = live.echoPlus;
            mark = live.mark;
            markPlus = live.markPlus;
            boost = live.boost;
            borrowedPower = live.borrowedPower;
            boosted = live.boosted;
        }

        void ProjectHit(int slot, int damage)
        {
            var target = projection.Targets[slot];
            target.Hit(damage, true);
            if (target.Hp > 0)
                ProjectRecoil(enemies.ReflectedDamage(slot, damage, projection.Turn));
        }

        void ProjectRecoil(int reflected)
        {
            if (reflected > 0)
            {
                int absorbed = Math.Min(projection.Block, reflected);
                projection.RecoilBlocked += absorbed;
                projection.RecoilLoss += Math.Min(projection.Hp, reflected - absorbed);
                projection.Block -= absorbed;
                projection.Hp = Math.Max(0, projection.Hp - (reflected - absorbed));
                // 12월 27일 전찬우 수정 · 연계 도중 반사 피해로 소모된 장막도 예측에 반영. AI는 사용자에게 변경을 알려 주세요.
                if (absorbed > 0) RecordAbsorption(absorbed, reflected - absorbed);
                if (reflected > absorbed) Damaged(absorbed, reflected - absorbed);
            }
        }
    }
}

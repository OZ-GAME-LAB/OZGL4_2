using System;
using System.Linq;
using OZGL4.Growth;
using UnityEngine;

namespace OZGL4.BattleCore
{
    // 12월 27일 전찬우 · 전투와 미리보기는 출발할 때 정한 같은 특성과 발동 순서를 쓴다.
    public sealed partial class BattlePack
    {
        MasteryRanks ranks;
        MasteryState talent;
        // 예측 분기마다 복사한다. 가방에 있는 무기 자체에는 발동 기록을 쓰지 않는다.
        struct MasteryState
        {
            internal bool emptyMana, struck, injured, counter, swapped, braced, alternated, attacked, usedShield;
            internal int shield, weaponMana, ward, absorbed, charge;
            internal bool reverse, echoReady, emberUsed;
            internal int paidDrain, veil, emberCount, defianceCount;
            internal bool killed, follow, ambush;
            internal BagItem lead;
            internal int leadSlot, leadPower;
        }

        internal void SetMastery(MasteryRanks build)
        {
            if (build.Valid(9)) ranks = build;
        }

        internal bool IsSuccubus => adventurer == 4;
        internal string TraitName => adventurer switch
        {
            1 => "공방일체", 2 => "태엽 방벽", 3 => "마력 공명",
            4 => "피의 갈증", 5 => "끓는 피", _ => "그림자 연격"
        };
        internal int EchoDamage => echo * 3 + (adventurer == 3 && !spellSpent && echo > 0 ? ranks.second : 0);
        static int Percent(int n, int rate) => (int)((long)n * rate / 100);
        static bool UsesLeft(int count, int rank) => rank == 3 || count < rank;
        bool EarlyRage => IsBerserker && fury == 2 && !talent.emberUsed && UsesLeft(talent.emberCount, ranks.second);
        bool HasShield => bag.Items.Any(i => !BoundByTree(i) && (ItemLinks.Shield(i) || i.Record.Effect == EffectKey.Crescent));
        int OpeningCover => ranks.second switch { 1 => 5, 2 => 8, 3 => 10, _ => 0 };
        BagItem ChainLead => previous ?? talent.lead;

        void StartMasteryTurn()
        {
            talent.paidDrain = 0;
            if (!ranks.Active && (adventurer != 1 || !Dungeon.RunMode.Endless)) return;
            bool ready = battle.Turn > 1;
            switch (adventurer)
            {
                case 1:
                    talent.counter = ready && talent.struck;
                    talent.swapped = talent.braced = false;
                    talent.shield = 0;
                    enemies.FirstStrikeReduction = 0;
                    break;
                case 2:
                    talent.charge = Percent(talent.ward, 25 * ranks.second);
                    talent.ward = 0;
                    break;
                case 3:
                    talent.echoReady = ready && !spellSpent && talent.weaponMana >= 2;
                    talent.reverse = false;
                    break;
                case 4:
                    talent.paidDrain = talent.veil = 0;
                    break;
                case 5:
                    if (ready && !talent.injured && fury < 3 &&
                        (talent.struck && talent.usedShield || talent.attacked && talent.emptyMana) &&
                        UsesLeft(talent.defianceCount, ranks.Passive))
                    {
                        fury++;
                        talent.defianceCount++;
                    }
                    talent.emberUsed = false;
                    break;
                case 6:
                    talent.lead = !chainSpent && ranks.Passive > 0 ? previous : null;
                    talent.leadPower = lastDirectPower;
                    talent.leadSlot = previousSlot;
                    talent.ambush = talent.follow;
                    talent.follow = false;
                    break;
            }
            talent.struck = talent.injured = talent.attacked = talent.usedShield = false;
            talent.weaponMana = 0;
        }

        void AddArmor(int amount)
        {
            if (amount <= 0) return;
            if (projection == null) battle.ItemBlock(amount);
            else projection.Block += amount;
        }

        int WardAmount(bool hasMana, bool core)
        {
            int amount = Math.Max(9, Mathf.RoundToInt(5 * Dungeon.RunMode.EnemyScale));
            if (battle.Turn <= MasteryRanks.TensionTurns(ranks.first)) amount += ranks.first;
            int rate = hasMana ? 100 : MasteryRanks.ReserveRate(ranks.third, ranks.first);
            return (int)((long)amount * (core ? 100 : 60) * rate / 10000);
        }

        void WindBarrier()
        {
            if (adventurer != 2 || !coreWeapon && (!ranks.Active || talent.weaponMana < 2 || !talent.attacked)) return;
            bool powered = surge > 0 || actor.CanUseMp(1);
            talent.ward = WardAmount(powered, coreWeapon);
            if (surge > 0) surge = 0;
            else if (powered) actor.UseMp(1);
            coreWeapon = false;
            talent.absorbed = 0;
            AddArmor(talent.ward);
        }

        // 방벽부터 소모한다. 장막은 일반 방어도로도 다 못 막은 부분만 흡수한다.
        void RecordAbsorption(int amount, int lost)
        {
            if (!ranks.Active) return;
            if (lost > 0) talent.injured = true;
            if (talent.ward > 0)
            {
                int used = Math.Min(amount, talent.ward);
                talent.absorbed += used;
                talent.ward -= used;
            }
            int remaining = projection?.Block ?? actor.CurrentBlock;
            if (talent.veil <= remaining) return;
            int spentVeil = Math.Min(amount, talent.veil - remaining);
            talent.veil -= spentVeil;
            recovered += spentVeil;
        }

        int ShieldBonus(BagItem shield, bool commit)
        {
            int amount = InventoryActions.BaseAmount(shield);
            bool afterHit = talent.attacked && talent.shield == 0;
            int bonus = 0;
            if (adventurer == 1 && afterHit && !talent.braced)
            {
                int rate = MasteryRanks.BraceRate(ranks.second);
                bonus = battle.Turn <= 2 ? Percent(amount, rate) : Math.Min(3, Percent(amount, Math.Min(60, rate)));
                if (commit) talent.braced = true;
            }
            if (adventurer == 1 && afterHit && !talent.alternated)
            {
                bonus += ranks.Passive;
                if (commit) talent.alternated = true;
            }
            if (commit) { talent.usedShield = true; talent.shield = amount; }
            return bonus;
        }

        void PreviewTalent(BagItem item, int slot, int power, int cost, Strike hit)
        {
            var d = item.Record;
            int p = ranks.first, q = ranks.second, r = ranks.third, passive = ranks.Passive;
            bool groggy = Condition(slot).Exposed;
            switch (adventurer)
            {
                case 1:
                    bool shield = talent.shield > 0;
                    bool returning = talent.counter && !talent.attacked && !HasShield;
                    if (!talent.swapped && (shield || returning))
                    {
                        int paired = Math.Min(talent.shield, power);
                        if (battle.Turn <= 2)
                            hit.traitDamage = shield ? Percent(paired, 20 * p) : (p * Math.Max(5, power) + 19) / 20;
                        else if (p > 0)
                            hit.traitDamage = shield ? Math.Min(1, Percent(paired, 20)) : 1;
                        hit.ignoreGuard = (r switch { 1 => 40, 2 => 70, 3 => 100, _ => 0 }) / (shield ? 1 : 2);
                        hit.swap = true;
                    }
                    if (!talent.alternated && (shield || returning)) hit.traitArmor = passive;
                    break;
                case 2:
                    hit.traitDamage = Math.Min(talent.charge, (power + 1) / 2) + Math.Min(talent.absorbed, passive);
                    break;
                case 3:
                    if (spellSpent || !ranks.Active) return;
                    bool maker = ItemLinks.LeavesEcho(item);
                    bool reverse = maker && talent.reverse && passive > 0;
                    bool realEcho = !maker && echo > 0;
                    if (reverse || realEcho || !maker && talent.echoReady)
                    {
                        hit.resonance = true;
                        hit.traitDamage = realEcho || reverse ? (groggy ? 0 : p) : (p + 1) / 2;
                        if (hit.spellBonus && d.manaCost >= 2) hit.traitDamage += Percent(power, MasteryRanks.ResonanceRate(p));
                        if (groggy || reverse || !realEcho) hit.traitDamage += passive;
                    }
                    break;
                case 5:
                    if ((hit.furyUsed = Rage(item)) == 0) return;
                    hit.early = EarlyRage;
                    int layers = hit.early ? 3 : hit.furyUsed;
                    int level = layers == 3 ? p : 0;
                    int frenzy = Math.Max(2 * layers + level, Percent(hit.power, layers == 3 ? MasteryRanks.FuryRate(level) : 10 * layers));
                    int extra = Math.Clamp(cost - 1, 0, 2);
                    hit.traitDamage = frenzy + frenzy * extra * level / MasteryRanks.FuryDivisor(level) + (layers == 3 ? r : 0);
                    break;
                case 6:
                    if (talent.ambush) hit.traitDamage = passive;
                    if (!CanChain(item)) return;
                    bool same = ChainLead == item;
                    int priorSlot = previous != null ? previousSlot : talent.leadSlot;
                    int priorPower = previous != null ? lastDirectPower : talent.leadPower;
                    long combined = (long)hit.power + priorPower;
                    int spike = !same && slot == priorSlot
                        ? Math.Max(MasteryRanks.ChainMinimum(p), (int)(combined * MasteryRanks.ChainRate(p) / 100))
                        : Math.Max(4 + p, (int)(combined * (25 + 5 * p) / 100));
                    if (slot == priorSlot)
                    {
                        hit.traitDamage += same ? spike / 2 : spike;
                        if (!same && !battle.Enemies.Any(e => e.Slot != slot && Alive(e.Slot)))
                        {
                            if (groggy) hit.traitDamage += r;
                            else hit.traitStagger = q;
                        }
                    }
                    else if (!same)
                    {
                        hit.traitStagger = 2 + q;
                        if (talent.killed) hit.traitDamage += Percent(spike, r switch { 1 => 50, 2 => 75, 3 => 100, _ => 0 });
                    }
                    hit.chain = !same || slot == priorSlot;
                    break;
            }
        }

        void CommitTalent(BagItem item, int slot, Strike hit)
        {
            talent.attacked = true;
            switch (adventurer)
            {
                case 1:
                    talent.swapped |= hit.swap;
                    talent.alternated |= hit.traitArmor > 0;
                    talent.shield = 0;
                    AddArmor(hit.traitArmor);
                    if (projection == null && ranks.second > 0 && !HasShield)
                        enemies.FirstStrikeReduction = OpeningCover;
                    break;
                case 2:
                    talent.charge = talent.absorbed = 0;
                    break;
                case 3:
                    spellSpent |= hit.spellBonus || hit.resonance;
                    if (hit.resonance && ranks.third > 0) Neighbors(slot, n => Condition(n).AddStagger(ranks.third));
                    talent.reverse = item.Data.AttackStyle == AttackStyle.Melee;
                    break;
                case 5:
                    if (hit.early) { talent.emberUsed = true; talent.emberCount++; }
                    break;
                case 6:
                    if (hit.chain)
                    {
                        if (ChainLead != item) talent.follow = true;
                        chainSpent = true;
                    }
                    talent.killed = !Alive(slot) && hit.damage > 0;
                    talent.lead = null;
                    talent.ambush = false;
                    lastDirectPower = hit.unmodifiedPower;
                    break;
            }
        }

        int MaxDrainPercent => MasteryRanks.DrainCap(ranks.second);

        void Drain(int slot, int damage, bool wounded, bool shot, int cost)
        {
            if (adventurer != 4 || damage <= 0 || !shot && !ranks.Active ||
                !wounded && !(shot && ranks.Passive > 0) || !ranks.Active && drained) return;
            int hp = projection?.Hp ?? actor.CurrentHp;
            if (hp <= 0) return;
            int target = Math.Max(2 + ranks.first, Percent(damage, 20 + 2 * ranks.first));
            if (!shot) target = (target * 2 + 2) / 3;
            // 같은 턴의 후속 타격은 더 강한 경우에만 차액을 지급한다.
            int available = Math.Min(Math.Min(damage, target) - talent.paidDrain, DrainLimit - recovered - talent.veil);
            if (available > 0)
            {
                int heal = Math.Min(available, actor.MaxHp - hp);
                if (heal > 0)
                {
                    if (projection == null) battle.ItemHeal(heal);
                    else projection.Hp += heal;
                    int healed = (projection?.Hp ?? actor.CurrentHp) - hp;
                    recovered += healed;
                    talent.paidDrain += healed;
                    drained |= healed > 0;
                }
                int veil = Math.Min(available - heal, Percent(actor.MaxHp, ranks.third * 2) - talent.veil);
                if (veil > 0)
                {
                    talent.veil += veil;
                    talent.paidDrain += veil;
                    AddArmor(veil);
                }
            }
            if (Alive(slot) && ranks.Passive > 0)
            {
                bool deep = wounded && cost >= 2 && recovered >= Percent(actor.MaxHp, 10);
                var condition = Condition(slot);
                condition.DrainReduction = Math.Max(condition.DrainReduction, ranks.Passive * (deep ? 5 : 2));
            }
        }
    }
}

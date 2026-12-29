using System;
using System.Collections.Generic;
using Key = MonsterActionKey;
using static MonsterActionKey;

namespace OZGL4.Monsters
{
    // One instance per boss / encounter. Commit on the actual result, never on intent reads.
    internal sealed class BossRhythm
    {
        readonly MonsterRecord db;
        readonly IReadOnlyDictionary<int, Key> keys;
        readonly bool final;
        readonly MonsterActionWeight[] pool;
        Key? last, lastGuardExit, lastLockExit, prevented, cached;
        bool afterGuard, afterLock;
        int sameAttack, quiet, heavyTurn, mirrorTurn, lastTurn, observed;
        readonly Key[] history = new Key[9];
        int count;
        internal bool SecondPhase { get; private set; }
        internal bool SupportingAttack { get; set; }
        internal bool AfterBreath { get; set; }

        internal bool Allows(Key key)
        {
            foreach (var entry in pool)
                if (entry.weight > 0 && keys[entry.actionId] == key) return true;
            return false;
        }
        bool recovering;

        void Record(Key key)
        {
            if (count == history.Length)
            {
                Array.Copy(history, 1, history, 0, count - 1);
                count--;
            }
            history[count++] = key;
        }
        // Penalize repeated motifs without deleting the remaining safe move.
        // Account for the next turn's restricted moves before entering a guard.
        bool RepeatsAfter(Key candidate, Key followUp)
        {
            for (int width = 2; width <= 4 && 2 * width <= count + 2; width++)
            {
                if (history[count - width] != candidate || history[count + 1 - width] != followUp)
                    continue;
                int offset = 1;
                while (offset < width - 1 && history[count - offset] == history[count - offset - width])
                    offset++;
                if (offset == width - 1)
                    return true;
            }
            return false;
        }
        int MemoryCost(Key next)
        {
            for (int n = 2; n <= 4 && 2 * n <= count + 1; n++)
            {
                if (history[count - n] != next)
                    continue;
                int k = 1;
                while (k < n && history[count - k] == history[count - n - k])
                    k++;
                if (k == n)
                    return 112;
            }
            int cost = 1;
            for (int i = 1; i < count; i++)
            {
                if (history[i] != next || history[i - 1] != history[count - 1])
                    continue;
                cost = 2;
                if (i >= 2 && i < count - 2 && history[i - 2] == history[count - 2])
                    return 6;
            }
            return cost;
        }
        // P1 presents guard and counter windows. P2 changes tempo without an extra action.
        // DB 원본은 보존한다. 아래 수치는 시안에서 검증한 상대 배율(100 = 원래 가중치)이다.
        int Pacing(Key key, int weight)
        {
            int scale = 100;
            if (!SecondPhase)
            {
                if (key == Defend)
                    scale = final ? 108 : 125;
                if (key == HeavyAttack)
                    scale = final ? 127 : 83;
                if (final && key == ReflectBuff)
                    scale = 115;
            }
            else
            {
                if (key == HeavyAttack)
                    scale = final ? 242 : 145;
                if (key == Defend)
                    scale = 80;
                if (key == SelfBuff)
                    scale = final ? 107 : 115;
            }
            return Math.Max(1, (weight * scale + 50) / 100);
        }

        public BossRhythm(MonsterRecord db, IReadOnlyDictionary<int, Key> keys)
        {
            this.db = db;
            this.keys = keys;
            final = db.grade == MonsterGrade.FinalBoss;
            pool = new MonsterActionWeight[db.actions.Length];
        }

        public void Complete(int turn, Key action, bool skipped, bool canceled)
        {
            if (turn != lastTurn || turn <= observed)
                return;
            observed = turn;
            recovering = skipped;
            prevented = skipped || canceled ? action : (Key?)null;
            last = prevented.HasValue ? null : action;
            if (last == HeavyAttack)
                heavyTurn = turn;
            if (last == ReflectBuff)
                mirrorTurn = turn;
            if (!last.HasValue)
                quiet++;
            else
            {
                Record(action);
                if (afterGuard)
                    lastGuardExit = last;
                if (afterLock)
                    lastLockExit = last;
                quiet = last == Attack || last == HeavyAttack ? 0 : quiet + 1;
                sameAttack = last == Attack ? sameAttack + 1 : 0;
            }
        }
        // 같은 턴의 예고 조회는 추첨이나 기억을 진행시키지 않는다.
        public Key Choose(int turn, int hp, int guard, int power, int reflect, int uses, bool forced,
                     Func<float> roll, Dictionary<Key, int> trace, int mp, int hideIn)
        {
            if (lastTurn == turn && cached.HasValue)
                return cached.Value;
            if (turn != lastTurn + 1 || observed != lastTurn)
                throw new InvalidOperationException("Turn sequence");
            bool hidden = !final && hideIn == 0;
            bool near = final && uses >= db.specialValue - Math.Max(1, mp);
            if (!SecondPhase && !recovering && hp > 0 && hp <= db.hp / 2)
                SecondPhase = true;
            bool opening = turn == 1;
            bool busy = reflect > 0 || power > 0;
            bool guardExit = last == Defend && guard > 0;
            bool justHit = last == HeavyAttack;
            int gap = turn - heavyTurn;
            bool allowHeavy = !SupportingAttack && !opening && !hidden && !near && !prevented.HasValue && reflect == 0
                && (heavyTurn == 0 || gap >= 2) && (power == 0 || (SecondPhase && last == SelfBuff));
            bool allowSetup = !opening && !near && !busy && !prevented.HasValue && quiet < 2;
            int total = 0;
            for (int i = 0; i < pool.Length; i++)
            {
                var link = db.actions[i];
                var k = keys[link.actionId];
                int w = link.weight;
                if (w > 0)
                    switch (k)
                    {
                        case Attack:
                            if (sameAttack >= 2 || (hidden && power > 0))
                                w = 0;
                            else if (justHit)
                                w = Math.Max(1, w / 4);
                            else if (sameAttack > 0)
                                w = Math.Max(1, w / 2);
                            break;
                        case HeavyAttack:
                            if (!allowHeavy)
                                w = 0;
                            else if (final || !guardExit)
                                w *= gap >= 5 ? 6 : gap >= 3 ? 5 : 2;
                            if (final && forced && w > 0)
                                w = Math.Max(1, w / 2);
                            break;
                        case Defend:
                            if (guard > 0 || prevented == Defend || quiet >= 2 || (!final && power > 1 && hideIn == 1))
                                w = 0;
                            else if (final && lastGuardExit == Attack && (near || uses + 2 * mp >= db.specialValue || busy || quiet > 0))
                                w = Math.Max(1, w / 4);
                            else if (near && power > 0)
                                w *= 3;
                            else if (busy && !hidden)
                                w = Math.Max(1, w / 2);
                            break;
                        case SelfBuff:
                            // If the following hidden turn cannot deal damage while boosted, avoid a third setup in a row.
                            if (!allowSetup || (!final && quiet > 0 && hideIn == 1))
                                w = 0;
                            else if (hidden)
                                w *= 2;
                            break;
                        case ReflectBuff:
                            if (AfterBreath || !allowSetup || (mirrorTurn > 0 && turn - mirrorTurn < 5))
                                w = 0;
                            break;
                        default:
                            throw new InvalidOperationException("Unconfigured boss action");
                    }
                if (w > 0 && ((guardExit && lastGuardExit == k) || (final && forced && lastLockExit == k && k == HeavyAttack)))
                    w = Math.Max(1, w / 16);
                if (w > 0)
                {
                    int cost = MemoryCost(k);
                    if (guardExit && lastGuardExit == k)
                        cost *= 3;
                    if (final && k == Defend && RepeatsAfter(k, Attack))
                        cost *= (busy || quiet > 0 || uses + 2 * mp >= db.specialValue ? 22 : 4);
                    if (final && k == Attack && RepeatsAfter(k, Defend) && uses + 2 * mp >= db.specialValue)
                        cost *= 3;
                    // 작은 가중치가 기억 페널티로 한꺼번에 0이 되지 않도록 정수 정밀도를 확보한다.
                    w = Math.Max(1, Pacing(k, w) * 48 / cost);
                }
                pool[i] = new MonsterActionWeight(link.actionId, w);
                total += w;
            }
            // A hidden boosted turn must stay non-damaging even after a canceled turn.
            if (total == 0)
            {
                Key safe = hidden && power > 0 ? Defend : Attack;
                for (int i = 0; i < pool.Length; i++)
                {
                    if (keys[pool[i].actionId] != safe || db.actions[i].weight <= 0) continue;
                    pool[i] = db.actions[i];
                    total = pool[i].weight;
                    break;
                }
                if (total == 0)
                    throw new InvalidOperationException("No enabled safe action");
            }
            if (trace != null)
            {
                foreach (var link in pool)
                    if (link.weight > 0) trace[keys[link.actionId]] = link.weight;
            }
            var temp = db;
            temp.actions = pool;
            var choice = keys[temp.PickActionId(roll())];
            afterGuard = guardExit;
            afterLock = final && forced;
            lastTurn = turn;
            cached = choice;
            return choice;
        }
    }
}

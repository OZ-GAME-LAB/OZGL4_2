using System;
using System.Collections.Generic;

namespace OZGL4.Collection
{
    internal struct BossReport
    {
        internal int monster, turn, hp;
        internal bool injured, enemyActed, guarded, spentLast, comeback, magicFinish;
    }

    // 한 전투의 실제 행동만 기록한다. 결과 정산과 저장 대기열에는 값 복사본만 건넨다.
    internal sealed class BossRecord
    {
        readonly int monster, maxHp;
        readonly HashSet<int> items = new();
        int hp, blockedTurn = -1, turn;
        long healed;
        bool hurt, critical, acted, mana, direct, lastMana, spentLast, magicFinish;

        internal BossRecord(int monster, int hp, int maxHp, int turn)
        {
            this.monster = monster;
            this.hp = hp;
            this.maxHp = maxHp;
            StartTurn(turn);
        }

        internal void StartTurn(int number)
        {
            turn = number;
            items.Clear();
            mana = false;
        }

        internal void Health(int value, int max)
        {
            if (value < hp)
            {
                hurt = true;
                if (value * 4L <= maxHp) critical = true;
            }
            hp = value;
        }

        internal void Healed(int amount)
        {
            if (critical && amount > 0) healed += amount;
        }

        internal void EnemyAction() => acted = true;
        internal void Blocked(int blocked, int damage)
        {
            if (blocked > 0 && damage == 0) blockedTurn = turn;
        }

        internal void Step(int sourceId, bool manual, int before, int after)
        {
            items.Add(sourceId);
            direct = manual;
            lastMana = before > 0 && after == 0;
        }

        internal void Recovered(int amount)
        {
            if (amount > 0) mana = true;
        }

        internal void DirectKill(int target, bool magicWeapon)
        {
            if (target != monster || !direct) return;
            spentLast = lastMana;
            magicFinish = magicWeapon && mana && items.Count >= 4;
        }

        internal void BasicKill(int target, bool empty)
        {
            if (target == monster) spentLast = empty;
        }

        internal BossReport Finish(int finalHp, int finalTurn) => new()
        {
            monster = monster, hp = finalHp, turn = finalTurn, injured = hurt, enemyActed = acted,
            guarded = blockedTurn >= 1 && blockedTurn + 1 == finalTurn && turn == finalTurn,
            spentLast = spentLast, magicFinish = magicFinish,
            comeback = critical && healed * 2 >= maxHp && finalHp * 10L >= maxHp * 9L
        };
    }
}

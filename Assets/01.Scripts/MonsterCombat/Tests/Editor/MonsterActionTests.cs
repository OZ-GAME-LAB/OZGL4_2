using System;
using System.Collections.Generic;
using System.Linq;
using OZGL4.Monsters;
using UnityEditor;
using UnityEngine;
using Key = MonsterActionKey;

namespace OZGL4.MonsterTest.Editor
{
    public static class MonsterActionTests
    {
        static void Check(bool ok, string description)
        {
            if (!ok) throw new InvalidOperationException("[DBQA] " + description);
        }

        [MenuItem("Tools/Monster/Verify DB Actions", true)]
        static bool Available() => Application.isPlaying && UnityEngine.Object.FindAnyObjectByType<MonsterDbArena>()
            && AssetDatabase.LoadAssetAtPath<MonsterDatabase>(MonsterArenaData.DatabasePath);

        [MenuItem("Tools/Monster/Verify DB Actions")]
        public static void Run()
        {
            var root = new GameObject("DB action fixtures");
            root.SetActive(false);
            try
            {
                var data = DataManager.Instance;
                var db = AssetDatabase.LoadAssetAtPath<MonsterDatabase>(MonsterArenaData.DatabasePath);
                MonsterUnit Clone(int id)
                {
                    if (!MonsterGroupFixture.Catalog.TryGetPrefab(id, out var prefab))
                        throw new InvalidOperationException($"프리팹 불일치 {id}");
                    return UnityEngine.Object.Instantiate(prefab.GetComponent<MonsterUnit>(), root.transform);
                }
                MonsterTurnPlanner[] SpawnTeam(MonsterGrade grade)
                {
                    var units = db.Monsters.Where(m => m.Data.grade == grade).OrderBy(m => m.Data.type)
                        .Select(m => Clone(m.Data.id)).ToArray();
                    return MonsterArenaData.Load(units, grade, data != null, out _);
                }
                var team = SpawnTeam(MonsterGrade.Normal).Concat(SpawnTeam(MonsterGrade.Elite)).ToArray();
                MonsterTurnPlanner Role(bool elite, global::MonsterType type) =>
                    team.Single(x => x.Unit.IsElite == elite && x.Source.Record.type == type);
                var p = Role(false, global::MonsterType.Physical);
                var m = Role(false, global::MonsterType.Magic);
                var h = Role(false, global::MonsterType.Buffer);
                var e = Role(true, global::MonsterType.Physical);
                var c = Role(true, global::MonsterType.Magic);
                var b = Role(true, global::MonsterType.Buffer);
                int links = 0;
                foreach (var slot in team)
                {
                    var r = slot.Source.Record;
                    Check(slot.Unit.MaxHp == r.hp && slot.Unit.AttackDamage == r.attack, "stats " + r.id);
                    var results = Enumerable.Range(0, 100).Select(i => slot.Source.Pick((i + .5f) / 100).id).ToArray();
                    foreach (var entry in r.actions)
                    {
                        Check(results.Count(id => id == entry.actionId) == entry.weight, "weight " + entry.actionId);
                        links++;
                    }
                    Debug.Log($"[DBQA] {r.id} {r.hp}/{r.attack} {r.ActionsText} PASS");
                }
                // 별도 계산한 누적 구간으로 행동을 지정한다. 실제 추첨 결과와 대조한다.
                MonsterActionRecord Row(MonsterTurnPlanner actor, Key key, out float roll)
                {
                    int start = 0;
                    foreach (var link in actor.Source.Record.actions)
                    {
                        var row = db.FindAction(link.actionId).Data;
                        if (row.key == key)
                        {
                            Check(link.weight > 0, $"{actor.Source.Record.id} {key} 가중치 0, 시나리오 실행 불가");
                            roll = (start + link.weight * .5f) / 100;
                            Check(actor.Source.Pick(roll).id == row.id, $"구간 {row.id}");
                            return row;
                        }
                        start += link.weight;
                    }
                    throw new InvalidOperationException($"{actor.Source.Record.id} 시나리오에 {key} 필요");
                }
                MonsterActionRecord Rule(MonsterTurnPlanner actor, Key key) => Row(actor, key, out _);
                int Damage(MonsterTurnPlanner actor, int power = 0, int vulnerable = 0, Key key = Key.Attack) =>
                    (int)decimal.Floor(actor.Source.Record.attack * (decimal)Rule(actor,key).value / 100 *
                        (1 + power / 100m) * (1 + vulnerable / 100m));
                var rolls = new Queue<float>();
                void Pick(MonsterTurnPlanner actor, Key key)
                {
                    Row(actor, key, out float roll);
                    rolls.Enqueue(roll);
                }
                MonsterActionResolver battle = null;
                MonsterTestReceiver hero = null;
                void Start(params MonsterTurnPlanner[] team)
                {
                    battle?.Dispose();
                    hero = new MonsterTestReceiver();
                    battle = new MonsterActionResolver(team, hero, rolls.Dequeue);
                    battle.Restart();
                }
                void Act()
                {
                    int predicted = Math.Min(hero.Hp, Math.Max(0, battle.Incoming() - hero.Block));
                    int before = hero.Hp;
                    while (battle.Next() is { } step)
                    {
                        Check(battle.Next() == step, "pending identity");
                        Check(battle.Impact(step) && !battle.Impact(step), "duplicate impact");
                    }
                    Check(before - hero.Hp == predicted, "forecast");
                }
                void Next()
                {
                    hero.Refill();
                    battle.CompleteRound();
                }

                // 고정 상황은 유지하되 기대 수치만 원본 행동 행에서 구한다.
                var burn = Rule(m, Key.ManaBurn);
                var guard = Rule(p, Key.Defend);
                var taunt = Rule(p, Key.Taunt);
                Check(Rule(h, Key.ChargeHeavyAttack).turns == 1, "강공격 준비는 현재 1턴만 지원");
                Pick(p, Key.Taunt); Pick(m, Key.ManaBurn); Pick(h, Key.ChargeHeavyAttack);
                Start(p,m,h);
                for (int j = 0; j < 30; j++) Check(battle.Incoming() == 0, "reroll");
                Act();
                Pick(p, Key.Defend); Pick(m, Key.Attack);
                Next();
                Check(hero.Mana == Math.Max(0, MonsterTestReceiver.MaxMana - burn.value) &&
                    battle.Taunt == 0 && battle.Hit(1, 14, false) == 0, "mana/taunt");
                int incoming = Damage(m) + Damage(h, key: Key.ChargeHeavyAttack);
                Check(h.Released && battle.Incoming() == incoming, "reserved strike");
                hero.Guard();
                int expectedHp = Math.Max(0, hero.Hp - Math.Max(0, incoming - hero.Block));
                Act();
                Check(hero.Hits == 2 && hero.Hp == expectedHp, "block once");
                Pick(p, Key.Attack); Pick(m, Key.Defend); Pick(h, Key.Heal);
                Next();
                int hit = (int)(MonsterTestReceiver.Attack * (decimal)p.Source.Record.physicalTaken * (100-guard.value) / 10000m);
                Check(hero.Mana == MonsterTestReceiver.MaxMana && battle.Taunt == (taunt.turns > 1 ? 0 : -1)
                    && battle.Hit(0,MonsterTestReceiver.Attack,false) == Math.Min(p.Unit.MaxHp, hit), "guard/taunt");
                Act();
                for (int i = 0; i < Math.Max(guard.turns, taunt.turns); i++)
                {
                    if (!p.Unit.IsDead) Pick(p, Key.Attack);
                    Pick(m, Key.Attack); Pick(h, Key.Attack);
                    Next();
                    Check(p.Guard == (i+1 < guard.turns ? guard.value : 0), "guard clock");
                    Act();
                }
                Check(battle.Taunt == -1, "taunt expiry");

                // 단독 회복과 예약 대상 사망 시 재선택을 따로 검증한다.
                Pick(h, Key.Heal);
                Start(h);
                int wound = h.Unit.TakeDamage(h.Unit.MaxHp - 1);
                Act();
                Check(h.Unit.CurrentHp == 1 + Math.Min(wound, Rule(h,Key.Heal).value), "self heal");
                Pick(m,Key.Attack); Pick(h,Key.Attack);
                Start(m,h);
                m.Unit.TakeDamage(m.Unit.MaxHp - 1);
                Act();
                Pick(m,Key.Attack); Pick(h,Key.Heal);
                Next();
                Check(battle.Preview(1).Target == 0, "target");
                h.Unit.TakeDamage(1);
                m.Unit.TakeDamage(m.Unit.CurrentHp);
                Check(battle.Preview(1).Target == 1 && battle.Preview(1).Retargeted, "retarget");
                Act();
                Check(h.Unit.CurrentHp == h.Unit.MaxHp - 1 + Math.Min(1,Rule(h,Key.Heal).value), "retarget heal");
                Pick(b, Key.Heal);
                Start(b);
                int fallbackHp = Math.Max(0, hero.Hp - Damage(b));
                Act();
                Check(hero.Hits == 1 && hero.Hp == fallbackHp, "fallback");
                Pick(e, Key.Defend); Pick(c, Key.Defend); Pick(b, Key.Heal);
                Start(e,c,b);
                int lost = Math.Min(e.Unit.MaxHp, c.Unit.MaxHp) - 1;
                e.Unit.TakeDamage(lost);
                c.Unit.TakeDamage(lost);
                Act();
                Check(e.Unit.CurrentHp == e.Unit.MaxHp - lost + Math.Min(lost, Rule(b,Key.Heal).value)
                    && c.Unit.CurrentHp == c.Unit.MaxHp - lost, "stable heal");

                var buff = Rule(b, Key.AllyDamageUp);
                var debuff = Rule(c, Key.DamageTakenUp);
                void Cast()
                {
                    Pick(b,Key.AllyDamageUp); Pick(c,Key.DamageTakenUp);
                }
                Cast(); Pick(e,Key.Attack);
                Start(b,c,e);
                int after = Math.Max(0, hero.Hp - Damage(e,buff.value,debuff.value));
                Act();
                Check(hero.Hp == after && hero.Hits == 1, "combined");
                for (int i = 1; i <= Math.Max(buff.turns,debuff.turns); i++)
                {
                    Pick(b,Key.Attack); Pick(c,Key.Attack); Pick(e,Key.Attack);
                    Next();
                    int power = i < buff.turns ? buff.value : 0;
                    int vuln = i < debuff.turns ? debuff.value : 0;
                    int first = Damage(b,power,vuln);
                    Check(battle.Incoming() == first + Damage(c,power,vuln) + Damage(e,power,vuln), "duration/floor");
                    Check(battle.AttackPreview(0) == first && battle.PowerTurns == (power > 0 ? buff.turns-i : 0)
                        && battle.VulnerabilityTurns == (vuln > 0 ? debuff.turns-i : 0), "card preview / clock");
                    Act();
                }
                Cast(); Start(b,c); Act();
                Cast(); Next();
                bool stopped = battle.Hit(0,1,true) > 0;
                bool interrupted = battle.Hit(1,1,false) > 0;
                Check(b.Interrupted == stopped && c.Interrupted == interrupted &&
                    battle.Power == (buff.turns > 1 ? buff.value : 0) &&
                    battle.Vulnerability == (debuff.turns > 1 ? debuff.value : 0), "counter");
                Act();
                b.Unit.TakeDamage(b.Unit.CurrentHp);
                Check(battle.Power == 0 && battle.Vulnerability ==
                    (!interrupted || debuff.turns > 1 ? debuff.value : 0), "caster death");
                Cast(); Start(b,c); Act();
                Cast(); Next(); Act();
                Check(battle.Power == buff.value && battle.Vulnerability == debuff.value &&
                    battle.PowerTurns == (buff.value == 0 ? 0 : buff.turns) &&
                    battle.VulnerabilityTurns == (debuff.value == 0 ? 0 : debuff.turns), "refresh without stacking");
                Pick(e,Key.StealGold);
                Start(e);
                int initial = hero.Gold, theft = Rule(e,Key.StealGold).value;
                hero.Guard();
                hero.TakeHit(hero.Block);
                Act();
                Check(hero.Gold == initial, "guard flag");
                Pick(e,Key.StealGold);
                Next();
                Act();
                Check(hero.Gold == Math.Max(0,initial-theft), "theft");
                e.Unit.TakeDamage(e.Unit.MaxHp);
                e.Unit.TakeDamage(e.Unit.MaxHp);
                Check(hero.Gold == initial, "refund once");
                var twin = SpawnTeam(MonsterGrade.Elite).Single(x => x.Source.Record.id == e.Source.Record.id);
                Pick(e,Key.StealGold); Pick(twin,Key.Attack);
                Start(e,twin);
                hero.Steal(initial - 2);
                Act();
                Check(hero.Gold == Math.Max(0,2-theft) && e.Stolen == Math.Min(2,theft) && twin.Stolen == 0 && hero.Hits == 1, "independent twins");
                Pick(e,Key.Attack); Pick(twin,Key.Attack);
                battle.Restart();
                Check(e.Stolen == 0 && battle.Round == 1 && rolls.Count == 0, "reset");
                battle.Dispose();
                Debug.Log($"[DBQA] PASS {team.Length*100} buckets, {links} links, counters, death, twins, refund, forecast and impact");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}

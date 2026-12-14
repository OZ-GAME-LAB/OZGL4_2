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
        static bool Available() => Application.isPlaying && UnityEngine.Object.FindAnyObjectByType<MonsterDbArena>();

        [MenuItem("Tools/Monster/Verify DB Actions")]
        public static void Run()
        {
            var root = new GameObject("DB action fixtures");
            root.SetActive(false);
            try
            {
                var data = DataManager.Instance;
                MonsterTurnPlanner Spawn(string name, int id)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<MonsterUnit>($"Assets/02.Prefabs/Monster/{name}Monster.prefab");
                    var unit = UnityEngine.Object.Instantiate(prefab, root.transform);
                    return new MonsterTurnPlanner(unit, data, id);
                }
                var p = Spawn("Physical", 21001);
                var m = Spawn("Magic", 21002);
                var h = Spawn("Support", 21003);
                var e = Spawn("ElitePhysical", 22001);
                var c = Spawn("EliteMagic", 22002);
                var b = Spawn("EliteSupport", 22003);
                int links = 0;
                foreach (var slot in new[] { p, m, h, e, c, b })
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
                Check(links == 22, "links");
                var rolls = new Queue<float>();
                void Pick(MonsterTurnPlanner actor, Key key)
                {
                    int i = Enumerable.Range(0,100).First(x => actor.Source.Pick((x+.5f)/100).key == key);
                    rolls.Enqueue((i+.5f)/100);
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

                Pick(p, Key.Taunt); Pick(m, Key.ManaBurn); Pick(h, Key.ChargeHeavyAttack);
                Start(p,m,h);
                for (int j = 0; j < 30; j++) Check(battle.Incoming() == 0, "reroll");
                Act();
                Pick(p, Key.Defend); Pick(m, Key.Attack);
                Next();
                Check(hero.Mana == 2 && battle.Taunt == 0 && battle.Hit(1, 14, false) == 0, "mana/taunt");
                Check(h.Released && battle.Incoming() == 13, "reserved strike");
                hero.Guard();
                Act();
                Check(hero.Hits == 2 && hero.Hp == 92, "block once");
                Pick(p, Key.Attack); Pick(m, Key.Defend); Pick(h, Key.Heal);
                Next();
                Check(hero.Mana == 3 && battle.Taunt == -1 && battle.Hit(0,14,false) == 7, "guard expiry/taunt");
                battle.Hit(1,12,false);
                battle.Hit(2,18,false);
                Act();
                Check(h.Unit.CurrentHp == 22, "self heal");
                Pick(p, Key.Attack); Pick(m, Key.Attack); Pick(h, Key.Heal);
                Next();
                Check(p.Guard == 0 && battle.Preview(2).Target == 1, "target/defense");
                m.Unit.TakeDamage(100);
                Check(battle.Preview(2).Target == 2 && battle.Preview(2).Retargeted, "retarget");
                Act();
                Check(h.Unit.CurrentHp == 30, "retarget heal");
                Pick(b, Key.Heal);
                Start(b);
                Act();
                Check(hero.Hits == 1 && hero.Hp == 93, "fallback");
                Pick(e, Key.Defend); Pick(c, Key.Defend); Pick(b, Key.Heal);
                Start(e,c,b);
                battle.Hit(0,20,false);
                battle.Hit(1,20,false);
                Act();
                Check(e.Unit.CurrentHp == 55 && c.Unit.CurrentHp == 40, "stable heal / elite 15");

                Pick(b,Key.AllyDamageUp); Pick(c,Key.DamageTakenUp); Pick(e,Key.Attack);
                Start(b,c,e);
                Act();
                Check(hero.Hp == 85 && hero.Hits == 1, "combined 15");
                Check(battle.PowerTurns == 2 && battle.VulnerabilityTurns == 2, "casting round");
                for (int i = 0; i < 2; i++)
                {
                    Pick(b,Key.Attack); Pick(c,Key.Attack); Pick(e,Key.Attack);
                    Next();
                    Check(battle.Incoming() == (i == 0 ? 43 : 23), "duration/floor");
                    Check(battle.AttackPreview(0) == (i == 0 ? 13 : 7) && battle.PowerTurns == 1-i &&
                          battle.VulnerabilityTurns == 1-i, "card preview / clock");
                    Act();
                }
                Pick(b,Key.AllyDamageUp); Pick(c,Key.DamageTakenUp);
                Start(b,c);
                Act();
                Pick(b,Key.AllyDamageUp); Pick(c,Key.DamageTakenUp);
                Next();
                battle.Hit(0,1,true); battle.Hit(1,1,false);
                Check(b.Interrupted && c.Interrupted && battle.Power == 30 && battle.Vulnerability == 50, "counter");
                Act();
                b.Unit.TakeDamage(100);
                Check(battle.Power == 0 && battle.Vulnerability == 50, "caster death");
                Pick(b,Key.AllyDamageUp); Pick(c,Key.DamageTakenUp);
                Start(b,c);
                Act();
                Pick(b,Key.AllyDamageUp); Pick(c,Key.DamageTakenUp);
                Next();
                Act();
                Check(battle.Power == 30 && battle.Vulnerability == 50 && battle.PowerTurns == 2 &&
                      battle.VulnerabilityTurns == 2, "refresh without stacking");
                Pick(e,Key.StealGold);
                Start(e);
                hero.Guard();
                hero.TakeHit(5);
                Act();
                Check(hero.Gold == 20, "guard flag");
                Pick(e,Key.StealGold);
                Next();
                Act();
                Check(hero.Gold == 15, "theft");
                e.Unit.TakeDamage(100);
                e.Unit.TakeDamage(100);
                Check(hero.Gold == 20, "refund once");
                var twin = Spawn("ElitePhysical", 22001);
                Pick(e,Key.StealGold); Pick(twin,Key.Attack);
                Start(e,twin);
                hero.Steal(18);
                Act();
                Check(hero.Gold == 0 && e.Stolen == 2 && twin.Stolen == 0 && hero.Hits == 1, "independent twins");
                Pick(e,Key.Attack); Pick(twin,Key.Attack);
                battle.Restart();
                Check(e.Stolen == 0 && battle.Round == 1 && rolls.Count == 0, "reset");
                battle.Dispose();
                Debug.Log("[DBQA] PASS 600 buckets, 22 links, 9 actions, counters, death, twins, refund, forecast and impact");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}

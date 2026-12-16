using System;
using System.Collections.Generic;
using System.Linq;
using OZGL4.Monsters;
using UnityEditor;
using UnityEngine;
using Key = MonsterActionKey;

namespace OZGL4.MonsterTest.Editor
{
    public static class BossActionTests
    {
        [MenuItem("Tools/Monster/Verify Boss Actions")]
        public static void Run()
        {
            var db = AssetDatabase.LoadAssetAtPath<MonsterDatabase>(MonsterArenaData.DatabasePath);
            foreach (var grade in new[] { MonsterGrade.MidBoss, MonsterGrade.FinalBoss })
            {
                var row = db.Monsters.Single(x => x.Data.grade == grade).Data;
                Require(MonsterGroupFixture.Catalog.TryGetPrefab(row.id, out var prefab), "catalog");
                var clone = UnityEngine.Object.Instantiate(prefab);
                try
                {
                    var unit = clone.GetComponent<MonsterUnit>();
                    var slot = MonsterArenaData.Load(new[] { unit }, grade, false, out _).Single();
                    Require(unit.Grade == grade && unit.CurrentHp == row.hp && unit.AttackDamage == row.attack, "stats");
                    var rows = row.actions.Select(x => db.FindAction(x.actionId).Data).ToArray();
                    var rolls = new Dictionary<Key,float>();
                    int offset = 0;
                    foreach (var link in row.actions)
                    {
                        var action = db.FindAction(link.actionId).Data;
                        for (int i = 0; i < link.weight; i++)
                        {
                            float roll = (offset + i + .5f) / row.TotalWeight;
                            Require(slot.Source.Pick(roll).Equals(action), $"weight {link.actionId}");
                            rolls[action.key] = roll;
                        }
                        offset += link.weight;
                    }
                    var hero = new MonsterTestReceiver();
                    var key = Key.SelfBuff;
                    using var battle = new MonsterActionResolver(new[] { slot }, hero, () => rolls[key]);
                    void Turn(Key next)
                    {
                        var ticket = battle.Next();
                        Require(ticket != null && ticket.Action.key == key && battle.Impact(ticket), "impact");
                        Require(!battle.Impact(ticket) && battle.Next() == null, "duplicate");
                        key = next;
                        hero.Refill();
                        battle.CompleteRound();
                    }
                    battle.Restart();
                    Turn(Key.HeavyAttack);
                    var buff = rows.Single(x => x.key == Key.SelfBuff);
                    var heavy = rows.Single(x => x.key == Key.HeavyAttack);
                    int expected = (int)(row.attack * (decimal)heavy.value * (100 + buff.value) / 10000);
                    Require(slot.SelfPower == buff.value && slot.PowerTurns == buff.turns, "power");
                    int before = hero.Hp;
                    Turn(Key.Attack);
                    Require(before - hero.Hp == expected, "buffed heavy");
                    if (grade == MonsterGrade.MidBoss)
                    {
                        for (int i = 0; i < row.specialValue * 2; i++)
                        {
                            bool hidden = battle.Round % row.specialValue == 0;
                            Require(battle.IntentHidden == hidden && (battle.Preview(0) == null) == hidden, "hide");
                            Require(!hidden || (battle.Incoming() == 0 && battle.AttackPreview(0) == 0), "preview leak");
                            int hp = hero.Hp;
                            Turn(Key.Attack);
                            Require(hp == 0 || hero.Hp < hp, "hidden hit");
                            if (battle.Round > buff.turns + 1) Require(slot.SelfPower == 0, "expire");
                        }
                    }
                    else
                    {
                        key = Key.ReflectBuff;
                        battle.Restart();
                        Turn(Key.Defend);
                        var reflect = rows.Single(x => x.key == Key.ReflectBuff);
                        Require(slot.ReflectTurns == reflect.turns, "duration");
                        Turn(Key.Attack);
                        int hp = hero.Hp;
                        int dealt = battle.Hit(0, 20, false);
                        Require(dealt == 20 * row.physicalTaken * (100 - slot.Guard) / 10000 &&
                                hp - hero.Hp == dealt * reflect.value / 100, "actual reflection");
                        Turn(Key.Attack);
                        Require(slot.Reflect == 0 && slot.Guard == 0, "expiration");
                        for (int i = 1; i < row.specialValue; i++) Require(!battle.ItemUsed(), "early end");
                        Require(battle.ItemUsed() && !battle.ItemUsed() && battle.Hit(0, 20, false) == 0, "turn lock");
                        Turn(Key.Attack);
                        Require(!battle.ForceEndRequested && slot.ItemUses == 0, "unlock");
                        key = Key.ReflectBuff;
                        battle.Restart();
                        Turn(Key.Attack);
                        hp = hero.Hp;
                        battle.Hit(0, int.MaxValue, false);
                        Require(unit.IsDead && hero.Hp == hp && !battle.ItemUsed(), "lethal priority");
                    }
                    Debug.Log($"[BossQA] PASS {row.id} {row.ActionsText} {row.specialKey} {row.specialValue}");
                }
                finally { UnityEngine.Object.DestroyImmediate(clone); }
            }
        }

        static void Require(bool ok, string name)
        {
            if (!ok) throw new InvalidOperationException("Boss test failed " + name);
        }
    }
}

using System;
using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OZGL4.MonsterTest.Editor
{
    public static class MonsterGroupTests
    {
        [MenuItem("Tools/Monster/Verify Map Groups", true)]
        static bool Available() => Application.isPlaying && Object.FindFirstObjectByType<MonsterMapMotionTest>() && checks == null;

        static IEnumerator checks;
        static float speed;
        static double deadline;

        [MenuItem("Tools/Monster/Verify Map Groups")]
        public static void Run()
        {
            var map = Object.FindFirstObjectByType<MonsterMapMotionTest>();
            if (!map || map.Busy || map.Encounter == null || checks != null)
                throw new InvalidOperationException("Map Battle Motion이 준비된 후 실행하세요.");
            Passed = false;
            checks = Verify(map);
            speed = Time.timeScale;
            Time.timeScale = 10;
            deadline = EditorApplication.timeSinceStartup + 120;
            EditorApplication.update += Tick;
        }

        public static bool Running => checks != null;
        public static bool Passed { get; private set; }

        static void Tick()
        {
            try
            {
                if (!Application.isPlaying) { End(); return; }
                Require(EditorApplication.timeSinceStartup < deadline, "timeout");
                if (checks.MoveNext()) return;
                End();
                Passed = true;
                Debug.Log("[SIX] PASS group turns, targets, restart, cancel, HUD");
            }
            catch { End(); throw; }
        }

        static void End()
        {
            EditorApplication.update -= Tick;
            checks = null;
            Time.timeScale = speed;
        }

        static void Require(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException("[SIX] " + message);
        }

        static IEnumerator Verify(MonsterMapMotionTest map)
        {
            Passed = false;
            var hero = map.Player;
            int count = 0;
            foreach (var group in map.Groups)
            {
                Require(group.Includes(group.minRound) && group.Includes(group.maxRound) &&
                    !group.Includes(group.minRound - 1) && !group.Includes(group.maxRound + 1), group.Label + " rounds");
                map.Load(group, true);
                yield return null;
                var units = map.Spawner.Spawned;
                Require(units.Count == group.ids.Length && units.Select(x => x.Unit).Distinct().Count() == units.Count,
                    group.Label + " independent instances");
                for (int i = 0; i < units.Count; i++)
                {
                    var x = units[i];
                    Require(x.MonsterId == group.ids[i] && DataManager.Instance.TryGetMonsterRecord(x.MonsterId, out var r)
                        && x.Unit.MaxHp == r.hp && x.Unit.CurrentHp == r.hp && x.Unit.AttackDamage == r.attack
                        && x.Unit.IsElite == (r.grade == MonsterGrade.Elite)
                        && OZGL4.Monsters.MonsterActionSource.DbType(x.Unit.Type) == r.type, group.Label + " slot " + i);
                    Require(!string.IsNullOrWhiteSpace(map.Intent(i)), "intent");
                    count++;
                }
                VerifyLayout(units.Count);
                Require(map.Select(0) && map.Strike(false), "attack");
                Require(units.Skip(1).All(x => x.Unit.CurrentHp == x.Unit.MaxHp), "shared HP");
                Require(map.Defend(), "defense");
                int expected = map.Encounter.PendingDamage, before = hero.CurrentHp;
                map.Play(false);
                map.Play(true);
                Require(map.Busy && !map.Strike(true) && !map.Defend() && !map.Select(1), "input lock");
                while (map.Busy) yield return null;
                Require(before - hero.CurrentHp == expected && map.Encounter.Round == 2 && hero.CurrentBlock == 0, "prediction " + group.Label);
                Require(map.Encounter.ForcedTarget < 0 || map.Selected == map.Encounter.ForcedTarget, "taunt");
                Require(map.Strike(true), "unlock");
                Debug.Log($"[SIX] {group.id} slots={units.Count} damage={expected} PASS");
            }
            Debug.Log($"[SIX] {map.Groups.Length} groups {count} slots");
            foreach (bool elite in new[] { false, true })
            {
                map.Load(elite, false);
                var units = map.Spawner.Spawned;
                int damage = units.Skip(1).Sum(x => {
                    var row = DataManager.Instance.GetMonster(x.MonsterId).Data;
                    var attack = row.actions.Select(link => DataManager.Instance.TryGetMonsterAction(link.actionId, out var a)
                        ? a : throw new InvalidOperationException("행동 누락")).Single(a => a.key == MonsterActionKey.Attack);
                    return (int)(row.attack * (decimal)attack.value / 100);
                });
                var first = units[0].Unit;
                var home = first.transform.position;
                var body = first.VisualRoot ? first.VisualRoot : first.GetComponentInChildren<Collider>().transform;
                var start = body.position;
                map.Play(false);
                while (body.position == start && !map.Encounter.Acted(0)) yield return null;
                Require(first.transform.position == home && !map.Encounter.Acted(0), "root moved or late death");
                first.TakeDamage(first.CurrentHp);
                while (map.Busy) yield return null;
                Require(hero.MaxHp - hero.CurrentHp == Math.Min(hero.MaxHp, damage), "dead attacker damage");
                map.Load(elite, false);
                map.Play(false);
                while (!GameObject.Find("Monster Projectile")) yield return null;
                var old = map.Encounter;
                var ticket = old.Next();
                map.Load(elite, true);
                Require(!old.Impact(ticket) && old.Finished && !map.Busy && !GameObject.Find("Monster Projectile"), "stale projectile");
                for (float t = Time.time + 2; Time.time < t;) yield return null;
                Require(hero.CurrentHp == hero.MaxHp && hero.CurrentMp == hero.MaxMp && map.Encounter.Round == 1 &&
                    map.Encounter.ForcedTarget < 0 && map.Gold == 20, "restart");
            }
            map.Load(false, false);
        }

        static void VerifyLayout(int count)
        {
            foreach (var size in new[] { new Vector2(1920,1080), new Vector2(1024,768), new Vector2(720,720) })
            {
                float scale = Mathf.Min(size.x/1024f, size.y/576f);
                for (int i = 0; i < count; i++)
                {
                    var card = MonsterMapMotionTest.Card(i,count);
                    Require(card.xMin >= 0 && card.yMin >= 0 && card.xMax <= 1024 && card.yMax*scale < size.y-152*scale, "HUD bounds");
                    if (i > 0) Require(!card.Overlaps(MonsterMapMotionTest.Card(i-1,count)), "HUD overlap");
                }
            }
        }
    }
}

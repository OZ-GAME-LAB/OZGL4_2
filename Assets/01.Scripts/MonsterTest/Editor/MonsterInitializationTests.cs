using System;
using OZGL4.Monsters;
using UnitType = global::OZGL4.Monsters.MonsterType;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OZGL4.MonsterTest.Editor
{
    public static class MonsterInitializationTests
    {
        [MenuItem("Tools/Monster/Verify Monster Initialization")]
        public static void Run()
        {
            var root = new GameObject("Monster initialization checks") { hideFlags = HideFlags.HideAndDontSave };
            root.SetActive(false);
            try
            {
                CheckGroup(root.transform, false, new[] { 26, 30, 24 }, new[] { 8, 6, 4 });
                CheckGroup(root.transform, true, new[] { 52, 44, 48 }, new[] { 12, 10, 6 });
                Debug.Log($"[MonsterInitializationTests] PASS 6 prefabs, 2 modes, playing={Application.isPlaying}");
            }
            finally
            {
                if (Application.isPlaying) Object.Destroy(root);
                else Object.DestroyImmediate(root);
            }
        }

        private static void CheckGroup(Transform root, bool elite, int[] hp, int[] attack)
        {
            var local = new MonsterUnit[3];
            var external = new MonsterUnit[3];
            var names = new[] { "Physical", "Magic", "Support" };
            for (int i = 0; i < names.Length; i++)
            {
                string name = (elite ? "Elite" : "") + names[i] + "Monster";
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/02.Prefabs/Monster/{name}.prefab");
                Require(asset && asset.GetComponent<MonsterUnit>(), name + " missing MonsterUnit");
                MonsterUnit Spawn() => Object.Instantiate(asset, root).GetComponent<MonsterUnit>();
                var type = (UnitType)i;
                var a = local[i] = Spawn();
                var b = external[i] = Spawn();
                Require(a.Type == type && a.IsElite == elite && a.MaxHp == hp[i] &&
                        a.CurrentHp == hp[i] && a.AttackDamage == attack[i], name + " defaults");
                Require(!a.TryInitialize(99, 25), name + " initialized after HP read");
                Require(b.TryInitialize(type, elite, 80 + i, 17 + i) &&
                        b.MaxHp == 80 + i && b.CurrentHp == b.MaxHp && b.AttackDamage == 17 + i,
                        name + " external stats");

                var probe = Spawn();
                Require(!probe.TryInitialize(null, null, null, null) &&
                        !probe.TryInitialize(type, elite, null, 3) &&
                        !probe.TryInitialize(type, elite, 10, null) &&
                        !probe.TryInitialize((UnitType)((i + 1) % 3), elite, 10, 3) &&
                        !probe.TryInitialize(type, !elite, 10, 3) &&
                        !probe.TryInitialize(0, 3) && !probe.TryInitialize(-1, 3) &&
                        !probe.TryInitialize(10, -1), name + " accepted invalid data");
                Require(probe.TryInitialize(1, 0) && probe.MaxHp == 1 && probe.AttackDamage == 0,
                        name + " minimum stats or retry after invalid data");
            }

            // Exercise the same state creation paths as both independent test scenes.
            var localBattle = elite ? new EliteBattle(local) : null;
            var teamBattle = elite ? new EliteBattle(external) : null;
            for (int i = 0; i < names.Length; i++)
            {
                var a = local[i];
                var b = external[i];
                var localState = elite ? null : a.gameObject.AddComponent<MonsterTestCube>().CreateState();
                var teamState = elite ? null : b.gameObject.AddComponent<MonsterTestCube>().CreateState();
                Require(b.TakeDamage(7) == 7 && b.CurrentHp == 73 + i && a.CurrentHp == hp[i],
                        b.name + " shared HP");
                Require(a.TakeDamage(2) == 2 && !b.TryInitialize(100, 100) &&
                        !b.TryInitialize(b.Type, elite, 100, 100) && b.CurrentHp == 73 + i &&
                        b.MaxHp == 80 + i && b.AttackDamage == 17 + i, b.name + " reinitialization");
                if (elite)
                    Require(localBattle.Enemies[i].Unit.CurrentHp == hp[i] - 2 &&
                            teamBattle.Enemies[i].Unit.CurrentHp == 73 + i &&
                            teamBattle.Enemies[i].Unit.AttackDamage == 17 + i, b.name + " elite battle");
                else
                    Require(localState.Hp == hp[i] - 2 && localState.AttackDamage == attack[i] &&
                            teamState.Hp == 73 + i && teamState.MaxHp == 80 + i &&
                            teamState.AttackDamage == 17 + i, b.name + " normal battle");
                Require(b.TakeDamage(int.MaxValue) == 73 + i && b.IsDead && b.TakeDamage(1) == 0 &&
                        !b.TryInitialize(10, 3) && b.IsDead && !a.IsDead &&
                        a.TakeDamage(int.MaxValue) == hp[i] - 2 && a.IsDead, b.name + " defeat");
                Debug.Log($"[Init] {a.name} default {hp[i]}/{attack[i]}, external {80+i}/{17+i} PASS");
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}

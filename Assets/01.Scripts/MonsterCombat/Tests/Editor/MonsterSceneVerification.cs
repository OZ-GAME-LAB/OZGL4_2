using System;
using System.Linq;
using System.Reflection;
using OZGL4.Monsters;
using UnitType = global::OZGL4.Monsters.MonsterType;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OZGL4.MonsterTest.Editor
{
    internal static class MonsterSceneVerification
    {
        private const string ScenePath = "Assets/00.Scenes/Test/CHA/MonsterTestScene/MonsterQuarterViewTest.unity";
        private const string PrefabFolder = "Assets/02.Prefabs/MonsterTest/Legacy/";
        private const string RunningKey = "OZGL4.MonsterSceneVerification.Running";
        private const string ResultKey = "OZGL4.MonsterSceneVerification.Result";
        private const BindingFlags InstancePrivate = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly string[] PrefabNames = { "PhysicalMonster", "MagicMonster", "SupportMonster" };

        private static MonsterTestArena arena;
        private static MonsterBattle battle;
        private static double deadline;
        private static int phase;
        private static int startupTicks;
        private static bool loadedBatchScene;
        private static bool loggedError;

        [InitializeOnLoadMethod]
        private static void Register() => EditorApplication.playModeStateChanged += OnPlayModeChanged;

        [MenuItem("Tools/Monster/Verify Quarter View Test Scene")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            if (Application.isBatchMode)
            {
                EditorSceneManager.OpenScene(ScenePath);
                EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            }
            else if (SceneManager.GetActiveScene().path != ScenePath)
            {
                Debug.LogWarning($"Open {ScenePath} before running the monster scene verification.");
                return;
            }

            VerifyPrefabLinks(SceneManager.GetActiveScene());
            SessionState.SetString(MonsterDbArena.LegacyRequest, ScenePath);
            SessionState.SetBool(RunningKey, true);
            SessionState.SetInt(ResultKey, 1);
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(RunningKey, false))
                return;

            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                phase = 0;
                startupTicks = 0;
                loadedBatchScene = false;
                loggedError = false;
                deadline = EditorApplication.timeSinceStartup + 30d;
                EditorApplication.update += VerifyFrame;
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.update -= VerifyFrame;
                Application.logMessageReceived -= OnLog;
                SessionState.EraseString(MonsterDbArena.LegacyRequest);
                SessionState.EraseBool(RunningKey);
                if (Application.isBatchMode)
                    EditorApplication.Exit(SessionState.GetInt(ResultKey, 1));
            }
        }

        private static void OnLog(string message, string stackTrace, LogType type)
        {
            loggedError |= type == LogType.Exception || type == LogType.Error || type == LogType.Assert;
        }

        private static void VerifyFrame()
        {
            try
            {
                if (Application.isBatchMode && phase > 0)
                    InvokeArena("Update");
                Require(!loggedError, "An error was logged in Play mode.");
                Require(EditorApplication.timeSinceStartup < deadline, $"The monster scene verification timed out at step {phase}.");
                if (phase == 0)
                {
                    if (++startupTicks < 15)
                        return;
                    arena = UnityEngine.Object.FindFirstObjectByType<MonsterTestArena>();
                    if (Application.isBatchMode && !loadedBatchScene &&
                        (arena == null || !arena.isActiveAndEnabled || SceneManager.GetActiveScene().path != ScenePath))
                    {
                        loadedBatchScene = true;
                        EditorSceneManager.LoadSceneInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
                        return;
                    }
                    VerifyScene();
                    Application.logMessageReceived += OnLog;
                    VerifyHudLayout();
                    Require(battle.PlayerHp == 100 && battle.PlayerMana == 3 && battle.PlayerMaxMana == 3,
                        "The player did not start with HP 100 and mana 3/3.");
                    VerifyEmptyMana();
                    BeginEnemyTurn();
                }
                else if (battle.IsEnemyTurn || ReadField("enemyTurn") != null)
                    return;
                else if (phase == 1)
                {
                    Require(battle.Round == 2 && battle.PlayerHp == 88 && battle.PlayerMana == 3,
                        "Round 1 did not resolve exactly one hit from each melee monster.");
                    BeginEnemyTurn();
                    Require(ReadField("manaSiphon") != null && battle.PlayerMana == 3,
                        "The mana siphon did not start with the gauge unchanged.");
                }
                else if (phase == 2)
                {
                    Require(battle.Round == 3 && battle.PlayerMana == 2 && battle.PlayerHp == 88,
                        "Round 2 changed HP or did not reduce mana by exactly one.");
                    VerifyEvent(2, "manaBurn", 1);
                    VerifyEvent(2, "charge", 0);
                    Require((int)ReadField("preparedSupport") == 2,
                        "The support monster did not hold its charge pose into the next turn.");
                    VerifyCharge(true);
                    Require(battle.Taunter != null && battle.Target == battle.Taunter,
                        "The physical monster's taunt no longer locks the target.");
                    Require(battle.Guard(), "The player could not guard after the charge.");
                    BeginEnemyTurn();
                }
                else
                {
                    Require(battle.Round == 4 && battle.PlayerHp == 79 && battle.PlayerMana == 2,
                        "Round 3 did not apply the guarded spell and heavy attack exactly once.");
                    VerifyEvent(3, "heavyAttack", 6);
                    Require((int)ReadField("preparedSupport") == -1 && ReadField("manaSiphon") == null,
                        "An effect stayed active after its action ended.");
                    VerifyCharge(false);
                    InvokeArena("ResetBattle");
                    VerifyCharge(false);
                    var reset = (MonsterBattle)ReadField("battle");
                    Require(reset.Round == 1 && reset.PlayerHp == 100 && reset.PlayerMana == 3,
                        "Reset did not restore the opening battle state.");
                    var physical = (Component)new SerializedObject(arena).FindProperty("monsters")
                        .GetArrayElementAtIndex(0).objectReferenceValue;
                    Require(reset.Attack() && physical.GetComponent<MonsterUnit>().CurrentHp == 12,
                        "The test battle and its physical prefab disagree about the monster's HP.");
                    Debug.Log("[MonsterSceneVerification] PASS: three prefabs, shared HP, HUD bounds at 16:9/4:3/1:1, mana 3 → 2 and 0 → 0, taunt, charge, guarded heavy attack 6 and reset.");
                    Finish(0);
                }
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                Finish(1);
            }
        }

        private static void VerifyCharge(bool active)
        {
            var actors = (MonsterTestCube[])ReadField("monsters");
            var look = actors[2].GetComponent<MonsterAppearance>();
            Require(look && look.Charging == active, $"Support charge should be {active}.");
            var skins = actors[2].GetComponentsInChildren<SkinnedMeshRenderer>();
            Require(skins.Any(r => r.enabled && r.sharedMesh), "Support model is not visible.");
            var horns = skins.SingleOrDefault(r => r.sharedMesh && r.sharedMesh.name == "ChargeHorns");
            if (horns)
                Require(horns.enabled == active, $"Charge horn visibility should be {active}.");
            Require(actors[2].transform.localPosition == ((Vector3[])ReadField("homes"))[2],
                "Charge changed the support monster's root position.");
        }

        private static void VerifyScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            GameObject[] roots = scene.GetRootGameObjects();
            foreach (GameObject root in roots)
            foreach (Transform node in root.GetComponentsInChildren<Transform>(true))
                Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject) == 0,
                    $"Missing script on {node.name}.");
            Require(arena != null && arena.isActiveAndEnabled && arena.gameObject.scene.path == ScenePath,
                $"The quarter view test arena is missing or inactive in {scene.path}. Roots: {string.Join(", ", roots.Select(root => root.name))}.");

            var actors = new SerializedObject(arena).FindProperty("monsters");
            Require(actors.arraySize == 3, "The test arena must reference three monsters.");
            VerifyPrefab(0, UnitType.Physical, 26, 8);
            VerifyPrefab(1, UnitType.Magic, 30, 6);
            VerifyPrefab(2, UnitType.Support, 24, 4);

            battle = (MonsterBattle)ReadField("battle");
            Require(battle != null, "The arena failed to initialize its battle state.");
        }

        private static void VerifyPrefabLinks(Scene scene)
        {
            var driver = scene.GetRootGameObjects().Select(root => root.GetComponent<MonsterTestArena>())
                .SingleOrDefault(component => component != null);
            Require(driver != null, "The saved test scene is missing its arena driver.");
            var actors = new SerializedObject(driver).FindProperty("monsters");
            Require(actors.arraySize == PrefabNames.Length, "The saved scene must reference three monsters.");
            for (int index = 0; index < actors.arraySize; index++)
            {
                var actor = (Component)actors.GetArrayElementAtIndex(index).objectReferenceValue;
                string path = actor != null ? PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(actor.gameObject) : null;
                Require(path == PrefabPath(index), $"Expected {PrefabPath(index)} at scene index {index}, got '{path}'.");
            }
        }

        private static string PrefabPath(int index) => PrefabFolder + PrefabNames[index] + ".prefab";

        private static void VerifyPrefab(int index, UnitType type, int hp, int attack)
        {
            string path = PrefabPath(index);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Require(prefab != null && PrefabUtility.GetPrefabAssetType(prefab) == PrefabAssetType.Regular,
                $"Expected an independent prefab at {path}.");
            Require(!AssetDatabase.GetDependencies(path).Any(asset => asset != path && (asset.Contains("/MonsterTest/") || asset.Contains("/MonsterCombat/Tests/"))),
                $"Unexpected test dependency in legacy prefab: {path}.");
            var clone = UnityEngine.Object.Instantiate(prefab);
            try
            {
                var unit = clone.GetComponent<MonsterUnit>();
                var renderer = clone.GetComponentInChildren<MeshRenderer>();
                Require(renderer != null && renderer.sharedMaterial != null && clone.GetComponentInChildren<BoxCollider>() != null,
                    $"The cube is missing a material or collider: {path}.");
                Require(unit != null && unit.Type == type && unit.CurrentHp == hp && unit.MaxHp == hp && unit.AttackDamage == attack,
                    $"Incorrect combat stats for {path}.");
                Require(unit.TakeDamage(10) == 10 && unit.CurrentHp == hp - 10 && !unit.IsDead,
                    $"Damage did not reduce the prefab's HP: {path}.");
                Require(unit.TakeDamage(hp) == hp - 10 && unit.CurrentHp == 0 && unit.IsDead && unit.TakeDamage(1) == 0,
                    $"Lethal damage did not stop at zero HP: {path}.");
            }
            finally
            {
                UnityEngine.Object.Destroy(clone);
            }
        }

        private static void VerifyEmptyMana()
        {
            var simulation = new MonsterBattle(new[]
            {
                new MonsterState(MonsterKind.Physical, 26, 8),
                new MonsterState(MonsterKind.Magic, 30, 6),
                new MonsterState(MonsterKind.Support, 24, 4)
            });
            while (simulation.Round < 11)
            {
                Require(simulation.Guard() && simulation.EndTurn(), "Could not advance the mana test to round 11.");
            }
            Require(simulation.PlayerMana == 0, "Expected an empty mana gauge before the fourth mana burn.");
            int hp = simulation.PlayerHp;
            Require(simulation.EndTurn() && simulation.PlayerHp == hp && simulation.PlayerMana == 0,
                "Mana burn changed HP or moved the empty mana gauge below zero.");
            Require(simulation.Events.Count(entry => entry.Round == 11 && entry.Kind == "manaBurn" && entry.Amount == 0) == 1,
                "Expected one zero-value mana burn event.");
        }

        private static void VerifyHudLayout()
        {
            Type type = typeof(MonsterTestArena).GetNestedType("HudLayout", BindingFlags.NonPublic);
            string[] panels = { "Header", "Cards", "Arena", "Controls", "Timeline" };
            foreach (Vector2Int size in new[] { new Vector2Int(1920, 1080), new Vector2Int(1200, 900), new Vector2Int(900, 900) })
            {
                object layout = Activator.CreateInstance(type, size.x, size.y);
                float scale = (float)type.GetField("Scale").GetValue(layout);
                Vector2 offset = (Vector2)type.GetField("Offset").GetValue(layout);
                Rect[] boxes = panels.Select(name => (Rect)type.GetField(name).GetValue(layout)).ToArray();
                for (int i = 0; i < boxes.Length; i++)
                {
                    Rect rect = boxes[i];
                    Vector2 min = rect.min * scale + offset;
                    Vector2 max = rect.max * scale + offset;
                    Require(min.x >= -1 && min.y >= -1 && max.x <= size.x + 1 && max.y <= size.y + 1,
                        $"HUD panel {panels[i]} is outside the {size.x}×{size.y} frame.");
                    for (int j = 0; j < i; j++)
                        Require(!rect.Overlaps(boxes[j]), $"HUD panels {panels[i]} and {panels[j]} overlap at {size.x}×{size.y}.");
                }
            }
        }

        private static void VerifyEvent(int round, string kind, int amount)
        {
            var events = battle.Events.Where(entry => entry.Round == round && entry.Kind == kind).ToArray();
            Require(events.Length == 1 && events[0].Amount == amount, $"Expected one {kind} event with value {amount} in round {round}.");
        }

        private static void BeginEnemyTurn()
        {
            InvokeArena("BeginEnemyTurn");
            phase++;
        }

        private static object ReadField(string name) => typeof(MonsterTestArena).GetField(name, InstancePrivate).GetValue(arena);
        private static void InvokeArena(string name) => typeof(MonsterTestArena).GetMethod(name, InstancePrivate).Invoke(arena, null);

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }

        private static void Finish(int result)
        {
            EditorApplication.update -= VerifyFrame;
            Application.logMessageReceived -= OnLog;
            SessionState.SetInt(ResultKey, result);
            EditorApplication.isPlaying = false;
        }
    }
}

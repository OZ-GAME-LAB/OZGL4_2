using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using OZGL4.Monsters;
using UnitType = global::OZGL4.Monsters.MonsterType;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace OZGL4.MonsterTest.Editor
{
    internal static class EliteSceneVerification
    {
        private const string ScenePath = "Assets/00.Scenes/Test/CHA/MonsterTestScene/EliteQuarterViewTest.unity";
        private const string PrefabFolder = "Assets/02.Prefabs/MonsterTest/Legacy/";
        private const string RunningKey = "OZGL4.EliteSceneVerification.Running";
        private const string ResultKey = "OZGL4.EliteSceneVerification.Result";
        private const BindingFlags ArenaFields = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly FieldInfo ActionField = typeof(EliteArena).GetField("step", ArenaFields);
        private static readonly FieldInfo ProgressField = typeof(EliteArena).GetField("progress", ArenaFields);
        private static readonly MethodInfo AdvanceMotion = typeof(EliteArena).GetMethod("AdvanceMotion", ArenaFields);
        private static readonly HashSet<EliteAction> Captured = new();

        private static EliteArena arena;
        private static IEnumerator<Action<EliteBattle>> combatChecks;
        private static double deadline;
        private static float previousTimeScale;
        private static int startupTicks;
        private static int expectedRound;
        private static bool loadedBatchScene;
        private static string errorDuringPlay;

        [InitializeOnLoadMethod]
        private static void Register() => EditorApplication.playModeStateChanged += OnPlayModeChanged;

        [MenuItem("Tools/Monster/Verify Elite Quarter View Test Scene")]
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
                Debug.LogWarning($"Open {ScenePath} before running elite scene verification.");
                return;
            }

            VerifyLinks(SceneManager.GetActiveScene());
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
                combatChecks = null;
                errorDuringPlay = null;
                loadedBatchScene = false;
                startupTicks = 0;
                Captured.Clear();
                previousTimeScale = Time.timeScale;
                Time.timeScale = 4f;
                deadline = EditorApplication.timeSinceStartup + 45d;
                Application.logMessageReceived += OnLog;
                EditorApplication.update += VerifyFrame;
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                Cleanup();
                SessionState.EraseString(MonsterDbArena.LegacyRequest);
                SessionState.EraseBool(RunningKey);
                if (Application.isBatchMode)
                    EditorApplication.Exit(SessionState.GetInt(ResultKey, 1));
            }
        }

        private static void VerifyFrame()
        {
            try
            {
                Require(errorDuringPlay == null, errorDuringPlay);
                Require(EditorApplication.timeSinceStartup < deadline, "Elite scene verification timed out.");
                if (combatChecks == null)
                {
                    if (++startupTicks < 15)
                        return;
                    var activeScene = SceneManager.GetActiveScene();
                    if (Application.isBatchMode && !loadedBatchScene && activeScene.path != ScenePath)
                    {
                        loadedBatchScene = true;
                        EditorSceneManager.LoadSceneInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
                        return;
                    }

                    arena = VerifyLinks(activeScene);
                    Require(arena.Battle != null && arena.Battle.PlayerHp == 100 &&
                        arena.Battle.PlayerMana == 3 && arena.Battle.PlayerGold == 20, "Incorrect starting player stats.");
                    VerifyPrefab(UnitType.Physical, 52, 12);
                    VerifyPrefab(UnitType.Magic, 44, 10);
                    VerifyPrefab(UnitType.Support, 48, 6);
                    combatChecks = Exercise().GetEnumerator();
                }
                else
                {
                    if (arena.Battle.IsBusy)
                    {
                        TryCaptureSpecial();
                        // A headless editor can tick EditorApplication without a Game view update.
                        if (Application.isBatchMode)
                            AdvanceMotion.Invoke(arena, new object[] { 1f / 60f });
                        return;
                    }
                    Require(arena.Battle.Round == expectedRound, "A command failed to advance the turn exactly once.");
                    combatChecks.Current(arena.Battle);
                }

                if (!combatChecks.MoveNext())
                {
                    Debug.Log("[EliteSceneVerification] PASS: scene links, three independent prefabs, signature moves and counters.");
                    Finish(0);
                }
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                Finish(1);
            }
        }

        private static IEnumerable<Action<EliteBattle>> Exercise()
        {
            arena.ResetEncounter(UnitType.Physical, false);
            BeginTurn(EliteMove.Wait);
            yield return battle => Require(battle.PlayerGold == 15 && battle.PlayerHp == 90,
                "Golden Hook did not steal 5 gold and preserve the expected HP.");

            arena.ResetEncounter(UnitType.Physical, false);
            BeginTurn(EliteMove.Guard);
            yield return battle => Require(battle.PlayerGold == 20 && battle.PlayerHp == 95,
                "Guard did not block Golden Hook and halve the attack.");

            arena.ResetEncounter(UnitType.Magic, false);
            BeginTurn(EliteMove.Wait);
            yield return battle => Require(battle.IsVulnerable && battle.PlayerHp == 73,
                "Vulnerability did not increase the first round's damage by 50%.");
            BeginTurn(EliteMove.Wait);
            yield return battle => Require(!battle.IsVulnerable && battle.PlayerHp == 58,
                "Vulnerability did not affect the next round and then expire.");

            arena.ResetEncounter(UnitType.Magic, false);
            BeginTurn(EliteMove.PhysicalAttack);
            yield return battle => Require(!battle.IsVulnerable && battle.PlayerHp == 82,
                "The physical counter did not interrupt the vulnerability cast.");

            arena.ResetEncounter(UnitType.Support, false);
            BeginTurn(EliteMove.Wait);
            yield return battle => Require(battle.PlayerHp == 86 && battle.Enemies[0].IsBuffed &&
                !battle.Enemies[1].IsBuffed && !battle.Enemies[2].IsBuffed,
                "Resonance did not boost attacks by 4 once for each other ally.");
            BeginTurn(EliteMove.Wait);
            yield return battle => Require(battle.PlayerHp == 64 && !battle.Enemies[0].IsBuffed,
                "The physical ally's boost did not apply once on its next attack.");

            arena.ResetEncounter(UnitType.Support, false);
            BeginTurn(EliteMove.MagicAttack);
            yield return battle => Require(battle.PlayerHp == 90 && battle.PlayerMana == 2 &&
                battle.Enemies.All(enemy => !enemy.IsBuffed),
                "The magic counter did not interrupt Resonance or consume exactly one mana.");

            var roots = arena.Battle.Enemies.Select(e => e.Unit.transform).ToArray();
            var homes = roots.Select(t => t.position).ToArray();
            var scales = roots.Select(t => t.localScale).ToArray();
            try
            {
                foreach (float factor in new[] { .7f, 1f, 1.4f })
                {
                    arena.ResetEncounter(UnitType.Physical, false);
                    for (int i = 0; i < roots.Length; i++)
                        roots[i].localScale = Vector3.Scale(scales[i], new Vector3(factor, factor, 1f));
                    Physics.SyncTransforms();
                    BeginTurn(EliteMove.Wait);
                    yield return battle =>
                    {
                        Require(battle.PlayerGold == 15 && battle.PlayerHp == 90, "Scaled turn impact");
                        for (int i = 0; i < roots.Length; i++)
                        {
                            var expected = Vector3.Scale(scales[i], new Vector3(factor, factor, 1f));
                            Require(roots[i].localScale == expected && roots[i].position == homes[i],
                                $"Motion changed position or scale of {roots[i].name} at {factor}");
                        }
                        Debug.Log($"[EliteMotion] PASS scale {factor}, position, gold and HP");
                    };
                }
            }
            finally
            {
                for (int i = 0; i < roots.Length; i++)
                    if (roots[i]) roots[i].localScale = scales[i];
            }
        }

        private static void BeginTurn(EliteMove move)
        {
            expectedRound = arena.Battle.Round + 1;
            arena.Command(move);
            Require(arena.Battle.IsBusy, $"The arena rejected {move}.");
        }

        private static EliteArena VerifyLinks(Scene scene)
        {
            Require(scene.path == ScenePath, $"Expected {ScenePath}, got {scene.path}.");
            var roots = scene.GetRootGameObjects();
            foreach (var root in roots)
                VerifyNoMissingScripts(root);

            var driver = roots.Select(root => root.GetComponent<EliteArena>()).SingleOrDefault(item => item != null);
            Require(driver != null && driver.isActiveAndEnabled, "Missing elite arena driver.");
            var serialized = new SerializedObject(driver);
            var view = serialized.FindProperty("view").objectReferenceValue as Camera;
            Require(view != null && view.orthographic, "Missing orthographic camera reference.");
            Require(serialized.FindProperty("player").objectReferenceValue is Transform, "Missing player transform.");
            var units = serialized.FindProperty("units");
            Require(units.arraySize == 3, "The elite scene must reference three monsters.");
            for (int i = 0; i < units.arraySize; i++)
            {
                var unit = units.GetArrayElementAtIndex(i).objectReferenceValue as MonsterUnit;
                var type = (UnitType)i;
                Require(unit != null && unit.IsElite && unit.Type == type, $"Incorrect MonsterUnit at index {i}.");
                // The saved prefab link is an authoring property. Play mode can unpack scene instances.
                if (!Application.isPlaying)
                    Require(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(unit.gameObject) == PrefabPath(type),
                        $"Incorrect prefab at index {i}.");
                else
                    Require(driver.Battle.Enemies[i].Unit == unit && unit.CurrentHp == unit.MaxHp,
                        $"Play mode did not bind the saved unit at index {i}.");
            }
            return driver;
        }

        private static string PrefabPath(UnitType type) => $"{PrefabFolder}Elite{type}Monster.prefab";

        private static void VerifyPrefab(UnitType type, int hp, int damage)
        {
            string path = PrefabPath(type);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Require(asset != null && PrefabUtility.GetPrefabAssetType(asset) == PrefabAssetType.Regular,
                $"Expected an independent prefab at {path}.");
            VerifyNoMissingScripts(asset);
            Require(!AssetDatabase.GetDependencies(path).Any(dependency =>
                dependency.StartsWith("Assets/01.Scripts/MonsterCombat/Tests/", StringComparison.Ordinal)),
                $"Unexpected test driver dependency in {path}.");

            var clone = UnityEngine.Object.Instantiate(asset);
            try
            {
                var unit = clone.GetComponent<MonsterUnit>();
                Require(unit != null && unit.IsElite && unit.Type == type && unit.CurrentHp == hp &&
                    unit.MaxHp == hp && unit.AttackDamage == damage, $"Incorrect elite stats in {path}.");
                var renderer = clone.GetComponentInChildren<MeshRenderer>();
                Require(renderer != null && renderer.sharedMaterial != null && clone.GetComponentInChildren<BoxCollider>() != null,
                    $"Missing visual, material or collider in {path}.");
                Require(unit.TakeDamage(1) == 1 && unit.CurrentHp == hp - 1 && !unit.IsDead &&
                    unit.TakeDamage(hp) == hp - 1 && unit.IsDead && unit.TakeDamage(1) == 0,
                    $"Incorrect HP and defeat behavior in {path}.");
            }
            finally
            {
                UnityEngine.Object.Destroy(clone);
            }
        }

        private static void VerifyNoMissingScripts(GameObject root)
        {
            foreach (var node in root.GetComponentsInChildren<Transform>(true))
                Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject) == 0,
                    $"Missing script on {node.name}.");
        }

        private static void TryCaptureSpecial()
        {
            if (!Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null ||
                ActionField?.GetValue(arena) is not EliteStep step ||
                step.Action is not (EliteAction.Steal or EliteAction.Curse or EliteAction.Buff) ||
                ProgressField?.GetValue(arena) is not float progress || progress < .35f || !Captured.Add(step.Action))
                return;

            try
            {
                string path = Path.Combine(Directory.GetParent(Application.dataPath).FullName, $"elite-{step.Action}.png");
                ScreenCapture.CaptureScreenshot(path);
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Could not capture {step.Action}: {error.Message}");
            }
        }

        private static void OnLog(string message, string stackTrace, LogType type)
        {
            // Unity 6 may start its editor-only search index during batch-mode domain reload.
            // Leave that diagnostic in the Editor log, separate from game failures.
            if (Application.isBatchMode && type == LogType.Exception &&
                stackTrace.Contains("UnityEditor.Search.SearchInit.IndexationOnStartup") &&
                stackTrace.Contains("UnityEditor.Search.SearchDatabase"))
                return;
            if (type is LogType.Error or LogType.Exception or LogType.Assert)
                errorDuringPlay ??= message;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }

        private static void Cleanup()
        {
            EditorApplication.update -= VerifyFrame;
            Application.logMessageReceived -= OnLog;
            combatChecks?.Dispose();
            combatChecks = null;
        }

        private static void Finish(int result)
        {
            Cleanup();
            Time.timeScale = previousTimeScale;
            SessionState.SetInt(ResultKey, result);
            EditorApplication.ExitPlaymode();
        }
    }
}

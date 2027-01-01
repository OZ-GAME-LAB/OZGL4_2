#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using OZGL4.BattleCore;
using OZGL4.Monsters;
using UnityEditor;
using UnityEngine;
using static OZGL4.Monsters.BossMove;
using Object = UnityEngine.Object;

namespace OZGL4.MonsterTest
{
    // The same database, bag, forecast and combat controller as the two story encounters.
    public static class BossPatternChecks
    {
        const int StoryTreantHp = 140;
        const int TreantHalf = StoryTreantHp / 2;
        const int StoryDragonHp = 250;
        const int DragonHalf = StoryDragonHp / 2;

        sealed class Fight : IDisposable
        {
            internal readonly PlayerStatus Hero;
            internal readonly MonsterUnit Unit;
            internal readonly BattleController Battle;
            internal readonly MonsterEncounter Room;
            internal readonly BagItem Sword, Shield, Hammer, Hook, Pierce, Torch;
            internal readonly int EntryMp;
            internal readonly List<EnemyTurnStep> Steps = new();
            internal int Deaths;
            readonly GameObject root;
            internal BossTurn Turn => Room.Boss;
            internal MonsterCondition Main => Room.Condition(0);
            internal int Hp(int slot) => Battle.GetEnemy(slot).Hp;
            internal int Risk => Battle.PendingDamage;
            // Both bosses take 80% physical damage. The scythe's base power comes from the item table.
            internal int ScytheDamage => Hook.Record.value * 80 / 100;
            internal readonly BagInventory Bag = new();

            internal Fight(DataManager data, ItemDatabase items, BossMove move, int seed, int leave,
                bool natural = false, bool classic = false, bool lone = false)
            {
                bool dragon = move is >= Nest and <= Eclipse;
                int id = dragon ? 24001 : 23001;
                Check(MonsterGroupFixture.Catalog.TryGetPrefab(id, out var prefab) &&
                    data.TryGetMonsterRecord(id, out _), "catalog");
                data.TryGetMonsterRecord(id, out var entry);
                var row = Dungeon.RunMode.ForEncounter(entry);
                int expectedHp = dragon ? StoryDragonHp : StoryTreantHp;
                Check(row.hp == expectedHp && row.attack == (dragon ? 14 : 12), "story boss stats");
                var repeated = Dungeon.RunMode.ForEncounter(row);
                Check(repeated.hp == row.hp && repeated.attack == row.attack, "story stats must not stack");
                root = new GameObject("Phase two test") { hideFlags = HideFlags.HideAndDontSave };
                root.transform.SetParent(data.transform);
                root.SetActive(false);
                Hero = root.AddComponent<PlayerStatus>();
                Hero.ResetStatus();
                Unit = Object.Instantiate(prefab, root.transform, false).GetComponent<MonsterUnit>();
                Check(Unit.TryInitialize(row.hp, row.attack), "HP");
                var spawned = new MonsterSpawner.SpawnedMonster(Unit.gameObject, Unit, id, null);
                UnityEngine.Random.InitState(seed);
                Check(EncounterEnemySide.TryCreate(new[] { spawned }, data, Hero, new RunGold(), out var side, out var error), error);
                Room = side.ItemTarget;
                Room.CompareClassic = classic;
                var setup = new BattleSetup(dragon ? 15 : 7, row.grade,
                    new[] { new EnemySpec(0, id, row.displayName, row.hp, row.attack) }, 5, 5);
                Battle = new BattleController(setup, new PlayerStatusBattleAdapter(Hero), side);
                Battle.EnemyDied += _ => Deaths++;
                Battle.EnemyActed += Steps.Add;
                Bag.ResetGrid(14, 6);
                BagItem Add(int key, int x)
                {
                    Check(Bag.TryAddAt(items.Find(key), new Vector2Int(x, 0), out var placed), "bag " + key);
                    return placed;
                }
                Sword = Add(11001, 0);
                if (!lone)
                {
                    Shield = Add(12001, 2);
                    Hammer = Add(11004, 4);
                    Hook = Add(11009, 7);
                    Pierce = Add(11003, 10);
                    Torch = Add(11005, 12);
                }
                Battle.Equip(Bag, Hero, Room);
                Battle.Start();
                Check(Unit.MaxHp == expectedHp && Battle.EnemyMaxHp == expectedHp && Hp(0) == expectedHp,
                    "spawn and battle stats");
                Check(Turn == null && Room.UnitCount == 1, "opening");
                if (natural) return;
                int at = move == Fog ? 3 : move == Slam ? 4 : 2;
                for (int n = 2; n < at; n++) { Hero.AddBlock(100); Battle.EndTurn(); }
                string before = Battle.GetIntent(0);
                int hp = leave < 0 ? row.hp / 2 : leave;
                Unit.TakeDamage(row.hp - hp);
                Battle.ItemDamage(0, 0);
                Check(Turn == null && Battle.GetIntent(0) == before, "intent changed mid-turn");
                Room.Rehearse(move);
                Hero.AddBlock(100);
                Battle.EndTurn();
                EntryMp = Hero.CurrentMp;
                Hero.ResetStatus();
                Steps.Clear();
                if (hp > row.hp / 2) Check(Turn == null, "early phase");
                else Check(Turn?.Move == move && Turn.Round == Battle.Turn, $"move {move}");
            }

            internal void Use(BagItem gear, int slot = 0)
            {
                int hp = Hp(slot);
                int count = Room.ItemUses;
                int round = Battle.Turn;
                var key = Battle.GetIntent(0);
                string random = JsonUtility.ToJson(UnityEngine.Random.state);
                var forecast = Battle.Pack.Forecast(gear, slot);
                Check(forecast.Plan.Valid, forecast.Plan.error);
                var first = forecast.Outcomes.Single();
                var next = Battle.Pack.Forecast(gear, slot).Outcomes.Single();
                Check(first.Hp == next.Hp && first.Block == next.Block && first.Mp == next.Mp &&
                    first.BossIncoming == next.BossIncoming && key == Battle.GetIntent(0) && Hp(slot) == hp &&
                    count == Room.ItemUses && JsonUtility.ToJson(UnityEngine.Random.state) == random, "forecast changed state");
                // The tenth item can kill the player in the reply. In that case the battle is over
                // and Turn never advances. Inspect the committed item before the enemy starts acting.
                bool captured = false;
                void AtCommit(BagItem used, IReadOnlyList<BagItem> _, ItemLinks.ProjectilePath path)
                {
                    if (used != gear) return;
                    captured = true;
                    Check(first.Hp == Hero.CurrentHp && first.Mp == Hero.CurrentMp &&
                        first.Block == Hero.CurrentBlock, "last item");
                    if (first.BossIncoming.HasValue) Check(first.BossIncoming == Room.IncomingDamage, "last threat");
                    for (int i = 0; i < first.Targets.Count; i++)
                        Check(first.Targets[i].Hp == Hp(i), "last target " + i);
                }
                if (first.ForcedEnd) Battle.Pack.Triggered += AtCommit;
                try { Check(Battle.Pack.TryUse(gear, slot, out var error), error); }
                finally { if (first.ForcedEnd) Battle.Pack.Triggered -= AtCommit; }
                if (first.ForcedEnd)
                {
                    Check(captured && (Battle.Finished || Battle.Turn == round + 1), "forced end once");
                    if (first.BossIncoming is int incoming && first.Targets.All(t => t.Condition.Burn == 0))
                        Check(Hero.CurrentHp == Math.Max(0, first.Hp - Math.Max(0, incoming - first.Block)),
                            "forced turn damage");
                    return;
                }
                Check(Battle.Turn == round, "unexpected forced turn");
                Check(first.Hp == Hero.CurrentHp && first.Mp == Hero.CurrentMp && first.Block == Hero.CurrentBlock, "player forecast");
                for (int i = 0; i < first.Targets.Count; i++)
                {
                    if (Battle.Finished && i > 0) continue;
                    var projected = first.Targets[i];
                    Check(projected.Hp == Hp(i) && projected.Condition.Stagger == Room.Condition(i).Stagger, $"target forecast {i}");
                }
                if (first.BossIncoming.HasValue) Check(first.BossIncoming == Room.IncomingDamage, $"threat {first.BossIncoming}/{Room.IncomingDamage}");
            }

            // Reproduce a finishing sweep after both altars have taken separate hits.
            internal void Weaken(int slot, int leave)
            {
                Check(leave > 0 && leave <= Hp(slot), "weaken " + slot);
                Battle.ItemDamage(slot, Room.ExtraHit(slot, Hp(slot) - leave));
            }

            internal void ChipAltars()
            {
                for (int slot = 1; slot <= 2; slot++)
                    Battle.ItemDamage(slot, Room.ExtraHit(slot, Hp(slot) - 4));
            }

            internal void End()
            {
                int hp = Hero.CurrentHp, risk = Risk;
                bool predictable = !Room.IntentHidden && Enumerable.Range(0, Room.UnitCount).All(i => Room.Condition(i).Burn == 0);
                Steps.Clear();
                Battle.EndTurn();
                if (predictable) Check(hp - Hero.CurrentHp == risk, $"damage {hp - Hero.CurrentHp}/{risk}");
            }

            public void Dispose()
            {
                Battle.Dispose();
                if (root) Object.DestroyImmediate(root);
            }
        }

        static void Check(bool pass, string message)
        {
            if (!pass) throw new InvalidOperationException("Phase two: " + message);
        }

        [MenuItem("Tools/Monster/Verify Phase Two")]
        public static void Run() => Debug.Log(Verify());

        public static string Verify()
        {
            if (Application.isPlaying || Dungeon.RunMode.Endless) throw new InvalidOperationException("Edit mode only");
            var random = UnityEngine.Random.state;
            var root = new GameObject("Boss checks") { hideFlags = HideFlags.HideAndDontSave };
            root.SetActive(false);
            try
            {
                var data = Object.Instantiate(AssetDatabase.LoadAssetAtPath<DataManager>("Assets/02.Prefabs/Manager/DataManager.prefab"),
                    root.transform, false);
                typeof(DataManager).GetMethod("BuildMonsterCache", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(data, null);
                var items = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/03.Data/ItemDatabase.asset");
                var cases = new List<string>();
                var errors = new List<string>();
                // Seed 42 opens with a strike. Seed 41 leaves a guard on the next turn.
                void Case(BossMove move, Action<Fight> act, int leave = -1, int seed = 42, bool lone = false)
                {
                    cases.Add(move.ToString());
                    try
                    {
                        using var f = new Fight(data, items, move, seed, leave, lone: lone);
                        act(f);
                    }
                    catch (Exception e) { errors.Add($"{move} #{cases.Count}: {e}"); }
                }

                Case(Roots, f => Check(f.Turn == null, "above half"), TreantHalf + 1);
                Case(Dive, f => Check(f.Turn == null, "above half"), DragonHalf + 1);
                Case(Roots, f => { f.Use(f.Sword); f.Use(f.Sword); Check(!f.Turn.Cut && f.Risk == 16, "repeat"); f.End(); });
                Case(Roots, f => { f.Use(f.Shield); f.Use(f.Sword); Check(f.Turn.Cut && f.Risk == 3, "release"); f.End(); }, TreantHalf - 1);
                Case(Roots, f => { f.Main.AddStagger(10); f.End(); Check(f.Steps.Count == 0, "stun"); });
                Case(Pitch, f => { f.Use(f.Shield); int hp = f.Hp(0); f.End(); Check(f.Hp(0) == hp - 12 && f.Steps.Count == 2, "return"); });
                Case(Pitch, f => { f.Use(f.Shield); f.End(); Check(f.Battle.Phase == BattlePhase.Won && f.Steps.Count == 1, "return kill"); }, 12);
                Case(Slam, f => { f.End(); Check(f.Turn.Move == Quake, "quake"); f.Main.AddStagger(10); f.End(); Check(f.Steps.Count == 0, "stun quake"); });
                Case(Slam, f => { f.Main.AddStagger(3); f.End(); Check(f.Turn.Move != Quake, "cancel quake"); });
                Case(Slam, f => { f.Main.AddStagger(10); f.End(); Check(f.Steps.Count == 0 && f.Turn.Move != Quake, "cancel slam"); });
                Case(Fog, f =>
                {
                    Check(f.Room.IntentHidden && f.Risk == 0 && f.Room.Preview(0) == null, "hidden");
                    f.Use(f.Shield); Check(!f.Room.IntentHidden && f.Room.Preview(0) != null, "reveal");
                    f.Use(f.Sword); f.Use(f.Sword); Check(f.Main.Stagger == 4, "one reward"); f.End();
                });
                Case(Bark, f =>
                {
                    f.Use(f.Pierce); Check(f.Hp(0) == TreantHalf - 4 && f.Turn.Direct == 1, "pierce");
                    f.Use(f.Sword); Check(f.Turn.Direct == 2 && f.Main.Stagger == 5, "crack");
                    f.End();
                });
                Case(Drain, f => { f.Use(f.Shield); f.End(); Check(f.Hp(0) == TreantHalf + 5 && f.Turn != null, "drain heal"); });
                // Exact block thresholds must not depend on the number of wooden shield uses.
                Case(Drain, f => { f.Hero.AddBlock(9); f.End(); Check(f.Hp(0) == TreantHalf + 1, "drain one remaining"); });
                Case(Drain, f => { f.Hero.AddBlock(10); f.End(); Check(f.Hp(0) == TreantHalf - 6, "drain reversal"); });
                Case(Grove, f =>
                {
                    Check(f.Room.UnitCount == 4 && f.Battle.CanTarget(3), "four targets");
                    Check(f.Hp(1) == 18 && f.Hp(2) == 18 && f.Hp(3) == 18 && f.Risk == 9, "three saplings");
                    f.Weaken(1, 4); f.Weaken(2, 4); f.Weaken(3, 4);
                    f.Use(f.Hook);
                    Check(f.Hp(0) == TreantHalf - f.ScytheDamage && f.Hp(1) == 0 && f.Hp(2) == 0 && f.Hp(3) == 4 && f.Deaths == 0, "scythe");
                    f.End();
                    Check(f.Turn.Shield == 4, "ward");
                    f.Use(f.Sword); Check(f.Hp(0) == TreantHalf - f.ScytheDamage && f.Turn.Shield == 0, "absorb");
                    f.Use(f.Sword, 3); Check(f.Hp(3) == 0 && f.Deaths == 0, "middle");
                });
                Case(Grove, f =>
                {
                    f.Weaken(3, 5); f.Use(f.Sword, 3); f.End();
                    Check(f.Hp(0) == TreantHalf + 4 && f.Turn.Shield == 0 && f.Hero.CurrentHp == 95, "two saplings");
                });
                Case(Grove, f =>
                {
                    int mp = f.Hero.CurrentMp;
                    Check(f.Turn.BoundItem == f.Shield && !f.Battle.Pack.Preview(f.Shield, 0).Valid &&
                        !f.Battle.Pack.TryUse(f.Shield, 0, out _) && f.Hero.CurrentMp == mp, "vine blocks preview and use");
                    f.End();
                    Check(f.Hero.CurrentHp == 91 && f.Steps.Where(step => step.Slot > 0).Select(step => step.PlayerDamage)
                        .SequenceEqual(new[] { 2, 3, 4 }), "own turns and damage");
                    Check(f.Turn.BoundItem == f.Shield && f.Turn.Shield == 4 && f.Hp(0) == TreantHalf + 4, "bind and secondary actions");
                    f.Weaken(2, 5); f.Use(f.Sword, 2);
                    Check(f.Turn.BoundItem == null && f.Battle.Pack.Preview(f.Shield, 0).Valid, "vine released immediately");
                    f.Use(f.Shield);
                });
                Case(Grove, f =>
                {
                    Check(f.Turn.BoundItem == null && f.Battle.Pack.Preview(f.Sword, 2).Valid, "weapon never sealed");
                    f.Use(f.Sword, 2);
                    Check(f.Hp(2) == 13, "only weapon works");
                }, lone: true);
                Case(Grove, f =>
                {
                    Check(f.Room.Guarded(0), "inherited guard");
                    f.Weaken(1, 4); f.Weaken(2, 4); f.Weaken(3, 4);
                    f.Use(f.Hook);
                    Check(f.Hp(0) == TreantHalf - f.ScytheDamage / 2 && f.Hp(1) == 0 && f.Hp(2) == 0 && f.Hp(3) == 4, "guard only on boss");
                }, seed: 41);
                Case(Grove, f => { f.Use(f.Sword); Check(f.Battle.Phase == BattlePhase.Won && f.Deaths == 1, "boss first"); }, 4);
                Case(Sap, f => { Check(f.Hp(1) == 30 && f.Hp(2) == 20, "totem HP");
                    f.Weaken(1, 4); f.Weaken(2, 4); f.Hero.TakeDamage(20); f.Use(f.Hook); Check(f.Hero.CurrentHp == 88 && f.Hp(0) == TreantHalf - f.ScytheDamage - 6, "both totems"); f.End(); });
                Case(Sap, f =>
                {
                    f.Weaken(2, 5); f.Weaken(1, 5); f.Hero.TakeDamage(20); f.Use(f.Sword, 2); f.End();
                    Check(f.Turn.Bloom && f.Hp(0) == TreantHalf - 2, "bloom");
                    f.Use(f.Sword, 1); Check(f.Hero.CurrentHp == 92 && f.Main.Stagger == 3, "flower");
                });
                Case(Sap, f => { f.End(); f.End(); Check(f.Hp(1) == 0 && f.Hp(2) == 0 && f.Hp(0) == TreantHalf + 12, "wilt"); });
                for (int mask = 0; mask < 4; mask++)
                    Case(Nest, f =>
                    {
                        var egg = f.Battle.GetEnemy(1);
                        Check(f.Hp(1) == 15 && f.Hp(2) == 15 && f.EntryMp == 1 && f.Turn.ManaDrained == 2, "egg health and cost");
                    f.Turn.HatchCost(f.Hero);
                    Check(f.Hero.CurrentMp == 3, "do not charge twice");
                    f.Weaken(1, 5); f.Weaken(2, 5);
                        if ((mask & 1) != 0) f.Use(f.Sword, 1);
                        if ((mask & 2) != 0) f.Use(f.Sword, 2);
                        f.End();
                        Check(f.Hero.CurrentHp == 100 && f.Deaths == 0, "hatch turn");
                        for (int i = 1; i <= 2; i++)
                            Check(f.Hp(i) == ((mask & i) != 0 ? 0 : i == 1 ? 12 : 14), "hatch " + mask);
                        if (mask == 0)
                        {
                            Check(f.Battle.GetEnemy(1) != egg && f.Battle.GetEnemy(1).MaxHp == 12 && f.Battle.GetEnemy(2).MaxHp == 14, "generation");
                            f.Room.Rehearse(Wing);
                            f.End();
                            Check(f.Turn.Shield == 8 && f.Turn.Covered == 1, "wing and pet");
                            f.Main.AddStagger(3); f.End();
                            Check(f.Steps.All(s => s.Slot != 1), "pet stun");
                        }
                    });
                Case(Nest, f =>
                {
                    f.Use(f.Hook);
                    Check(f.Hp(1) == 11 && f.Hp(2) == 11, "splash alone leaves both eggs");
                    f.End();
                    Check(f.Hp(1) == 12 && f.Hp(2) == 14, "newborn health");
                });
                Case(Nest, f =>
                {
                    f.Weaken(1, 5);
                    f.Use(f.Pierce, 1);
                    f.Use(f.Torch, 1);
                    Check(f.Room.Condition(1).Burn > 0, "burn");
                    f.End(); Check(f.Hp(1) == 0 && f.Hp(2) == 14, "burn before hatch");
                });
                Case(Nest, f =>
                {
                    f.End();
                    Check(f.Room.PreviewDamage(1) == 8 && f.Room.PreviewDamage(2) == 0, "hatchling threat");
                    f.Use(f.Hammer, 1);
                    Check(f.Hp(1) == 4 && f.Risk >= 8, "one medium attack is not enough");
                    f.Use(f.Sword, 1);
                    Check(f.Hp(1) == 0 && f.Hp(2) == 14, "focus ember");
                    f.End();
                    Check(f.Turn.Shield == 8, "ash grants a shield");
                });
                Case(Nest, f =>
                {
                    f.End();
                    f.Use(f.Sword, 2); f.Use(f.Sword, 2); f.Use(f.Sword, 2);
                    Check(f.Hp(1) == 12 && f.Hp(2) == 0 && f.Risk >= 8, "focus ash");
                    f.End(); Check(f.Turn.Shield == 0, "ash no longer grants a shield");
                });
                Case(Altar, f =>
                {
                    Check(f.Hp(1) == 10 && f.Hp(2) == 8 && f.Risk == 34, "enhanced breath");
                    f.End(); Check(f.Room.Guarded(0) && f.Turn.Move == Heat, "scale guard");
                    Check(f.Steps.Select(step => step.PlayerDamage).SequenceEqual(new[] { 10, 10, 14 }), "one triple breath");
                });
                Case(Altar, f =>
                {
                    f.Use(f.Hook);
                    Check(f.Hp(0) == DragonHalf - f.ScytheDamage && f.Hp(1) == 6 && f.Hp(2) == 4 && f.Risk == 34 &&
                        f.Hero.CurrentBlock == 0, "splash cannot trigger either altar");
                    f.End();
                });
                Case(Altar, f =>
                {
                    f.Use(f.Sword, 1);
                    Check(f.Hp(1) == 5 && f.Risk == 34 && f.Hp(0) == DragonHalf, "damaged flame stays active");
                    f.Use(f.Sword, 1);
                    Check(f.Hp(0) == DragonHalf - 10 && f.Risk == 20 && f.Turn.Alive(2), "flame only");
                    f.End(); Check(f.Room.Guarded(0) && f.Steps.Count == 1, "scale still active, single attack");
                });
                Case(Altar, f =>
                {
                    f.Use(f.Hammer, 2);
                    Check(f.Hp(0) == DragonHalf && f.Risk == 20 && f.Hero.CurrentBlock == 14, "scale only");
                    f.End(); Check(!f.Room.Guarded(0) && f.Turn.Move == Heat, "prevent scale guard");
                });
                Case(Altar, f =>
                {
                    f.Hero.IncreaseMaxMp(1); f.Hero.RefillMp();
                    f.Use(f.Sword, 1); f.Use(f.Sword, 1); f.Use(f.Hammer, 2);
                    Check(f.Hp(0) == DragonHalf - 10 && f.Risk == 6 && f.Hero.CurrentBlock == 14, "both altars");
                    f.End();
                });
                Case(Altar, f =>
                {
                    f.ChipAltars();
                    f.Use(f.Hook);
                    Check(f.Hp(0) == DragonHalf - f.ScytheDamage - 10 && f.Risk == 6 && f.Hero.CurrentBlock == 14, "pair"); f.End();
                });
                Case(Altar, f => { f.Main.AddStagger(10); f.End(); Check(f.Turn.Move != Heat && f.Hp(1) == 0 && f.Hp(2) == 0, "no breath"); });
                Case(Altar, f => { f.Use(f.Sword, 1); f.Use(f.Sword, 1); Check(f.Battle.Phase == BattlePhase.Won && f.Deaths == 1, "backfire"); }, 10);
                Case(Dive, f => { f.Hero.AddBlock(9); f.End(); Check(f.Steps.Count == 2 && f.Hero.CurrentHp == 89, "tail after partial block"); });
                Case(Dive, f => { f.Hero.AddBlock(10); f.End(); Check(f.Steps.Count == 1 && f.Hero.CurrentHp == 100, "dodge"); });
                Case(Dive, f => { f.Use(f.Shield); f.End(); Check(f.Steps.Count == 2 && f.Hero.CurrentHp == 85, "tail"); }, DragonHalf - 1);
                Case(Wing, f => { f.Use(f.Hammer); Check(f.Risk == 6 && !f.Room.Guarded(0), "open wing"); f.End(); });
                Case(Mirror, f =>
                {
                    f.Use(f.Sword); Check(f.Hero.CurrentHp == 98, "one bounce");
                    int normal = f.Battle.Pack.Predict(f.Pierce, 0).damage;
                    f.Use(f.Pierce); f.Use(f.Pierce);
                    Check(normal == 8 && f.Hp(0) == DragonHalf - 16 && f.Hero.CurrentHp == 98, "second only");
                    f.End();
                });
                Case(Heat, f =>
                {
                    for (int i = 0; i < 9; i++) f.Room.NotifyItemUsed();
                    int turn = f.Battle.Turn;
                    f.Use(f.Sword);
                    Check(f.Battle.Turn == turn + 1 && f.Hp(0) == DragonHalf - 14 && f.Room.ItemUses == 0, "tenth gear");
                });
                Case(Rain, f =>
                {
                    f.Hero.TakeDamage(96);
                    for (int i = 0; i < 9; i++) f.Room.NotifyItemUsed();
                    f.Use(f.Sword);
                    Check(f.Battle.Phase == BattlePhase.Lost && f.Steps.Count == 1, "tenth item into defeat");
                });
                Case(Heat, f => { f.Use(f.Shield); f.Use(f.Sword); Check(f.Hp(0) == DragonHalf - 4, "spent"); });
                Case(Rain, f =>
                {
                    f.Use(f.Sword);
                    Check(f.Risk == 18 && f.Turn.RainMask == 7 && f.Hp(2) == 5, "boss is separate");
                    f.Use(f.Sword, 2);
                    Check(f.Hp(1) == 3 && f.Hp(2) == 0 && f.Hp(3) == 3 &&
                        f.Risk == 12 && f.Turn.RainMask == 5 && f.Hero.CurrentHp == 97, "center pop");
                    f.Use(f.Sword, 1);
                    Check(f.Hp(3) == 3 && f.Turn.Rain == 1 && f.Risk == 6 && f.Hero.CurrentHp == 94, "no jump over gap");
                    f.End();
                    Check(f.Steps.Count == 1 && f.Steps[0].Ticket.RainMask == 4 && f.Deaths == 0, "right only");
                });
                Case(Rain, f =>
                {
                    f.Use(f.Sword, 1);
                    Check(f.Hp(2) == 3 && f.Hp(3) == 5, "adjacent only");
                    f.Use(f.Sword, 3);
                    Check(f.Hp(2) == 1, "double splash");
                    f.Use(f.Sword, 2);
                    Check(f.Risk == 0 && f.Hero.CurrentHp == 91 && f.Turn.Rain == 0, "all clear");
                    f.End();
                    Check(f.Steps.Count == 0 && f.Deaths == 0, "no ghost turn");
                });
                Case(Rain, f =>
                {
                    f.Weaken(2, 2); f.Weaken(3, 2);
                    f.Use(f.Sword, 1);
                    f.Battle.CollectCompanions();
                    Check(f.Turn.Rain == 0 && f.Hero.CurrentHp == 97 && f.Hp(0) == DragonHalf && f.Deaths == 0, "chain recoil once");
                });
                Case(Rain, f =>
                {
                    Check(f.Bag.TryAdd(items.Find(11011), out var bow), "bow fits");
                    f.Use(bow, 2); f.Use(f.Pierce, 1);
                    Check(f.Hero.CurrentHp == 100 && f.Turn.RainMask == 4, "bow and spell");
                    f.End();
                });
                Case(Rain, f =>
                {
                    f.Use(f.Pierce, 2);
                    Check(f.Turn.Rain == 3 && f.Hp(2) == 1 && f.Hero.CurrentHp == 100, "not a killing blow");
                    f.Use(f.Shield); f.Use(f.Sword, 2);
                    Check(f.Hero.CurrentHp == 100 && f.Hero.CurrentBlock == 2, "block absorbs recoil"); f.End();
                });
                Case(Rain, f =>
                {
                    f.Hero.TakeDamage(97);
                    f.Use(f.Sword, 2);
                    Check(f.Battle.Phase == BattlePhase.Lost && f.Steps.Count == 0, "melee death before volley");
                });
                Case(Rain, f =>
                {
                    var first = f.Battle.GetEnemy(1);
                    f.Battle.Attack(1);
                    Check(f.Hero.CurrentHp == 97 && f.Hp(2) == 3 && f.Turn.Rain == 2, "basic melee");
                    f.Room.Rehearse(Rain); f.End();
                    Check(first != f.Battle.GetEnemy(1) && f.Turn.RainMask == 7 &&
                        f.Hp(1) == 5 && f.Hp(2) == 5 && f.Hp(3) == 5, "fresh balls");
                });
                Case(Rain, f => { f.Hero.TakeDamage(97); f.End(); Check(f.Steps.Count == 1 && f.Battle.Phase == BattlePhase.Lost, "lethal"); });
                Case(Eclipse, f => { Check(f.Risk == 0, "full mana"); f.Use(f.Sword); Check(f.Risk == 10, "one mana"); f.End(); Check(f.Steps.Count == 10, "ten contacts"); });
                Case(Eclipse, f => { f.Hero.RestoreRun(100, 100, 0, 2); Check(f.Risk == 20, "max mana"); f.End(); });
                Case(Eclipse, f =>
                {
                    f.Hero.UseMp(3);
                    Check(f.Risk == 30, "full beam");
                    f.End();
                    Check(f.Steps.Count == 30 && f.Steps.All(s => s.PlayerDamage == 1 && s.Ticket.Action.value == 1)
                        && f.Steps.Select(s => s.Ticket.Part).SequenceEqual(Enumerable.Range(0, 30)), "thirty contacts");
                });
                Case(Eclipse, f =>
                {
                    var dragon = f.Room.Preview(0).Actor;
                    dragon.Buff(new MonsterActionRecord { key = MonsterActionKey.SelfBuff, value = 50, turns = 2 });
                    Check(dragon.SelfPower == 50, "dragon carries power across the phase change");
                    f.Hero.UseMp(2);
                    Check(f.Room.PreviewDamage(0) == 20 && f.Risk == 20, "mana controls empowered eclipse");
                    f.Hero.UseMp(1);
                    Check(f.Room.PreviewDamage(0) == 30 && f.Risk == 30, "empowered eclipse limit");
                    f.End();
                    Check(f.Hero.CurrentHp == 70 && f.Steps.Count == 30 &&
                        f.Steps.All(s => s.PlayerDamage == 1), "one damage per empowered contact");
                });
                Case(Eclipse, f =>
                {
                    f.Hero.UseMp(3);
                    f.Hero.TakeDamage(94);
                    f.End();
                    Check(f.Steps.Count == 6 && f.Battle.Phase == BattlePhase.Lost, "stop on lethal");
                });
                Case(Eclipse, f =>
                {
                    f.End();
                    Check(f.Hero.CurrentHp == 100 && f.Steps.All(s => s.PlayerDamage == 0), "eclipse cancelled");
                });
                Case(Eclipse, f =>
                {
                    f.Hero.UseMp(3);
                    f.Main.Apply(new BattleStatus(EffectKey.Weaken, 6, 1, StatusTarget.Enemy));
                    f.Main.DrainReduction = 25;
                    Check(f.Risk == 18, "reductions before splitting");
                    f.End();
                    Check(f.Steps.Count == 18 && f.Steps.All(s => s.PlayerDamage == 1), "weakened contacts");
                });
                Case(Eclipse, f =>
                {
                    f.Hero.UseMp(1);
                    f.Main.Apply(new BattleStatus(EffectKey.Weaken, 10, 1, StatusTarget.Enemy));
                    Check(f.Risk == 0, "no charge after weakness");
                    f.End();
                    Check(f.Steps.Count == 1 && f.Steps[0].Ticket.Action.value == 0 && f.Hero.CurrentHp == 100,
                        "cancel fully weakened beam");
                });
                // Cross the line while a previous action is canceled. The recovery turn stays in phase one.
                foreach (var move in new[] { Roots, Dive })
                {
                    Case(move, f =>
                    {
                        int hp = f.Hp(0);
                        f.Unit.TakeDamage(hp - 1);
                        f.Battle.ItemDamage(0, 0);
                        f.Use(f.Sword);
                        Check(f.Turn == null && f.Battle.Phase == BattlePhase.Won &&
                            f.Deaths == 1 && f.Room.UnitCount == 1, "no shift after lethal hit");
                    }, move == Roots ? 112 : 219);
                }
                Case(Drain, f =>
                {
                    f.Main.AddStagger(10);
                    f.Use(f.Sword);
                    f.End();
                    Check(f.Turn == null && f.Steps.Count == 0 && f.Hp(0) < TreantHalf, "recovery");
                    f.End();
                    Check(f.Turn != null, "shift after recovery");
                }, TreantHalf + 1);
                Case(Grove, f =>
                {
                    f.Weaken(1, 5); f.Use(f.Sword, 1);
                    f.End();
                    Check(f.Hp(0) == TreantHalf && f.Hero.CurrentHp == 93 && f.Turn.Shield == 4 &&
                        f.Room.UnitCount == 4 && !f.Battle.CanTarget(1), "bud first");
                    Check(f.Room.IntentHidden && f.Room.PreviewDamage(2) == 3 && f.Room.PreviewDamage(3) == 4 && f.Room.PreviewDamage(0) == 0 &&
                        f.Risk == 0, "fog hides only the boss");
                });
                Case(Grove, f =>
                {
                    f.Weaken(2, 5); f.Weaken(3, 5); f.Use(f.Sword, 2);
                    f.End();
                    Check(f.Hp(0) == TreantHalf + 4 && f.Hero.CurrentHp == 94 && f.Turn.Shield == 4 && f.Turn.Move == Fog,
                        "thorn first and over threshold");
                    f.Use(f.Sword, 3);
                    f.End();
                    Check(f.Turn.Shield == 0 && f.Deaths == 0, "expired shield");
                });
                Case(Grove, f =>
                {
                    int seed = f.Main.Stagger;
                    var random = JsonUtility.ToJson(UnityEngine.Random.state);
                    for (int i = 0; i < 8; i++)
                    {
                        var p = f.Battle.Pack.Forecast(f.Hook, 0).Outcomes.Single();
                        Check(p.Targets[1].Hp == 14 && p.Targets[2].Hp == 14 && p.Targets[3].Hp == 18, "adjacent");
                    }
                    Check(f.Main.Stagger == seed && f.Hp(1) == 18 && f.Hp(2) == 18 && f.Turn.Alive(1) && f.Turn.Alive(2)
                        && f.Deaths == 0 && JsonUtility.ToJson(UnityEngine.Random.state) == random, "cancel selection");
                });
                Case(Sap, f =>
                {
                    f.Hero.TakeDamage(3);
                    f.Weaken(1, 5); f.Use(f.Sword, 1);
                    f.Battle.CollectCompanions();
                    Check(f.Hero.CurrentHp == f.Hero.MaxHp, "heal cap");
                    f.Hero.TakeDamage(10);
                    f.Battle.CollectCompanions();
                    Check(f.Hero.CurrentHp == f.Hero.MaxHp - 10, "heal once");
                    f.End();
                    Check(f.Hero.CurrentHp == 84 && f.Hp(0) == TreantHalf && f.Hp(2) == 0, "spine wilt");
                });
                Case(Nest, f =>
                {
                    f.End();
                    f.Use(f.Hammer, 1);
                    f.Use(f.Sword, 1);
                    Check(f.Hp(1) == 0 && f.Hp(2) == 14 && f.Deaths == 0, "hatchling defeated");
                    f.Hero.RestoreMp(1);
                    f.Use(f.Sword);
                    Check(f.Battle.Finished && f.Deaths == 1 && f.Hp(2) == 0, "live hatchling dismissed");
                }, 2);
                Case(Altar, f =>
                {
                    f.ChipAltars();
                    for (int i = 0; i < 9; i++) f.Room.NotifyItemUsed();
                    int before = f.Battle.Turn;
                    f.Use(f.Hook);
                    Check(f.Battle.Phase == BattlePhase.Won && f.Battle.Turn == before && f.Deaths == 1 &&
                        f.Hero.CurrentBlock == 14 && f.Steps.Count == 0 && f.Hp(1) == 0 && f.Hp(2) == 0, "lethal tenth sweep");
                }, 15);
                Case(Nest, f =>
                {
                    for (int i = 0; i < 9; i++) f.Room.NotifyItemUsed();
                    int before = f.Battle.Turn;
                    f.Weaken(2, 5); f.Use(f.Sword, 2);
                    Check(f.Battle.Turn == before + 1 && f.Hp(1) == 12 && f.Hp(2) == 0 && f.Hero.CurrentHp == 100 &&
                        f.Room.ItemUses == 0 && f.Deaths == 0, "tenth on egg");
                });
                Case(Mirror, f =>
                {
                    f.Hero.TakeDamage(99);
                    f.Use(f.Sword);
                    Check(f.Battle.Phase == BattlePhase.Lost && f.Steps.Count == 0, "mirror loss");
                });
                Case(Eclipse, f =>
                {
                    f.Use(f.Sword);
                    f.Use(f.Shield);
                    f.Use(f.Sword);
                    Check(f.Risk == 25 && f.Hero.CurrentMp == 0, "mana before refill");
                    f.End();
                    Check(f.Steps.Count == 30 && f.Steps.Take(5).All(s => s.Ticket.FullyBlocked)
                        && f.Steps.Skip(5).All(s => s.PlayerDamage == 1), "shield breaks mid-beam");
                });
                Case(Eclipse, f =>
                {
                    f.Hero.UseMp(3);
                    f.Hero.AddBlock(30);
                    typeof(BattlePack).GetField("adventurer", BindingFlags.Instance | BindingFlags.NonPublic)
                        .SetValue(f.Battle.Pack, 6);
                    int ripostes = 0;
                    f.Battle.Pack.RiposteQueued += (_, _, _) => ripostes++;
                    Check(f.Risk == 0, "fully shielded beam");
                    f.End();
                    Check(f.Steps.Count == 30 && f.Steps.All(s => s.Ticket.FullyBlocked)
                        && ripostes == 30 && f.Hp(0) == DragonHalf - 90, "thirty guarded contacts");
                });
                Case(Eclipse, f =>
                {
                    f.Hero.UseMp(2);
                    f.Hero.AddBlock(3);
                    Check(f.Risk == 17, "one mana and three block");
                    f.End();
                    Check(f.Steps.Count == 20 && f.Steps.Sum(s => s.PlayerDamage) == 17, "short beam");
                });
                Case(Eclipse, f =>
                {
                    f.Hero.UseMp(3);
                    f.Hero.TakeDamage(99);
                    f.End();
                    Check(f.Steps.Count == 1 && f.Battle.Phase == BattlePhase.Lost, "one lethal contact");
                });
                Case(Dive, f =>
                {
                    // Same passive as the assassin in Endless. No need to mutate shared RunMode or the player's rig.
                    typeof(BattlePack).GetField("adventurer", BindingFlags.Instance | BindingFlags.NonPublic)
                        .SetValue(f.Battle.Pack, 6);
                    int count = 0;
                    f.Battle.Pack.RiposteQueued += (_, _, _) => count++;
                    f.Hero.AddBlock(10);
                    f.End();
                    Check(f.Hp(0) == DragonHalf - 3 && f.Steps.Count == 1 && count == 1, "one riposte and no tail");
                });
                Case(Altar, f =>
                {
                    f.Hero.AddBlock(34);
                    typeof(BattlePack).GetField("adventurer", BindingFlags.Instance | BindingFlags.NonPublic)
                        .SetValue(f.Battle.Pack, 6);
                    int count = 0;
                    f.Battle.Pack.RiposteQueued += (_, _, _) => count++;
                    f.End();
                    Check(f.Steps.Count == 3 && f.Hero.CurrentHp == 100 && count == 3, "three blocked contacts");
                });
                Case(Altar, f =>
                {
                    f.Hero.TakeDamage(84);
                    f.Battle.EndTurn();
                    Check(f.Steps.Count == 2 && f.Battle.Phase == BattlePhase.Lost, "breath ends on lethal hit");
                });
                Case(Mirror, f =>
                {
                    var actor = f.Room.Preview(0).Actor;
                    var picker = new BossMovePicker(true);
                    actor.Plan(6, null, new MonsterActionRecord { key = MonsterActionKey.Attack });
                    Check(picker.Prepare(actor, 6, f.Main, null, 3, () => 0).Move == Wing, "first move");
                    var reflect = new MonsterActionRecord { key = MonsterActionKey.ReflectBuff, value = 50, turns = 2 };
                    actor.Buff(reflect);
                    actor.Plan(7, null, reflect);
                    Check(actor.Reflect == 50, "carry from phase one");
                    var next = picker.Prepare(actor, 7, f.Main, null, 3, () => 0);
                    Check(next.Move == Mirror && actor.Reflect == 0 && next.ReturnRate(0) == 50, "only one reflection");
                });
                if (errors.Count != 0) throw new InvalidOperationException(string.Join("\n", errors));
                return $"PASS {cases.Count} branches / {cases.Distinct().Count()} moves";
            }
            finally
            {
                Object.DestroyImmediate(root);
                UnityEngine.Random.state = random;
            }
        }
    }
}
#endif

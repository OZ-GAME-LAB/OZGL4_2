#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using OZGL4.BattleCore;
using OZGL4.Monsters;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OZGL4.MonsterTest
{
    // 정식 전투의 편성·장비·예측·턴 처리를 함께 돌린다. 지도와 저장 파일은 열지 않는다.
    public static class TreantTrialChecks
    {
        sealed class Fight : IDisposable
        {
            internal readonly PlayerStatus Hero;
            internal readonly BattleController Battle;
            internal readonly MonsterEncounter Room;
            internal BagItem Sword, Shield;
            internal readonly BagInventory Bag = new();
            internal TreantTurn Trees => Room.Trees;
            internal int Deaths, Endings;
            readonly GameObject root;

            internal Fight(DataManager data, ItemDatabase items, MonsterFormationSet book, string code, int shield)
            {
                var group = book.groups.Single(g => g.code == code);
                var roster = book.Select(group, data);
                root = new GameObject(code) { hideFlags = HideFlags.HideAndDontSave };
                root.SetActive(false);
                root.transform.SetParent(data.transform, false);
                Hero = root.AddComponent<PlayerStatus>();
                Hero.ResetStatus();
                var specs = new EnemySpec[roster.Length];
                var mobs = new MonsterSpawner.SpawnedMonster[roster.Length];
                for (int i = 0; i < roster.Length; i++)
                {
                    var entry = roster[i];
                    var row = entry.record;
                    var u = Object.Instantiate(entry.prefab, root.transform, false);
                    Check(u.TryInitialize(row.hp, row.attack), row.displayName);
                    specs[i] = new EnemySpec(i, row.id, row.displayName, row.hp, row.attack);
                    mobs[i] = new MonsterSpawner.SpawnedMonster(u.gameObject, u, row.id, null, row);
                }
                Check(EncounterEnemySide.TryCreate(mobs, data, Hero, new RunGold(), out var side, out var error), error);
                Room = side.ItemTarget;
                Battle = new BattleController(new BattleSetup(0, group.grade, specs, 5, 5),
                    new PlayerStatusBattleAdapter(Hero), side);
                Battle.EnemyDied += _ => Deaths++;
                Battle.BattleEnded += _ => Endings++;
                Bag.ResetGrid(14, 6);
                Check(Bag.TryAddAt(items.Find(11001), Vector2Int.zero, out Sword), "검");
                if (shield > 0)
                    Check(Bag.TryAddAt(items.Find(shield), new Vector2Int(2, 0), out Shield), "방패");
                Battle.Equip(Bag, Hero, Room);
                Battle.Start();
                Check(Trees != null && Room.Boss == null && Room.UnitCount == group.ids.Length, code);
                for (int i = 0; i < roster.Length; i++)
                    Check((int)Trees.Role(i) == group.ids[i] % 100 && Trees.Growth(i) == 0, code + " 맨손");
            }

            internal int Hp(int i) => Battle.GetEnemy(i).Hp;
            internal bool Bound(BagItem item) => Battle.Pack.IsBound(item);
            internal void End()
            {
                int risk = Battle.PendingDamage, hp = Hero.CurrentHp;
                Battle.EndTurn();
                Check(Hero.CurrentHp == Math.Max(0, hp - risk), $"예고 {risk}, 받은 피해 {hp - Hero.CurrentHp}");
            }

            internal void Use(int slot) => Use(slot < 0 ? Shield : Sword, Math.Max(0, slot));
            internal void Use(BagItem gear, int slot)
            {
                var pack = Battle.Pack;
                int uses = Room.ItemUses;
                string State() => string.Join("/", Battle.Enemies.Select(e =>
                    $"{e.Hp}.{Trees.Bark(e.Slot)}.{Room.Condition(e.Slot).Stagger}.{Trees.Growth(e.Slot)}")) +
                    $":{Hero.CurrentMp}.{Hero.CurrentBlock}.{Hero.CurrentHp}.{Bound(Sword)}.{Bound(Shield)}";
                string before = State();
                var random = UnityEngine.Random.state;
                var preview = pack.Forecast(gear, slot);
                Check(preview.Plan.Valid, preview.Plan.error);
                var a = preview.Outcomes.Single();
                var b = pack.Forecast(gear, slot).Outcomes.Single();
                Check(State() == before && Room.ItemUses == uses && random.Equals(UnityEngine.Random.state) &&
                    a.BossIncoming == b.BossIncoming && a.Mp == b.Mp, "조준 중 상태 변경");
                Check(pack.TryUse(gear, slot, out var error), error);
                Check(a.Hp == Hero.CurrentHp && a.Mp == Hero.CurrentMp && a.Block == Hero.CurrentBlock, "장비 사용 예측");
                for (int i = 0; i < a.Targets.Count; i++)
                {
                    Check(a.Targets[i].Hp == Hp(i) && a.Trees.Bark(i) == Trees.Bark(i), $"체력·수피 {i}");
                    if (!Battle.Finished && Hp(i) > 0)
                        Check(a.Targets[i].Condition.Stagger == Room.Condition(i).Stagger &&
                            a.Trees.Growth(i) == Trees.Growth(i) && a.Trees.Held(i) == Trees.Held(i) &&
                            a.Trees.Interrupted(i) == Trees.Interrupted(i), $"그로기·생장 {i}");
                }
                if (a.BossIncoming is int incoming)
                    Check(Room.IncomingDamage == incoming, $"공격 예고 {incoming} / {Room.IncomingDamage}");
            }

            internal void Weaken(int index, int amount, EffectKey key = EffectKey.Weaken)
            {
                Check(BattleStatus.TryCreate(key, amount, 1, out var status), "상태");
                Check(Room.Apply(index, status, out var result), result);
            }

            public void Dispose()
            {
                Battle.Dispose();
                if (root) Object.DestroyImmediate(root);
            }
        }

        static void Check(bool ok, string description)
        {
            if (!ok) throw new InvalidOperationException(description);
        }

        [MenuItem("Tools/Monster/Verify Treant Trial")]
        public static void Run() => Debug.Log(Verify());

        public static string Verify(string[] routes = null)
        {
            if (Application.isPlaying || Dungeon.RunMode.Endless) throw new InvalidOperationException("기본 모드에서 Play를 멈추고 검사하세요.");
            var previous = UnityEngine.Random.state;
            var root = new GameObject("Treant trials") { hideFlags = HideFlags.HideAndDontSave };
            root.SetActive(false);
            try
            {
                var data = Object.Instantiate(AssetDatabase.LoadAssetAtPath<DataManager>(
                    "Assets/02.Prefabs/Manager/DataManager.prefab"), root.transform, false);
                typeof(DataManager).GetMethod("BuildMonsterCache", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(data, null);
                var items = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/03.Data/ItemDatabase.asset");
                var book = AssetDatabase.LoadAssetAtPath<MonsterFormationSet>("Assets/03.Data/Monster/TreantTrial.asset");
                int cases = 0, turns = 0, actions = 0;
                BagItem Add(Fight f, int id, int x)
                {
                    var item = items.Find(id);
                    Check(f.Bag.TryAddAt(item, new Vector2Int(x, 0), out var gear), item.Data.displayName);
                    return gear;
                }
                BagItem Core(Fight f, bool forward = true)
                {
                    // 기본 모드의 전투 한 건만 코어 전용으로 바꾼다. 모험가 선택과 무한 모드 기록은 그대로 둔다.
                    f.Bag.ResetGrid(14, 6);
                    var core = Add(f, 15001, 0);
                    f.Sword = Add(f, 11001, forward ? 3 : 7);
                    f.Shield = Add(f, 12001, forward ? 7 : 3);
                    typeof(BattlePack).GetField("adventurer", BindingFlags.Instance | BindingFlags.NonPublic)
                        .SetValue(f.Battle.Pack, 2);
                    Check(f.Battle.Pack.CoreOnly(f.Sword), "코어 전용 모험가");
                    return core;
                }
                void Case(string code, Action<Fight> test, int shield = 12001)
                {
                    using var f = new Fight(data, items, book, code, shield);
                    try { test(f); }
                    catch (Exception e) { throw new InvalidOperationException($"{code} {f.Battle.Turn}턴 검사 {cases+1} · {e.Message}", e); }
                    cases++;
                }
                foreach (var group in book.groups) Case(group.code, f => f.End());
                Case("T01", f =>
                {
                    f.Use(0); f.Use(0); f.Use(0); f.End();
                    Check(!f.Bound(f.Shield) && f.Battle.PendingDamage == 15 && f.Trees.Strength(1) == 6, "굵은 뿌리");
                    f.Use(1);
                    Check(f.Trees.Interrupted(1) && f.Battle.PendingDamage == 9 && f.Trees.Plan(1) == null, "솟기 차단");
                    f.Use(-1); f.Use(-1); f.End();
                    Check(f.Hero.CurrentHp == 95 && f.Hp(0) == 12 && f.Trees.Broken(0), "완전 방어");
                    f.End();
                    Check(f.Trees.Burrowing(1) && !f.Trees.Interrupted(1) && f.Battle.PendingDamage == 9, "4턴 솟기");
                    f.Room.Condition(1).AddStagger(10);
                    Check(!f.Bound(f.Shield) && f.Battle.PendingDamage == 3, "그로기 중 뿌리 차단");
                });
                Case("T5", f =>
                {
                    int[] power = { 2, 6, 2, 6, 2, 2 };
                    foreach (var hit in power)
                    {
                        Check(f.Battle.PendingDamage == hit && !f.Bound(f.Shield) && !f.Bound(f.Sword), "뿌리 교대");
                        f.End();
                    }
                }, 12005);
                Case("T04", f =>
                {
                    f.End(); f.Use(1);
                    Check(f.Battle.PendingDamage == 8 && !f.Trees.Interrupted(0), "다른 나무로 차단 불가");
                    f.Use(0);
                    Check(f.Battle.PendingDamage == 2 && f.Trees.Interrupted(0), "직접 공격으로 차단");
                    f.End();
                    Check(!f.Trees.Interrupted(0) && f.Battle.PendingDamage == 2, "다음 턴 회복");
                });
                Case("T01", f =>
                {
                    var mana = Add(f, 14002, 7);
                    f.End();
                    Check(f.Trees.Waiting(1) && !f.Bound(f.Shield), "물약 사용을 감안한 방패 예고");
                    f.Use(1);
                    f.Use(mana, 0);
                    f.Use(-1);
                    Check(f.Hero.CurrentBlock >= 14 && !f.Bound(f.Shield), "태양 방패");
                }, 12005);
                Case("T01", f =>
                {
                    var core = Core(f);
                    f.End();
                    var pack = f.Battle.Pack;
                    Check(!f.Bound(f.Shield) && pack.Preview(core, 0).steps.SequenceEqual(new[] { f.Sword, f.Shield }) &&
                        pack.Preview(core, 1).steps.SequenceEqual(new[] { f.Sword, f.Shield }), "대상과 무관한 코어 전류");
                    f.Use(core, 1);
                    Check(f.Hero.CurrentBlock >= 5 && !f.Bound(f.Shield) && f.Hp(1) < 35 && f.Trees.Interrupted(1), "검으로 뿌리 차단 후 방패");
                });
                Case("T01", f =>
                {
                    var core = Core(f, false);
                    f.End();
                    Check(!f.Bound(f.Shield), "방패 다음 검");
                    f.Use(core, 0);
                    Check(f.Hero.CurrentBlock >= 5 && f.Hp(0) < 41, "방패 선행 전류");
                });
                Case("TE4", f =>
                {
                    var core = Core(f);
                    f.End();
                    Check(!f.Trees.Waiting(1), "결제된 코어 도중에는 방어구를 잡지 않는다");
                    f.Use(core, 0);
                    Check(!f.Bound(f.Sword) && f.Trees.Bark(0) < 12 && f.Hero.CurrentBlock >= 5, "검 하나의 전류 경로 보존");
                });
                // 첫 검으로 보석이 발동해도 실물은 가방에 남는다. 다음 턴이 되어도 잡힌 동안만 효과를 끈다.
                foreach (string code in new[] { "T01", "TE3" })
                {
                    Case(code, f =>
                    {
                        var ruby = Add(f, 13001, 1);
                        int before = f.Hp(0);
                        f.End();
                        Check(f.Trees.Watched == ruby, "보석 예고");
                        f.Use(0);
                        Check(f.Hp(0) == before - 7 && f.Bound(ruby), "보석 발동 뒤 포획");
                        Check(!f.Bound(f.Sword) && f.Bag.Find(ruby.Uid) == ruby, "가방과 무기 유지");
                        f.End();
                        Check(f.Bound(ruby) && !f.Battle.Pack.Spent(ruby), "새 턴에도 보석 속박");
                        int hp = f.Hp(1);
                        f.Use(1);
                        Check(hp - f.Hp(1) == 5 && !f.Bound(ruby), "보석 없이 직격 후 반환");
                        hp = f.Hp(0);
                        f.Use(0);
                        Check(hp - f.Hp(0) == 7, "회수한 보석의 다음 검부터 강화");
                    }, 0);
                    foreach (int id in new[] { 14001, 14002, 14005 })
                    {
                        Case(code, f =>
                        {
                            var drink = Add(f, id, 3);
                            int size = f.Bag.Items.Count;
                            f.End();
                            Check(f.Trees.Watched == drink, "소모품 예고");
                            f.Use(0);
                            int mp = f.Hero.CurrentMp, hp = f.Hero.CurrentHp;
                            Check(f.Bound(drink) && !f.Battle.Pack.TryUse(drink, 0, out _) &&
                                f.Bag.Find(drink.Uid) == drink && f.Bag.Items.Count == size &&
                                f.Hero.CurrentMp == mp && f.Hero.CurrentHp == hp, "속박 중 소모품 보존");
                            f.Use(1);
                            Check(!f.Bound(drink) && f.Trees.Interrupted(1) && f.Bag.Find(drink.Uid) == drink, "회수");
                            f.Use(drink, 0);
                            Check(f.Bag.Find(drink.Uid) == null && f.Bag.Items.Count == size - 1, "회수 후 한 번만 소비");
                        }, 0);
                    }
                    Case(code, f =>
                    {
                        var drink = Add(f, 14001, 3);
                        var gem = Add(f, 13003, 4);
                        f.End();
                        Check(f.Trees.Watched == drink, "첫 아이템 예고");
                        f.Use(drink, 0);
                        Check(!f.Trees.Waiting(1) && f.Trees.Watched == null, "사용한 물약 예고 취소");
                        f.Use(0);
                        Check(!f.Bound(gem) && !f.Bound(drink), "대체 포획 불가");
                    }, 0);
                    Case(code, f =>
                    {
                        var item = Add(f, 13003, 7);
                        f.End();
                        Check(f.Trees.Watched == f.Shield, "2턴 첫 후보");
                        f.Use(1);
                        f.End(); f.End();
                        Check(f.Trees.Watched == item, "4턴 두 번째 후보");
                        f.Use(0);
                        Check(f.Bound(item) && !f.Bound(f.Shield), "청옥 포획");
                    });
                    Case(code, f =>
                    {
                        var pipe = Add(f, 15002, 7);
                        f.End();f.Use(0);
                        Check(f.Bound(pipe) && !f.Bound(f.Sword), "연결 부품도 무기와 구분");
                        f.Use(1);
                        Check(!f.Bound(pipe), "연결 부품 회수");
                    }, 0);
                }
                Case("TE4", f =>
                {
                    f.End();
                    Check(f.Trees.Bark(0) == 12 && f.Trees.Covers(0, 1) && f.Battle.PendingDamage == 17, "철갑 나무와 가시 뿌리");
                    f.Use(0);
                    Check(f.Bound(f.Shield) && f.Trees.Bark(0) == 7, "철갑 본체를 노린 검");
                    f.Use(1);
                    Check(!f.Bound(f.Shield) && !f.Trees.Interrupted(1) && f.Trees.Bark(0) == 2 &&
                        f.Battle.PendingDamage == 17, "0 피해 직격은 회수만");
                    f.Use(1);
                    Check(f.Trees.Interrupted(1) && f.Trees.Raising(0) && f.Battle.PendingDamage == 0,
                        "관통 후 뿌리 차단과 껍질 재생");
                    f.End();
                    Check(f.Trees.Bark(0) == 12 && f.Trees.Plan(0).Strike, "철갑 복구 후 돌진");
                });
                Case("T8", f =>
                {
                    foreach (int power in new[] { 4, 8, 4, 8, 4 })
                    {
                        Check(f.Battle.PendingDamage == power && !f.Trees.Waiting(0), "가시 뿌리 단독 공격");
                        f.End();
                    }
                });
                var guardFormation = book.groups.Single(v => v.code == "TW");
                foreach (var ids in new[] { new[] { 54002, 54001, 54005 }, new[] { 54001, 54002, 54005 }, new[] { 54001, 54005, 54002 } })
                {
                    var original = (int[])ids.Clone();
                    var arranged = book.Select(new MonsterFormationSet.Group { grade = guardFormation.grade, ids = ids }, data);
                    Check(arranged.Select(m => m.record.id).SequenceEqual(new[] { 54001, 54002, 54005 }) &&
                        original.SequenceEqual(ids), "세 자리 수호목 정렬과 원본 보존");
                }
                Case("TW", f =>
                {
                    Check(f.Trees.Raising(1) && f.Battle.PendingDamage == 5 && !f.Trees.Covers(1, 0), "맨손으로 방벽 준비");
                    f.End();
                    Check(f.Trees.Bark(1) == 9 && f.Trees.Covers(1, 0) && f.Trees.Covers(1, 2) &&
                          !f.Trees.Covers(1, 1) && f.Trees.Plan(1).Strike && f.Battle.PendingDamage == 17, "양옆만 보호");
                    f.Use(0);
                    Check(f.Trees.Bark(1) == 4 && f.Hp(0) == 41 && f.Trees.Plan(1).Strike, "첫 뿌리 흡수");
                    f.Use(2);
                    Check(f.Trees.Bark(1) == 0 && f.Hp(2) == 34 && f.Trees.Interrupted(2) &&
                          f.Trees.Raising(1) && !f.Trees.Plan(1).Strike && f.Battle.PendingDamage == 9, "관통 1로 솟기 차단, 즉시 방벽 회복 예고");
                    f.Use(0);
                    Check(f.Hp(0) == 36 && f.Trees.Bark(1) == 0, "보호막 0에서 흡수 중단");
                    f.End();
                    Check(f.Trees.Bark(1) == 9 && f.Trees.Plan(1).Strike, "본인 턴에 재시전");
                    f.Use(1);
                    Check(f.Hp(1) == 39 && f.Trees.Bark(1) == 9, "시전자 직격");
                    f.Use(2);
                    f.End();
                    Check(f.Trees.Bark(1) == 4 && f.Trees.Plan(1).Strike, "남은 보호막 이월");
                    f.Use(0);
                    f.End();
                    Check(f.Trees.Bark(1) == 9, "두 번째 재시전");
                });
                Case("TW", f =>
                {
                    f.End(); f.Use(2);
                    Check(f.Trees.Bark(1) == 4 && !f.Trees.Interrupted(2) && f.Hp(2) == 35, "모두 막으면 뿌리 솟기 유지");
                    f.Room.Condition(1).AddStagger(MonsterCondition.Threshold);
                    Check(!f.Trees.Covers(1, 0) && !f.Trees.Covers(1, 2) && f.Trees.Growth(1) == 0, "기절 중에는 방벽 중단");
                    f.Use(0);
                    Check(f.Hp(0) == 36 && f.Trees.Bark(1) == 4, "기절한 수호목 보호막 보존");
                    f.End();
                    var exposed = f.Room.Condition(1);
                    Check(!exposed.SkipAction && exposed.Exposed && f.Trees.Covers(1, 0) && f.Trees.Covers(1, 2) &&
                        f.Trees.Bark(1) == 4 && f.Room.PreviewDamage(1) == 2, "취약만 남은 턴에는 방벽 재개");
                    Check(GameLab.UI.TreantTell.Read(f.Trees, 1).Mark == "보호막 4", "재개한 방벽 잔량");
                    f.Use(0);
                    Check(f.Hp(0) == 35 && f.Trees.Bark(1) == 0 && f.Trees.Raising(1) &&
                        f.Battle.PendingDamage == 11, "방벽 재개 후 4 흡수와 재시전");
                    f.End();
                    Check(!f.Room.Condition(1).Exposed && f.Trees.Bark(1) == 9, "취약 해제와 방벽 회복");
                });
                Case("TW", f =>
                {
                    var mask = Add(f, 12004, 7);
                    f.Use(mask, 1);
                    Check(f.Trees.SealedCover(1) && GameLab.UI.TreantTell.Read(f.Trees, 1).Intent == "방벽 차단" &&
                        f.Battle.PendingDamage == 5, "가면이 이번 방벽을 막는다고 표시");
                    f.End();
                    Check(f.Trees.Bark(1) == 0 && f.Trees.Raising(1), "강화 차단으로 방벽 실패");
                    f.End();
                    Check(f.Trees.Bark(1) == 9, "차단이 끝나면 재시도");
                    f.Use(mask, 1);
                    Check(!f.Trees.SealedCover(1) && f.Trees.Bark(1) == 9 && f.Room.PreviewDamage(1) == 2, "이미 세운 방벽은 유지");
                    f.End();
                    Check(!f.Room.Condition(1).SealBuff && f.Trees.Bark(1) == 9, "밀치기 턴에 봉인 만료");
                    f.Use(0); f.Use(2); f.End();
                    Check(f.Trees.Bark(1) == 9, "앞 턴의 봉인이 다음 회복에 남지 않음");
                });
                Case("T2", f =>
                {
                    f.End(); f.End();
                    Check(!f.Trees.Raising(0) && f.Trees.Bark(0) == 0 && f.Hero.CurrentHp == 96, "혼자라면 계속 공격");
                });
                Case("T03", f =>
                {
                    f.End();
                    f.Trees.Neighbour(1).TakeDamage(99);
                    Check(!f.Trees.Covers(1, 0) && f.Trees.Absorb(0, 7, false) == 7, "수호목 사망 시 보호 해제");
                });
                Case("T03", f =>
                {
                    var potion = Add(f, 14002, 7);
                    for (int j = 1; j <= 3; ++j)
                    {
                        f.Use(0); f.Use(0); f.Use(0);
                        if (j < 3) f.End();
                    }
                    Check(f.Hp(0) == 8 && f.Trees.Bark(1) == 0 && f.Room.Condition(0).Stagger == 9, "완전방어 반동 직전");
                    f.Use(potion, 0); f.Use(-1);
                    Check(f.Battle.PendingDamage == 0 && f.Trees.Raising(1), "반동사 전 예고");
                    int hp = f.Hero.CurrentHp;
                    f.End();
                    Check(f.Hp(0) == 0 && f.Deaths == 1 && f.Hero.CurrentHp == hp && f.Trees.Bark(1) == 0 &&
                       f.Room.PreviewDamage(1) == 2, "마지막 동료가 반동으로 쓰러지면 다음 턴부터 밀치기");
                }, 12003);
                Case("T03", f =>
                {
                    f.Battle.ItemDamage(0, f.Room.ExtraHit(0, 40));
                    f.Weaken(0, 2, EffectKey.Burn);
                    f.Room.Condition(0).AddStagger(MonsterCondition.Threshold);
                    Check(f.Battle.PendingDamage == 0 && f.Trees.Raising(1), "화상 직전 방벽 예고");
                    f.End();
                    Check(f.Hp(0) == 0 && f.Trees.Bark(1) == 0 && f.Room.PreviewDamage(1) == 2, "화상으로 동료가 쓰러져도 예고 외 공격 없음");
                });
                Case("T03", f =>
                {
                    f.Trees.Neighbour(0).TakeDamage(99);
                    Check(!f.Trees.Raising(1) && f.Trees.Plan(1).Strike, "마지막 동료가 쓰러지면 공격");
                });
                Case("T03", f =>
                {
                    f.End(); f.Use(0);
                    Check(f.Hp(0) == 41 && f.Trees.Bark(1) == 4, "동료 보호");
                    f.Use(-1); f.Use(-1); f.End();
                    Check(f.Hp(0) == 29 && f.Trees.Bark(1) == 4, "반동 무시 금지");
                    f.Use(0);
                    Check(f.Hp(0) == 28 && f.Trees.Bark(1) == 0, "뿌리 관통");
                });
                Case("T02", f =>
                {
                    f.End(); f.Use(0); f.Use(1); f.End();
                    Check(f.Trees.Recipient() == 0, "동률");
                    f.End();
                    Check(f.Hp(0) == 41 && f.Hp(1) == 31, "초과 회복");
                    f.End(); f.Use(1); f.End();
                    Check(f.Hp(1) == 26, "직격으로 회복 중단");
                });
                Case("T4", f =>
                {
                    f.End(); f.End(); int hp = f.Hero.CurrentHp;
                    f.End();
                    Check(hp == f.Hero.CurrentHp, "회복 대상 없음");
                });
                Case("TE1", f =>
                {
                    var mask = Add(f, 12004, 7);
                    f.Use(mask, 0);
                    Check(f.Trees.SealedCover(0) && f.Trees.Raising(0), "동료를 지키려는 이번 방벽 차단");
                    f.End();
                    Check(!f.Room.Condition(0).SealBuff && f.Trees.Bark(0) == 0 &&
                        f.Trees.Raising(0) && !f.Trees.Covers(0, 1), "차단을 소모하고 다음 턴에 재시도");
                    f.End();
                    Check(f.Trees.Covers(0, 1) && f.Trees.Bark(0) == 12 &&
                        f.Trees.Strength(0) == 9, "방벽 성공 후 돌진");
                });
                Case("T6", f =>
                {
                    var mask = Add(f, 12004, 7);
                    f.Use(mask, 0);
                    Check(f.Room.Condition(0).SealBuff, "올빼미 가면 발동");
                    f.End();
                    Check(f.Trees.Denied(0) && f.Trees.Strength(0) == 3 && f.Trees.Bark(0) == 0, "혼자일 때 첫 성장 차단");
                });
                foreach (var room in new[] { "T01", "TE1", "TE3", "TE4" })
                    foreach (int shield in new[] { 0, 12001, 12003, 12005 })
                        foreach (int count in new[] { 1, 2, 3 })
                            Case(room, f =>
                            {
                                for (int n = 1; n < count; n++) Add(f, n == 1 ? 11001 : 11004, n * 4 + 2);
                                void WeaponsFree()
                                {
                                    var weapons = f.Bag.Items.Where(x => x.Record.category == ItemCategory.Weapon);
                                    Check(weapons.Count() == count && !weapons.Any(f.Bound), $"무기 {count}개 모두 사용 가능");
                                    Check(f.Trees.Held(1) == null || f.Trees.Held(1) == f.Shield, "예고한 방패 한 개만 속박");
                                }
                                bool grab = shield is 12001 or 12003;
                                for (int turn = 2; turn <= 4; turn += 2)
                                {
                                    if (turn == 4) f.End();
                                    f.End();
                                    Check(f.Trees.Waiting(1) == grab, "비용을 감당할 수 있는 방어구만 예고");
                                    WeaponsFree();
                                    f.Use(0);
                                    WeaponsFree();
                                    Check(f.Bound(f.Shield) == grab && f.Battle.Pack.Preview(f.Sword, 0).Valid, "직격 직후 무기 사용 가능");
                                    f.Use(0);
                                    WeaponsFree();
                                    Check(f.Bound(f.Shield) == grab, "동료 재타격은 해제 불가");
                                    f.Use(1);
                                    Check(!f.Bound(f.Shield), "잡은 나무를 직접 쳐서 회수");
                                }
                            }, shield);
                Case("TE4", f =>
                {
                    Add(f, 14002, 7);
                    var other = Add(f, 12001, 10);
                    f.End(); f.Use(0);
                    Check(f.Bound(f.Shield) && !f.Bound(f.Sword) && !f.Bound(other), "방어구 하나만 갈퀴에 걸림");
                    f.Use(other, 0);
                    Check(f.Bound(f.Shield), "다른 방어구로는 해제 불가");
                    f.Use(1);
                    Check(!f.Bound(f.Shield), "직격으로 회수");
                });
                Case("TE4", f =>
                {
                    var spare = Add(f, 11001, 7);
                    f.End();
                    Check(f.Trees.Watched == f.Shield, "같은 검 두 자루여도 방어구만 예고");
                    f.Use(0);
                    Check(!f.Bound(f.Sword) && !f.Bound(spare) && f.Bound(f.Shield) && f.Trees.Bark(0) == 7, "검 두 자루 보존");
                    int mp = f.Hero.CurrentMp;
                    Check(!f.Battle.Pack.TryUse(f.Shield, 0, out _) && f.Hero.CurrentMp == mp, "잡힌 방어구 마나 보존");
                    f.Use(0);
                    Check(f.Bound(f.Shield) && !f.Bound(f.Sword) && f.Trees.Bark(0) == 0 && f.Hp(0) == 66 && f.Trees.Strength(0) == 3, "껍질을 깨도 방패 유지");
                    f.Use(spare, 1);
                    Check(!f.Bound(f.Shield), "다른 검으로 가시 덩굴목 직격");
                });
                Case("TE3", f =>
                {
                    var spare = Add(f, 11001, 7);
                    f.End();
                    f.Trees.PrepareHook(spare);
                    Check(!f.Trees.Waiting(1), "무기를 직접 넘겨도 예고하지 않는다");
                    f.Use(spare, 0);
                    Check(!f.Bound(f.Sword) && !f.Bound(spare) && f.Trees.Held(1) == null, "가방에 검만 있을 때");
                    f.Use(spare, 0);
                    Check(!f.Bound(spare) && !f.Bound(f.Sword), "같은 무기 재사용");
                }, 0);
                Case("T01", f =>
                {
                    f.End();
                    f.Trees.PrepareHook(f.Sword);
                    Check(!f.Bound(f.Sword) && f.Trees.Held(1) == null, "덩굴목도 무기 제외");
                }, 0);
                Case("TE3", f =>
                {
                    var spare = Add(f, 11001, 7);
                    f.End(); f.Use(1); f.Use(0);
                    Check(!f.Bound(f.Sword) && !f.Bound(spare) && !f.Bound(f.Shield), "가시 덩굴목 선공");
                });
                Case("TE3", f =>
                {
                    var spare = Add(f, 11001, 7);
                    f.End(); f.Use(-1); f.Use(-1); f.Use(0);
                    Check(!f.Bound(f.Sword) && !f.Bound(spare) && !f.Bound(f.Shield), "방어구에 쓸 마나를 먼저 소모");
                });
                Case("TE3", f =>
                {
                    var spare = Add(f, 11001, 7);
                    f.End(); f.Use(spare, 0);
                    Check(f.Bound(f.Shield) && !f.Bound(spare), "두 번째 검을 먼저 써도 방어구만 속박");
                    f.End(); Check(f.Bound(f.Shield), "턴을 넘겨도 방어구 유지");
                    f.Use(1); Check(!f.Bound(f.Shield), "다음 턴 회수");
                    f.End(); f.Use(0);
                    Check(f.Bound(f.Shield) && !f.Bound(f.Sword), "넷째 턴 방어구 속박");
                    f.Room.Condition(1).AddStagger(MonsterCondition.Threshold);
                    Check(!f.Bound(f.Shield), "가시 덩굴목이 기절하면 해제");
                    f.End();
                    Check(!f.Bound(f.Shield), "기절이 끝나도 되잡지 않음");
                });
                Case("TE4", f =>
                {
                    var spare = Add(f, 12001, 7);
                    f.End(); f.Use(0);
                    f.End(); f.End();
                    Check(f.Bound(f.Shield) && !f.Bound(spare) && !f.Trees.Waiting(1), "넷째 턴이 와도 한 개만 잡기");
                    f.Use(1); f.Use(0);
                    Check(!f.Bound(f.Shield) && !f.Bound(spare), "회수한 턴에는 다시 잡지 않음");
                });
                Case("TE4", f =>
                {
                    f.End(); f.Use(0);
                    f.Battle.ItemDamage(1, f.Room.ExtraHit(1, 3));
                    Check(f.Bound(f.Shield), "간접 피해로는 해제 불가");
                    f.Battle.ItemDamage(1, f.Room.ExtraHit(1, 65));
                    Check(!f.Bound(f.Shield), "가시 덩굴목이 쓰러지면 해제");
                });
                Case("T8", f =>
                {
                    Add(f, 11001, 7);
                    f.End(); f.Use(0);
                    Check(!f.Bound(f.Shield) && !f.Bound(f.Sword) && !f.Trees.Waiting(0), "동료 없을 때");
                });
                Case("T6", f =>
                {
                    f.End();
                    var mask = Add(f, 12004, 7);
                    f.Use(mask, 0);
                    Check(f.Trees.Bark(0) == 12 && f.Trees.Strength(0) == 9, "자란 껍질은 유지");
                });
                Case("T7", f =>
                {
                    f.End(); f.Use(-1); f.End();
                    Check(f.Trees.Broken(0) && f.Hp(0) == 52 && !f.Room.Condition(0).SkipAction, "일찍 막기");
                }, 12003);
                Case("T7", f =>
                {
                    f.End(); f.End(); f.Weaken(0, 2); f.Hero.AddBlock(12); f.End();
                    Check(f.Hp(0) == 52 && f.Room.Condition(0).SkipAction, "약해진 손날");
                    f.Use(0);
                    Check(f.Hp(0) == 45, "그로기");
                    f.End(); Check(!f.Room.Condition(0).SkipAction && f.Trees.Strength(0) == 4, "휴식 1회");
                });
                Case("T7", f =>
                {
                    f.End(); f.Weaken(0, 9); f.Hero.AddBlock(9); f.End();
                    Check(!f.Trees.Broken(0) && f.Hp(0) == 64, "공격력 0");
                });
                Case("T7", f =>
                {
                    f.End(); f.End(); f.Use(-1); f.End();
                    Check(f.Hp(0) == 52 && f.Room.Condition(0).SkipAction && f.Hero.CurrentHp == 87, "태양 방패로 손날 방어");
                }, 12005);
                Case("TE4", f =>
                {
                    var spare = Add(f, 12001, 7);
                    f.End(); f.Use(0);
                    Check(f.Bound(f.Shield) != f.Bound(spare), "방패 하나만 속박");
                    f.Use(f.Bound(spare) ? f.Shield : spare, 0);
                    Check(f.Hero.CurrentBlock == 5, "다른 방패 사용");
                });
                Case("T1", f =>
                {
                    f.End(); f.Battle.ItemDamage(0, f.Room.ExtraHit(0, 30)); f.Hero.AddBlock(9); f.End();
                    Check(f.Battle.Phase == BattlePhase.Won && f.Deaths == 1 && f.Endings == 1, "마지막 반동");
                });
                List<(int hp, int hit)> Counters(Fight f)
                {
                    typeof(BattlePack).GetField("adventurer", BindingFlags.Instance | BindingFlags.NonPublic)
                        .SetValue(f.Battle.Pack, 6);
                    var received = new List<(int, int)>();
                    f.Battle.Pack.RiposteQueued += (slot, target, damage) =>
                    {
                        // 전투 목록의 체력은 적의 행동이 끝난 뒤 갱신한다. 반격 직전에는 공격자의 실제 체력을 읽는다.
                        Check(slot == 0, "반격 대상");
                        received.Add((target.CurrentHp, damage));
                    };
                    return received;
                }
                Case("T1", f =>
                {
                    var counters = Counters(f);
                    f.End(); f.Hero.AddBlock(9); f.End();
                    Check(counters.SequenceEqual(new[] { (29, 3) }) && f.Trees.Broken(0) && f.Hp(0) == 26,
                        "옹이 파손 12와 반격 3");
                    f.Hero.AddBlock(3); f.End();
                    Check(counters.SequenceEqual(new[] { (29, 3), (26, 3) }) && f.Hp(0) == 23, "부러진 주먹은 반격만");
                });
                Case("T1", f =>
                {
                    var counters = Counters(f);
                    f.End(); f.Battle.ItemDamage(0, f.Room.ExtraHit(0, 27)); f.Hero.AddBlock(9); f.End();
                    Check(counters.SequenceEqual(new[] { (2, 1) }) && f.Hp(0) == 1 && f.Deaths == 0,
                        "반동 뒤 반격으로 체력 1 보존");
                });
                Case("T1", f =>
                {
                    var counters = Counters(f);
                    f.End(); f.Battle.ItemDamage(0, f.Room.ExtraHit(0, 29)); f.Hero.AddBlock(9); f.End();
                    Check(counters.Count == 0 && f.Deaths == 1 && f.Endings == 1 && f.Battle.Phase == BattlePhase.Won,
                        "반동으로 쓰러졌을 때 반격 생략");
                });
                Case("T7", f =>
                {
                    var counters = Counters(f);
                    f.End(); f.Hero.AddBlock(8); f.End();
                    Check(counters.Count == 0 && !f.Trees.Broken(0) && f.Trees.Strength(0) == 14 &&
                          f.Hero.CurrentHp == 95, "손날 부분 방어");
                    f.Hero.AddBlock(14); f.End();
                    Check(counters.SequenceEqual(new[] { (52, 3) }) && f.Hp(0) == 49 &&
                          f.Trees.Broken(0) && f.Room.Condition(0).SkipAction, "손날 파손과 반격");
                    f.End();
                    Check(!f.Room.Condition(0).SkipAction && f.Trees.Strength(0) == 4 &&
                          counters.Count == 1 && f.Hero.CurrentHp == 95, "그로기는 한 턴만");
                });
                Case("T03", f =>
                {
                    f.End();
                    var pack = f.Battle.Pack;
                    for (int i = 0; i < 8; i++)
                    {
                        var preview = pack.Forecast(f.Sword, 0);
                        Check(preview.Outcomes.All(outcome => outcome.Trees.Bark(1) == 4) &&
                              f.Trees.Bark(1) == 9 && f.Hp(0) == 41, "수호목 예고 중 방어량 보존");
                    }
                    f.Use(0);
                    Check(f.Trees.Bark(1) == 4 && f.Hp(0) == 41, "명중 시 한 번만 흡수");
                });
                // 전투 연습표의 각 줄은 편성, 전략, 매 턴의 입력과 종료 직후 남은 체력이다.
                if (routes != null)
                    foreach (string line in routes)
                    {
                        var row = line.Split('|');
                        Case(row[0], f =>
                        {
                            for (int i = 2; i < row.Length; i++)
                            {
                                var expected = row[i].Split(',');
                                foreach (char action in expected[0])
                                {
                                    f.Use(action == 'B' ? -1 : action - '0');
                                    actions++;
                                }
                                if (!f.Battle.Finished) f.End();
                                var actual = string.Join(",", f.Battle.Enemies.Select(e => e.Hp));
                                Check(f.Hero.CurrentHp == int.Parse(expected[1]) && actual == string.Join(",", expected.Skip(2)),
                                    $"{row[1]} {i - 1}턴 {row[i]} 실제 {f.Hero.CurrentHp},{actual}");
                                turns++;
                            }
                            Check(f.Battle.Phase == BattlePhase.Won && f.Battle.Turn == row.Length - 2 &&
                                f.Endings == 1 && f.Deaths == f.Room.UnitCount, row[1] + " 종료");
                        });
                    }
                return $"트랜트 검사 {cases}건 통과. 공략표 {turns}턴, 장비 {actions}회 일치";
            }
            finally
            {
                Object.DestroyImmediate(root);
                UnityEngine.Random.state = previous;
            }
        }
    }
}
#endif

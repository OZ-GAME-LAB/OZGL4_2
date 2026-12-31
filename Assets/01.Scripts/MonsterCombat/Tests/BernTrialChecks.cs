#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using OZGL4.BattleCore;
using OZGL4.Monsters;
using UnityEditor;
using UnityEngine;
using static OZGL4.Monsters.BossMove;
using Object = UnityEngine.Object;

namespace OZGL4.MonsterTest
{
    // 테스트 편성에서 실제 장비 예측, 사용, 적 턴을 순서대로 검사한다. 저장 프로필에는 접근하지 않는다.
    public static class BernTrialChecks
    {
        sealed class Duel : IDisposable
        {
            readonly GameObject host;
            internal readonly PlayerStatus Hero;
            internal readonly BattleController Battle;
            internal readonly MonsterEncounter Room;
            internal readonly BagInventory Bag = new();
            internal readonly BagItem Sword, Shield, Spare, Pierce, Torch, Hammer;
            internal readonly List<EnemyTurnStep> Blows = new();
            internal int Endings, Echoes, Deaths, Forecasts;
            internal BossTurn Turn => Room.Boss;
            internal MonsterCondition Main => Room.Condition(0);
            internal int Hp(int slot = 0) => Battle.GetEnemy(slot).Hp;
            internal int Risk => Battle.PendingDamage;
            internal int Incoming => Room.IncomingDamage;
            internal BossMove Move => Turn.Move;

            internal Duel(DataManager db, ItemDatabase items, MonsterFormationSet book, BossMove practice)
            {
                int page = practice == None ? 0 : practice == Rally ? 1 : 2 + (int)practice - (int)Falling;
                var group = book.groups[page];
                var member = book.Select(group, db).Single();
                var row = member.record;
                host = new GameObject("Bern test") { hideFlags = HideFlags.HideAndDontSave };
                host.SetActive(false);
                host.transform.SetParent(db.transform, false);
                Hero = host.AddComponent<PlayerStatus>();
                Hero.ResetStatus();
                var unit = Object.Instantiate(member.prefab, host.transform, false);
                unit.GetComponent<BernKnight>().Practice = practice;
                Check(unit.TryInitialize(row.hp, row.attack), "베른 체력");
                var spawn = new MonsterSpawner.SpawnedMonster(unit.gameObject, unit, row.id, null, row);
                Check(EncounterEnemySide.TryCreate(new[] { spawn }, db, Hero, new RunGold(), out var side, out string error), error);
                Room = side.ItemTarget;
                var spec = new EnemySpec(0, row.id, row.displayName, row.hp, row.attack);
                Battle = new BattleController(new BattleSetup(0, group.grade, new[] { spec }, 5, 5),
                    new PlayerStatusBattleAdapter(Hero), side);
                Battle.BattleEnded += _ => Endings++;
                Battle.EnemyDied += index => { if (index == 0) Deaths++; else Echoes++; };
                Battle.EnemyActed += Blows.Add;
                Bag.ResetGrid(14, 6);
                BagItem Add(int key, int x)
                {
                    Check(Bag.TryAddAt(items.Find(key), new Vector2Int(x, 0), out var value), "가방 " + key);
                    return value;
                }
                Sword = Add(11001, 0);
                Shield = Add(12001, 2);
                Spare = Add(11001, 4);
                Pierce = Add(11003, 6);
                Torch = Add(11005, 8);
                Hammer = Add(11004, 11);
                Battle.Equip(Bag, Hero, Room);
                Battle.Start();
                Check(Turn is { Bern: true } && !Room.IsSecondPhase(0) && Room.UnitCount == 1, "1페이즈");
                Check(Hp() == (practice == None ? 240 : 120), "연습 시작 체력");
                if (practice == None) return;
                Hero.AddBlock(100);
                End();
                Check(Move == practice && Room.IsSecondPhase(0), $"선택한 패턴 {practice} / {Move}");
                Hero.ResetStatus();
                Blows.Clear();
            }

            internal void Weaken(int leave)
            {
                var old = Move;
                Room.UnitAt(0).TakeDamage(Hp() - leave);
                Battle.ItemDamage(0, 0);
                Check(Hp() == leave && Move == old, "체력 변화로 턴 도중 행동 변경");
            }

            internal void Use(BagItem item, int slot = 0)
            {
                var action = Move;
                string State() => string.Join("/", Battle.Enemies.Select(t => t.Hp)) +
                    $" {Hero.CurrentHp} {Hero.CurrentMp} {Hero.CurrentBlock} {Turn.Intercepts} {Turn.Gear} {Turn.Direct} {Turn.Cut} {Room.ItemUses} {Incoming} {Main.Stagger} {Battle.GetIntent(0)}";
                string before = State(), random = JsonUtility.ToJson(UnityEngine.Random.state);
                var first = Battle.Pack.Forecast(item, slot).Outcomes.Single();
                var again = Battle.Pack.Forecast(item, slot).Outcomes.Single();
                Check(before == State() && random == JsonUtility.ToJson(UnityEngine.Random.state) &&
                    first.BossIncoming == again.BossIncoming && first.Targets.Count == again.Targets.Count &&
                    first.Targets.Select(x => x.Hp).SequenceEqual(again.Targets.Select(x => x.Hp)),
                    $"미리 보기 상태 오염 {action}");
                Check(Battle.Pack.TryUse(item, slot, out var reason), $"{action} {slot}번 장비 사용 {reason}");
                Forecasts++;
                Check(first.Hp == Hero.CurrentHp && first.Mp == Hero.CurrentMp &&
                    first.Block == Hero.CurrentBlock, $"{action} 모험가 예측");
                if (Battle.Finished) return;
                for (int i = 0; i < first.Targets.Count; i++)
                {
                    var projected = first.Targets[i];
                    Check(projected.Hp == Hp(i) && projected.Condition.Stagger == Room.Condition(i).Stagger,
                        $"{action} {i}번 대상 체력 {projected.Hp}/{Hp(i)} 그로기 {projected.Condition.Stagger}/{Room.Condition(i).Stagger}");
                }
                Check(first.BossIncoming == Incoming, $"{action} 예측 피해 {first.BossIncoming}/{Incoming}");
            }

            internal void Play(string commands)
            {
                foreach (char key in commands)
                {
                    if (Battle.Finished) break;
                    if (key == 'b') Use(Shield);
                    else if (key == 'y') Use(Spare);
                    else Use(Sword, key == 'x' ? 0 : key - '0');
                }
            }

            internal void End()
            {
                int round = Battle.Turn, damage = Risk, hp = Hero.CurrentHp;
                var move = Move;
                Blows.Clear();
                Battle.EndTurn();
                Check(Hero.CurrentHp == Math.Max(0, hp - damage),
                    $"{round}턴 {move} 실제 피해 {hp - Hero.CurrentHp} 예상 {damage}");
                Check(Battle.Finished || Battle.Turn == round + 1 && Turn.Round == Battle.Turn, $"턴 진행 {move}");
            }

            public void Dispose()
            {
                Battle.Dispose();
                if (host) Object.DestroyImmediate(host);
            }
        }

        static void Check(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException(reason);
        }

        [MenuItem("Tools/Monster/Verify Bern Trial")]
        public static void Run() => Debug.Log(Verify());

        public static string Verify()
        {
            if (Application.isPlaying || Dungeon.RunMode.Endless)
                throw new InvalidOperationException("기본 모드에서 Play를 멈추고 검사하세요.");
            var previous = UnityEngine.Random.state;
            var root = new GameObject("Bern trials") { hideFlags = HideFlags.HideAndDontSave };
            root.SetActive(false);
            try
            {
                var db = Object.Instantiate(AssetDatabase.LoadAssetAtPath<DataManager>(
                    "Assets/02.Prefabs/Manager/DataManager.prefab"), root.transform, false);
                typeof(DataManager).GetMethod("BuildMonsterCache", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(db, null);
                var items = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/03.Data/ItemDatabase.asset");
                var book = AssetDatabase.LoadAssetAtPath<MonsterFormationSet>("Assets/03.Data/Monster/BernTrial.asset");
                var notes = new StringBuilder();
                int cases = 0, forecasts = 0, turns = 0;
                void Trial(BossMove practice, Action<Duel> test)
                {
                    using var f = new Duel(db, items, book, practice);
                    test(f);
                    cases++;
                    forecasts += f.Forecasts;
                    turns += f.Battle.Turn;
                }

                Trial(None, f =>
                {
                    Check(f.Move == TwinCut && f.Incoming == 8, "장검 예고");
                    f.Play("bxx");
                    Check(f.Incoming == 4 && f.Risk == 0, "첫 베기 방어");
                    f.End();
                    Check(f.Move == Rush && f.Incoming == 10, "돌진 예고");
                    f.Play("xx");
                    Check(f.Incoming == 4, "찌르기 전환");
                    f.End();
                    Check(f.Move == Gate && f.Incoming == 16, "성문 예고");
                    f.Play("xxx");
                    Check(f.Incoming == 8, "성문 약화");
                    f.End();
                    Check(f.Move == Kindle && f.Incoming == 0, "점화 예고");
                    f.Play("bb");
                    Check(f.Hero.CurrentMp == 1 && f.Hero.CurrentBlock == 9 && f.Incoming == 0, "마나 1");
                    f.Play("b");
                    // 나무 방패를 같은 턴에 세 번 쓰면 방어도가 5, 4, 3씩 쌓인다.
                    Check(f.Hero.CurrentMp == 0 && f.Hero.CurrentBlock == 12 &&
                        f.Incoming == 16 && f.Risk == 4, "마나 0");
                    f.End();
                });
                Trial(None, f =>
                {
                    f.Weaken(121);
                    f.End();
                    Check(f.Move == Rush && !f.Room.IsSecondPhase(0), "121");
                    f.Weaken(120);
                    Check(!f.Room.IsSecondPhase(0), "전환 보류");
                    f.End();
                    Check(f.Move == Watch && f.Room.IsSecondPhase(0), "120");
                });
                void Pair(BossMove name, string path, int incoming, int heal = 0)
                {
                    Trial(name, f =>
                    {
                        f.Play(path);
                        Check(f.Incoming == incoming, $"{name} {path} 피해 {f.Incoming}/{incoming}");
                        int hp = f.Hp();
                        f.End();
                        Check(f.Hp() == hp + heal, $"{name} {path} 회복 {f.Hp() - hp}/{heal}");
                    });
                }
                Pair(Falling, "", 20);
                Pair(Falling, "b", 16);
                Pair(Falling, "1bx", 4);
                Pair(Memory, "", 10);
                Pair(Memory, "x", 14);
                Pair(Memory, "xx", 12);
                Pair(Memory, "1xx", 4);
                Pair(Prayer, "", 16, 12);
                Pair(Prayer, "1bb", 16);
                Pair(Watch, "bbb", 16);
                Pair(Watch, "x1", 0);
                Pair(Draw, "", 18);
                Pair(Draw, "bx", 14);
                Pair(Draw, "xxb", 4);
                Pair(Overlap, "xx", 22);
                Pair(Overlap, "xy", 16);
                Pair(Overlap, "xxx", 14);
                Pair(Overlap, "bbb", 22);
                Pair(Overlap, "xbb", 16);
                Pair(Muster, "", 10);
                Pair(Muster, "xx", 0);
                Pair(Muster, "xxx", 16);
                Pair(Brand, "", 18);
                Pair(Brand, "xxb", 12);
                Pair(Brand, "bxx", 4);
                Trial(Watch, f =>
                {
                    var lance = f.Room.UnitAt(1);
                    f.End();
                    Check(f.Turn.DelayedLance && lance == f.Room.UnitAt(1) && f.Incoming == 20, "다음 턴까지 남은 창");
                    f.Play("1");
                    Check(!f.Battle.CanTarget(1) && f.Incoming == 8, "창 저지");
                    f.End();
                });
                Trial(Rally, f =>
                {
                    Check(f.Room.UnitCount == 5 && f.Battle.Enemies.Count == 5 &&
                        Enumerable.Range(0, 5).All(f.Battle.CanTarget), "집결 슬롯");
                    int hp = f.Hp(), life = f.Hero.CurrentHp;
                    Check(f.Incoming == 12, "첫 집결");
                    f.End();
                    Check(f.Turn.Wave == 2 && f.Incoming == 30 && f.Hp() - hp == 10, "두 번째 집결");
                    f.End();
                    Check(life - f.Hero.CurrentHp == 42 && f.Hp() - hp == 20 && f.Move == TwinCut, "집결 총합");
                    Check(!Enumerable.Range(1, 4).Any(f.Battle.CanTarget), "기사단 퇴장");
                });
                Trial(Rally, f =>
                {
                    f.Play("x");
                    Check(f.Hp() == 120 && f.Hp(2) == 3 && !f.Turn.Intercepts, "로트 가로막기");
                    f.Play("x");
                    Check(f.Hp() < 120 && f.Hp(2) == 3, "두 번째 공격은 본체에 명중");
                    f.End();
                    Check(f.Turn.Intercepts, "다음 턴 가로막기");
                    f.Play("x");
                    Check(!f.Battle.CanTarget(2), "로트 처치");
                    f.End();
                });
                Trial(Rally, f =>
                {
                    f.Play("144");
                    Check(f.Incoming == 4 && !f.Battle.CanTarget(4), "장검과 지팡이 처치");
                    f.End();
                    f.Play("33b");
                    Check(f.Incoming == 4 && f.Hp() == 120 && f.Risk == 0, "대검 저지");
                    f.End();
                    Check(f.Move == Rush, "살아남은 로트");
                });

                // 네 무기 각각에서 2페이즈로 넘어간다. 집결 후 누구의 무기를 쥐는지에 따라
                // 첫 연계가 바뀌어도 한 바퀴에 여덟 기술이 한 번씩 나와야 한다.
                for (int opening = 0; opening < 4; opening++)
                    foreach (var route in new[] { ("", ""), ("144", "33b"), ("122", "44"), ("122", "33b") })
                        Trial(None, f =>
                        {
                            for (int n = 0; n < opening; n++)
                            {
                                f.Hero.AddBlock(100);
                                f.End();
                            }
                            f.Weaken(120);
                            var seen = new HashSet<BossMove>();
                            int waves = 0, cycles = 0;
                            for (int i = 0; i < 38; i++)
                            {
                                var previous = f.Turn;
                                f.Hero.AddBlock(100);
                                f.End();
                                if (f.Move == Rally)
                                {
                                    waves++;
                                    f.Play(waves == 1 ? route.Item1 : route.Item2);
                                }
                                if (previous.Move == Watch) Check(f.Move == TwinCut, "투창 후 장검");
                                if (!f.Turn.Linked) continue;
                                Check(previous.Arm == f.Move.Echo(), $"무기 인계 {previous.Arm}에서 {f.Move}");
                                Check(seen.Add(f.Move), $"이미 쓴 연계 {f.Move}, {f.Turn.Round}턴");
                                if (seen.Count != 8) continue;
                                seen.Clear();
                                cycles++;
                            }
                            Check(cycles == 2 && waves == 2, $"연계 {cycles}바퀴 집결 {waves}/2");
                        });

                // 화상은 적 턴의 첫 타격보다 먼저 처리된다. 표시와 실제 대상이 같은지 검사한다.
                Trial(Prayer, f =>
                {
                    f.Use(f.Torch, 1);
                    Check(f.Battle.CanTarget(1) && f.Hp(1) == 1, "잔영은 화상에 면역");
                    f.End();
                    Check(f.Hp() == 132, "직접 때리지 않은 지팡이의 기도");
                });
                Trial(Rally, f =>
                {
                    f.Use(f.Hammer, 3);
                    f.End();
                    f.Use(f.Torch, 3);
                    Check(f.Battle.CanTarget(3) && f.Hp(3) == 4 && f.Incoming == 12 &&
                        f.Room.PreviewDamage(3) == 0, "낙하 전 대검 화상");
                    f.End();
                    Check(f.Hero.CurrentHp == 76 && f.Hp() == 140, "대검은 화상으로 소멸");
                });
                Trial(Draw, f =>
                {
                    f.Weaken(4);
                    f.Use(f.Torch);
                    Check(f.Risk == 0 && f.Room.PreviewDamage(0) == 0 && f.Hp() == 4 &&
                        !f.Battle.Finished, "행동 전 화상 예고");
                    f.End();
                    Check(f.Battle.Phase == BattlePhase.Won && f.Endings == 1 && f.Deaths == 1, "화상 승리");
                });
                Trial(Rally, f =>
                {
                    f.Use(f.Pierce);
                    Check(f.Hp(2) == 4 && f.Hp() == 120 && !f.Turn.Intercepts, "관통 가로막기");
                    f.Use(f.Torch, 2);
                    Check(f.Incoming == 8, "로트 화상");
                    f.End();
                    Check(!f.Battle.CanTarget(2) && !f.Turn.Intercepts, "로트 재등장 금지");
                    Check(f.Main.AddStagger(10) && f.Risk == 0, "집결 기절");
                    f.End();
                    Check(f.Main.Exposed && f.Hero.CurrentHp == 92 && f.Hp() == 130, "집결 도중 기절");
                    Check(!Enumerable.Range(1, 4).Any(f.Battle.CanTarget), "기절로 기사단 해산");
                });

                void Route(string style, int last, int life, int boss)
                {
                    Trial(None, f =>
                    {
                        string[] plan = style.Split(' ');
                        var trace = new StringBuilder();
                        for (int i = 0; i < last && !f.Battle.Finished; i++)
                        {
                            string route = plan[i % plan.Length];
                            trace.Append($"{i+1} {f.Move} {route} ");
                            f.Play(route);
                            if (!f.Battle.Finished) f.End();
                            trace.Append($"{f.Hero.CurrentHp}/{f.Hp()} ");
                        }
                        Check(f.Battle.Finished && f.Battle.Turn == last && f.Hero.CurrentHp == life &&
                            f.Hp() == boss && f.Endings == 1, $"경로 불일치 {style} {trace}");
                        notes.AppendLine($"{style} {last}턴 모험가 {life} 베른 {boss}");
                    });
                }
                Route("xxx", 12, 0, 44);
                Route("xxb", 19, 0, 31);
                Route("bxx xxb xxx xx bxx xxb xxx xx bxx 1xx xxx 144 33b xxb xxb xxx 1bx xx bxx x", 20, 68, 0);
                Route("", 11, 0, 240);

                return $"베른 {cases}전 · {turns}턴 · 장비 예측 {forecasts}회\n" + notes;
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

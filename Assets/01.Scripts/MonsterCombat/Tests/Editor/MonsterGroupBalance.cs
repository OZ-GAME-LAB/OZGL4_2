using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OZGL4.Monsters;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OZGL4.MonsterTest.Editor
{
    public static class MonsterGroupBalance
    {
        const int Trials = 1000, TurnLimit = 100, Seed = 1214000;

        [MenuItem("Tools/Monster/Measure Group Balance", true)]
        static bool Available() => Application.isPlaying && Object.FindFirstObjectByType<MonsterMapMotionTest>();

        [MenuItem("Tools/Monster/Measure Group Balance")]
        public static void Run()
        {
            var map = Object.FindFirstObjectByType<MonsterMapMotionTest>();
            if (!map || map.Busy || map.Encounter == null) throw new InvalidOperationException("Map Battle Motion 준비 후 실행하세요.");
            var lines = new List<string> { "group,attack,seed,trials,wins,losses,timeout,meanTurns,meanHP,zeroMpTurns,forecasts" };
            foreach (var group in map.Groups)
            {
                var root = new GameObject("Balance fixture") { hideFlags = HideFlags.HideAndDontSave };
                root.SetActive(false);
                try
                {
                    var team = group.Resolve(3).Select((asset, i) => new MonsterTurnPlanner(
                        Object.Instantiate(asset, root.transform).GetComponent<MonsterUnit>(), DataManager.Instance, group.ids[i])).ToArray();
                    foreach (int attack in new[] { map.Attack, MonsterTestReceiver.Attack }.Distinct())
                        lines.Add(Measure(group.id, team, attack));
                }
                finally { Object.DestroyImmediate(root); }
            }
            var path = Path.GetFullPath("Library/MonsterGroupBalance.csv");
            File.WriteAllLines(path, lines);
            Debug.Log($"[BAL] PASS {(lines.Count-1)*Trials} trials {path}");
        }

        // 동일 시드로 물리 공격만 반복해 공격 수치 차이를 분리한다. 아이템 효과는 가정하지 않는다.
        static string Measure(int id, MonsterTurnPlanner[] team, int attack)
        {
            int wins = 0, losses = 0, turns = 0, hp = 0, locked = 0, forecasts = 0;
            for (int i = 0; i < Trials; i++)
            {
                var random = new System.Random(Seed+i);
                var hero = new MonsterTestReceiver();
                using var battle = new MonsterActionResolver(team, hero, () => (float)random.NextDouble());
                battle.Restart();
                for (int turn = 1; turn <= TurnLimit; turn++)
                {
                    turns++;
                    if (hero.Mana == 0) locked++;
                    int Living() => Array.FindIndex(team, s => !s.Unit.IsDead);
                    while (Living() >= 0 && hero.Spend())
                        battle.Hit(battle.Taunt >= 0 ? battle.Taunt : Living(), attack, false);
                    if (Living() < 0) { wins++; break; }
                    int before = hero.Hp;
                    int expected = Math.Min(before, battle.Incoming());
                    while (hero.Hp > 0 && battle.Next() is { } step)
                        if (!battle.Impact(step) || battle.Impact(step)) throw new InvalidOperationException("중복 적중");
                    forecasts++;
                    if (before-hero.Hp != expected)
                        throw new InvalidOperationException($"예고 불일치 {id} seed={Seed+i} turn={turn}");
                    if (hero.Hp == 0) { losses++; break; }
                    hero.Refill();
                    battle.CompleteRound();
                }
                hp += hero.Hp;
            }
            return FormattableString.Invariant($"{id},{attack},{Seed},{Trials},{wins},{losses},{Trials-wins-losses},{turns/(double)Trials:F3},{hp/(double)Trials:F3},{locked},{forecasts}");
        }
    }
}

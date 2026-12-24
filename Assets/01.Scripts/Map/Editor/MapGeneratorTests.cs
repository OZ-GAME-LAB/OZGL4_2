// 2026-12-21 한승범 | 추가: 지도 생성 자동 테스트 (Window > General > Test Runner > EditMode 에서 실행)
// 테스트 패키지가 이 폴더의 스크립트를 테스트로 인식하지 않으면 이 파일 전체가 컴파일에서 빠진다 (에러 없음).
// 그때는 Tools > Map > 맵 미리보기 창의 "여러 판 검사" 버튼으로 같은 검사를 할 수 있다.
#if UNITY_INCLUDE_TESTS
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;

namespace Dungeon.Tests
{
    public class MapGeneratorTests
    {
        const int SeedCount = 1000;

        /// <summary>지도 전체를 글자로 바꾼다. 같은 글자 = 같은 지도</summary>
        static string Signature(MapData map)
        {
            var sb = new StringBuilder();
            foreach (var floor in map.Floors)
                foreach (var node in floor)
                {
                    sb.Append(node.Floor).Append(':').Append(node.Lane).Append(':').Append((int)node.Type).Append('>');
                    foreach (var next in node.Next) sb.Append(next.Lane).Append(',');
                    sb.Append('|');
                }
            return sb.ToString();
        }

        /// <summary>시드 여러 개로 지도를 만들어 검사하고, 실패한 시드를 최대 5개까지 메시지로 보여 준다</summary>
        static void AssertAllValid(MapRules rules, int seedCount)
        {
            var failures = new List<string>();
            int failedMaps = 0;
            for (int seed = 0; seed < seedCount; seed++)
            {
                var problems = MapValidator.Validate(MapGenerator.Generate(seed, rules), rules);
                if (problems.Count == 0) continue;
                failedMaps++;
                if (failures.Count < 5) failures.Add($"시드 {seed}: {problems[0]} (외 {problems.Count - 1}건)");
            }
            if (failedMaps > 0)
                Assert.Fail($"{seedCount}판 중 {failedMaps}판 규칙 위반\n" + string.Join("\n", failures));
        }

        [Test]
        public void 스토리_첫_전투가_끝나면_2층에서_길을_고른다()
        {
            var rules = new MapRules();
            for (int seed = 0; seed < 100; seed++)
            {
                var story = MapGenerator.Generate(seed, rules, storyStart: true);
                Assert.IsEmpty(MapValidator.Validate(story, rules), $"시드 {seed}");
                Assert.AreEqual(1, story.Floors[0].Count);
                var first = story.Floors[0][0];
                Assert.AreEqual(NodeType.Fight, first.Type);
                Assert.AreEqual(rules.columns / 2, first.Lane);
                Assert.That(first.Next.Count, Is.InRange(2, 3));
                CollectionAssert.AreEquivalent(story.Floors[1], first.Next);
                Assert.GreaterOrEqual(MapGenerator.Generate(seed, rules).Floors[0].Count, 2);
            }
        }

        [Test]
        public void 같은_시드면_같은_지도()
        {
            var rules = new MapRules();
            for (int seed = 0; seed < 50; seed++)
                Assert.AreEqual(Signature(MapGenerator.Generate(seed, rules)),
                                Signature(MapGenerator.Generate(seed, rules)), $"시드 {seed}");
        }

        [Test]
        public void 다른_시드면_대부분_다른_지도()
        {
            var rules = new MapRules();
            var unique = new HashSet<string>();
            for (int seed = 0; seed < 100; seed++) unique.Add(Signature(MapGenerator.Generate(seed, rules)));
            Assert.GreaterOrEqual(unique.Count, 95, "시드가 달라도 같은 지도가 너무 많이 나온다");
        }

        [Test]
        public void 기본_규칙_1000판_모두_통과()
        {
            AssertAllValid(new MapRules(), SeedCount);
        }

        // 층 수, 중간 보스 층, 열 수, 길 수, 보스 Lane
        [TestCase(15, 5, 7, 6, 3, TestName = "규칙 변경: 기본값")]
        [TestCase(15, 7, 7, 6, 3, TestName = "규칙 변경: 중간 보스 7층")]
        [TestCase(10, 5, 5, 3, 2, TestName = "규칙 변경: 10층, 5열, 길 3개")]
        [TestCase(15, 20, 7, 6, 3, TestName = "규칙 변경: 중간 보스 없음")]
        [TestCase(15, 5, 3, 6, 3, TestName = "규칙 변경: 3열 (보스 Lane 자동 보정)")]
        [TestCase(15, 5, 7, 1, 3, TestName = "규칙 변경: 길 1개")]
        [TestCase(15, 5, 9, 8, 4, TestName = "규칙 변경: 9열, 길 8개")]
        [TestCase(15, 2, 7, 6, 3, TestName = "규칙 변경: 중간 보스 2층")]
        public void 규칙을_바꿔도_통과(int floorCount, int midBoss, int columns, int pathCount, int bossLane)
        {
            var rules = new MapRules
            {
                floorCount = floorCount,
                midBossFloorNumber = midBoss,
                columns = columns,
                pathCount = pathCount,
                bossLane = bossLane,
            };
            AssertAllValid(rules, 300);
        }

        [Test]
        public void 휴식_상점이_많아도_규칙을_지킨다()
        {
            var rules = new MapRules { fightWeight = 1f, randomWeight = 1f, restWeight = 100f, shopWeight = 100f };
            AssertAllValid(rules, 300);
        }

        [Test]
        public void 중간_보스는_규칙의_층에_있다()
        {
            var rules = new MapRules();
            var map = MapGenerator.Generate(1, rules);
            var floor = map.Floors[rules.midBossFloorNumber - 1];
            Assert.AreEqual(1, floor.Count);
            Assert.AreEqual(NodeType.MidBoss, floor[0].Type);
        }

        [Test]
        public void 기본_지도에는_일반_칸과_보스만_나온다()
        {
            var rules = new MapRules();
            var seen = new HashSet<NodeType>();
            for (int seed = 0; seed < 200; seed++)
                foreach (var floor in MapGenerator.Generate(seed, rules).Floors)
                    foreach (var node in floor) seen.Add(node.Type);

            // 투기장과 엘리트는 기본 지도를 만든 뒤 무한 모드의 ChallengePaths가 배치한다.
            CollectionAssert.AreEquivalent(new[] {
                NodeType.Fight, NodeType.Random, NodeType.Rest, NodeType.Shop, NodeType.MidBoss, NodeType.FinalBoss
            }, seen);
        }

        [Test]
        public void 평균_칸_수가_기대_범위()
        {
            var rules = new MapRules();
            long total = 0;
            for (int seed = 0; seed < SeedCount; seed++) total += MapValidator.Collect(MapGenerator.Generate(seed, rules)).NodeCount;
            float average = (float)total / SeedCount;
            // Python 시뮬레이션 5,000판 평균 약 55칸
            Assert.That(average, Is.InRange(40f, 70f), $"평균 {average:0.0}칸");
        }

        // ── 검사기 자체가 문제를 잡아내는지 (일부러 망가뜨린 지도) ──

        [Test]
        public void 검사기는_고정_층_위반을_잡는다()
        {
            var rules = new MapRules();
            var map = MapGenerator.Generate(7, rules);
            map.Floors[0][0].Type = NodeType.Shop;   // 1층은 전부 전투여야 한다
            Assert.IsNotEmpty(MapValidator.Validate(map, rules));
        }

        [Test]
        public void 검사기는_막다른_길을_잡는다()
        {
            var rules = new MapRules();
            var map = MapGenerator.Generate(7, rules);
            map.Floors[2][0].Next.Clear();
            Assert.IsNotEmpty(MapValidator.Validate(map, rules));
        }

        [Test]
        public void 검사기는_엇갈린_선을_잡는다()
        {
            var rules = new MapRules();
            var map = MapGenerator.Generate(7, rules);
            // 7층은 중간 보스 한 칸이다. 일반 층에서 대각선 두 개를 그릴 자리를 찾는다.
            for (int f = 0; f + 1 < map.FloorCount; f++)
            {
                var floor = map.Floors[f];
                var above = map.Floors[f + 1];
                for (int i = 0; i + 1 < floor.Count; i++)
                {
                    var left = floor[i];
                    var right = floor[i + 1];
                    if (right.Lane != left.Lane + 1) continue;
                    var upLeft = above.Find(n => n.Lane == left.Lane);
                    var upRight = above.Find(n => n.Lane == right.Lane);
                    if (upLeft == null || upRight == null) continue;
                    left.Next.Add(upRight);
                    right.Next.Add(upLeft);
                    Assert.IsTrue(MapValidator.Validate(map, rules).Exists(error => error.Contains("엇갈림")));
                    return;
                }
            }
            Assert.Fail("이 시드에서는 X자 선을 만들 자리가 없음");
        }
    }
}
#endif

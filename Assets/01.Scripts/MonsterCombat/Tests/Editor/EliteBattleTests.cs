using System;
using System.Linq;
using OZGL4.Monsters;
using UnitType = global::OZGL4.Monsters.MonsterType;
using UnityEditor;
using UnityEngine;

namespace OZGL4.MonsterTest
{
    public static class EliteBattleTests
    {
        private const string PrefabFolder = "Assets/02.Prefabs/MonsterTest/Legacy/";

        [MenuItem("Tools/Monster/Verify Elite Battle Logic")]
        public static void Run()
        {
            using var fixture = new Fixture();
            VerifySteal(fixture);
            VerifyCurse(fixture);
            VerifyBuff(fixture);
            VerifyWeights(fixture);
            VerifyHeal(fixture);
            VerifyTauntAndManaBurn(fixture);
            VerifyTurnLifecycle(fixture);
            VerifyExternalDamage(fixture);
            VerifyContact();
            Debug.Log("EliteBattleTests passed.");
        }

        private static void VerifyExternalDamage(Fixture fixture)
        {
            var battle = fixture.Create();
            Resolve(battle, EliteMove.Wait);
            fixture.Physical.TakeDamage(int.MaxValue);
            Require(battle.PlayerGold == 20 && battle.StolenGold == 0 &&
                battle.Target == fixture.Magic, "외부 처치 후 골드 회수와 대상 갱신");
            battle.Restart(UnitType.Support, false);
            Require(battle.PreviewDamage(battle.Enemies[1], out int bonus) == 14 && bonus == 4,
                "마법형 강화 예고");
            Resolve(battle, EliteMove.Wait);
            fixture.Support.TakeDamage(int.MaxValue);
            Require(!battle.Enemies[0].IsBuffed, "외부 처치 후 강화 해제");
            battle.Restart(UnitType.Magic, false);
            Require(battle.PreviewDamage(battle.Enemies[0], out _) == 18, "취약 예고");
            using var turn = battle.Play(EliteMove.Wait).GetEnumerator();
            Require(turn.MoveNext(), "적 행동 시작");
            foreach (var enemy in battle.Enemies) enemy.Unit.TakeDamage(int.MaxValue);
            Require(turn.Current.Apply() == 0 && !turn.MoveNext() && battle.HasWon &&
                battle.Events.Count(e => e.Kind == "won") == 1 && !battle.IsVulnerable, "적중 전 외부 전멸");
        }

        private static void VerifyContact()
        {
            var target = new Bounds(new Vector3(5, 0, 2), Vector3.one);
            foreach (float width in new[] { .7f, 1f, 1.4f })
            {
                var body = new Bounds(Vector3.zero, new Vector3(width, 1, 1));
                Vector3 offset = MonsterContact.Offset(body, target);
                Require(Mathf.Approximately(offset.x + body.extents.x, target.min.x) &&
                    offset.y == 0, "크기별 근접 접촉");
            }
            Require(MonsterContact.Offset(target, target) == Vector3.zero, "접촉 시 추가 이동 금지");
        }

        private static void VerifySteal(Fixture fixture)
        {
            EliteBattle battle = fixture.Create();
            Require(battle.Target == fixture.Physical && battle.PlayerGold == 20, "물리형 시연 초기 상태");
            Require(battle.PreviewHp(false) == 90 && battle.PreviewHp(true) == 95, "방어 전후 예상 HP");
            using (var turn = battle.Play(EliteMove.Wait).GetEnumerator())
            {
                Require(turn.MoveNext(), "탈취 단계 시작");
                EliteStep step = turn.Current;
                Require(step.Action == EliteAction.Steal && battle.PlayerGold == 20, "적중 전 골드 유지");
                Require(battle.IsBusy && !battle.Select(fixture.Magic) &&
                    !battle.Play(EliteMove.Wait).Any(), "행동 중 재입력 차단");
                Require(step.Apply() == 5 && step.Apply() == 5 && battle.PlayerGold == 15, "탈취 중복 적용 차단");
                while (turn.MoveNext())
                    turn.Current.Apply();
            }
            Require(battle.Round == 2 && battle.PlayerHp == 90 && battle.StolenGold == 5, "탈취 다음 라운드");

            battle.Restart(UnitType.Physical, false);
            Resolve(battle, EliteMove.Guard);
            Require(battle.PlayerGold == 20 && battle.StolenGold == 0 &&
                battle.PlayerHp == 95 && !battle.PlayerGuarding, "방어로 탈취 차단");

            battle = fixture.Create(random: new SequenceRandom(99, 55, 55));
            for (int i = 0; i < 5; i++)
                Resolve(battle, EliteMove.Wait);
            Require(battle.PlayerGold == 0 && battle.StolenGold == 20, "골드 0 하한");
            Require(battle.PreviewAttack(EliteMove.MagicAttack) == 21, "물리형 마법 약점");
            for (int i = 0; i < 3; i++)
                Resolve(battle, EliteMove.MagicAttack);
            Require(fixture.Physical.IsDead && battle.PlayerGold == 20 &&
                battle.StolenGold == 0 && battle.Target == fixture.Magic, "탈취한 골드 회수");
        }

        private static void VerifyCurse(Fixture fixture)
        {
            EliteBattle battle = fixture.Create(UnitType.Magic);
            Require(battle.PreviewHp(false) == 73, "낙인 뒤 같은 턴 피해 예고");
            Resolve(battle, EliteMove.Wait);
            Require(battle.IsVulnerable && battle.PlayerHp == 73, "낙인 적용과 피해 증가");
            int guardedHp = battle.PreviewHp(true);
            Resolve(battle, EliteMove.Guard);
            Require(guardedHp == 66 && battle.PlayerHp == guardedHp &&
                !battle.IsVulnerable && battle.Events.Any(item => item.Kind == "curseExpired"), "낙인 만료와 방어 피해");

            battle.Restart(UnitType.Magic, false);
            Require(battle.PreviewAttack(EliteMove.PhysicalAttack) == 21, "마법형 물리 약점");
            Resolve(battle, EliteMove.PhysicalAttack);
            Require(fixture.Magic.CurrentHp == 23 && !battle.IsVulnerable &&
                battle.PlayerHp == 82 && battle.Events.Any(item => item.Kind == "interrupt"), "물리 공격으로 낙인 차단");

            battle = fixture.Create(UnitType.Magic, new SequenceRandom(20, 90, 55));
            Resolve(battle, EliteMove.Wait);
            Resolve(battle, EliteMove.Wait);
            Require(battle.IsVulnerable && battle.PlayerHp == 64, "연속 낙인 지속 시간 갱신");
        }

        private static void VerifyBuff(Fixture fixture)
        {
            EliteBattle battle = fixture.Create(UnitType.Support);
            Require(battle.PreviewHp(false) == 86, "강화 뒤 같은 턴 피해 예고");
            Resolve(battle, EliteMove.Wait);
            Require(battle.PlayerHp == 86 && battle.Enemies[0].IsBuffed &&
                !battle.Enemies[1].IsBuffed && !battle.Enemies[2].IsBuffed, "아군별 강화 적용과 소모");
            Resolve(battle, EliteMove.Wait);
            Require(battle.PlayerHp == 64 && !battle.Enemies[0].IsBuffed, "다음 공격에서 남은 강화 소모");

            battle.Restart(UnitType.Support, false);
            Resolve(battle, EliteMove.MagicAttack);
            Require(battle.PlayerMana == 2 && battle.PlayerHp == 90 &&
                battle.Enemies.All(enemy => !enemy.IsBuffed) &&
                battle.Events.Any(item => item.Kind == "interrupt"), "마법 공격으로 강화 차단");

            battle = fixture.Create(UnitType.Support, new SequenceRandom(55, 55, 90));
            Resolve(battle, EliteMove.Wait);
            Resolve(battle, EliteMove.Wait);
            Require(battle.Enemies[0].IsBuffed && battle.Enemies[1].IsBuffed, "공격 없이 강화 유지");
            for (int i = 0; i < 4; i++)
                Resolve(battle, EliteMove.PhysicalAttack);
            Require(fixture.Support.IsDead && battle.Enemies.All(enemy => !enemy.IsBuffed), "버퍼형 처치 시 잔여 강화 해제");
        }

        private static void VerifyWeights(Fixture fixture)
        {
            EliteBattle battle = fixture.Create(random: new SequenceRandom(19, 20, 54, 55, 79, 80, 99, 0, 20));
            Require(battle.Weighted && HasIntents(battle, EliteAction.Taunt, EliteAction.MagicAttack, EliteAction.PhysicalAttack), "가중치 0~54 구간");
            Resolve(battle, EliteMove.Wait);
            Require(HasIntents(battle, EliteAction.Guard, EliteAction.Guard, EliteAction.Buff), "가중치 55~80 경계");
            Resolve(battle, EliteMove.Wait);
            Require(HasIntents(battle, EliteAction.Steal, EliteAction.ManaBurn, EliteAction.PhysicalAttack), "가중치 99와 0 경계");
        }

        private static void VerifyHeal(Fixture fixture)
        {
            EliteBattle battle = fixture.Create(random: new SequenceRandom(55, 55, 0));
            Require(battle.Enemies[2].Intent == EliteAction.PhysicalAttack, "회복 대상 없으면 공격");
            Require(battle.Select(fixture.Magic), "회복 테스트 대상 선택");
            Resolve(battle, EliteMove.PhysicalAttack);
            Require(fixture.Magic.CurrentHp == 33 && battle.PlayerHp == 100, "피해 이후 회복 선택");
            battle.Select(fixture.Physical);
            Resolve(battle, EliteMove.MagicAttack);
            Require(fixture.Physical.CurrentHp == 42 && fixture.Magic.CurrentHp == 43, "HP가 가장 많이 줄어든 아군 우선");
            Resolve(battle, EliteMove.MagicAttack);
            Require(fixture.Physical.CurrentHp == 42 && fixture.Magic.CurrentHp == 43, "회복 후보 재평가");
        }

        private static void VerifyTauntAndManaBurn(Fixture fixture)
        {
            EliteBattle battle = fixture.Create(UnitType.Magic, new SequenceRandom(0, 55, 55, 55, 55, 55));
            Resolve(battle, EliteMove.Wait);
            Require(battle.Target == fixture.Physical && battle.IsTaunted && !battle.Select(fixture.Magic), "다음 턴 물리형 도발");
            Resolve(battle, EliteMove.Wait);
            Require(!battle.IsTaunted && battle.Select(fixture.Magic), "도발 지속 종료");

            battle = fixture.Create(random: new SequenceRandom(55, 0, 55));
            Resolve(battle, EliteMove.Wait);
            Require(battle.PlayerMana == 2 && battle.PlayerHp == 100, "마나번은 마나만 감소");
            for (int i = 0; i < 4; i++)
                Resolve(battle, EliteMove.Wait);
            Require(battle.PlayerMana == 0 && !battle.CanPlay(EliteMove.MagicAttack), "마나 0 하한 및 마법 공격 비활성");
        }

        private static void VerifyTurnLifecycle(Fixture fixture)
        {
            EliteBattle battle = fixture.Create(random: new SequenceRandom(55, 55, 55));
            EliteStep canceled;
            using (var turn = battle.Play(EliteMove.MagicAttack).GetEnumerator())
            {
                Require(turn.MoveNext(), "플레이어 투사체 단계");
                canceled = turn.Current;
            }
            Require(canceled.Apply() == 0 && !battle.IsBusy && battle.Round == 1 &&
                battle.PlayerMana == 3 && fixture.Physical.CurrentHp == 52, "취소된 타격의 지연 호출 차단");

            for (int i = 0; i < 30 && !battle.IsOver; i++)
                Resolve(battle, EliteMove.PhysicalAttack);
            Require(battle.HasWon && battle.Target == null && !battle.CanPlay(EliteMove.Wait)
                && battle.Events.Count == 16, "사망 자동 대상 선택과 승리");

            battle = fixture.Create(random: new SequenceRandom(20, 20, 20));
            for (int i = 0; i < 4; i++)
                Resolve(battle, EliteMove.Wait);
            Require(battle.HasLost && battle.PlayerHp == 0 &&
                battle.Events[0].Kind == "lost" && battle.Events[1].Actor == "마법형", "패배 직후 나머지 행동 중단");
        }

        private static bool HasIntents(EliteBattle battle, params EliteAction[] intents) =>
            battle.Enemies.Select(enemy => enemy.Intent).SequenceEqual(intents);

        private static void Resolve(EliteBattle battle, EliteMove move)
        {
            foreach (EliteStep step in battle.Play(move))
                step.Apply();
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException("엘리트 전투 검증 실패 · " + message);
        }

        private sealed class Fixture : IDisposable
        {
            private readonly GameObject root = new GameObject("Elite Battle Test Fixture");
            private readonly MonsterUnit[] units;

            public MonsterUnit Physical => units[0];
            public MonsterUnit Magic => units[1];
            public MonsterUnit Support => units[2];

            public Fixture()
            {
                root.hideFlags = HideFlags.HideAndDontSave;
                root.SetActive(false);
                try
                {
                    units = new[] { Load("Physical", 52, 12), Load("Magic", 44, 10), Load("Support", 48, 6) };
                }
                catch
                {
                    Dispose();
                    throw;
                }
            }

            private EliteBattle active;

            public EliteBattle Create(UnitType focus = UnitType.Physical, System.Random random = null)
            {
                active?.Dispose();
                return active = new EliteBattle(units, focus, random != null, random);
            }

            private MonsterUnit Load(string name, int maxHp, int attack)
            {
                string path = PrefabFolder + "Elite" + name + "Monster.prefab";
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Require(asset != null, path);
                var unit = UnityEngine.Object.Instantiate(asset, root.transform).GetComponent<MonsterUnit>();
                Require(unit != null && unit.MaxHp == maxHp && unit.AttackDamage == attack, name + " 프리팹 스탯");
                return unit;
            }

            public void Dispose()
            {
                active?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private sealed class SequenceRandom : System.Random
        {
            private readonly int[] rolls;
            private int index;

            public SequenceRandom(params int[] rolls) => this.rolls = rolls;

            public override int Next(int maxValue) => rolls[index++ % rolls.Length];
        }
    }
}

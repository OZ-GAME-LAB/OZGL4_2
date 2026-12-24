#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using OZGL4.Monsters;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace OZGL4.MonsterTest
{
    // 전용 메뉴의 플레이 세션에서만 사용한다. 씬에 저장된 스포너와 버튼 설정은 유지한다.
    public sealed partial class MonsterMapMotionTest : MonoBehaviour, IPartyGold
    {
        public MonsterEncounter Encounter { get; private set; }
        public bool Busy { get; private set; }
        public int Gold { get; private set; }
        public PlayerStatus Player { get; private set; }
        public MonsterSpawner Spawner { get; private set; }
        public MonsterGroupFixture[] Groups { get; private set; }
        public int Attack { get; private set; }
        public int Block { get; private set; }
        public int Selected { get; private set; }
        MonsterMotion motion;
        Transform[] points;
        Collider target;
        MonsterGroupFixture current;
        bool guarded, weighted;
        string last;

        IEnumerator Start()
        {
            yield return null;
            var flow = FindFirstObjectByType<GameFlow>();
            flow.NewGame();
            var ui = FindFirstObjectByType<GameLab.UI.UiShowcase>();
            if (ui) ui.Park();
            // 테스트가 직접 편성을 만들기 때문에 팀 전투를 중복 시작하지 않고 무대만 연다.
            flow.ShowArenaStage();
            yield return null;
            var demo = FindFirstObjectByType<BattleDemo>(FindObjectsInactive.Include);
            using var refs = new SerializedObject(demo);
            var original = (MonsterSpawner)refs.FindProperty("monsterSpawner").objectReferenceValue;
            Player = (PlayerStatus)refs.FindProperty("_playerStatus").objectReferenceValue;
            target = Player.GetComponentInChildren<Collider>();
            Block = refs.FindProperty("blockAmount").intValue;
            Attack = refs.FindProperty("attack").intValue;
            var button = (Button)refs.FindProperty("turnEndButton").objectReferenceValue;
            if (button && button.GetComponentInParent<Canvas>(true) is Canvas controls)
                controls.gameObject.SetActive(false);
            foreach (var field in new[] { "enemyBar", "playerBar" })
                if (refs.FindProperty(field).objectReferenceValue is OverheadHealthBar bar)
                    bar.gameObject.SetActive(false);

            using var source = new SerializedObject(original);
            var positions = source.FindProperty("points");
            points = positions.arraySize > 0 ? Enumerable.Range(0, positions.arraySize)
                .Select(i => (Transform)positions.GetArrayElementAtIndex(i).objectReferenceValue).ToArray()
                : original.transform.Cast<Transform>().ToArray();
            original.Clear();
            Spawner = gameObject.AddComponent<MonsterSpawner>();
            motion = gameObject.AddComponent<MonsterMotion>();
            Groups = MonsterGroupFixture.Read();
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR" }, 18);
            Load(false, false);
        }

        public void Load(bool elite, bool weights) => Load(MonsterGroupFixture.Trio(elite), weights);

        public void Load(MonsterGroupFixture group, bool weights)
        {
            var prefabs = group.Resolve(points.Length);
            var data = DataManager.Instance;
            var plans = group.ids.Select((id, i) =>
                new MonsterActionSource(data, id, prefabs[i].GetComponent<MonsterUnit>())).ToArray();
            if (points.Take(plans.Length).Any(p => !p)) throw new InvalidOperationException("스폰 위치 누락");
            Close();
            current = group;
            weighted = weights;
            using var config = new SerializedObject(Spawner);
            var list = config.FindProperty("prefabs");
            var ids = config.FindProperty("monsterIds");
            var locations = config.FindProperty("points");
            list.arraySize = ids.arraySize = locations.arraySize = plans.Length;
            for (int i = 0; i < plans.Length; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = prefabs[i];
                ids.GetArrayElementAtIndex(i).intValue = group.ids[i];
                locations.GetArrayElementAtIndex(i).objectReferenceValue = points[i];
            }
            config.ApplyModifiedPropertiesWithoutUndo();
            Player.ResetStatus();
            Gold = 20;
            guarded = false;
            Selected = 0;
            Spawner.Spawn();
            Encounter = new MonsterEncounter(Spawner.Spawned, data, Player, this,
                weights ? null : FixedAttacks(plans));
            Encounter.Log += message => last = message;
            last = "위 카드를 눌러 대상을 선택하세요.";
        }

        // 공격 고정은 생존 개체가 줄어도 해당 개체의 공격 구간을 사용한다.
        Func<float> FixedAttacks(MonsterActionSource[] plans)
        {
            var rolls = plans.Select(p => Enumerable.Range(0, p.Record.TotalWeight)
                .Select(n => (n + .5f) / p.Record.TotalWeight)
                .First(v => p.Pick(v).key == MonsterActionKey.Attack)).ToArray();
            int next = 0;
            return () =>
            {
                for (int i = 0; i < rolls.Length; i++)
                {
                    int index = next;
                    next = (next + 1) % rolls.Length;
                    if (!Spawner.Spawned[index].Unit.IsDead) return rolls[index];
                }
                throw new InvalidOperationException("행동할 개체가 없습니다.");
            };
        }

        public bool Select(int index)
        {
            if (Busy || Encounter == null || Encounter.Finished || index < 0 || index >= Spawner.Spawned.Count ||
                Spawner.Spawned[index].Unit.IsDead || (Encounter.ForcedTarget >= 0 && Encounter.ForcedTarget != index)) return false;
            Selected = index;
            return true;
        }

        void Refresh()
        {
            Spawner.RefreshHealthBars();
            foreach (var entry in Spawner.Spawned)
                if (entry.Unit.IsDead) entry.Unit.HideDefeated();
            if (Encounter.Finished) return;
            if (Encounter.ForcedTarget >= 0) Selected = Encounter.ForcedTarget;
            else if (Spawner.Spawned[Selected].Unit.IsDead)
                Selected = Enumerable.Range(0, Spawner.Spawned.Count).First(i => !Spawner.Spawned[i].Unit.IsDead);
        }

        bool Ready => !Busy && Encounter != null && !Encounter.Finished && Player.CanUseMp(1);

        public bool Strike(bool magic)
        {
            if (!Ready || !Encounter.TryHit(Selected, Attack, magic, out _)) return false;
            Player.UseMp(1);
            Refresh();
            return true;
        }

        public bool Defend()
        {
            if (!Ready) return false;
            Player.UseMp(1);
            Player.AddBlock(Block);
            guarded = true;
            return true;
        }

        public void Play(bool defend)
        {
            if (Busy || Encounter == null || Encounter.Finished || !target || (defend && !Defend())) return;
            if (!Encounter.BeginEnemyTurn(guarded)) return;
            Busy = true;
            StartCoroutine(RunTurn());
        }

        IEnumerator RunTurn()
        {
            yield return motion.PlayTurn(Encounter, target, Refresh);
            if (!Encounter.Finished && target)
            {
                Player.RefillMp();
                Player.ResetBlock();
                if (!Encounter.AfterPlayerRefill()) throw new InvalidOperationException("적 턴 미완료");
                guarded = false;
            }
            Refresh();
            Busy = false;
        }

        public int WithdrawUpTo(int amount)
        {
            int result = Mathf.Min(amount, Gold);
            Gold -= result;
            return result;
        }

        public void Deposit(int amount) => Gold += amount;

        void Close()
        {
            StopAllCoroutines();
            if (motion) motion.Cancel();
            Busy = false;
            Encounter?.Dispose();
            Encounter = null;
            if (Spawner) Spawner.Clear();
        }

        void OnDisable() => Close();
        void OnDestroy() { if (font) Destroy(font); }
    }
}
#endif

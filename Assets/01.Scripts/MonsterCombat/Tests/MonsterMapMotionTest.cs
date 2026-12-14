#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OZGL4.Monsters;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace OZGL4.MonsterTest
{
    // 전용 메뉴로 진입한 Play 세션에서만 생성한다. 공용 버튼의 바인딩은 변경하지 않는다.
    public sealed class MonsterMapMotionTest : MonoBehaviour, IPartyGold
    {
        public MonsterEncounter Encounter { get; private set; }
        public bool Busy { get; private set; }
        public int Gold { get; private set; }
        MonsterMotion motion;
        MonsterSpawner spawner;
        GameFlow flow;
        PlayerStatus player;
        Collider target;
        GameObject controls, legacyBar;
        Font font;
        int guard;
        bool elite, weighted;
        string last;

        IEnumerator Start()
        {
            yield return null;
            var demo = FindFirstObjectByType<BattleDemo>();
            flow = FindFirstObjectByType<GameFlow>();
            var refs = new SerializedObject(demo);
            spawner = (MonsterSpawner)refs.FindProperty("monsterSpawner").objectReferenceValue;
            player = (PlayerStatus)refs.FindProperty("_playerStatus").objectReferenceValue;
            target = player.GetComponentInChildren<Collider>();
            guard = refs.FindProperty("blockAmount").intValue;
            var button = (Button)refs.FindProperty("turnEndButton").objectReferenceValue;
            controls = button.GetComponentInParent<Canvas>(true).gameObject;
            var bar = (OverheadHealthBar)refs.FindProperty("enemyBar").objectReferenceValue;
            legacyBar = bar ? bar.gameObject : null;
            motion = gameObject.AddComponent<MonsterMotion>();
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR" }, 18);
            flow.NewGame();
            Load(false, false);
        }

        public void Load(bool useElite, bool useWeights)
        {
            if (Busy) return;
            Encounter?.Dispose();
            Encounter = null;
            elite = useElite;
            weighted = useWeights;
            var data = DataManager.Instance;
            var rows = data.GetMonstersByGrade(elite ? MonsterGrade.Elite : MonsterGrade.Normal);
            var rolls = new Queue<float>();
            // 실행 중인 스포너에만 편성을 넣고 팀의 실제 초기화 경로를 사용한다.
            var config = new SerializedObject(spawner);
            var list = config.FindProperty("prefabs");
            var ids = config.FindProperty("monsterIds");
            string[] roles = { "Physical", "Magic", "Support" };
            list.arraySize = ids.arraySize = roles.Length;
            for (int i = 0; i < roles.Length; i++)
            {
                string file = (elite ? "Elite" : "") + roles[i] + "Monster.prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02.Prefabs/Monster/" + file);
                var type = MonsterActionSource.DbType(prefab.GetComponent<MonsterUnit>().Type);
                var row = rows.Single(m => m.Data.type == type).Data;
                list.GetArrayElementAtIndex(i).objectReferenceValue = prefab;
                ids.GetArrayElementAtIndex(i).intValue = row.id;
                if (!weighted)
                {
                    float roll = Enumerable.Range(0, row.TotalWeight).Select(n => (n + .5f) / row.TotalWeight)
                        .First(v => data.TryGetMonsterAction(row.PickActionId(v), out var a) && a.key == MonsterActionKey.Attack);
                    rolls.Enqueue(roll);
                }
            }
            config.ApplyModifiedPropertiesWithoutUndo();
            player.ResetStatus();
            Gold = 20;
            flow.ShowBattle();
            controls.SetActive(false);
            if (legacyBar) legacyBar.SetActive(false);
            float NextRoll()
            {
                float roll = rolls.Dequeue();
                rolls.Enqueue(roll);
                return roll;
            }
            Encounter = new MonsterEncounter(spawner.Spawned, data, player, this, weighted ? null : NextRoll);
            Encounter.Log += message => last = message;
            last = "적 턴 실행을 누르면 순서대로 행동합니다.";
        }

        public void Play(bool defend)
        {
            if (Busy || Encounter == null || Encounter.Finished || !target) return;
            if (defend && !player.CanUseMp(1)) return;
            if (!Encounter.BeginEnemyTurn(defend)) return;
            Busy = true;
            if (defend)
            {
                player.UseMp(1);
                player.AddBlock(guard);
            }
            StartCoroutine(RunTurn());
        }

        IEnumerator RunTurn()
        {
            yield return motion.PlayTurn(Encounter, target, spawner.RefreshHealthBars);
            if (!Encounter.Finished)
            {
                player.RefillMp();
                player.ResetBlock();
                Encounter.AfterPlayerRefill();
            }
            Busy = false;
        }

        public int WithdrawUpTo(int amount)
        {
            int result = Mathf.Min(amount, Gold);
            Gold -= result;
            return result;
        }

        public void Deposit(int amount) => Gold += amount;

        void OnDisable()
        {
            StopAllCoroutines();
            if (motion) motion.Cancel();
            Encounter?.Dispose();
            Encounter = null;
        }

        void OnDestroy()
        {
            if (font) Destroy(font);
        }

        void OnGUI()
        {
            if (Encounter == null) return;
            var matrix = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 1000f, Screen.height / 540f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float y = Screen.height / scale - 108;
            float x = (Screen.width / scale - 980) / 2;
            var text = new GUIStyle(GUI.skin.label) { font = font, fontSize = 17 };
            var button = new GUIStyle(GUI.skin.button) { font = font, fontSize = 16 };
            GUI.Box(new Rect(x, y, 980, 106), "");
            GUI.Label(new Rect(x+12,y+6,960,32), $"{(elite ? "엘리트" : "일반")}  R{Encounter.Round}   HP {player.CurrentHp}   MP {player.CurrentMp}   방어 {player.CurrentBlock}   골드 {Gold}   예상 피해 {Encounter.PendingDamage}       {last}", text);
            GUI.enabled = !Busy;
            if (GUI.Button(new Rect(x+10,y+45,105,47), "일반 3종",button)) Load(false, weighted);
            if (GUI.Button(new Rect(x+120,y+45,115,47), "엘리트 3종",button)) Load(true, weighted);
            if (GUI.Button(new Rect(x+240,y+45,215,47), weighted ? "DB 가중치 → 공격 고정" : "공격 고정 → DB 가중치",button)) Load(elite,!weighted);
            if (GUI.Button(new Rect(x+460,y+45,120,47), "다시 시작",button)) Load(elite,weighted);
            GUI.enabled = !Busy && !Encounter.Finished;
            if (GUI.Button(new Rect(x+595,y+45,160,47), "적 턴 실행",button)) Play(false);
            if (GUI.Button(new Rect(x+760,y+45,210,47), "방어 후 적 턴 실행",button)) Play(true);
            GUI.enabled = true;
            GUI.matrix = matrix;
        }
    }
}
#endif

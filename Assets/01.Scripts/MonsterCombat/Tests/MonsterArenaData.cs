#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using OZGL4.Monsters;
using UnityEditor;
using UnityEngine;

namespace OZGL4.MonsterTest
{
    // 전용 씬만 사용한다. 독립 실행에서는 싱글톤을 만들거나 수정하지 않는다.
    public static class MonsterArenaData
    {
        public const string DatabasePath = "Assets/03.Data/MonsterDatabase.asset";
        internal static string BackupPath(MonsterGrade grade) => $"Library/MonsterCombat/{grade}-v1.json";

        [Serializable]
        sealed class Snapshot
        {
            public MonsterRecord[] monsters;
            public MonsterActionRecord[] actions;
        }

        public static MonsterTurnPlanner[] Load(MonsterUnit[] units, MonsterGrade grade, bool managed,
            out string label)
        {
            bool boss = grade is MonsterGrade.MidBoss or MonsterGrade.FinalBoss;
            if (units == null || units.Length != (boss ? 1 : 3) || units.Any(u => !u) ||
                units.Select(u => u.Type).Distinct().Count() != units.Length)
                throw new InvalidDataException(boss ? "보스 1종이 필요합니다." : "씬에 서로 다른 몬스터 3종이 필요합니다.");

            var db = AssetDatabase.LoadAssetAtPath<MonsterDatabase>(DatabasePath);
            if (!db && (managed || File.Exists(DatabasePath) || AssetDatabase.LoadMainAssetAtPath(DatabasePath)))
                throw new InvalidDataException("MonsterDatabase를 읽지 못했습니다. 참조와 컴파일 상태를 확인하세요.");

            Snapshot snapshot;
            if (db)
            {
                if (db.Monsters.Any(m => !m) || db.Actions.Any(a => !a))
                    throw new InvalidDataException("DB 서브에셋 누락");
                snapshot = new Snapshot {
                    monsters = db.Monsters.Select(m => m.Data).ToArray(),
                    actions = db.Actions.Select(a => a.Data).ToArray()
                };
                label = managed ? "DataManager" : "독립 DB";
            }
            else
            {
                if (!File.Exists(BackupPath(grade)))
                    throw new InvalidDataException("로컬 DB와 검증 사본이 없습니다. DB 복구 후 실행하세요.");
                snapshot = JsonUtility.FromJson<Snapshot>(File.ReadAllText(BackupPath(grade)));
                label = "독립 사본 " + File.GetLastWriteTime(BackupPath(grade)).ToString("MM/dd HH:mm");
            }

            if (snapshot?.actions == null || snapshot.monsters == null)
                throw new InvalidDataException("몬스터 또는 행동 목록 누락");
            var actions = snapshot.actions.ToDictionary(a => a.id);
            var records = snapshot.monsters.ToDictionary(m => m.id);
            var rows = records.Values.Where(m => m.grade == grade).ToDictionary(m => m.type);
            if (rows.Count != units.Length)
                throw new InvalidDataException($"{grade} 편성 수 또는 타입 오류");

            var manager = managed ? GetManager() : null;
            var sources = units.Select(unit => {
                if (!rows.TryGetValue(MonsterActionSource.DbType(unit.Type), out var row))
                    throw new InvalidDataException($"{grade} {unit.Type} ID 누락");
                // 전투 모드에 맞춰 수치가 바뀌기 전에 두 DB의 원본을 비교한다.
                if (manager && (!manager.TryGetMonsterRecord(row.id, out var raw) ||
                    JsonUtility.ToJson(raw) != JsonUtility.ToJson(row)))
                    throw new InvalidDataException($"{row.id} DataManager와 로컬 DB 불일치");
                var source = manager ? new MonsterActionSource(manager, row.id, unit)
                    : new MonsterActionSource(row, unit, actions.TryGetValue);
                if (manager && row.actions.Any(link => !manager.TryGetMonsterAction(link.actionId, out var actual)
                    || !actions.TryGetValue(link.actionId, out var expected) || !actual.Equals(expected)))
                    throw new InvalidDataException($"{row.id} 행동 DB 불일치");
                if (source.Record.actions.Any(link => actions[link.actionId].key == MonsterActionKey.ChargeHeavyAttack &&
                    actions[link.actionId].turns != 1))
                    throw new InvalidDataException($"{row.id} 강공격 준비는 1턴만 지원합니다.");
                return source;
            }).ToArray();

            // 모든 연결을 확인한 뒤 최초 HP 조회 전에 한 번만 초기화한다.
            var result = units.Select((unit, i) => new MonsterTurnPlanner(unit, sources[i])).ToArray();
            if (db && !managed) Cache(snapshot, grade);
            return result;
        }

        static DataManager GetManager()
        {
            if (DataManager.Instance) return DataManager.Instance;
            var prefab = AssetDatabase.LoadAssetAtPath<DataManager>("Assets/02.Prefabs/Manager/DataManager.prefab");
            if (!prefab) throw new InvalidDataException("DataManager 프리팹 누락");
            return UnityEngine.Object.Instantiate(prefab);
        }

        static void Cache(Snapshot snapshot, MonsterGrade grade)
        {
            // 등급별로 직접 검증한 레코드만 저장한다.
            var path = BackupPath(grade);
            var selected = snapshot.monsters.Where(m => m.grade == grade).ToArray();
            var ids = selected.SelectMany(m => m.actions).Select(a => a.actionId).ToHashSet();
            var data = new Snapshot {
                monsters = selected, actions = snapshot.actions.Where(a => ids.Contains(a.id)).ToArray()
            };
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var json = JsonUtility.ToJson(data);
                if (File.Exists(path) && File.ReadAllText(path) == json) return;
                File.WriteAllText(path + ".tmp", json);
                if (File.Exists(path)) File.Replace(path + ".tmp", path, null);
                else File.Move(path + ".tmp", path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning("독립 사본 저장 실패 " + e.Message);
            }
        }
    }
}
#endif

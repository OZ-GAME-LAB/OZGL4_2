using TMPro;
using UnityEngine;

namespace OZGL4.Monsters
{
    // 스포너가 체력 갱신 시 다시 쓰는 인스턴스 이름만 표시 단계에서 변환한다.
    // 오브젝트 이름, HP 숫자, 행동 예고 등 다른 텍스트에는 관여하지 않는다.
    internal sealed class MonsterNameplate : ITextPreprocessor
    {
        readonly string instanceName;
        readonly string displayName;
        static TMP_FontAsset koreanFont;

        MonsterNameplate(string instanceName, string displayName)
        {
            this.instanceName = instanceName;
            this.displayName = displayName;
        }

        public string PreprocessText(string text) => text == instanceName ? displayName : text;

        public static void Bind(MonsterUnit unit)
        {
            var spawner = unit.GetComponentInParent<MonsterSpawner>();
            if (!spawner) return;

            foreach (var entry in spawner.Spawned)
            {
                if (entry.Unit != unit || !entry.HealthBar) continue;
                string name = Resolve(unit, DataManager.Instance, entry.MonsterId);
                foreach (var label in entry.HealthBar.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (label.text != unit.name || label.textPreprocessor != null) continue;
                    if (!EnsureFont(label, name)) return;
                    label.textPreprocessor = new MonsterNameplate(unit.name, name);
                    label.havePropertiesChanged = true;
                    label.SetAllDirty();
                    return;
                }
                return;
            }
        }

        internal static string Resolve(MonsterUnit unit, DataManager data, int id)
        {
            if (unit.FormationSlot is { } slot) return slot.Record.displayName;
            var grade = unit.Grade;
            var type = MonsterActionSource.DbType(unit.Type);
            if (data && id > 0 && data.TryGetMonsterRecord(id, out var record) &&
                record.grade == grade && record.type == type && !string.IsNullOrWhiteSpace(record.displayName))
                return record.displayName.Trim();

            // ID가 없는 기존 전투에서는 같은 등급과 타입의 행이 유일할 때만 사용한다.
            if (data && id == 0)
            {
                MonsterData match = null;
                foreach (var candidate in data.AllMonsters)
                {
                    if (candidate.Data.grade != grade || candidate.Data.type != type) continue;
                    if (match) { match = null; break; }
                    match = candidate;
                }
                if (match && !string.IsNullOrWhiteSpace(match.Data.displayName))
                    return match.Data.displayName.Trim();
            }

            if (unit.Type == MonsterType.MidBoss) return "중간보스";
            if (unit.Type == MonsterType.FinalBoss) return "최종보스";
            string role = unit.Type switch
            {
                MonsterType.Physical => "물리형",
                MonsterType.Magic => "마법형",
                MonsterType.Support => "버퍼",
                _ => "몬스터"
            };
            return (unit.IsElite ? "엘리트 " : "일반 ") + role;
        }

        static bool EnsureFont(TMP_Text label, string name)
        {
            if (label.font && label.font.HasCharacters(name, out uint[] _, true, true)) return true;
            if (!koreanFont)
            {
                foreach (var family in new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR" })
                {
                    koreanFont = TMP_FontAsset.CreateFontAsset(family, "Regular");
                    if (koreanFont) break;
                }
            }
            if (!koreanFont || !koreanFont.HasCharacters(name, out uint[] _, true, true))
            {
                Debug.LogWarning($"한글 폰트 누락으로 기존 몬스터 이름을 유지합니다. {name}", label);
                return false;
            }
            label.font = koreanFont;
            return true;
        }
    }
}

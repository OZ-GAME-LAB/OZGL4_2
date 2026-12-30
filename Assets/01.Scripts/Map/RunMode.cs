using System;
using System.Collections.Generic;
using OZGL4.BattleCore;
using UnityEngine;
#if UNITY_EDITOR
using PlayerPrefs = OZGL4.Save.EditorGamePrefs;
#endif

namespace Dungeon
{
    // 2026-12-21 한승범 | 추가: 판 종류(스토리 / 무한 모드)와 무한 모드 회차·최고 기록
    /// <summary>
    /// 무한 모드: 타이틀에서 고르면 15층 지도를 회차마다 새로 만들어 계속 내려간다.
    /// 최종 보스를 이기면 판이 끝나지 않고 다음 회차 지도로 넘어가며, 회차마다 적 능력치가 오른다.
    /// 쓰러지면 끝. 가장 깊이 간 기록(회차·층)을 남긴다.
    ///
    /// 어디서나 읽을 수 있게 static 으로 둔다.
    /// - 타이틀 UI: 새 게임 전에 BeginStory() 또는 BeginEndless()
    /// - 전투: 적을 만들 때 ScaleEnemies() 로 회차 배율 적용
    /// - 화면: FloorLabel(), BestText 로 표시
    /// </summary>
    public static class RunMode
    {
        /// <summary>지금 판이 무한 모드인지 (false = 스토리 모드)</summary>
        const string StoryClearKey = "GameLab.Story.Clear.v1";
        internal static bool StoryCleared => PlayerPrefs.GetInt(StoryClearKey, 0) == 1;

        internal static bool UnlockEndless()
        {
            if (OZGL4.Save.RunSaveFile.Isolated || StoryCleared) return false;
            PlayerPrefs.SetInt(StoryClearKey, 1);
            PlayerPrefs.Save();
            return true;
        }

        public static bool Endless { get; private set; }

        /// <summary>무한 모드 회차 (1부터). 스토리 모드는 항상 1</summary>
        public static int Loop { get; private set; } = 1;

        /// <summary>회차가 하나 오를 때마다 적 체력과 일반·엘리트 공격에 더하는 비율 (0.25 = 2회차 1.25배, 3회차 1.5배). RunFlow 인스펙터 값으로 덮어쓴다</summary>
        public static float ScalePerLoop = 0.25f;

        /// <summary>지금 적 능력치 배율 (스토리 모드·1회차 = 1)</summary>
        public static float EnemyScale => Endless ? 1f + (Loop - 1) * ScalePerLoop : 1f;

        /// <summary>새 회차 시작 (2회차부터). 인자 = 회차</summary>
        public static event Action<int> LoopStarted;

        /// <summary>판 종류가 바뀜 (타이틀에서 모드를 고를 때)</summary>
        public static event Action ModeChanged;

        // 플레이 모드 진입 시 초기화 (Enter Play Mode 설정에서 도메인 리로드를 끈 경우에도 지난 플레이 값이 남지 않게)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Endless = false;
            Loop = 1;
            LoopStarted = null;
            ModeChanged = null;
        }

        // ───────────── 모드 고르기 (타이틀 UI 가 새 게임 전에 부른다) ─────────────

        public static void BeginStory() => SetMode(false);

        public static void BeginEndless() => SetMode(true);

        internal static void RestoreEndless(int loop)
        {
            if (loop < 1) throw new ArgumentOutOfRangeException(nameof(loop));
            SetMode(true, loop);
            if (loop > 1) LoopStarted?.Invoke(loop);
        }

        private static void SetMode(bool endless, int loop = 1)
        {
            bool changed = Endless != endless;
            Endless = endless;
            Loop = loop;
            if (changed) ModeChanged?.Invoke();
        }

        /// <summary>다음 회차로 (RunFlow 가 최종 보스를 이겼을 때 부른다)</summary>
        public static void NextLoop()
        {
            if (!Endless) return;
            Loop++;
            LoopStarted?.Invoke(Loop);
        }

        /// <summary>판이 끝남 (쓰러짐·타이틀로). 모드는 그대로 두고 회차만 1로</summary>
        public static void EndRun() => Loop = 1;

        // ───────────── 최고 기록 (PlayerPrefs) ─────────────

        private const string BestLoopKey = "Dungeon.Endless.BestLoop";
        private const string BestFloorKey = "Dungeon.Endless.BestFloor";

        public static int BestLoop => PlayerPrefs.GetInt(BestLoopKey, 0);
        public static int BestFloor => PlayerPrefs.GetInt(BestFloorKey, 0);

        /// <summary>표시용 최고 기록 (예: "3회차 12층", 없으면 "기록 없음")</summary>
        public static string BestText => BestLoop == 0 ? "기록 없음" : $"{BestLoop}회차 {BestFloor}층";

        /// <summary>무한 모드에서 이 층에 도달했다고 기록한다. 최고 기록을 넘으면 저장하고 true</summary>
        public static bool Record(int floor)
        {
            if (!Endless || floor <= 0) return false;
            if (Loop < BestLoop || (Loop == BestLoop && floor <= BestFloor)) return false;

            PlayerPrefs.SetInt(BestLoopKey, Loop);
            PlayerPrefs.SetInt(BestFloorKey, floor);
            PlayerPrefs.Save();
            return true;
        }

        /// <summary>최고 기록 지우기 (테스트용)</summary>
        public static void ClearRecord()
        {
            PlayerPrefs.DeleteKey(BestLoopKey);
            PlayerPrefs.DeleteKey(BestFloorKey);
            PlayerPrefs.Save();
        }

        // ───────────── 전투·화면에서 쓰는 도우미 ─────────────

        // 12/22 전찬우 · 스폰과 전투 검증에 같은 회차 수치 사용 · AI 검토 시 사용자에게 공유
        public static MonsterRecord ForEncounter(MonsterRecord record)
        {
            if (Endless)
            {
                record.hp = Mathf.RoundToInt(record.hp * EnemyScale);
                record.attack = AttackAt(record.grade, record.attack);
            }
            // 스토리 보스는 DB에서 읽은 복사본에 최종값을 지정한다.
            else if (record.id == 23001)
                record.hp = 140;
            else if (record.id == 24001)
            {
                record.hp = 250;
                record.attack = 14;
            }
            return record;
        }

        // 보스의 기본 공격과 강공은 같은 공격력을 쓴다. 고유 기술은 BossTurn의 수치를 따른다.
        internal static int AttackAt(MonsterGrade grade, int attack) => grade switch
        {
            MonsterGrade.MidBoss => 20 + 3 * (Loop - 1),
            MonsterGrade.FinalBoss => 22 + 7 * (Loop - 1),
            _ => Mathf.RoundToInt(attack * EnemyScale)
        };

        // 몬스터를 직접 생성하지 않는 BattleDemo의 대체 경로.
        public static List<EnemySpec> ScaleEnemies(List<EnemySpec> enemies)
        {
            if (enemies == null || !Endless) return enemies;
            var data = DataManager.Instance;
            var scaled = new List<EnemySpec>(enemies.Count);
            foreach (var e in enemies)
            {
                var grade = data && data.TryGetMonsterRecord(e.MonsterId, out var row) ? row.grade : MonsterGrade.Normal;
                scaled.Add(new EnemySpec(e.Slot, e.MonsterId, e.Name,
                    Mathf.RoundToInt(e.MaxHp * EnemyScale), AttackAt(grade, e.Attack)));
            }
            return scaled;
        }

        /// <summary>지도·전투 화면의 층 표시 (스토리: "제5층   /   15층", 무한: "2회차   ·   제5층")</summary>
        public static string FloorLabel(int floor, int floorCount) =>
            Endless ? $"{Loop}회차   ·   제{floor}층" : $"제{floor}층   /   {floorCount}층";
    }
}

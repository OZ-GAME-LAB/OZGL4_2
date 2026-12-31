using System.Collections;
using System.Collections.Generic;
using Dungeon;
using GameLab.UI;
using UnityEngine;

namespace OZGL4.Save
{
    /// <summary>
    /// 진행 중인 판의 자동 저장과 타이틀의 이어하기.
    /// 씬의 빈 오브젝트에 직접 붙인 씬에서만 동작한다. 실게임 UI(UiShowcase + RunSession)가 있는 씬에 하나만 둔다.
    ///
    /// 스토리 첫 대화가 끝날 때 전투 직전 상태를 저장하고, 이후에는 지도에서 저장한다. 다음 칸을 고를 수 있게 된 순간과, 지도에서 가방이나 골드가 바뀐 뒤에 쓴다.
    /// 전투, 상점, 이벤트 도중에 꺼지면 그 칸에 들어가기 전의 지도로 돌아가 다음 칸을 다시 고른다.
    /// 종료 신호를 기다리지 않고 그때그때 파일에 쓰므로 강제 종료에도 마지막 저장이 남는다.
    /// 쓰러지거나 최종 클리어하거나 모험을 포기하면 종료 상태를 기록한다.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(200)]
    [AddComponentMenu("OZGL4/Run Autosave")]
    public sealed class RunAutosave : MonoBehaviour
    {
        // UI 준비를 기다리는 최대 프레임 수
        const int MaxWaitFrames = 120;

        // 저장에 실패했을 때 다시 시도하는 간격(초)
        const float RetrySeconds = 2f;

        // 전찬우 · 실게임 두 씬만 시작할 때 한 번 이어서 진행한다. 테스트 씬은 수동 불러오기를 유지한다.
        [SerializeField, Tooltip("진행 중인 모험이 있으면 시작할 때 마지막 지도에서 자동으로 이어갑니다.")]
        bool resumeOnStart;

        [Tooltip("타이틀에 만든 이어하기 버튼. 이어 할 저장이 있을 때만 켜진다. 비워 두면 HasSavedRun 을 직접 읽어 켜고 끈다")]
        [SerializeField] GameObject continueButton;

        /// <summary>타이틀에서 이어 할 저장이 있는지. 이어하기 버튼을 켜고 끄는 기준</summary>
        public bool HasSavedRun => atTitle && offered != null;

        static RunAutosave active;

        UiShowcase ui;
        RunSession session;
        RunSaveFile file;

        // 마지막으로 파일에 쓴 내용
        RunSaveData written;

        // dirty: 지도에서 저장할 변화가 있음 / owned: 파일의 저장이 지금 하는 판의 것
        bool dirty, owned, practice;
        int threadRevision;
        float nextTry;

        // 타이틀 화면
        bool atTitle, collectionReady;
        RunSaveData offered;

        // UI 와 플레이어가 준비되면 한 번 연결한다
        IEnumerator Start()
        {
            if (active && active != this)
            {
                Debug.LogWarning("[RunSave] RunAutosave 가 두 개 이상 있어 하나만 사용합니다.", this);
                yield break;
            }
            active = this;
            ShowButton();
            for (int frame = 0; frame < MaxWaitFrames; frame++)
            {
                if (!TryGetComponent(out UiShowcase found))
                    found = FindFirstObjectByType<UiShowcase>(FindObjectsInactive.Include);
                if (found && found.root && found.Run && found.Run.SaveSourcesReady)
                {
                    Connect(found);
                    yield break;
                }
                yield return null;
            }
            Debug.LogWarning("[RunSave] 이 씬에서 게임 UI 를 찾지 못해 자동 저장을 사용하지 않습니다.", this);
        }

        void Connect(UiShowcase showcase)
        {
            file = new RunSaveFile();
            ui = showcase;
            session = showcase.Run;
            session.Payments.RestoreDeferred(file.ReadDeferred(out var activeRun), activeRun);
            session.FirstBattleReady += SaveOpening;
            session.map.AvailableChanged += PathsChanged;
            session.player.HpChanged += StatusChanged;
            session.combat.Gold.Changed += GoldChanged;
            session.Bag.Changed += MarkDirty;

            PrepareCollection();
        }

        void PrepareCollection()
        {
            collectionReady = session.OpenCollection();
            if (!collectionReady) { nextTry = Time.unscaledTime + RetrySeconds; return; }
            nextTry = 0;
            if (resumeOnStart && session.Route == "title")
            {
                atTitle = true;
                offered = file.Read(data => !data.practice && session.CanRestore(data), session.ClosedBagRun);
                if (offered != null) ui.root.PrepareAdventure(false, ContinueSavedRun);
            }
        }

        void OnDestroy()
        {
            if (active == this) active = null;
            if (!session) return;
            session.FirstBattleReady -= SaveOpening;
            session.map.AvailableChanged -= PathsChanged;
            if (session.player) session.player.HpChanged -= StatusChanged;
            if (session.combat) session.combat.Gold.Changed -= GoldChanged;
            if (session.rooms) session.Bag.Changed -= MarkDirty;
        }

        void MarkDirty() => dirty = true;
        void StatusChanged(int hp, int maxHp)
        {
#if UNITY_EDITOR
            if (session && session.InTrial) return;
#endif
            dirty = true;
        }
        void GoldChanged(int gold) => dirty = true;

        // 다음 칸을 고를 수 있게 되면 지도 저장을 예약한다. 비워지는 것은 칸에 들어가는 순간이라 저장하지 않는다
        void PathsChanged(IReadOnlyList<MapNode> paths)
        {
            if (paths.Count > 0) dirty = true;
        }

        void LateUpdate()
        {
#if UNITY_EDITOR
            if (session && session.InTrial) return;
#endif
            if (!session) return;

            if (!collectionReady)
            {
                if (Time.unscaledTime >= nextTry) PrepareCollection();
                return;
            }
            if (session.SavingBags) return;
            bool title = session.Route == "title";
            if (title != atTitle) { atTitle = title; TitleChanged(); }
            if (title) return;

            // 전찬우 · F1 연습 도중에는 일반 판의 마지막 지도와 종료 여부를 바꾸지 않는다.
            if (resumeOnStart && session.IsPracticeRun) return;

            // 결과가 정해진 판은 다시 이어 할 수 없게 기록한다
            if (session.RunOver)
            {
                if (owned && Time.unscaledTime >= nextTry)
                {
                    if (session.CloseBagRun(written) && file.MarkFinished(session.Payments.CaptureDeferred(true))) { owned = false; written = null; }
                    else nextTry = Time.unscaledTime + RetrySeconds;
                }
                return;
            }

            // 연습 판으로 바뀐 것도 저장에 남긴다
            // 결과에서 곧바로 재도전하면 타이틀 전환 없이 모험 ID가 바뀐다.
            if (owned && written != null && !session.OwnsCheckpoint(written))
            {
                owned = false;
                written = null;
                dirty = true;
            }
            if (practice != session.IsPracticeRun) { practice = session.IsPracticeRun; dirty = true; }
            if (session.ReadingStory) dirty = true;
            if (Time.unscaledTime < nextTry) return;

            if (dirty && session.CanCheckpoint) SaveOnMap();
            else if (owned && written != null && threadRevision != session.Payments.Revision) SaveThreads();
        }

        void SaveOpening()
        {
            if (resumeOnStart && session.IsPracticeRun) return;
            if (atTitle) { atTitle = false; TitleChanged(); }
            Write(session.CaptureRun());
        }

        void SaveOnMap() => Write(session.CaptureRun());

        // 지도 복귀 전에도 지급 기록과 재시도할 재봉실·모험가 경험치를 보존한다.
        void SaveThreads()
        {
            session.UpdateCheckpointRewards(written);
            Write(written, threadsOnly: true);
        }

        void Write(RunSaveData data, bool threadsOnly = false)
        {
            data.deferredThreads = session.Payments.CaptureDeferred(false);
            if (!file.Write(data)) { dirty = true; nextTry = Time.unscaledTime + RetrySeconds; return; }
            written = data;
            owned = true;
            // 이전 지도에는 정산 내역과 확정한 투기장 기록만 반영한다. 새 위치와 장비의 저장 예약은 남긴다.
            if (!threadsOnly) dirty = false;
            threadRevision = session.Payments.Revision;
        }

        // 정상 종료나 앱 전환 때 아직 쓰지 않은 변화를 한 번 더 저장한다
        void Flush()
        {
#if UNITY_EDITOR
            if (session && session.InTrial) return;
#endif
            if (session) session.FlushCollection();
            if (!session || file == null || !collectionReady || session.SavingBags || (resumeOnStart && session.IsPracticeRun)) return;
            if (session.RunOver)
            {
                if (owned && session.CloseBagRun(written) && file.MarkFinished(session.Payments.CaptureDeferred(true))) owned = false;
                return;
            }
            if (dirty && session.CanCheckpoint) SaveOnMap();
            else if (owned && written != null && session.OwnsCheckpoint(written) &&
                     threadRevision != session.Payments.Revision) SaveThreads();
        }

        void OnApplicationQuit() => Flush();
        void OnApplicationPause(bool paused) { if (paused) Flush(); }

        // ───────────── 타이틀의 이어하기 ─────────────

        void TitleChanged()
        {
            owned = false;
            written = null;
            offered = atTitle && !resumeOnStart ? file.Read(session.CanRestore, session.ClosedBagRun) : null;
            ShowButton();
        }

        void ShowButton()
        {
            if (continueButton && continueButton.activeSelf != HasSavedRun) continueButton.SetActive(HasSavedRun);
        }

        /// <summary>이어하기 버튼의 OnClick 에 연결한다. 저장된 판을 지도 화면으로 연다</summary>
        public void ContinueSavedRun()
        {
            if (!HasSavedRun || ui.root.CapturesGameInput) return;
            var data = offered;
            if (!session.ContinueRun(data)) return;
            offered = null;
            atTitle = false;
            owned = true;
            written = data;
            practice = session.IsPracticeRun;
            threadRevision = session.Payments.Revision;
            dirty = false;
            ShowButton();
        }

        // 인스펙터 우클릭 메뉴: 버튼 없이 저장된 판을 불러온다. 불러올 수 없으면 이유를 콘솔에 알린다
        [ContextMenu("저장된 판 불러오기 (이어하기)")]
        private void DebugContinue()
        {
            string problem = null;
            if (!Application.isPlaying) problem = "플레이를 시작한 뒤 타이틀 화면에서 눌러 주세요.";
            else if (!session) problem = "아직 게임 UI 와 연결되지 않았습니다. 컴포넌트가 켜져 있는지 확인하고 잠시 뒤 다시 눌러 주세요.";
            else if (!atTitle) problem = "타이틀 화면에서만 불러올 수 있습니다.";
            else if (offered == null) problem = "불러올 저장이 없습니다. 지도 화면까지 한 번 가면 저장됩니다.";
            else if (ui.root.CapturesGameInput) problem = "열려 있는 창을 닫고 다시 눌러 주세요.";
            if (problem != null) { Debug.LogWarning("[RunSave] " + problem, this); return; }

            ContinueSavedRun();
            if (atTitle) Debug.LogWarning("[RunSave] 저장된 판을 열지 못했습니다.", this);
            else Debug.Log("[RunSave] 저장된 판을 불러왔습니다.", this);
        }
    }
}

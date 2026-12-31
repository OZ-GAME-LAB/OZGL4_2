#if UNITY_EDITOR
using System;
using System.Collections;
using OZGL4.BattleCore;
using OZGL4.Monsters;
using UnityEditor;
using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        const string TrialPath = "Assets/02.Prefabs/UI/03_Battle/PF_BattleTrial.prefab";
        const string BossTrialPath = "Assets/02.Prefabs/UI/03_Battle/PF_BossTrial.prefab";
        BattleTrialPanel trialPanel;
        sealed class TrialVisit
        {
            internal int hp, maxHp, mp, maxMp, block;
            internal TrialKit kit;
            internal float speed;
            internal float? priorSpeed;
            internal MonsterFormationSet.Group group;
        }
        TrialVisit visit;
        internal bool InTrial => visit != null;
        bool CanVisit => !InTrial && Route == "map" && enableDeveloperTools && !terminal && !SavingBags &&
            !ShowingBagAward && finishRoom == null && (!arena || !arena.Running) && CanTest();

        void ShowTrials(string result = null)
        {
            if (!CanVisit) return;
            if (!trialPanel)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<BattleTrialPanel>(BossTrialPath);
                if (!prefab) prefab = AssetDatabase.LoadAssetAtPath<BattleTrialPanel>(TrialPath);
                if (!prefab || !prefab.book || prefab.formations.Length != prefab.book.groups.Length)
                {
                    notice = "테스트 전투 편성표를 확인해 주세요.";
                    ShowTools();
                    return;
                }
                trialPanel = Instantiate(prefab, Root.popupLayer, false);
            }
            trialPanel.Open(Root, Endless && Progress.Hero == 2, result, StartTrial);
        }

        BagInventory TrialItems(TrialKit kit)
        {
            var separate = TrialBag();
            if (kit == TrialKit.Current)
            {
                if (!separate.RestoreRun(Bag.CaptureRun(), FindGear))
                    throw new InvalidOperationException("현재 가방을 복사할 수 없습니다.");
            }
            else
            {
                var sword = FindGear(11001);
                var extra = FindGear(kit switch
                {
                    TrialKit.Hawk => 12003,
                    TrialKit.Sun => 12005,
                    TrialKit.Ruby => 13001,
                    TrialKit.Potion => 14001,
                    TrialKit.Mana => 14002,
                    _ => 12001
                });
                separate.ResetGrid(initialCells);
                if (!sword || !extra || !separate.TryAdd(sword, out _) || !separate.TryAdd(extra, out _) ||
                    kit == TrialKit.Pair && !separate.TryAdd(sword, out _))
                    throw new InvalidOperationException("연습용 아이템을 가방에 넣을 수 없습니다.");
            }
            return separate;
        }

        void StartTrial(MonsterFormationSet.Group group, TrialKit kit)
        {
            if (!CanVisit || !trialPanel) return;
            try
            {
                var members = trialPanel.Roster.Select(group, DataManager.Instance);
                var items = TrialItems(kit);
                visit = new TrialVisit
                {
                    hp = player.CurrentHp, maxHp = player.MaxHp, mp = player.CurrentMp,
                    maxMp = player.MaxMp, block = player.CurrentBlock, kit = kit, group = group,
                    speed = Time.timeScale, priorSpeed = normalSpeed
                };
                EndAside();
                if (kit != TrialKit.Current) player.RestoreRun(100, 100, 3, 3);
                flow.ShowArenaStage();
                var practice = trialPanel.bern ? trialPanel.bern.Practice(group) : BossMove.None;
                combat.BeginTrial(members, group.grade, items, practice);
                if (trialPanel.Travel != TreantTravel.Default)
                {
                    foreach (var spawn in combat.Stage.Spawned)
                        if (spawn.Unit && spawn.Unit.TryGetComponent<TreantGrowth>(out var tree) && tree.tuck)
                            tree.travel = trialPanel.Travel;
                }
                if (!fighting || battle != combat.Battle || battle.Pack?.Inventory != items)
                    throw new InvalidOperationException("연습용 가방과 전투 화면을 연결하지 못했습니다.");
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
                if (InTrial) LeaveTrial();
                ShowTrials("입장 실패   " + e.Message);
            }
        }

        void TrialEnded(bool victory)
        {
            resolving = true;
            fighting = false;
            battle.BattleEnded -= BattleEnded;
            battle.EnemyActed -= WarnBeforeStrike;
            bool showKnight = !Root.reduceMotion && IsBossBattle && combat.Stage.Spawned.Count == 1 &&
                combat.Stage.Spawned[0].Unit && combat.Stage.Spawned[0].Unit.TryGetComponent<BernKnight>(out _);
            StartCoroutine(EndTrialAfterImpact(battle, victory, showKnight));
        }

        IEnumerator EndTrialAfterImpact(BattleController owner, bool victory, bool showKnight)
        {
            var actors = combat.GetComponent<ChaTierView>();
            var hud = battlePanel.battle;
            if (victory && showKnight)
            {
                while (InTrial && battle == owner && actors && actors.WaitingForFall) yield return null;
                if (!InTrial || owner != battle) yield break;
                BeginSequence(BossShot.Fall);
            }
            yield return null;
            while (InTrial && battle == owner && ((actors && actors.PlayingActions) ||
                (hud.turnBanner && hud.turnBanner.WaitingForImpact) || (hud.itemCue && hud.itemCue.FinishingGrowth)))
                yield return null;
            if (!InTrial || owner != battle) yield break;
            if (showKnight && !victory) BeginSequence(BossShot.Triumph);
            if (showKnight && sequence != null)
            {
                yield return new WaitForSecondsRealtime(victory ? .163f : .343f);
                if (!InTrial || owner != battle) yield break;
                if (sequence != null)
                {
                    HideBattlePanel();
                    ui.FinishBossHeaders();
                    sequence.Reveal();
                    while (InTrial && owner == battle && sequence != null) yield return null;
                }
            }
            else yield return new WaitForSecondsRealtime(Root.reduceMotion ? .12f : victory ? .92f : 1.8f);
            if (!InTrial || owner != battle) yield break;
            var result = $"{visit.group.code}    {(victory ? "승리" : "패배")}    ·    {owner.Turn}턴    ·    남은 체력 {player.CurrentHp}";
            LeaveTrial();
            yield return null;
            ShowTrials(result);
        }

        void LeaveTrial()
        {
            if (visit == null) return;
            var saved = visit;
            try
            {
                if (battle != null)
                {
                    battle.BattleEnded -= BattleEnded;
                    battle.EnemyActed -= WarnBeforeStrike;
                }
                StopSequence();
                fighting = resolving = inMenu = false;
                // 방어 직후 바로 돌아가도 수치 표시를 마친 다음 전투 패널을 닫는다.
                var cue = battlePanel.battle.itemCue;
                if (cue && cue.isActiveAndEnabled) cue.FinishSequence();
                HideBattlePanel();
                combat.LeaveTrial();
                battle = null;
                flow.ShowMap();
            }
            finally
            {
                Time.timeScale = saved.speed;
                normalSpeed = saved.priorSpeed;
                player.RestoreRun(saved.hp, saved.maxHp, saved.mp, saved.maxMp);
                if (saved.block > 0) player.AddBlock(saved.block);
                visit = null;
            }
            ui.Show("map");
        }

        IEnumerator ReselectTrial()
        {
            LeaveTrial();
            yield return null;
            ShowTrials();
        }

        IEnumerator RepeatTrial()
        {
            var last = visit;
            float speed = Time.timeScale;
            LeaveTrial();
            yield return null;
            StartTrial(last.group, last.kit);
            if (InTrial) Time.timeScale = speed;
        }
    }
}
#endif

using OZGL4.BattleCore;
using TMPro;
using UnityEngine;
#if UNITY_EDITOR
using PlayerPrefs = OZGL4.Save.EditorGamePrefs;
#endif
using UnityEngine.UI;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        const string GuideKey = "GameLab.Story.FirstTurn.v1";
        enum Lesson { None, Intent, Sword, Mana, Shield, EndTurn }
        Lesson lesson;
        Button skipGuide;
        LessonFocus guideMark;
        RectTransform firstEnemy;
        bool usedSword, usedShield, choseEnemy, practiceGuided;
        float lessonTime;
        internal bool Guiding => lesson != Lesson.None;

        bool LocalGuide
        {
            get
            {
#if UNITY_EDITOR
                if (!string.IsNullOrEmpty(UnityEditor.SessionState.GetString("GameLab.RunSave.TestDirectory", "")))
                    return true;
#endif
                return PracticeRun;
            }
        }

        void StartGuide()
        {
            if (Endless || Floor != 1 || story?.Read(1) != true || !battlePanel.bag) return;
            if (LocalGuide ? practiceGuided : PlayerPrefs.GetInt(GuideKey, 0) == 1 ||
                PlayerPrefs.GetInt(StoryClearKey, 0) == 1) return;

            if (!skipGuide)
            {
                skipGuide = Instantiate(Resources.Load<Button>("GameLab/Story/StoryHint"), battlePanel.transform, false);
                UiWidget.Place((RectTransform)skipGuide.transform, new Rect(1596, 952, 250, 60));
                var label = skipGuide.GetComponentInChildren<TMP_Text>(true);
                UiWidget.Place(label.rectTransform, new Rect(8, 0, 234, 60));
                label.text = "안내 건너뛰기";
                skipGuide.onClick.AddListener(() => StopGuide(true));
                guideMark = Instantiate(Resources.Load<LessonFocus>("GameLab/Story/LessonFocus"), battlePanel.transform, false);
                guideMark.gameObject.SetActive(false);
                skipGuide.transform.SetAsLastSibling();
            }
            skipGuide.gameObject.SetActive(false);
            battlePanel.battle.TargetChosen += ChoseEnemy;
            battlePanel.battle.ItemCommitted += GuideItem;
            usedSword = usedShield = choseEnemy = false;
            firstEnemy = null;
            lessonTime = 0;
            lesson = Lesson.Intent;
        }

        void ChoseEnemy(int slot)
        {
            if (!battle.CanTarget(slot)) return;
            choseEnemy = true;
            if (lesson == Lesson.Sword) battlePanel.bag.Say("");
        }

        // 실제로 사용에 성공한 장비만 반영한다. 방패부터 눌러도 순서를 강제하지 않는다.
        void GuideItem(BagItem item)
        {
            if (item.Record.id == 11001) usedSword = true;
            if (item.Record.id == 12001) usedShield = true;
        }

        void StopGuide(bool remember)
        {
            if (!Guiding) return;
            lesson = Lesson.None;
            firstEnemy = null;
            if (battlePanel)
            {
                battlePanel.battle.TargetChosen -= ChoseEnemy;
                battlePanel.battle.ItemCommitted -= GuideItem;
                battlePanel.bag.Say("");
            }
            if (guideMark) guideMark.gameObject.SetActive(false);
            if (skipGuide) skipGuide.gameObject.SetActive(false);
            if (!remember) return;
            if (LocalGuide) practiceGuided = true;
            else
            {
                PlayerPrefs.SetInt(GuideKey, 1);
                PlayerPrefs.Save();
            }
        }

        Lesson NextLesson()
        {
            if (!battle.CanAct || usedSword && usedShield) return Lesson.EndTurn;
            if (usedSword)
            {
                if (lesson == Lesson.Shield || lesson == Lesson.Mana && lessonTime >= 3.3f)
                    return Lesson.Shield;
                return Lesson.Mana;
            }
            if (lesson == Lesson.Intent && !usedShield && !choseEnemy && lessonTime < 5f)
                return Lesson.Intent;
            return Lesson.Sword;
        }

        void UpdateGuide()
        {
            if (!Guiding || !fighting || inMenu) return;
            if (battle.Turn > 1 || battle.Phase == BattlePhase.EnemyTurn) { StopGuide(true); return; }
            var bag = battlePanel.bag;
            if (!CanSpeakInBattle || bag.Arriving || bag.Folded || bag.grid.IsDragging)
            {
                if (guideMark) guideMark.gameObject.SetActive(false);
                return;
            }
            bool firstCue = !skipGuide.gameObject.activeSelf;
            skipGuide.gameObject.SetActive(true);
            lessonTime += Mathf.Min(.1f, Time.unscaledDeltaTime);
            // 3D 모델을 직접 누른 경우에도 대상 변경을 따라간다.
            if (lesson == Lesson.Intent && bag.face.target)
            {
                if (!firstEnemy) firstEnemy = bag.face.target;
                else if (firstEnemy != bag.face.target) choseEnemy = true;
            }
            var step = NextLesson();
            if (step != lesson || !bag.speechAnchor.gameObject.activeSelf || firstCue)
            {
                if (step != lesson) lessonTime = 0;
                lesson = step;
                bag.GuideLine(step switch
                {
                    Lesson.Intent => "적 머리 위에 다음 행동이 보여.\n공격할 적을 눌러 봐.",
                    Lesson.Sword when usedShield => "방어도가 올랐어.\n이번엔 검으로 공격해 봐.",
                    Lesson.Sword => choseEnemy ? "좋아, 이제 내 안에 있는 검을 눌러 봐." : "금빛 원이 뜬 적을 공격할 거야.\n내 안의 검을 눌러 봐.",
                    Lesson.Mana => "검을 쓰면 마나가 하나 줄어.\n다음 턴에 다시 차.",
                    Lesson.Shield => "나무 방패를 눌러 봐.\n방어도만큼 피해를 막아 줘.",
                    _ => "턴을 끝내면 적이 움직여.\n스페이스바를 눌러 봐."
                });
            }
            MarkLesson(step, bag);
        }

        void MarkLesson(Lesson step, TalkingBag bag)
        {
            if (!guideMark) return;
            RectTransform target = step switch
            {
                Lesson.Intent => bag.face.target,
                Lesson.Mana => (RectTransform)bag.mana.transform,
                Lesson.EndTurn => (RectTransform)bag.action.transform,
                _ => null
            };
            if (step is Lesson.Sword or Lesson.Shield)
            {
                int id = step == Lesson.Sword ? 11001 : 12001;
                foreach (var view in bag.grid.Items)
                    if (view.isActiveAndEnabled && view.entry?.source?.Record.id == id)
                    {
                        target = (RectTransform)view.transform;
                        break;
                    }
            }
            var (label, direction) = step switch
            {
                Lesson.Intent => ("적의 행동 예고", Vector2.up),
                Lesson.Sword => ("검으로 공격", Vector2.down),
                Lesson.Mana => ("마나 1 소모", Vector2.right),
                Lesson.Shield => ("방패로 방어", Vector2.down),
                _ => ("턴 종료", Vector2.up)
            };
            guideMark.PointAt(target, label, direction, bag.speechAnchor);
        }
    }
}

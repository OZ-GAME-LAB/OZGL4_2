using System;
using OZGL4.Growth;
using static GameLab.UI.MasteryArt;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameLab.UI
{
    internal readonly struct AdventureRecord
    {
        internal readonly bool Practice, Abandoned, Best;
        internal readonly int Loop, Floor, PreviousLoop, PreviousFloor, Wins, Kills;
        internal AdventureRecord(bool practice,bool abandoned,bool best,int loop,int floor,
            int previousLoop,int previousFloor,int wins,int kills)
        {
            Practice = practice;
            Abandoned = abandoned;
            Best = best;
            Loop = loop;
            Floor = floor;
            PreviousLoop = previousLoop;
            PreviousFloor = previousFloor;
            Wins = wins;
            Kills = kills;
        }
    }

    public sealed class AdventureReport : MonoBehaviour
    {
        [SerializeField] CanvasGroup shade, page, record, numbers, purse, actions, growth, promotion;
        [SerializeField] TMP_Text caption, headline, best, floors, fights, monsters, earned, balance, breakdown;
        [SerializeField] Button title, again, inspect;
        [SerializeField] RawImage portrait;
        [SerializeField] TMP_Text hero, before, after, gained, award, until, threadLabel;
        [SerializeField] GameObject progress, practice;
        [SerializeField] CanvasGroup preview;
        [SerializeField] MasteryMeter meter;
        [SerializeField] RectTransform medallion, streak;
        [SerializeField] AudioClip levelUp;
        ThreadWallet wallet;
        Details.UiDetails.RecordLayout recordLayout;
        long? openingBalance;
        int number, startXp, endXp, startLevel, lastLevel;
        bool training;
        [SerializeField] RectTransform spool, star, sweep;
        [SerializeField] AudioClip settle, shine, collect;
        [SerializeField] RectTransform line;
        [SerializeField] MasteryLight lights;
        [SerializeField] RectTransform atelier;
        float age, promotedAt;
        int levels;
        float Duration => training ? 1.65f : levels > 0 ? 2.46f : endXp > startXp ? 2.24f : 1.78f;
        UiRoot root;
        Action<bool> leave;
        ThreadJournal journal;
        long shown;
        int startFrame, heldThrough;
        bool improved, opened, recordCue, walletCue;
        float clock;

        void Awake()
        {
            title.onClick.AddListener(() => Leave(false));
            again.onClick.AddListener(() => Leave(true));
            inspect.onClick.AddListener(() =>
            {
                if (training || leave == null || root.CapturesGameInput || Skip()) return;
                AdventurerSheet.Show(root, wallet, number, true);
            });
        }

        internal void Show(UiRoot owner, AdventureRecord stats, ThreadJournal log, ThreadWallet threads, int adventurer, Action<bool> go,
            long? atEntry = null)
        {
            root = owner;
            journal = log;
            wallet = threads;
            number = adventurer;
            training = stats.Practice;
            openingBalance = training ? null : atEntry;
            age = 0;
            promotedAt = -10;
            lights.Clear();
            RefreshMastery();
            progress.SetActive(!training);
            practice.SetActive(training);
            inspect.gameObject.SetActive(!training);
            inspect.interactable = wallet.CanTrain(number);
            Anchor((RectTransform)title.transform, training ? 804 : 675);
            Anchor((RectTransform)again.transform, training ? 1116 : 1245);
            threadLabel.text = training ? "연습용 재봉실" : "재봉실";
            Anchor(earned.rectTransform, training ? 942 : 861);
            BindPortrait();
            leave = go;
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            startFrame = heldThrough = Time.frameCount;
            opened = recordCue = walletCue = false;
            improved = stats.Best && stats.PreviousLoop > 0;
            caption.text = (stats.Practice ? "연습 기록" : "무한 모드") + "    ·    " + (stats.Abandoned ? "모험 포기" : "모험 종료");
            headline.text = stats.Floor == 0 ? "던전 입구" : training ? $"{stats.Loop}회차   {stats.Floor}층" :
                $"{stats.Loop:N0}회차   {stats.Floor:N0}층 도달";
            string previous = $"{stats.PreviousLoop}회차 {stats.PreviousFloor}층";
            best.text = stats.Floor == 0 ? "아직 입장한 층이 없어요" :
                stats.PreviousLoop == 0 ? "첫 기록" : improved ? "최고 기록 갱신     ·     이전 " + previous : "최고 기록     " + previous;
            floors.text = log.Completed.ToString("N0") + "층";
            fights.text = stats.Wins.ToString("N0") + "승";
            monsters.text = stats.Kills.ToString("N0") + "마리";
            if (training) best.text = "연습 기록은 저장되지 않습니다";
            recordLayout ??= new Details.UiDetails.RecordLayout(numbers, balance, floors, fights, monsters);
            recordLayout.AlignColumns(training);
            RefreshTotal(wallet.Balance);
            Sample(root.reduceMotion ? Duration : 0);
            Illuminate();
        }

        void RefreshMastery()
        {
            var mastery = wallet.Mastery(number);
            startXp = mastery.Before(journal.RunId);
            endXp = mastery.experience;
            startLevel = lastLevel = AdventurerMastery.LevelAt(startXp);
            int newLevels = mastery.Level - lastLevel;
            levels = newLevels;
            hero.text = MasteryText.Heroes[number - 1];
            float x = 698 + hero.preferredWidth + 21;
            Anchor(before.rectTransform, x + 32);
            Anchor(promotion.GetComponent<RectTransform>(), x + 69);
            before.text = $"Lv.{lastLevel}";
            after.text = $"Lv.{mastery.Level}";
            gained.text = $"+{endXp - startXp} XP";
            gained.gameObject.SetActive(startLevel < AdventurerMastery.MaxLevel);
            Anchor(meter.amount.rectTransform, startLevel < AdventurerMastery.MaxLevel ? 1179 : 1272);
            award.text = $"+{newLevels} 포인트";
            promotion.gameObject.SetActive(!training && newLevels > 0);
            preview.gameObject.SetActive(!training && newLevels > 0);
            until.gameObject.SetActive(!training && newLevels == 0);
            until.text = mastery.Level == AdventurerMastery.MaxLevel ? "최고 레벨" :
                $"다음 레벨까지  {AdventurerMastery.Threshold(mastery.Level + 1) - endXp} XP";
        }

        internal void RefreshTotal(long total)
        {
            if (!training && wallet.Mastery(number).experience != endXp)
            {
                RefreshMastery();
                Sample(Duration);
            }
            shown = journal.Earned;
            var parts = new List<string>(5);
            void Add(ThreadSource source, string name)
            {
                long n = journal.Amount(source);
                if (n > 0) parts.Add(training ? $"{name} {n:N0}" : $"{name} <color=#FFF0D3>{n:N0}</color>");
            }
            Add(ThreadSource.Floor, "층 완료");
            Add(ThreadSource.Boss, "보스");
            Add(ThreadSource.Elite, "엘리트");
            Add(ThreadSource.Event, "이벤트");
            Add(ThreadSource.Arena, "투기장");
            if (!training) breakdown.richText = true;
            breakdown.text = journal.Pending ? "저장하지 못한 보상을 다시 정산하고 있어요." : parts.Count > 0 ?
                string.Join("    ·    ", parts) : "층을 마치면 재봉실을 얻을 수 있어요";
            earned.text = shown > 0 ? $"+{shown:N0}개" : "0개";
            balance.text = $"보유  <b>{total:N0}개</b>";
            recordLayout?.AlignBalance(openingBalance, total, shown, journal.Pending);
        }

        static readonly float[] Width = { 1.92f, 1.81f, 1.70f, 1.75f, 1.69f, 1.83f };
        static readonly float[] Center = { .01f, -.005f, -.015f, .01f, -.015f, .035f };
        static readonly float[] Top = { .014f, -.045f, -.039f, -.044f, -.021f, .012f };

        void BindPortrait()
        {
            int h = number - 1;
            var image = Portrait(number);
            float w = 102 * Width[h];
            float height = w * image.height / image.width;
            portrait.texture = image;
            portrait.rectTransform.sizeDelta = new Vector2(w, height);
            portrait.rectTransform.anchoredPosition = new Vector2(51 + 102 * Center[h], -height * .5f - 102 * Top[h]);
        }

        internal bool Skip()
        {
            if (root.HasModal || Time.frameCount <= heldThrough) return true;
            if (clock >= Duration) return false;
            heldThrough = Time.frameCount;
            promotedAt = -10;
            age = Duration;
            Sample(Duration);
            Illuminate();
            return true;
        }

        void Leave(bool retry)
        {
            if (leave == null || root.CapturesGameInput || Skip()) return;
            var action = leave;
            leave = null;
            root.PlayButton();
            action(retry);
        }

        void Update()
        {
            if (!root || !isActiveAndEnabled || leave == null) return;
            Vector2 view = ((RectTransform)transform).rect.size;
            page.transform.localScale = Vector3.one * Mathf.Min(view.x / 1920, view.y / 1080);
            if (root.HasModal) return;
            age += Mathf.Min(.05f, MotionDelta);
            if (root.reduceMotion && clock<Duration) Sample(Duration);
            var keys = Keyboard.current;
            var pointer = Pointer.current;
            if (Time.frameCount > startFrame && clock < Duration &&
                (pointer?.press.wasPressedThisFrame == true || keys?.enterKey.wasPressedThisFrame == true ||
                 keys?.spaceKey.wasPressedThisFrame == true))
            {
                Skip();
                return;
            }
            if (clock < Duration)
            {
                // 처음 그림을 읽느라 늦어진 한 프레임에 정산 연출이 건너뛰지 않도록 한다.
                float t = Mathf.Min(Duration, clock + Mathf.Min(.05f, MotionDelta));
                if (!opened && t >= .14f) { opened = true; root.Play(settle); }
                if (!recordCue && t >= .57f && improved) { recordCue = true; root.Play(shine); }
                if (!walletCue && t >= 1.07f && shown > 0) { walletCue = true; root.Play(collect); }
                Sample(t);
            }
            Illuminate();
            if (!actions.interactable && clock >= Duration && Time.frameCount > heldThrough &&
                pointer?.press.isPressed != true && keys?.enterKey.isPressed != true && keys?.spaceKey.isPressed != true)
                actions.interactable = actions.blocksRaycasts = true;
        }

        void Illuminate()
        {
            if (root.reduceMotion) { lights.Pause(); return; }
            lights.Results(age,Duration,shown > 0 ? 1 : 0, meter.marker.anchoredPosition.x/meter.width,
                age-promotedAt,clock >= Duration,!training && endXp>startXp);
        }

        // 한 번에 여러 단계를 올려도 첫 레벨의 끝과 마지막 레벨의 남은 경험치를 각각 보여 준다.
        int ExperienceAt(float time)
        {
            if (startXp == endXp || time >= Duration) return endXp;
            int Segment(int a, int b, float first, float last)
            {
                float t = Mathf.SmoothStep(0,1,Mathf.InverseLerp(first,last,time));
                return a + Mathf.RoundToInt((b-a)*t);
            }
            if (levels == 0) return Segment(startXp,endXp,1.18f,Duration-.32f);
            int next = AdventurerMastery.Threshold(startLevel+1);
            if (time < 1.62f) return Segment(startXp,next-1,1.16f,1.55f);
            int final = AdventurerMastery.Threshold(startLevel+levels);
            float rollover = levels>1 ? 1.99f : 1.62f;
            if (time < rollover) return Segment(next,final,1.62f,rollover);
            return Segment(final,endXp,rollover+.035f,2.19f);
        }

        void Sample(float time)
        {
            clock = time;
            float Phase(float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,time));
            float Beat(float a,float b) => Mathf.Sin(Mathf.PI*Mathf.InverseLerp(a,b,time));
            shade.alpha = Phase(0, .32f);
            atelier.localScale = Vector3.one*(1+.055f*(1-Phase(0,1.68f)));
            Reveal(page, Phase(.04f, .40f), 19);
            Reveal(record, Phase(.24f, .68f), 19);
            Reveal(numbers, Phase(.55f, .91f), 14);
            Reveal(purse, Phase(.78f, 1.18f), 15);
            Reveal(growth, Phase(.94f, 1.32f), 16);
            Reveal(actions, Phase(Duration-.4f,Duration), 16);
            actions.interactable = actions.blocksRaycasts = false;
            float travel = Phase(.32f, .88f);
            line.localScale = new Vector3(travel, 1, 1);
            sweep.anchoredPosition = new Vector2(540+travel*840,-379);
            sweep.localScale = Vector3.one*(improved ? Beat(.32f,.88f) : 0);
            star.localRotation = Quaternion.Euler(0,0,66*(1-Phase(.08f,.87f)));
            star.localScale = Vector3.one*(.76f+.24f*Phase(.04f,.44f)+.095f*Beat(.26f,.73f));
            headline.rectTransform.localScale = Vector3.one*(1+.069f*(1-Phase(.24f,.7f)));
            float glint = Beat(.81f,1.35f);
            spool.localScale = Vector3.one*(1+.13f*glint);
            spool.localRotation = Quaternion.Euler(0, 0, -10*glint);
            earned.rectTransform.localScale = Vector3.one*(1+.105f*Beat(.98f,1.36f));
            medallion.localScale = Vector3.one;
            if (training) return;
            int xp = ExperienceAt(time);
            meter.Display(xp);
            int reached = AdventurerMastery.LevelAt(xp);
            if (lastLevel < reached)
            {
                if (lastLevel == startLevel && time < Duration && !root.reduceMotion)
                {
                    root.PlayAccent(levelUp,.65f);
                    promotedAt = age;
                }
                after.text = $"Lv.{reached}";
                award.text = $"+{reached-startLevel} 포인트";
                lastLevel = reached;
            }
            bool promoted = reached > startLevel;
            float flash = promoted ? Beat(1.62f,2.21f) : 0;
            promotion.alpha = promoted ? Phase(1.62f,1.81f) : 0;
            preview.alpha = promoted ? Phase(1.8f,2f) : 0;
            award.alpha = 1;
            after.rectTransform.localScale = Vector3.one*(1+.18f*flash);
            award.rectTransform.localScale = Vector3.one*(1+.1f*Beat(1.82f,2.2f));
            gained.rectTransform.localScale = Vector3.one*(1+.092f*Beat(1.21f,1.62f));
            medallion.localScale = Vector3.one*(1+.101f*flash);
            medallion.localRotation = Quaternion.Euler(0,0,4*Beat(.91f,1.39f));
            streak.localScale = Vector3.one*(flash*.86f);
        }
    }
}

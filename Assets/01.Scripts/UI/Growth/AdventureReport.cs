using System;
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
        [SerializeField] CanvasGroup shade, page, record, numbers, purse, actions;
        [SerializeField] TMP_Text caption, headline, best, floors, fights, monsters, earned, balance, breakdown;
        [SerializeField] Button title, again;
        [SerializeField] RectTransform spool, star, sweep;
        [SerializeField] AudioClip settle, shine, collect;
        [SerializeField] Image line;
        const float Duration = 1.45f;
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
        }

        internal void Show(UiRoot owner, AdventureRecord stats, ThreadJournal log, long total, Action<bool> go)
        {
            root = owner;
            journal = log;
            leave = go;
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            startFrame = heldThrough = Time.frameCount;
            opened = recordCue = walletCue = false;
            improved = stats.Best && stats.PreviousLoop > 0;
            caption.text = (stats.Practice ? "연습 기록" : "무한 모드") + "    ·    " + (stats.Abandoned ? "모험 포기" : "모험 종료");
            headline.text = stats.Floor == 0 ? "던전 입구" : $"{stats.Loop}회차   {stats.Floor}층";
            string previous = $"{stats.PreviousLoop}회차 {stats.PreviousFloor}층";
            best.text = stats.Floor == 0 ? "아직 입장한 층이 없어요" :
                stats.PreviousLoop == 0 ? "첫 기록" : improved ? "최고 기록 갱신     ·     이전 " + previous : "최고 기록     " + previous;
            floors.text = log.Completed.ToString("N0") + "층";
            fights.text = stats.Wins.ToString("N0") + "승";
            monsters.text = stats.Kills.ToString("N0") + "마리";
            RefreshTotal(total);
            Sample(root.reduceMotion ? Duration : 0);
        }

        internal void RefreshTotal(long total)
        {
            shown = journal.Earned;
            var parts = new List<string>(5);
            void Add(ThreadSource source, string name)
            {
                long n = journal.Amount(source);
                if (n > 0) parts.Add($"{name} {n:N0}");
            }
            Add(ThreadSource.Floor, "층 완료");
            Add(ThreadSource.Boss, "보스");
            Add(ThreadSource.Elite, "엘리트");
            Add(ThreadSource.Event, "이벤트");
            Add(ThreadSource.Arena, "투기장");
            breakdown.text = journal.Pending ? "저장 재시도 중  ·  게임을 종료하면 미지급분이 사라져요" : parts.Count > 0 ?
                string.Join("    ·    ", parts) : "층을 마치면 재봉실을 얻을 수 있어요";
            earned.text = shown > 0 ? $"+{shown:N0}개" : "0개";
            balance.text = shown == 0 || total < shown ? $"보유   {total:N0}개" : $"보유   {total-shown:N0}  →  {total:N0}개";
        }

        internal bool Skip()
        {
            if (Time.frameCount <= heldThrough) return true;
            if (clock >= Duration) return false;
            heldThrough = Time.frameCount;
            Sample(Duration);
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
                float t = Mathf.Min(Duration, clock + Time.unscaledDeltaTime);
                if (!opened && t >= .14f) { opened = true; root.Play(settle); }
                if (!recordCue && t >= .57f && improved) { recordCue = true; root.Play(shine); }
                if (!walletCue && t >= 1.07f && shown > 0) { walletCue = true; root.Play(collect); }
                Sample(t);
            }
            if (!actions.interactable && clock >= Duration && Time.frameCount > heldThrough &&
                pointer?.press.isPressed != true && keys?.enterKey.isPressed != true && keys?.spaceKey.isPressed != true)
                actions.interactable = actions.blocksRaycasts = true;
        }

        void Sample(float time)
        {
            clock = time;
            float Phase(float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,time));
            void Reveal(CanvasGroup part,float t,float y)
            {
                part.alpha = t;
                ((RectTransform)part.transform).anchoredPosition = new Vector2(0, -y*(1-t));
            }
            shade.alpha = Phase(0,.32f);
            Reveal(page,Phase(.12f,.47f),18);
            Reveal(record,Phase(.35f,.8f),12);
            Reveal(numbers,Phase(.76f,1.06f),9);
            Reveal(purse,Phase(.91f,1.28f),10);
            Reveal(actions,Phase(1.16f,Duration),6);
            actions.interactable = actions.blocksRaycasts = false;
            float travel = Phase(.38f,.86f);
            line.fillAmount = travel;
            sweep.anchoredPosition = new Vector2((travel-.5f)*780,57);
            sweep.localScale = Vector3.one * (improved && travel < 1 ? Mathf.Sin(travel*Mathf.PI) : 0);
            star.localRotation = Quaternion.Euler(0,0,28*(1-travel));
            float glint = Mathf.Sin(Phase(.94f,1.42f)*Mathf.PI);
            spool.localScale = Vector3.one * (1+.095f*glint);
            spool.localRotation = Quaternion.Euler(0,0,-8*glint);
        }
    }
}

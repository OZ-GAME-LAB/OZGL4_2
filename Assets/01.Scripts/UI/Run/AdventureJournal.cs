using OZGL4.Growth;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 일지는 모험 상태를 읽기만 한다. 표시나 닫기 때문에 층·보상·세이브가 갱신되지 않는다.
    public sealed class AdventureJournal : MonoBehaviour
    {
        public TMP_Text chapter, location, hero, life, experience, gold, battles, extraLabel, extraValue,
                        lastLabel, lastValue, note, section;
        public RawImage extraIcon, lastIcon;
        public GameObject recordRows, empty;
        public TMP_Text emptyTitle, emptyCopy;
        public UiControl close;
        [SerializeField] HudTrim portrait;
        UiRoot root;

        void Awake() => close.Clicked+=_=>root.DismissModal();

        internal void Present(UiRoot owner, bool endless, string mode, string place, JourneyHud hud,
                              int wins, int defeated, int arenaWins, int mana, int cells, ThreadJournal log, bool first)
        {
            root=owner;
            chapter.text=mode;
            location.text=place;
            var title=portrait && hud.portrait ? portrait.ShowPortrait(hud.portrait.Adventurer) : "모험가";
            hero.text=title+"   "+hud.level.text;
            life.text=hud.life.text;
            experience.text=hud.experience.text;
            gold.text=hud.gold.text;
            battles.text=wins+"회";
            bool preparing=first && wins==0 && (!endless || log==null || log.Earned==0);
            recordRows.SetActive(!preparing);
            empty.SetActive(preparing);
            emptyTitle.text="출발 전";
            emptyCopy.text="던전에 들어가면 여기에 모험 기록이 남습니다.";
            section.text=endless?"전투 기록":"모험 기록";
            extraIcon.uvRect=new Rect(endless?0:.75f,endless?1f/3:2f/3,.25f,1f/3);
            extraLabel.text=endless?"처치한 적":"최대 마나";
            extraValue.text=endless?$"{defeated:N0}마리":mana.ToString();
            lastIcon.uvRect=new Rect(endless ? .25f:.75f,endless?0:1f/3,.25f,1f/3);
            lastLabel.text=endless?"투기장":"수납칸";
            lastValue.text=endless?$"{arenaWins:N0}승":$"{cells}칸";
            if(endless && log!=null)
            {
                note.text=log.Earned>0 ? $"이번 모험에서 얻은 재봉실   {log.Earned:N0}개" : "층을 통과하면 재봉실을 얻습니다.";
                if (log.Revision>0) note.text+=$"\n최근 획득   {log.Last.Reason} +{log.Last.Total:N0}개";
            }
            else note.text=preparing ? $"최대 마나   {mana}      ·      수납칸   {cells}칸" :
                "이번 모험을 마치면 기록이 초기화됩니다.";
            owner.OpenModal(gameObject,close.gameObject);
        }
    }
}

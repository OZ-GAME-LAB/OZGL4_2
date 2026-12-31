#if UNITY_EDITOR || DEVELOPMENT_BUILD
using OZGL4.Growth;
using System;
using Dungeon;
using OZGL4.BattleCore;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        [SerializeField, InspectorName("개발 도구 (F1)")]
        [Tooltip("에디터와 개발 빌드에서 F1로 테스트 패널을 엽니다. 일반 빌드에서는 사용할 수 없습니다.")]
        bool enableDeveloperTools = true;

        GameObject tools;
        int toolPage;
        float? normalSpeed;
        BagStory mutedStory;
        bool silentStart;
        string notice;

        void CheckTools()
        {
            if (!enableDeveloperTools)
            {
                if (tools || normalSpeed.HasValue) StopTools();
                return;
            }
            if (tools && tools.activeSelf)
            {
                if (Keyboard.current?.f1Key.wasPressedThisFrame == true) CloseTools();
                return;
            }
            if (Keyboard.current?.f1Key.wasPressedThisFrame == true && CanTest()) ShowTools();
        }

        bool CanTest() => !Root.CapturesGameInput && !Reading && !Opening && !resolving && !inMenu &&
            !ui.EditingSearch && !Bag.IsExpanding && (Route == "title" ||
            Route == "map" && !routes.Entering || fighting && battle.Phase == BattlePhase.PlayerTurn);

        void CloseTools()
        {
            if (tools && tools.activeSelf && Root.HasModal) Root.CloseModal();
        }

        void StopTools()
        {
            CloseTools();
            if (tools) Destroy(tools);
            tools = null;
            if (normalSpeed.HasValue) Time.timeScale = normalSpeed.Value;
            normalSpeed = null;
        }

        void Practice() => Payments.Practice();

#if UNITY_EDITOR
        public enum UiTest { Threads, Map, Road, Shop, Rest, Journal }
        public static string RoadLabel(int index) => RoadView.TitleOf((RoadKind)index);

        // 본편 UI 관리 재생에서만 기존 연습 기능과 방문 절차를 사용한다.
        public void PreviewUi(UiTest test, int index = 0)
        {
            if (!OZGL4.Save.RunSaveFile.Isolated ||
                UnityEditor.SessionState.GetString("GameLab.UI.Management.Live", "") != OZGL4.Save.RunSaveFile.SaveDirectory ||
                !CanTest()) return;
            if (Route == "title")
            {
                if (test == UiTest.Road && index >= 1 && index <= (int)RoadKind.Bern && TryGetComponent<UnknownRoad>(out var road))
                    TestRoad(road, (RoadKind)index);
                else if (test == UiTest.Threads)
                {
                    Practice();
                    Threads.Reward(Guid.NewGuid().ToString("N"), 1, false, 100);
                }
                else if (test == UiTest.Map)
                {
                    Practice();
                    if (BeginEndless(default))
                    {
                        Wallet.Deposit(650);
                        Status();
                    }
                }
                return;
            }
            if (Route != "map" || !Endless || finishRoom != null) return;
            if (test == UiTest.Journal) OpenJournal();
            else if (test == UiTest.Shop) EnterShop(null, () => { });
            else if (test == UiTest.Rest) EnterRest(null, 25, () => player.Heal(restAmount), () => { });
        }
#endif

        void SetSpeed(int speed)
        {
            normalSpeed ??= Time.timeScale;
            Time.timeScale = speed;
        }

        void Silence()
        {
            silentStart = !silentStart;
            EndAside();
            if (silentStart) { mutedStory = story; story = null; }
            else { story = mutedStory; mutedStory = null; }

            if (Route == "map") OfferDiscovery();
        }

        void DevStart()
        {
            mutedStory = null;
            if (!silentStart || Endless) return;
            Practice();
            mutedStory = story;
            story = null;
        }

        void SkipRoom()
        {
            var node = routes.Selected;
            if (!rooms.isActiveAndEnabled || !map.CanSelect(node) || node.Next.Count == 0) return;
            rooms.enabled = false;
            try { if (map.Select(node)) map.CompleteCurrent(); }
            finally { rooms.enabled = true; }
            ui.Show("map");
        }

        void WinFight()
        {
            for (int i = 0; i < 32 && fighting && battle.Phase == BattlePhase.PlayerTurn; i++)
                if (!battle.UseItem(new BattleItemEffect(0, 100000), battle.DefaultTargetSlot, out _)) break;
        }

        // 현재 마나를 amount 만큼 늘린다. 최대 마나가 모자라면 모자란 만큼만 최대 마나도 늘린다
        void AddMana(int amount)
        {
            player.IncreaseMaxMp(player.CurrentMp + amount - player.MaxMp);
            player.RestoreMp(amount);
            notice = "마나   "+player.CurrentMp+" / "+player.MaxMp;
        }

        // 개발용 오버레이. 게임과 같은 모달 스택으로 하단 입력 차단.
        void ShowTools()
        {
            if (tools) Destroy(tools);
            var font = Root.GetComponentInChildren<TMP_Text>(true).font;
            RectTransform Rect(string key, Transform parent, float x, float y, float w, float h)
            {
                var t = (RectTransform)new GameObject(key, typeof(RectTransform)).transform;
                t.SetParent(parent, false);
                t.sizeDelta = new Vector2(w, h);
                t.anchoredPosition = new Vector2(x, y);
                return t;
            }
            void Label(RectTransform rect, string text, int size)
            {
                var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
                label.font = font;
                label.fontSize = size;
                label.alignment = TextAlignmentOptions.Center;
                label.color = new Color32(253,236,201,255);
                label.text = text;
                label.raycastTarget = false;
            }
            var shade = Rect("DevOnly", Root.popupLayer, 0, 0, 0, 0);
            tools = shade.gameObject;
            shade.anchorMin = Vector2.zero;
            shade.anchorMax = Vector2.one;
            tools.AddComponent<Image>().color = new Color(0,0,0,.6f);
            var road = GetComponent<UnknownRoad>();
            bool roadTools = road && road.Ready && (Route == "map" || Route == "title");
            var pad = Rect("F1",shade,roadTools ? -193 : 0,0,800,630);
            RectTransform events = null;
            if (roadTools)
            {
                events = Rect("Road tests", shade, 413, 0, 370, 630);
                events.gameObject.AddComponent<Image>().color = new Color32(36,25,27,253);
                Label(Rect("Road title",events,0,265,342,48),"미지의 길",28);
                Label(Rect("Road info",events,0,213,345,53),"새 연습 지도에서 시작합니다.",18);
            }
            pad.gameObject.AddComponent<Image>().color = new Color32(29,23,28,253);
            Label(Rect("Title",pad,0,265,750,48),"개발 도구     /     "+Route+"     /     F1 닫기",26);
            Label(Rect("Info",pad,0,212,770,44),notice ?? "기능을 사용하면 이번 판의 재봉실은 저장되지 않아요.",19);
            GameObject focus = null;
            void Key(int i,string text,Action action,bool ok=true,bool stay=false,bool cheat=true)
            {
                var cell = i < 18 ? Rect(text,pad,-248+i%3*248,146-i/3*68,234,54)
                    : Rect(text,events,0,150-(i-18)*58,314,48);
                cell.gameObject.AddComponent<Image>().color = new Color32(97,68,48,255);
                var button = cell.gameObject.AddComponent<Button>();
                button.interactable = ok;
                if (ok && !focus) focus = cell.gameObject;
                Label(Rect("Caption",cell,0,0,226,48),text,19);
                button.onClick.AddListener(() =>
                {
                    CloseTools();
                    if (cheat) Practice();
                    notice = null;
                    action();
                    if (stay && CanTest()) ShowTools();
                });
            }
#if UNITY_EDITOR
            if (InTrial)
            {
                pad.Find("Info").GetComponent<TMP_Text>().text = "연습을 마치면 원래 지도와 가방으로 돌아갑니다.";
                Key(0, "이어서 싸우기", () => { }, true, false, false);
                Key(1, "1배속", () => SetSpeed(1), true, true, false);
                Key(2, "3배속", () => SetSpeed(3), true, true, false);
                Key(3, "처음부터 다시", () => StartCoroutine(RepeatTrial()), true, false, false);
                Key(4, "지도로 돌아가기", LeaveTrial, true, false, false);
                Key(5, "마나 +1", () => AddMana(1), true, true, false);
                if (trialPanel && trialPanel.bern && trialPanel.bern.Selected)
                    Key(6, "패턴 다시 선택", () => StartCoroutine(ReselectTrial()), true, false, false);
                Root.OpenModal(tools,focus,CloseTools);
                return;
            }
#endif
            bool atTitle = Route=="title";
            bool onMap = Route=="map";
            bool playerReady = !atTitle;
            Key(0,silentStart?"스토리 켜기":"스토리 끄기",Silence,atTitle || !fighting && !Endless,true);
            Key(1,"1배속",()=>SetSpeed(1),true,true,false);
            Key(2,"3배속",()=>SetSpeed(3),true,true,false);
            Key(3,"선택한 층 건너뛰기",SkipRoom,onMap && routes.Selected?.Next.Count>0);
            Key(4,"전투 승리",WinFight,fighting);
            Key(5,"체력 · 마나 회복",()=>{player.Heal(player.MaxHp);player.RefillMp();if (!fighting) Status();},playerReady);
            Key(6,"골드 +10,000",()=>{Wallet.Deposit(10000);Status();},playerReady && !fighting);
            Key(7,"연습용 재봉실 +100",()=>{
                Threads.Reward(Guid.NewGuid().ToString("N"),1,false,100);
                notice = "연습용 재봉실   "+Threads.Balance+"개";
            },true,true);
            Key(8,"닫기",()=>{},true,false,false);
            if (atTitle) Key(10,"무한 모드 준비 테스트",()=>BeginEndless(new AdventurePreparation(3,3,true)));
            // 전투 중 마나 늘리기. 가득 차 있으면 최대 마나도 한계(MaxMpLimit)까지 함께 늘린다
            if (fighting)
            {
                bool canAddMana = player.CurrentMp < player.MaxMpLimit;
                Key(9,"마나 +1",()=>AddMana(1),canAddMana,true);
                Key(10,"마나 "+player.MaxMpLimit+"까지 채우기",()=>AddMana(player.MaxMpLimit-player.CurrentMp),canAddMana,true);
            }
            if (onMap)
            {
                var entries = ui.inventory.library.entries;
                int n = entries.Length;
                for (int i=0;i<6 && toolPage*6+i<n;i++)
                {
                    var item = entries[toolPage*6+i].item;
                    if (!item) continue;
                    Key(9+i,item.Data.displayName,()=>{
                        notice = Bag.TryAdd(item,out _) ? item.Data.displayName+" 추가" : "가방에 빈자리가 없어요.";
                    },true,true);
                }
                Key(15,"이전",()=>toolPage--,toolPage>0,true,false);
                Key(16,"아이템  "+(toolPage+1)+" / "+((n+5)/6),()=>{},false);
                Key(17,"다음",()=>toolPage++,6*(toolPage+1)<n,true,false);
            }
            if (roadTools)
            {
                for (int i=0; i<(int)RoadKind.Bern; i++)
                {
                    var kind = (RoadKind)(i+1);
                    Key(18+i, RoadView.TitleOf(kind), () => TestRoad(road, kind), true, false, false);
                }
                if (roadReturn != null && onMap && PracticeRun)
                    Key(25,"원래 모험으로",ReturnFromRoad,true,false,false);
            }
            Root.OpenModal(tools,focus,CloseTools);
        }
    }
}
#endif

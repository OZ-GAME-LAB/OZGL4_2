using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        BagStory story;
        BagStoryView dialogue;
        Button discovery;
        StoryLeather outfit;
        string outfitKey;
        bool Reading=>dialogue && dialogue.Busy;
        internal StoryLeather Outfit=>outfit;

        void RestartStory()
        {
            ResetJourney();
            story=new BagStory();
            DressBag();
        }

        internal void DressBag()
        {
            if(outfitKey==story.Dress)return;
            outfitKey=story.Dress;
            var old=outfit;
            outfit=outfitKey!=null?new StoryLeather(outfitKey):null;
            if(dialogue)dialogue.dialogue.bag.Wear(outfit);
            if(battlePanel.bag)battlePanel.bag.Wear(outfit);
            foreach(var page in ui.panels)
                foreach(var actor in page.GetComponentsInChildren<TalkingBag>(true))
                    actor.Wear(outfit);
            old?.Dispose();
        }

        void OnDestroy()
        {
            outfit?.Dispose();
            if(dialogue)Destroy(dialogue.gameObject);
            if(picker)Destroy(picker.gameObject);
        }

        void ReadStory(int floor,System.Action after)
        {
            if(!dialogue)
                dialogue=Instantiate(Resources.Load<BagStoryView>("GameLab/Story/StoryStage"),Root.popupLayer,false);
            EndAside();
            dialogue.Begin(this,story,floor,()=>{StoryItems(floor);GiveBagTime(12);after?.Invoke();});
        }

        internal event System.Action FirstBattleReady;

        void FirstBattle()
        {
            FirstBattleReady?.Invoke();
            map.Select(map.Available[0]);
        }

        void BeginTravel()
        {
            var node=routes.Selected;
            if(!map.CanSelect(node))return;
            if(story!=null && story.BeforeTravel(node.Floor) && !story.Read(node.Floor))
            {
                ReadStory(node.Floor,()=>{
                    if(routes.Selected==node && map.CanSelect(node))routes.Travel();
                });
                return;
            }
            routes.Travel();
        }

        // 9층은 길을 고르는 도중에만 말을 건다. 그냥 출발해도 된다.
        void OfferDiscovery()
        {
            if(discovery)discovery.gameObject.SetActive(false);
            if(story==null || map.Available.Count==0)return;
            int floor=map.Available[0].Floor;
            if(floor!=9 || story.Read(floor))return;
            if(!discovery){
                discovery=Instantiate(Resources.Load<Button>("GameLab/Story/StoryHint"),Page.transform,false);
                discovery.onClick.AddListener(InspectDiscovery);
            }
            discovery.GetComponentInChildren<TMP_Text>(true).text="가방    “"+story.Discovery+"”     ›";
            discovery.transform.SetAsLastSibling();
            discovery.gameObject.SetActive(true);
        }
        void InspectDiscovery()
        {
            if(!discovery || routes.Entering || Root.CapturesGameInput || map.Available.Count==0)return;
            var floor=map.Available[0].Floor;
            if(floor!=9 || story.Read(floor))return;
            ReadStory(floor,OfferDiscovery);
        }

        // 흑룡을 잡은 기록은 그대로 두고 마지막 대화와 이어지는 그림과 문구만 바꾼다.
        void ShowEnding()
        {
            if(story?.Final==null || ui.Current!="result")return;
            PresentEnding(ui,story.Survived ? "survivor" : story.Final);
        }

        internal static void PresentEnding(UiShowcase owner, string path)
        {
            var (ending,title,words)=path switch{
                "survivor"=>("생환","왼손","“……종이만요.”"),
                "hunger"=>("포식","첫 종이 울릴 때","“오른쪽.”"),
                "release"=>("해방","한 땀","“아뇨. 거긴 그대로 둬 주세요.”"),
                _=>("우정","빵 두 개","“빵 두 개 주세요.”")
            };
            var panel=owner.currentPanel;
            var fields=panel.Find("panel_vellum_0").texts;
            fields[0].text="던전 클리어    ·    "+ending;
            fields[1].text=title;
            fields[2].text=words;
            var room=panel.Find("room_journey_0");
            var still=panel.GetComponentInChildren<EndingStill>(true);
            if(still)still.Show(path);
            if(path!="hunger")return;
            var scene=owner.samples.Resolve("result/loss");
            if(scene?.layout==null || room==null || !room.graphic)return;
            foreach(var art in scene.layout)
                if(art.key==room.key && art.sprite)room.graphic.sprite=art.sprite;
        }

        void StoryResult(bool win)
        {
            int section=win?Floor:-Floor;
            if(story!=null && section is 15 or -15 or -7 && !story.Read(section))
                ReadStory(section,()=>{
                    Result(win);
                    if(win)ShowEnding();
                });
            else Result(win);
        }
    }
}

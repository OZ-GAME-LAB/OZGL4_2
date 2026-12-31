using UnityEngine;
namespace GameLab.UI
{
    public sealed partial class UiShowcase
    {
        int road,beat;
        ForgeStation forge;
        MerchantCounter merchant;
        BagItem smithItem;
        bool forgeFromBag;
        ItemBrowser browser;
        internal IItemUnlocks AccountUnlocks { get; set; }
        internal bool FromTitle => PreviousScreen=="title";
        internal string CodexOrigin => PreviousScreen switch {
            "title"=>"타이틀", "village"=>"마을", "map"=>"탐험 지도",
            "shop"=>"상점", "forge"=>"마력 부여", "rest"=>"휴식처", _=>"모험"
        };
        public ItemTooltip tooltip;
        bool fullscreen;
        string eventChoice,chosen,returnPick;
        void Record(UiIntent intent,string key){
            var queue=currentPanel.requests;
            if(queue.Request(intent,Current,key))queue.Reply(queue.Current.ticket,true);
        }
        public string moviePath;

        internal void PlayStoryOpening(System.Action begin)
        {
            var next=samples.Resolve("opening");
            var panel=System.Array.Find(panels,p=>p && p.screenId=="opening");
            if(next==null || !panel || !panel.film){begin();return;}

            // 모드 선택 직후에는 오프닝 메뉴와 패널 등장 연출을 건너뛴다.
            headers?.Finish();
            ReplacePanel(panel,next,false);
            AfterChange();
            panel.film.Play(0,begin);
        }

        public void LockBehind(){
            bool overlay=false;
            foreach(var state in active.layout){
                if(state.role=="overlay")overlay=true;
                var c=currentPanel.Find(state.key)?.control;
                if(c)ButtonFinish.SetAvailable(c.button, overlay&&!state.disabled);
            }
            if(Bag){
                Bag.fold.interactable=false;Bag.ask.interactable=false;Bag.action.button.interactable=false;
                Bag.grid.SetCellInput(false);
                foreach(var item in Bag.grid.Items)item.button.interactable=false;
            }
            if(currentPanel.battle){
                Bag.speechAnchor.gameObject.SetActive(false);
                currentPanel.battle.traveller.gameObject.SetActive(false);
                currentPanel.battle.ShowCount(0);
                foreach(var b in currentPanel.battle.targets)b.interactable=false;
            }
        }
        void Title()=>Show("title");
        void TargetPicked(int i)=>Handle("target:"+i);
        partial void EnterScene(){
            beat=0;
            chosen=active.mode=="level"?"focus":"potion";
            road=active.mode=="camp"?3:active.mode=="boss"?5:0;
            if(currentPanel.film){
                var movie=currentPanel.film;movie.linked=Current=="opening";movie.Finished+=Title;
                movie.Source=Run ? null : moviePath;
            }
            if(currentPanel.battle){
                currentPanel.battle.TargetChosen+=TargetPicked;
            }
            if(Bag){
                Bag.ask.interactable=true;Bag.fold.interactable=active.screen!="dialogue";
                Bag.grid.SetCellInput(true);
                foreach(var item in Bag.grid.Items)item.button.interactable=true;
            }
            if(Current=="battle/menu"||Current=="title/exit")LockBehind();
            if(active.screen=="reward")BeginVictory();
            if(!Run && Current=="event/done")PresentChoice();
            if(active.screen=="dialogue")Bag.Say(active.line);
            forge=currentPanel.GetComponent<ForgeStation>();
            merchant=currentPanel.GetComponent<MerchantCounter>();
            browser=currentPanel.GetComponent<ItemBrowser>();
            if(browser){
                if(browser.unlocks)browser.unlocks.Enter(this);
                browser.Display(active.mode,0,searchQuery);
            }
            if(currentPanel.search){
                currentPanel.search.restoreOriginalTextOnEscape=false;
                currentPanel.search.onEndEdit.AddListener(SearchEnded);
                currentPanel.search.SetTextWithoutNotify(searchQuery);currentPanel.search.onValueChanged.AddListener(Filter);
            }
        }
        partial void ExitScene(){
            EndCue();
            browser=null;
            if(merchant){merchant.Close();merchant=null;}
            if(forge){smithItem=forge.Selected;forge.Close();forge=null;}
            victory=null;
            if(!currentPanel)return;
            if(currentPanel.film){currentPanel.film.Finished-=Title;currentPanel.film.Stop();}
            if(currentPanel.search){
                currentPanel.search.onEndEdit.RemoveListener(SearchEnded);
                currentPanel.search.onValueChanged.RemoveListener(Filter);
            }
            if(currentPanel.battle){
                currentPanel.battle.TargetChosen-=TargetPicked;
            }
        }
        int searchEndFrame=-1;
        void SearchEnded(string _) => searchEndFrame=Time.frameCount;
        internal bool EditingSearch => currentPanel && currentPanel.search && (currentPanel.search.isFocused || searchEndFrame==Time.frameCount);

        void Filter(string query){
            if(browser)browser.Search(query);
        }
        void Choice(string command){
            var e=samples.Alternative(Current,command);
            currentPanel.Render(e.layout);
            if(currentPanel.search)Filter(currentPanel.search.text);
        }
        partial void OtherAction(string command,ref bool handled){
            handled=true;
            if(currentPanel.film){
                if(command=="start")currentPanel.film.Play();
                else if(command=="select")currentPanel.film.ToggleList();
                else Title();
                return;
            }
            if(command=="dialogue"&&beat++==0){
                string line=active.mode=="guide"?"이제 적을 골라. 맞는 건 네 몫이야.":active.mode=="after"?"저기요! 혹시 던전에 들어가시나요?":"내 주인이 저 안에 있거든. 네가 앞장서.";
                // Bag.speechAnchor.sizeDelta=new Vector2(360f,99.6f);Bag.speechAnchor.anchoredPosition=new Vector2(672f,-105f);
                UiWidget.Place(Bag.speechAnchor,active.bubble);
                Bag.Say(line);currentPanel.Find("panel_talk-card_0").texts[0].text="말하는 가방　 /　 2 · 2";
                foreach(var w in currentPanel.widgets)if(w.control&&w.control.command=="dialogue")w.texts[0].text=active.mode=="guide"?"적 고르기":active.mode=="after"?"다음 모험가":"마을로";
                return;
            }
            if(browser && browser.Choose(command))return;
            if(forge && command=="forge"){ReforgePreview();return;}
            if(forge && (command=="forge-back" || forgeFromBag && command=="go:bag")){Back();return;}
            if(command=="rest" && Current=="rest"){RestPreview();return;}
            if(command.StartsWith("pick:")){chosen=command.Substring(5);Choice(command);return;}
            if(command.StartsWith("route:")){
                SelectRoad(command);
                return;
            }
            if(active.screen=="map" && rehearsal){
                if(command=="center"){Routes.Center();return;}
                if(command=="travel"){rehearsal.Travel();return;}
            }
            if(command=="travel"){VisitRoad();return;}
            if(command.StartsWith("event:")){
                eventChoice=command.Substring(6);Show("event/done",true);
                return;
            }
            if(Current=="event/done" && command.StartsWith("go:"))eventChoice=null;
            if(command=="claim")Record(UiIntent.Reward,chosen);
            if(command=="apply")Record(UiIntent.Apply,active.mode);
            if(merchant && command=="go:map" && fromMarketRoad){Show("map/camp");return;}
            if(command=="trade"){TradePreview();return;}
            if(command=="tier" && browser){browser.CycleTier();return;}
            if(command=="item-search"){currentPanel.search.ActivateInputField();return;}
            if(command=="enable-fx"||command=="audio"||command=="sound"){
                root.muted=!root.muted;
                PresentOptions();
                return;
            }
            if(command=="volume")return;
            if(command=="fullscreen" || command=="screen"){
                fullscreen=!fullscreen;
                PresentOptions();
                return;
            }
            if(command=="exit"){Title();return;}
            handled=false;
        }
    }
}

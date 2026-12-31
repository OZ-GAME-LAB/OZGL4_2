using System;
using UnityEngine;

namespace GameLab.UI
{
    // State for DEV_UIManagement only. Never writes scene samples, game saves or map nodes.
    public sealed partial class UiShowcase
    {
        sealed class PauseState
        {
            public readonly string route,item;
            public readonly int target,count;
            public readonly bool folded;
            public PauseState(string route,string item,int target,int count,bool folded)
            {
                this.route=route;this.item=item;this.target=target;this.count=count;this.folded=folded;
            }
        }
        PauseState pauseState;
        (bool muted,float volume,bool fullscreen) settingsSnapshot;
        int previewHP=38, gold=68, previewXP=32, wins;
        string searchQuery="",rewardExit="map/camp";
        bool finalApproach,fromMarketRoad;
        static readonly string[] Visits={"battle","event","shop","rest","enemy/elite","enemy","enemy/final"};

        internal bool TryPreviewChallenge(string mode)
        {
#if UNITY_EDITOR
            if (rehearsal)
            {
                rehearsal.PreviewChallenge(this, mode);
                return true;
            }
#endif
            return false;
        }

        // 공용 화면 이동으로 이어지는 명령은 false를 반환한다.
        bool HandlePreviewCommand(string command)
        {
            switch (command)
            {
                case "journal" when rehearsal:
                    PreviewJournal();
                    return true;
                case "apply" when rehearsal && active.screen == "settings":
                    CommitOptions(false);
                    break;
                case "go:map" when visits:
                    return visits.Depart(() => Show("map/camp"));
                case "start" when active.screen == "title":
                    if (currentPanel.TryGetComponent<TitleMenu>(out var menu))
                    {
                        menu.Choose(() => {
                            ResetPreview();
                            if (!TryPreviewChallenge("story")) Show("dialogue");
                        });
                        return true;
                    }
                    ResetPreview();
                    break;
                case "new" when active.screen == "result":
                    ResetPreview();
                    if (TryPreviewChallenge("story")) return true;
                    break;
                case "restart" when Current == "battle/menu":
                    RestartPreview();
                    return true;
            }
            return false;
        }

        void ResetPreview()
        {
            foreach(var panel in panels)
                if(panel.TryGetComponent<MerchantCounter>(out var m))m.ResetStock();
            if(rehearsal)rehearsal.ResetMap();
            previewHP=38;gold=68;previewXP=32;wins=0;smithItem=null;forgeFromBag=false;
            eventChoice=null;pauseState=null;rewardExit="map/camp";
            finalApproach=fromMarketRoad=false;
            if(inventory && testBag && testLevel)inventory.SeedPreview(this);
        }

        void ResumePreview()
        {
            var saved=pauseState;
            pauseState=null;
            Switch(samples.Resolve(saved?.route??"battle"));
            if(saved==null)return;
            CountEnemies(saved.count);
            Bag.SetFolded(saved.folded,false);
            if(saved.item==null)return;
            if(selection!=saved.item && Array.Exists(active.items,e=>e.id==saved.item && e.kind is "blade" or "focus"))
                Pick(saved.item);
            if(selection!=null)LookAt(saved.target);
        }

        void RestartPreview()
        {
            var route=pauseState?.route;
            pauseState=null;
            Switch(samples.Resolve(route!=null && route.StartsWith("enemy",StringComparison.Ordinal)?route:"battle"));
        }

        internal const string MapReturnCaption="지도로 돌아가기";

        internal string ReturnCaption(string fallback)
        {
            if(rehearsal && pauseState!=null)return "전투 계속";
            if(!Run && !rehearsal)return fallback;
            if(Run && Run.InBattleMenu)return "전투 계속";
            if(!CanReturn)return fallback;
            return PreviousScreen switch{
                "shop"=>"상점으로", "forge"=>"마력 부여로", "map"=>MapReturnCaption,
                "village"=>"마을로", "title"=>"타이틀로", _=>fallback
            };
        }

        bool settingsPending,openingOptions;
        GameOptions options;
        internal AdventureRetire RetirePrompt => options ? options.retirement : null;
        internal static string Aspect()
        {
            int x=Screen.width,y=Screen.height;
            if(x==0||y==0)return "";
            int a=x,b=y;
            while(b!=0)(a,b)=(b,a%b);
            return $"{x/a} : {y/a}";
        }

        internal void ApplyRunOptions(bool remember)
        {
            CommitOptions(remember);
            if (!Application.isEditor) Screen.fullScreen = fullscreen;
        }

        void CommitOptions(bool remember)
        {
            if(options && options.isActiveAndEnabled)options.Commit(remember);
        }
        void SettingsReturn(bool refresh=false)
        {
            var pending=settingsSnapshot!=(root.muted,root.volume,fullscreen) || (options && options.Changed);
            if(!refresh && pending==settingsPending)return;
            settingsPending=pending;
            if(options)
            {
                options.ShowReturn(pending?"변경 취소":ReturnCaption("돌아가기"));
                return;
            }
            var button=currentPanel.Find("control_j-btn_3");
            button.texts[0].text=pending?"변경 취소":ReturnCaption("뒤로");
        }

        void PresentOptions()
        {
            void Set(string key,bool state){
                var option=currentPanel.Find(key);
                if(option!=null && option.anchor.gameObject.activeSelf)
                    option.graphic.GetComponent<OptionIndicator>()?.Display(state);
            }
            if(active.screen=="settings"){
                if(Run || rehearsal)
                {
                    if(!options)
                    {
                        options=currentPanel.GetComponentInChildren<GameOptions>(true);
                        if(!options)options=Instantiate(Resources.Load<GameOptions>("GameLab/GameOptions"),currentPanel.transform,false);
                        openingOptions=true;
                    }
                    options.Bind(this,openingOptions,fullscreen,Aspect());
                    openingOptions=false;
                    SettingsReturn(true);
                    return;
                }
                SettingsReturn(true);
                Set("control_enable-fx_0",!root.muted);
                Set("control_screen-switch_0",fullscreen);
                if(active.mode=="audio"){
                    var volume=currentPanel.Find("control_volume_0");
                    volume.anchor.GetComponent<VolumeTrack>()?.Bind(root,currentPanel.Find("panel_vellum_0").texts[3]);
                }
            }else if(currentPanel.battle){
                Set("control_fullscreen_0",fullscreen);
                Set("control_menu-audio_0",!root.muted);
                currentPanel.battle.ShowSound(root.muted);
                if(rehearsal && currentPanel.Find("hud_turn-stamp_0")!=null){
                    currentPanel.battle.OpenSettings=OpenPreviewSettings;
                    currentPanel.battle.SetJourney(rehearsal.EndlessPreview,1);
                    currentPanel.battle.ShowExamples(active);
                }
            }
        }

        void OpenPreviewSettings() => Handle("pause");

        void PresentChoice()
        {
            var source=Array.Find(samples.Resolve("event").layout,w=>w.command=="event:"+(eventChoice??"rest"));
            if(source==null)return;
            currentPanel.Find("panel_vellum_0").texts[3].text=source.labels[0].text;
            var button=currentPanel.Find("control_j-btn_0");
            button.texts[0].text=source.labels[1].text;
            button.control.command="go:"+(eventChoice??"rest");
        }

        void SelectRoad(string command)
        {
            if(!int.TryParse(command.Substring(6),out int index))return;
            var node=currentPanel.Find("control_pin_"+index);
            if(node==null || !node.control.button.IsInteractable())return;
            road=index;
            Choice(command);
            PresentPreview();
            var here=Array.Find(active.layout,w=>w.command!=null && w.command.StartsWith("route:") &&
                w.labels.Length>0 && w.labels[0].text.StartsWith("◆"));
            if(here!=null)BeginCue(PreviewFeedback.Cue.Path,node.anchor,currentPanel.Find(here.key).anchor,.56f);
        }

        void VisitRoad()
        {
            if(active.screen!="map")return;
            int index=finalApproach && road==5?6:road;
            Record(UiIntent.Travel,index.ToString());
            fromMarketRoad=index==2;
            Show(Visits[index],true);
        }

        void PresentPreview()
        {
            PresentOptions();
            if(active.screen=="map" && rehearsal)rehearsal.ShowMap(this);
            else if(Current=="map/boss" && finalApproach){
                currentPanel.Find("control_pin_5").texts[0].text="◇ 최종 보스";
                currentPanel.Find("panel_j-header_0").texts[0].text="제1층　 /　 15구간";
                var labels=currentPanel.Find("panel_vellum_0").texts;
                labels[0].text="다음 구간　 /　 최종 보스";
                labels[1].text="황혼의 군주";
                labels[2].text=RunMap.FinalBossHint();
            }
            if(!inventory || !testBag || !testLevel)return;
            if(inventory.Target==null && active.screen is ("shop" or "forge" or "village"))
                inventory.SeedPreview(this);
            if(active.screen=="rest" && previewHP==48 && active.mode!="full"){
                currentPanel.Render(samples.Resolve("rest/full").layout);
            }
            if(active.screen=="rest"){
                var hp=active.mode=="full"?48:previewHP;
                var stats=currentPanel.Find("panel_j-stats_0").texts;
                stats[1].text=hp+" / 48";
                stats[3].text="+"+(48-hp);
                stats[5].text="48";
                currentPanel.GetComponentInChildren<RestGauge>(true).Display(hp,48-hp,48);
                currentPanel.Find("control_j-btn_1").texts[0].text=hp==48?"휴식처 나가기":"휴식하기";
            }
            if(active.screen=="village"){
                if(rehearsal && currentPanel.Find("control_j-btn_3") is {control:{command:"go:codex"}} duplicate){
                    duplicate.anchor.gameObject.SetActive(false);
                    var enter=currentPanel.Find("control_j-btn_4").anchor;
                    enter.anchoredPosition=new Vector2(enter.anchoredPosition.x,-730);
                }
                var stats=currentPanel.Find("panel_j-stats_0").texts;
                stats[1].text=previewHP+" / 48";
                stats[2].text="최대 마나";
                stats[3].text=active.limit.ToString();
                stats[5].text=testBag.Inventory.UsedCount+" / "+testBag.Inventory.OpenCount;
            }
            if(active.screen=="result"){
                RunRoomView.Button(currentPanel,1,"새 게임","new");
                var stats=currentPanel.Find("panel_j-stats_0").texts;
                stats[0].text="도달 구간";
                stats[1].text=active.mode=="loss"?"7층":"15층";
                if(wins>0){stats[3].text=wins+"회";stats[5].text=gold+" G";}
            }
            if(InBattle){
                var player=currentPanel.Find("hud_traveller_0");
                if(player!=null)player.texts[1].text="Lv. "+testLevel.Level;
                if(player!=null && player.anchor.gameObject.activeSelf){
                    int hp=active.mode=="danger" && int.TryParse(player.texts[2].text,out var low)?low:previewHP;
                    int.TryParse(player.texts[4].text,out int block);
                    currentPanel.battle.ShowStatus(hp,48,block,hp);
                }
            }
            PresentWallet();
            BindFeedback();
            if(forge)forge.Open(this,smithItem,gold,forgeFromBag);
            if(merchant)merchant.Open(this,Current=="shop/poor"?3:gold,active.mode=="sell",Current=="shop/poor");
        }

        JourneyHud previewHud;
        AdventureJournal previewBook;

        void PreviewJournal()
        {
            if(!previewHud || !previewHud.isActiveAndEnabled || root.CapturesGameInput)return;
            if(!previewBook)previewBook=Instantiate(Resources.Load<AdventureJournal>("GameLab/AdventureJournal"),root.popupLayer,false);
            var place=active.screen switch{
                "village"=>"성문 앞 광장", "shop"=>"상점", "forge"=>"마력 부여", _=>"탐험 지도"
            };
            bool start=active.screen=="village";
            var floor=rehearsal.map.Current?.Floor??0;
            var progress=start?"출발 준비":floor>0?$"제{floor}층":"던전 입구";
            bool endless=rehearsal.EndlessPreview;
            previewBook.Present(root,endless,endless?"무한 모드   ·   1회차":"스토리 모드",
                progress+"   ·   "+place,previewHud,wins,0,0,active.limit>0?active.limit:3,
                testBag.Inventory.OpenCount,rehearsal.Records,start);
        }

        void PresentWallet()
        {
            previewHud=null;
            var hud=currentPanel.Find("panel_j-hud_0");
            if(hud==null || !hud.anchor.gameObject.activeSelf)return;
            if(rehearsal){
                previewHud=hud.anchor.GetComponentInChildren<JourneyHud>(true);
                if(!previewHud)previewHud=Instantiate(Resources.Load<JourneyHud>("GameLab/JourneyHud"),hud.anchor,false);
                UiWidget.Place(hud.anchor,new Rect(642,64,1190,122));
                if(hud.graphic)hud.graphic.enabled=false;
                foreach(var label in hud.texts)if(label)label.enabled=false;
                foreach(var key in new[]{"control_j-btn_0","control_j-btn_1"}){
                    var button=currentPanel.Find(key);
                    if(button?.control && button.control.command is "go:bag" or "go:settings")
                        button.anchor.gameObject.SetActive(false);
                }
                previewHud.Bind(this,rehearsal.EndlessPreview,"Lv. "+testLevel.Level,
                    previewHP+" / 48",previewHP/48f,previewXP+" / 100",previewXP/100f,Current=="shop/poor"?3:gold);
                if(rehearsal.EndlessPreview)previewHud.ShowThreads(rehearsal.Wallet,rehearsal.Records,0);
                return;
            }
            hud.texts[1].text="Lv. "+testLevel.Level;
            hud.texts[2].text=previewHP+" / 48";
            hud.texts[3].text=previewXP+" / 100";
            hud.texts[5].text=(Current=="shop/poor"?3:gold)+" G";
        }

        void ApplyRewardPreview(UiExample result,bool collected)
        {
            // Reward labels are example data supplied by the showcase. Never roll drops here.
            if(!collected && int.TryParse(result.gold?.Trim('+',' ','G'),out int amount))gold+=amount;
            if(int.TryParse(result.experience?.Split('+')[^1],out int xp))
                previewXP=Mathf.Min(100,(result.mode=="level"?0:previewXP)+xp);
        }
    }
}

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

        internal string ReturnCaption(string fallback)
        {
            if(!Run)return fallback;
            if(Run.InBattleMenu)return "전투 계속";
            if(!CanReturn)return fallback;
            return samples.Resolve(history.Peek())?.screen switch{
                "shop"=>"상점으로", "forge"=>"마력 부여로", "map"=>"지도로",
                "village"=>"마을로", "title"=>"타이틀로", _=>fallback
            };
        }

        bool settingsPending;
        void SettingsReturn(bool refresh=false)
        {
            var pending=settingsSnapshot!=(root.muted,root.volume,fullscreen);
            if(!refresh && pending==settingsPending)return;
            settingsPending=pending;
            var button=currentPanel.Find("control_j-btn_3");
            button.texts[0].text=pending?"변경 취소":ReturnCaption("뒤로");
        }

        void GameControls()
        {
            var w=currentPanel.Find("panel_vellum_0");
            var frame=Array.Find(samples.Resolve("settings").layout,v=>v.key==w.key);
            w.graphic.sprite=frame.sprite;
            for(int i=1;i<w.texts.Length;i++)w.texts[i].gameObject.SetActive(false);
            void Row(int index,float y,string description,string key){
                for(int j=0;j<2;j++){
                    var label=w.texts[index+j];
                    label.gameObject.SetActive(true);
                    label.text=j==0?description:key;
                    label.fontSize=j==0?24:23;
                    label.fontStyle=TMPro.FontStyles.Normal;
                    label.enableAutoSizing=false;
                    label.color=j==0?root.style.theme.text:root.style.theme.brass;
                    label.alignment=j==0?TMPro.TextAlignmentOptions.MidlineLeft:TMPro.TextAlignmentOptions.MidlineRight;
                    UiWidget.Place(label.rectTransform,new Rect(j==0?88:478,y,j==0?386:269,44));
                }
            }
            Row(1,294,"아이템 설명 보기","Tab  /  Shift + Tab");
            Row(3,349,"가방에서 드래그 중 회전","휠  /  R");
            Row(5,426,"기본 공격   ·   마나 1","적 명패 클릭");
            Row(7,482,"선택 취소 / 설정","Esc");
            Row(9,570,"선택 취소 / 턴 종료","Space");
        }

        void PresentOptions()
        {
            void Set(string key,bool state){
                var option=currentPanel.Find(key);
                if(option!=null && option.anchor.gameObject.activeSelf)
                    option.graphic.GetComponent<OptionIndicator>()?.Display(state);
            }
            if(active.screen=="settings"){
                SettingsReturn(true);
                if(Run && active.mode=="keys")GameControls();
                Set("control_enable-fx_0",!root.muted);
                Set("control_screen-switch_0",fullscreen);
                if(active.mode=="audio"){
                    var volume=currentPanel.Find("control_volume_0");
                    volume.anchor.GetComponent<VolumeTrack>()?.Bind(root,currentPanel.Find("panel_vellum_0").texts[3]);
                }
            }else if(currentPanel.battle){
                Set("control_fullscreen_0",fullscreen);
                Set("control_menu-audio_0",!root.muted);
                var sound=currentPanel.Find("control_sound_0")?.control;
                if(sound){
                    sound.normal=root.muted?Color.white:root.style.theme.brass;
                    sound.Refresh();
                }
            }
        }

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
                labels[2].text="아이템을 10회 사용하면 턴이 끝납니다.";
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
            }
            if(active.screen=="village"){
                var stats=currentPanel.Find("panel_j-stats_0").texts;
                stats[1].text=previewHP+" / 48";
                stats[5].text=testBag.Inventory.UsedCount+" / "+testBag.Inventory.OpenCount;
            }
            if(active.screen=="result" && wins>0){
                var stats=currentPanel.Find("panel_j-stats_0").texts;
                stats[3].text=wins+"회";
                stats[5].text=gold+" G";
            }
            if(InBattle){
                var player=currentPanel.Find("hud_traveller_0");
                if(player!=null)player.texts[1].text="LV. "+testLevel.Level.ToString("00");
                if(previewHP!=38 && active.mode!="danger"){
                    currentPanel.battle.ShowStatus(previewHP,48,0,previewHP);
                    if(readout!=null && readout.texts.Length>=4 && selection==null &&
                        int.TryParse(readout.texts[1].text,out int hp) && hp==38 &&
                        int.TryParse(readout.texts[3].text,out int remaining)){
                        readout.texts[1].text=previewHP.ToString();
                        readout.texts[3].text=(remaining+previewHP-hp).ToString();
                    }
                }
            }
            PresentWallet();
            BindFeedback();
            if(forge)forge.Open(this,smithItem,gold,forgeFromBag);
            if(merchant)merchant.Open(this,Current=="shop/poor"?3:gold,active.mode=="sell",Current=="shop/poor");
        }

        void PresentWallet()
        {
            var hud=currentPanel.Find("panel_j-hud_0");
            if(hud==null || !hud.anchor.gameObject.activeSelf)return;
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

using UnityEngine;
using UnityEngine.InputSystem;
namespace GameLab.UI
{
    public sealed partial class UiShowcase
    {
        int tier,road,beat;
        public ItemTooltip tooltip;
        bool confirmed,fullscreen;
        string eventChoice,chosen,returnPick;
        void Record(UiIntent intent,string key){
            var queue=currentPanel.requests;
            if(queue.Request(intent,Current,key))queue.Reply(queue.Current.ticket,true);
        }
        public string moviePath;
        public void LockBehind(){
            bool overlay=false;
            foreach(var state in active.layout){
                if(state.role=="overlay")overlay=true;
                var c=currentPanel.Find(state.key)?.control;
                if(c)c.button.interactable=overlay&&!state.disabled;
            }
            if(Bag){
                Bag.fold.interactable=false;Bag.ask.interactable=false;Bag.action.button.interactable=false;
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
        void Watch(UiControl c){
            if(selection!=null&&c.command!=null&&c.command.StartsWith("target:"))LookAt(int.Parse(c.command.Substring(7)));
        }
        partial void EnterScene(){
            tier=0;beat=0;confirmed=false;
            chosen=active.screen=="shop"?(active.mode=="sell"?"potion":"gem"):active.mode=="level"?"focus":"potion";
            road=active.mode=="camp"?3:active.mode=="boss"?5:0;
            if(currentPanel.film){
                var movie=currentPanel.film;movie.linked=Current=="opening";movie.Finished+=Title;
                movie.Source=string.IsNullOrWhiteSpace(moviePath)?System.IO.Path.GetFullPath("Library/GameLabUI/Opening.mp4"):moviePath;
            }
            if(currentPanel.battle){
                currentPanel.battle.TargetChosen+=TargetPicked;
                if(stage)foreach(var w in stage.widgets)if(w.control)w.control.Pointed+=Watch;
            }
            if(Bag){
                Bag.ask.interactable=true;Bag.fold.interactable=active.screen!="dialogue";
                foreach(var item in Bag.grid.Items)item.button.interactable=true;
            }
            if(Current=="battle/menu"||Current=="title/exit")LockBehind();
            if(active.screen=="reward")currentPanel.feedback.Play(new Vector2(801,-140),new Vector2(801,-106),root.style.theme.brass,root.reduceMotion);
            if(active.screen=="rest"&&active.mode=="full")currentPanel.feedback.Play(new Vector2(1010,-522),new Vector2(951,-436),root.style.theme.mana,root.reduceMotion,"+10");
            if(active.screen=="dialogue")Bag.Say(active.line);
            if(currentPanel.search){
                currentPanel.search.SetTextWithoutNotify("");currentPanel.search.onValueChanged.AddListener(Filter);
            }
        }
        partial void ExitScene(){
            if(!currentPanel)return;
            if(currentPanel.film){currentPanel.film.Finished-=Title;currentPanel.film.Stop();}
            if(currentPanel.search)currentPanel.search.onValueChanged.RemoveListener(Filter);
            if(currentPanel.battle){
                currentPanel.battle.TargetChosen-=TargetPicked;
                if(stage)foreach(var w in stage.widgets)if(w.control)w.control.Pointed-=Watch;
            }
        }
        void Filter(string query){
            int visible=0;
            foreach(var w in currentPanel.widgets){
                if(!w.key.StartsWith("control_j-card_"))continue;
                var data=System.Array.Find(active.layout,t=>t.key==w.key);
                if(data==null)continue;
                var text=data.labels[0].text;
                string tag=tier==4?"소모품":tier+"티어";
                bool match=text.Contains(query.Trim())&&(tier==0||data.labels[1].text==tag);
                w.anchor.gameObject.SetActive(match);
                if(match){
                    var rect=data.rect;
                    rect.x=122+(visible%3)*232;rect.y=342+(visible/3)*233;
                    UiWidget.Place(w.anchor,rect);visible++;
                }
            }
            currentPanel.Find("control_tier_0").texts[0].text=tier==0?"전체 티어":tier==4?"무등급":tier+"티어";
            var description=currentPanel.Find("panel_vellum_1");
            if(description!=null)description.anchor.gameObject.SetActive(visible>0);
            var stats=currentPanel.Find("panel_j-stats_0");if(stats!=null)stats.anchor.gameObject.SetActive(visible>0);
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
                Bag.speechAnchor.sizeDelta=new Vector2(300,83);Bag.speechAnchor.anchoredPosition=new Vector2(560,-87.5f);
                Bag.Say(line);currentPanel.Find("panel_talk-card_0").texts[0].text="말하는 가방　 /　 2 · 2";
                foreach(var w in currentPanel.widgets)if(w.control&&w.control.command=="dialogue")w.texts[0].text=active.mode=="guide"?"적 고르기":active.mode=="after"?"다음 모험가":"마을로";
                return;
            }
            if(command.StartsWith("pick:")){chosen=command.Substring(5);confirmed=false;Choice(command);return;}
            if(command.StartsWith("route:")){
                road=int.Parse(command.Substring(6));Choice(command);
                var pin=currentPanel.Find("control_pin_"+road);
                if(pin!=null)currentPanel.feedback.Play(new Vector2(596,-740),pin.anchor.anchoredPosition,root.style.theme.brass,root.reduceMotion);
                return;
            }
            if(command=="travel"){Record(UiIntent.Travel,road.ToString());Show(new[]{"battle","event","shop","rest","enemy/elite","enemy","enemy/final"}[road],true);return;}
            if(command.StartsWith("event:")){
                eventChoice=command.Substring(6);Show("event/done",true);
                return;
            }
            if(Current=="event/done"&&command.StartsWith("go:")&&eventChoice!=null){
                var choice=eventChoice;eventChoice=null;Show(choice,true);return;
            }
            if(command=="claim")Record(UiIntent.Reward,chosen);
            if(command=="apply")Record(UiIntent.Apply,active.mode);
            if(command=="trade"){
                if(confirmed)Record(UiIntent.Trade,chosen);
                foreach(var w in currentPanel.widgets)if(w.control&&w.control.command=="trade"&&w.texts.Length>0){
                    w.texts[0].text=confirmed?"거래 완료":"거래 확정";
                    if(confirmed)w.control.button.interactable=false;
                }
                confirmed=true;return;
            }
            if(command=="tier"){tier=(tier+1)%5;Filter(currentPanel.search.text);return;}
            if(command=="item-search"){currentPanel.search.ActivateInputField();return;}
            if(command=="enable-fx"||command=="audio"||command=="sound"){
                root.muted=!root.muted;
                if(active.screen=="settings")Choice(root.muted?"":"enable-fx");
                else{var button=currentPanel.Find(command=="audio"?"control_menu-audio_0":"control_sound_0");if(button!=null)button.graphic.color=root.muted?Color.white:root.style.theme.brass;}
                return;
            }
            if(command=="volume"){
                var w=currentPanel.Find("control_volume_0");
                if(Pointer.current!=null&&RectTransformUtility.ScreenPointToLocalPointInRectangle(w.anchor,Pointer.current.position.ReadValue(),null,out var p)){
                    root.volume=Mathf.Clamp01(p.x/w.anchor.rect.width+.5f);
                    currentPanel.Find("panel_vellum_0").texts[3].text=Mathf.RoundToInt(100*root.volume).ToString();
                }
                return;
            }
            if(command=="fullscreen"||command=="screen"){
                fullscreen=!fullscreen;
                var control=currentPanel.Find(command=="screen"?"control_screen-switch_0":"control_fullscreen_0");
                if(control!=null)control.graphic.rectTransform.localScale=new Vector3(fullscreen?-1:1,1,1);
                return;
            }
            if(command=="exit"){Title();return;}
            handled=false;
        }
    }
}

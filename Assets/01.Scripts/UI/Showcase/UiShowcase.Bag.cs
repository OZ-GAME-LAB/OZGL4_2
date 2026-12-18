using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;
namespace GameLab.UI
{
    public sealed partial class UiShowcase
    {
        public TalkingBag Bag{get;private set;}
        public string selection{get;private set;}
        public bool refuseNext;
        public float responseDelay=.26f;
        public int Target{get;private set;}
        UiWidget readout;
        readonly List<Vector2Int> expanded=new();
        BagEntry[] arrangement;
        float resultAt=-1,repeatAt;
        string pending;
        int version;
        partial void EnterScene();
        partial void ExitScene();
        partial void TickScene();
        partial void OtherAction(string command,ref bool handled);
        partial void BeforeChange(){
            if(LiveBag)inventory.Detach();
            version++;if(currentPanel){currentPanel.requests.Cancel();currentPanel.feedback.Stop();}
            if(tooltip)tooltip.Hide();
            ExitScene();if(arena)arena.Display(false,0);
            if(Bag){
                Bag.face.target=null;Bag.Requested-=Handle;Bag.FoldOffset-=MoveReadout;
                Bag.grid.Chosen-=Pick;Bag.grid.Inspected-=Inspect;Bag.grid.Dropped-=Move;Bag.grid.CellClicked-=Cell;
            }
            readout=null;Bag=null;selection=null;Target=0;resultAt=-1;expanded.Clear();
        }
        partial void AfterChange(){
            repeatAt=3.5f;
            if(currentPanel.battle){
                int n=0;foreach(var t in currentPanel.battle.plates)if(t.gameObject.activeSelf)n++;
                CountEnemies(n);
            }
            if(currentPanel.bagSlot&&currentPanel.bagSlot.gameObject.activeSelf){
                Bag=currentPanel.bag;
                readout=currentPanel.Find("hud_readout_0");
                if(readout!=null)readoutY=readout.anchor.anchoredPosition.y;
                RefreshForecast();
                Bag.Requested+=Handle;Bag.FoldOffset+=MoveReadout;
                Bag.grid.Chosen+=Pick;Bag.grid.Inspected+=Inspect;Bag.grid.Dropped+=Move;Bag.grid.CellClicked+=Cell;
                ProjectInventory();
                if(Current=="battle/menu"){
                    var storage=currentPanel.Find("control_button_0");
                    int limit=InventoryDesk.MaxSlots;
                    storage.texts[1].text=active.cells.Length+" / "+limit+"칸";
                    storage.control.button.interactable=active.cells.Length<limit;
                    storage.control.Refresh();
                }
                arrangement=active.items;
                Bag.grid.FitAllCells=true;
                Bag.grid.CanDrag=active.screen=="bag";Bag.Speed=speed;
                Bag.Configure(active.folded,active.bubble,active.line,active.action,
                    active.mode=="aim"?"Esc":InBattle?"Space":"",true);
                Bag.grid.Present(active.cells,active.choices,active.items,Used(active));
                var aimed=active.mode=="aim"?System.Array.Find(active.items,i=>i.kind=="blade" || i.kind=="focus"):null;
                Bag.mana.Display(active.mana,active.limit,aimed?.cost??0);
                Bag.action.button.interactable=Current!="expand";Bag.action.Refresh();
                if(aimed!=null){selection=aimed.id;Bag.grid.Highlight(selection);root.SetTarget(CancelSelection);LookAt(0);DescribeGear(aimed);}
                if(active.mode=="motion" || active.mode=="guard"){
                    bool guard=active.mode=="guard";
                    var gear=System.Array.Find(active.items,it=>guard?it.kind=="shield":it.kind=="blade");
                    if(currentPanel.battle && currentPanel.battle.itemCue && gear?.source!=null)
                        currentPanel.battle.itemCue.ShowExample(gear);
                    else Bag.React(guard?BagReaction.Guard:BagReaction.Attack);
                }
                PreviewAction();
            }
            EnterScene();
            if(LiveBag){
                Bag.grid.Chosen-=Pick;Bag.grid.Inspected-=Inspect;Bag.grid.Dropped-=Move;Bag.grid.CellClicked-=Cell;
                Bag.FoldOffset-=MoveReadout;
                inventory.Attach(this);
            }
        }
        bool InBattle=>active!=null && (active.screen=="enemy"||active.screen=="battle");
        int Used(UiExample s){
            int n=0;foreach(var t in s.items)n+=(t.cells!=null&&t.cells.Length>0)?t.cells.Length:t.size.x*t.size.y;return n;
        }
        void MoveReadout(float shift){
            if(readout==null)return;
            if(tooltip&&tooltip.panel.gameObject.activeSelf)tooltip.Hide();
            var a=readout.anchor;
            float travel=shift-(active.folded?TalkingBag.FoldTravel:0);
            a.anchoredPosition=new Vector2(a.anchoredPosition.x,readoutY+travel*currentPanel.bagSlot.localScale.y);
        }
        float readoutY;
        public void LookAt(int i){
            if(!Bag)return;
            if(i<0||i>=EnemyCount)return;
            Bag.face.target=currentPanel.battle.plates[i];Target=i;
            currentPanel.battle.Focus(i,selection!=null);
        }
        void Inspect(BagItemView view){
            if(tooltip&&active.screen=="bag"){
                if(!view)tooltip.Hide();
                else tooltip.Inspect((RectTransform)view.transform,root.tooltipLayer,view.entry.icon,view.entry.title,
                    view.entry.detail);
                return;
            }
            if(selection!=null||readout==null||!InBattle||Current=="battle/menu")return;
            if(!view){if(tooltip)tooltip.Hide();else RestoreReadout();return;}
            var t=view.entry;
            var description=t.detail;
            var name=t.title+(t.cost>=0?"     마나 "+t.cost:"");
            if(tooltip)tooltip.Inspect((RectTransform)view.transform,root.tooltipLayer,t.icon,name,description,t.effect);
            else Describe(name,description);
        }
        void RefreshForecast(){
            var hud=currentPanel.battle;
            if(!hud || !hud.forecastIcon)return;
            bool forecast=readout!=null && readout.texts.Length>=5 && readout.texts[4].gameObject.activeSelf
                && (readout.texts.Length==5 || !readout.texts[5].gameObject.activeSelf);
            hud.forecastIcon.enabled=forecast;
            if(forecast)HudLayout.Forecast(readout,hud.forecastIcon,false);
        }
        void Describe(string title,string detail){
            if(currentPanel.battle && currentPanel.battle.forecastIcon)currentPanel.battle.forecastIcon.enabled=false;
            if(readout==null||readout.texts.Length<2)return;
            var texts=readout.texts;float w=readout.anchor.rect.width;
            for(int i=0;i<texts.Length;i++){
                var t=texts[i];t.gameObject.SetActive(i<2);if(i>=2)continue;
                t.text=i==0?title:detail;
                t.fontStyle=i==0?TMPro.FontStyles.Bold:TMPro.FontStyles.Normal;
                t.color=i==0?root.style.theme.text:Color.white;
                HudLayout.Description(t,w,i==0);
            }
        }
        void RestoreReadout(){
            if(readout==null)return;
            var data=System.Array.Find(active.layout,w=>w.key==readout.key);
            if(data!=null){readout.Apply(data,root.style);RefreshForecast();MoveReadout(Bag.Folded?TalkingBag.FoldTravel:0);}
        }
        public void Pick(string id){
            if(resultAt>=0||root.IsBlocked||Current=="battle/menu")return;
            var item=System.Array.Find(active.items,x=>x.id==id);
            if(item==null)return;
            if(active.screen=="bag"){
                selection=id==selection?null:id;Bag.grid.Highlight(selection);
                if(selection==null)root.SetTarget(null);else root.SetTarget(CancelSelection);
                return;
            }
            if(!InBattle)return;
            if(id==selection){CancelSelection();return;}
            if(item.cost<0){Inspect(Bag.grid.Items[System.Array.IndexOf(active.items,item)]);return;}
            if(tooltip)tooltip.Hide();
            if(item.cost>Bag.mana.Value){
                currentPanel.battle.itemCue?.ShowExample(item,true);
                Describe("마나가 부족합니다.","다른 장비를 고르세요.");return;
            }
            var current=Bag.grid.Items[System.Array.IndexOf(active.items,item)];
            Vector2 end=root.screens.InverseTransformPoint(current.transform.position);
            Vector2 source=root.screens.InverseTransformPoint(Bag.mana.transform.position);
            var center=new Vector2(960f,-540f);
            currentPanel.feedback.Play(source+center,end+center,root.style.theme.mana,root.reduceMotion);
            selection=id;Bag.grid.Highlight(id);Bag.mana.Display(Bag.mana.Value,Bag.mana.Limit,item.cost);
            root.SetTarget(CancelSelection);root.Play(root.style.sounds.select);Bag.SetAction("선택 취소","Esc");
            if(item.kind=="blade"||item.kind=="focus"){
                DescribeGear(item);
                LookAt(0);Say("누굴 먼저 칠까?");
            }else Submit("use:"+id);
        }
        public void Say(string line){
            if(!Bag)return;
            // Bag.speechAnchor.sizeDelta=new Vector2(Mathf.Clamp(line.Length*19.2f+52.8f,208.8f,345.6f),line.Length>15?91.2f:60f);
            // Bag.speechAnchor.anchoredPosition=new Vector2(492f+Bag.speechAnchor.sizeDelta.x*.5f,-121.2f-Bag.speechAnchor.sizeDelta.y*.5f);
            UiWidget.Place(Bag.speechAnchor,new Rect(492f,121.2f,0,0));
            Bag.Say(line);
        }
        public void CancelSelection(){
            if(tooltip)tooltip.Hide();
            root.SetTarget(null);resultAt=-1;
            currentPanel.requests.Cancel();currentPanel.feedback.Stop();
            if(!Bag)return;
            selection=null;
            if(currentPanel.battle)currentPanel.battle.Focus(0,false);
            if(Current=="battle/aim"){Show("battle",true);return;}
            Bag.face.target=null;Bag.grid.Highlight(null);Bag.mana.Display(Bag.mana.Value,Bag.mana.Limit);
            Bag.SetAction(active.action,InBattle?"Space":"");RestoreReadout();
            UiWidget.Place(Bag.speechAnchor,active.bubble);Bag.Say(active.line,true);
        }
        void Move(string id,Vector2Int pos){
            if(!Bag||!Bag.grid.CanDrag)return;
            var queue=currentPanel.requests;if(!queue.Request(UiIntent.Move,Current,id,cell:pos))return;
            // 전시에서 허용한 이동 예시만 재생한다. 실제 배치 판정은 인벤토리에서 받는다.
            var preview=System.Array.Find(active.items,x=>x.id==id);
            var origin=active.mode=="full"?new Vector2Int(1,1):active.mode=="range"?new Vector2Int(0,1):Vector2Int.zero;
            var example=pos-origin;
            bool demoSlot=preview!=null&&(preview.position==pos||(preview.kind switch{
                "blade"=>example==new Vector2Int(3,0),
                "gem" or "potion"=>example==new Vector2Int(1,2)||example==new Vector2Int(2,2),
                _=>false
            }));
            if(System.Array.Exists(arrangement,x=>x.id!=id && x.position==pos))demoSlot=false;
            queue.Reply(queue.Current.ticket,!refuseNext&&demoSlot,refuseNext||!demoSlot?"배치 불가":"");
            Request?.Invoke("move:"+id+":"+pos.x+","+pos.y);
            if(tooltip)tooltip.Hide();
            if(refuseNext||!demoSlot){refuseNext=false;CancelSelection();Say("거긴 안 돼. 다른 칸을 봐.");return;}
            if(arrangement==active.items)arrangement=(BagEntry[])active.items.Clone();
            int i=System.Array.IndexOf(active.items,preview);
            arrangement[i]=new BagEntry{id=id,kind=preview.kind,title=preview.title,detail=preview.detail,icon=preview.icon,
                trim=preview.trim,cost=preview.cost,tilt=preview.tilt,size=preview.size,position=pos,appearance=preview.appearance,definition=preview.definition};
            CancelSelection();Bag.grid.Present(active.cells,active.choices,arrangement,Used(active));
        }
        void Cell(Vector2Int pos){
            if(!Bag)return;
            if(Bag.grid.CanDrag&&selection!=null){Move(selection,pos);return;}
            if(Current!="expand"||!System.Array.Exists(active.choices,v=>v==pos))return;
            if(expanded.Remove(pos))Bag.grid.Mark(pos,false);
            else if(expanded.Count<3){expanded.Add(pos);Bag.grid.Mark(pos,true);}
            var info=currentPanel.Find("panel_vellum_0");if(info!=null)info.texts[3].text=expanded.Count+" / 3칸 선택";
            if(readout!=null&&readout.texts.Length>2)readout.texts[2].text="선택 "+expanded.Count+" / 3";
            Bag.action.button.interactable=expanded.Count==3;Bag.action.Refresh();
        }
        void Submit(string command){
            if(resultAt>=0)return;
            if(!currentPanel.requests.Request(command=="end-turn"?UiIntent.EndTurn:UiIntent.Use,Current,selection,selection==null?-1:Target))return;
            pending=command;resultAt=clock+responseDelay;lastAction=command;Request?.Invoke(command);
            root.SetTarget(null);Bag.action.button.interactable=false;
        }
        partial void BagCommand(string command,ref bool handled){
            if(LiveBag && inventory.Expanding && command=="growth:clear"){
                inventory.Model.ClearExpansionSelection();
                handled=true;
                return;
            }
            if(LiveBag && command=="action"){
                handled=true;
                if(inventory.Sorting)inventory.BackFromTray();
                else if(inventory.Expanding)inventory.ConfirmExpansion();
                else if(CanReturn)Back();else Show("village");
                return;
            }
            OtherAction(command,ref handled);
            if(handled||!Bag||Current=="battle/menu")return;
            handled=true;
            if(command=="talk"){Say("다음엔 누가 날 메고 갈까?");return;}
            if(command.StartsWith("target:")){
                int i=int.Parse(command.Substring(7));LookAt(i);
                if(selection!=null)Submit("use:"+selection+":"+i);
                return;
            }
            if(command!="action"){handled=false;return;}
            if(active.screen=="bag"){if(CanReturn)Back();else Show("village",true);return;}
            if(active.screen=="expand"){
                if(Current=="expand"&&expanded.Count<3)return;
                var queue=currentPanel.requests;
                if(!queue.Request(UiIntent.Expand,Current,unlock:expanded.ToArray()))return;
                queue.Reply(queue.Current.ticket,!refuseNext);
                if(refuseNext){refuseNext=false;Say("이번엔 펼칠 수 없어.");return;}
                Show(active.mode=="mana"?"battle/expanded":active.mode=="full"?"bag/full":"bag/range",true);root.Play(root.style.sounds.expand);return;
            }
            if(!InBattle)return;
            if(selection!=null){if(resultAt<0)CancelSelection();return;}
            Submit("end-turn");
        }
        // The test hero has no world-space head marker. The arena projects its centre in HUD units.
        Vector2 HeroValueOrigin(){
            if(arena && arena.hero && currentPanel.battle.Project(arena.hero.position,out var p))
                return new Vector2(p.x,p.y+212.4f);
            return new Vector2(762f,-601.2f);
        }
        void PresentResult(BagEntry item,int target){
            var hud=currentPanel.battle;
            if(!hud || item==null)return;
            hud.ProjectAll();
            var origin=HeroValueOrigin();
            var key=item.definition?item.definition.Data.effectKey:"";
            switch(key){
                case "PhysicalDamage":case "Pierce":
                    var plate=hud.plates[Mathf.Clamp(target,0,hud.plates.Length-1)];
                    // hud.ShowValue(BattleValue.Damage,item.magnitude,plate.anchoredPosition+Vector2.up*(plate.rect.height*.5f+38.4f),root.reduceMotion);
                    hud.ShowValue(BattleValue.Damage,item.magnitude,plate.anchoredPosition+Vector2.up*(BattleHud.PlateSize(plate).y*.5f+38.4f),root.reduceMotion);
                    break;
                case "Block":hud.ShowValue(BattleValue.Block,item.magnitude,origin,root.reduceMotion);break;
                case "Heal":hud.ShowValue(BattleValue.Heal,item.magnitude,origin,root.reduceMotion);break;
                default:hud.Impact(item.title,origin,root.style.theme.text,root.reduceMotion);break;
            }
        }
        partial void Playback(){
            if(LiveBag)return;
            TickScene();
            currentPanel.feedback.Tick(Time.unscaledDeltaTime*speed);
            if(Run || !Bag||Current=="battle/menu")return;
            Bag.Speed=speed;
            if(repeat&&clock>=repeatAt){repeatAt=clock+3.5f;Bag.Say(active.line);Bag.React(BagReaction.Attack);}
            if(resultAt>=0&&clock>=resultAt){
                resultAt=-1;Bag.action.button.interactable=true;
                var queue=currentPanel.requests;
                if(!queue.Reply(queue.Current.ticket,!refuseNext,refuseNext?"사용 불가":""))return;
                if(refuseNext){refuseNext=false;CancelSelection();Describe("사용할 수 없습니다.","다른 대상을 고르세요.");return;}
                if(pending=="end-turn"){if(arena)arena.React(-1,false);currentPanel.battle.ShowStatus(previewHP-8,48,0,previewHP);currentPanel.battle.ShowValue(BattleValue.Hurt,8,HeroValueOrigin(),root.reduceMotion);Bag.React(BagReaction.Hurt);Describe($"피격 후 체력     {previewHP-8} / 48","잿빛 검병에게 피해 8을 받았습니다.");return;}
                var item=System.Array.Find(active.items,i=>i.id==selection);
                if(item!=null){
                    var mode=item.kind=="shield"?"battle/guard":"battle/motion";
                    int i=Target;
                    bool hit=item.definition && item.definition.Data.effectKey is "PhysicalDamage" or "Pierce";
                    if(active.screen=="enemy"||active.mode=="expanded"||i>0||(!hit && item.kind!="shield")){
                        CancelSelection();
                        if(currentPanel.battle.itemCue && item.source!=null)currentPanel.battle.itemCue.ShowExample(item);
                        else Bag.React(item.kind=="shield"?BagReaction.Guard:BagReaction.Attack);
                    }else {Show(mode,true);PreviewAction(item);}
                    if(arena)arena.React(-1,true);
                    PresentResult(item,i);
                    return;
                }
            }
            var k=Keyboard.current;if(k==null||active.screen=="dialogue")return;
            if(k.bKey.wasPressedThisFrame){if(tooltip)tooltip.Hide();Bag.SetFolded(!Bag.Folded,true);}
            var es=UnityEngine.EventSystems.EventSystem.current;
            bool focused=es&&es.currentSelectedGameObject&&es.currentSelectedGameObject.GetComponent<UnityEngine.UI.Button>();
            if(!focused&&k.spaceKey.wasPressedThisFrame&&Bag.action.button.IsInteractable())Handle("action");
            if(k.digit1Key.wasPressedThisFrame)PickSlot(0);
            if(k.digit2Key.wasPressedThisFrame)PickSlot(1);
            if(k.digit3Key.wasPressedThisFrame)PickSlot(2);
            if(k.digit4Key.wasPressedThisFrame)PickSlot(3);
            if(selection!=null&&currentPanel.battle){
                int n=currentPanel.battle.VisibleCount;
                if(n>0&&k.leftArrowKey.wasPressedThisFrame)LookAt((Target+n-1)%n);
                if(n>0&&k.rightArrowKey.wasPressedThisFrame)LookAt((Target+1)%n);
                if(n>0&&!focused&&k.enterKey.wasPressedThisFrame)Handle("target:"+Target);
            }
        }
    }
}

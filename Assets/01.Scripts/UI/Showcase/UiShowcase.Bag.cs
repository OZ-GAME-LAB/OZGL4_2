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
                Bag.Requested+=Handle;Bag.FoldOffset+=MoveReadout;
                Bag.grid.Chosen+=Pick;Bag.grid.Inspected+=Inspect;Bag.grid.Dropped+=Move;Bag.grid.CellClicked+=Cell;
                arrangement=active.items;
                Bag.grid.CanDrag=active.screen=="bag";Bag.Speed=speed;
                Bag.Configure(active.folded,active.bubble,active.line,active.action,
                    active.mode=="aim"?"Esc":InBattle?"Space":"",true);
                Bag.grid.Present(active.cells,active.choices,active.items,Used(active));
                Bag.mana.Display(active.mana,active.limit,active.mode=="aim"?2:0);
                Bag.action.button.interactable=Current!="expand";Bag.action.Refresh();
                if(active.mode=="aim"){selection="blade1";Bag.grid.Highlight(selection);root.SetTarget(CancelSelection);LookAt(0);}
                if(active.mode=="motion")Bag.React(BagReaction.Attack);
                if(active.mode=="guard")Bag.React(BagReaction.Guard);
            }
            EnterScene();
        }
        bool InBattle=>active.screen=="enemy"||active.screen=="battle";
        int Used(UiExample s){
            int n=0;foreach(var t in s.items)n+=(t.cells!=null&&t.cells.Length>0)?t.cells.Length:t.size.x*t.size.y;return n;
        }
        void MoveReadout(float shift){
            if(readout==null)return;
            if(tooltip&&tooltip.panel.gameObject.activeSelf)tooltip.Hide();
            var a=readout.anchor;
            a.anchoredPosition=new Vector2(a.anchoredPosition.x,-(BagOffset()+586+a.rect.height*.5f-shift));
        }
        float BagOffset()=>-currentPanel.bagSlot.anchoredPosition.y;
        public void LookAt(int i){
            if(!Bag)return;
            if(i<0||i>=EnemyCount)return;
            if(!showMock){
                Bag.face.target=currentPanel.battle.plates[i];Target=i;
                currentPanel.battle.Focus(i,selection!=null);return;
            }
            var actor=stage?stage.Find("actor_actor_"+(1+i)):null;
            if(actor!=null&&actor.anchor.gameObject.activeInHierarchy){
                Bag.face.target=actor.anchor;Target=i;
                if(currentPanel.battle)currentPanel.battle.Focus(i,selection!=null);
            }
        }
        void Inspect(BagItemView view){
            if(tooltip&&active.screen=="bag"){
                if(!view)tooltip.Hide();
                else tooltip.Inspect((RectTransform)view.transform,root.tooltipLayer,view.entry.icon,view.entry.title,
                    view.entry.kind=="gem"?"같은 열의 무기 피해 +2":"빈칸으로 끌어 배치하세요.");
                return;
            }
            if(selection!=null||readout==null||!InBattle||Current=="battle/menu")return;
            if(!view){if(tooltip)tooltip.Hide();else RestoreReadout();return;}
            var t=view.entry;
            var description=t.kind switch {"blade"=>"적 하나에게 피해 14","shield"=>"이번 턴에 방어 8","potion"=>"체력을 회복합니다.","gem"=>"같은 열에 있는 무기를 강화합니다.",_=>"아이템 정보"};
            var name=t.title+(t.cost>=0?"     마나 "+t.cost:"");
            if(tooltip)tooltip.Inspect((RectTransform)view.transform,root.tooltipLayer,t.icon,name,description);
            else Describe(name,description);
        }
        void Describe(string title,string detail){
            if(readout==null||readout.texts.Length<2)return;
            var texts=readout.texts;float w=readout.anchor.rect.width;
            for(int i=0;i<texts.Length;i++){
                var t=texts[i];t.gameObject.SetActive(i<2);if(i>=2)continue;
                t.text=i==0?title:detail;t.fontSize=i==0?18:16;
                t.alignment=TMPro.TextAlignmentOptions.MidlineLeft;
                t.color=i==0?root.style.theme.text:Color.white;
                UiWidget.Place(t.rectTransform,new Rect(54,11+i*30,w-65,24));
            }
        }
        void RestoreReadout(){
            if(readout==null)return;
            var data=System.Array.Find(active.layout,w=>w.key==readout.key);
            if(data!=null){readout.Apply(data,root.style);MoveReadout(Bag.Folded?283:0);}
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
            if(item.cost>Bag.mana.Value){Describe("마나가 부족합니다.","다른 장비를 고르세요.");return;}
            var current=Bag.grid.Items[System.Array.IndexOf(active.items,item)];
            Vector2 end=root.screens.InverseTransformPoint(current.transform.position);
            currentPanel.feedback.Play(new Vector2(244,-344),end+new Vector2(800,-450),root.style.theme.mana,root.reduceMotion);
            selection=id;Bag.grid.Highlight(id);Bag.mana.Display(Bag.mana.Value,Bag.mana.Limit,item.cost);
            root.SetTarget(CancelSelection);root.Play(root.style.sounds.select);Bag.SetAction("선택 취소","Esc");
            if(item.kind=="blade"||item.kind=="focus"){
                var preview=System.Array.Find(samples.Resolve("battle/aim").layout,x=>x.key=="hud_readout_0");
                if(item.kind=="blade"&&readout!=null&&preview!=null&&preview.labels.Length<=readout.texts.Length){
                    readout.Apply(preview,root.style);
                    MoveReadout(Bag.Folded?283:0);
                }else Describe(item.title+"     마나 "+item.cost,"공격할 적을 고르세요.");
                LookAt(0);Say("누굴 먼저 칠까?");
            }else Submit("use:"+id);
        }
        public void Say(string line){
            if(!Bag)return;
            Bag.speechAnchor.sizeDelta=new Vector2(Mathf.Clamp(line.Length*16+44,174,288),line.Length>15?76:50);
            Bag.speechAnchor.anchoredPosition=new Vector2(410+Bag.speechAnchor.sizeDelta.x*.5f,-101-Bag.speechAnchor.sizeDelta.y*.5f);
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
                trim=preview.trim,cost=preview.cost,tilt=preview.tilt,size=preview.size,position=pos};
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
        partial void Playback(){
            TickScene();
            currentPanel.feedback.Tick(Time.unscaledDeltaTime*speed);
            if(!Bag||Current=="battle/menu")return;
            Bag.Speed=speed;
            if(repeat&&clock>=repeatAt){repeatAt=clock+3.5f;Bag.Say(active.line);Bag.React(BagReaction.Attack);}
            if(resultAt>=0&&clock>=resultAt){
                resultAt=-1;Bag.action.button.interactable=true;
                var queue=currentPanel.requests;
                if(!queue.Reply(queue.Current.ticket,!refuseNext,refuseNext?"사용 불가":""))return;
                if(refuseNext){refuseNext=false;CancelSelection();Describe("사용할 수 없습니다.","다른 대상을 고르세요.");return;}
                if(pending=="end-turn"){if(arena)arena.React(-1,false);currentPanel.battle.ShowStatus(30,48,0,38);currentPanel.battle.Impact("-8",new Vector2(635,-390),root.style.theme.warning,root.reduceMotion);Bag.React(BagReaction.Hurt);Describe("피격 후 체력     30 / 48","잿빛 검병에게 피해 8을 받았습니다.");return;}
                var item=System.Array.Find(active.items,i=>i.id==selection);
                if(item!=null){
                    var mode=item.kind=="shield"?"battle/guard":"battle/motion";
                    int i=Target;
                    if(active.screen=="enemy"||active.mode=="expanded"||i>0){
                        Bag.React(item.kind=="shield"?BagReaction.Guard:BagReaction.Attack);
                        CancelSelection();
                    }else Show(mode,true);
                    if(arena)arena.React(-1,true);
                    if(currentPanel.battle){
                        var plate=currentPanel.battle.plates[Mathf.Min(i,currentPanel.battle.plates.Length-1)];
                        currentPanel.battle.Impact(item.kind=="shield"?"+7":"-14",plate.anchoredPosition+Vector2.up*72,root.style.theme.text,root.reduceMotion);
                    }
                    return;
                }
            }
            var k=Keyboard.current;if(k==null||active.screen=="dialogue")return;
            if(k.bKey.wasPressedThisFrame){if(tooltip)tooltip.Hide();Bag.SetFolded(!Bag.Folded,true);}
            var es=UnityEngine.EventSystems.EventSystem.current;
            bool focused=es&&es.currentSelectedGameObject&&es.currentSelectedGameObject.GetComponent<UnityEngine.UI.Button>();
            if(!focused&&k.spaceKey.wasPressedThisFrame&&Bag.action.button.IsInteractable())Handle("action");
            if(k.digit1Key.wasPressedThisFrame)Pick("blade1");
            if(k.digit2Key.wasPressedThisFrame)Pick("shield2");
            if(k.digit3Key.wasPressedThisFrame)Pick("potion3");
            if(k.digit4Key.wasPressedThisFrame)Pick("gem4");
            if(selection!=null&&currentPanel.battle){
                int n=currentPanel.battle.VisibleCount;
                if(n>0&&k.leftArrowKey.wasPressedThisFrame)LookAt((Target+n-1)%n);
                if(n>0&&k.rightArrowKey.wasPressedThisFrame)LookAt((Target+1)%n);
                if(n>0&&!focused&&k.enterKey.wasPressedThisFrame)Handle("target:"+Target);
            }
        }
    }
}

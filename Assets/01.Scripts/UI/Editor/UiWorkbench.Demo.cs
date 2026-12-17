using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.Linq;
namespace GameLab.UI
{
    public sealed partial class UiWorkbench
    {
        bool controls=true;
        int slotChoice=0,cap=5;
        string lastRoute;
        readonly string[] modes={"3D 예시","HUD만"};
        static readonly string[] sizesBag=Enumerable.Range(0,(InventoryDesk.MaxSlots-12)/3+1)
            .Select(n=>(12+3*n).ToString()).ToArray();
        partial void DemoControls(){
            controls=EditorGUILayout.Foldout(controls,"조작과 연출",true);
            if(!controls)return;
            if(show.currentPanel.film){
                var film=show.currentPanel.film;
                if(GUILayout.Button("로컬 오프닝 선택")){
                    var path=EditorUtility.OpenFilePanel("오프닝 선택","","mp4");
                    if(!string.IsNullOrEmpty(path))film.Source=show.moviePath=path;
                }
            }
            var hud=show.currentPanel.battle;
            if(hud){
                int prev=show.useArena&&show.arena?0:1;
                int mode=GUILayout.Toolbar(prev,modes);
                if(mode!=prev)show.Background(mode);
                using(new EditorGUILayout.HorizontalScope()){
                    if(GUILayout.Button("승리 → 전리품   F10"))show.FinishBattle();
                    if(GUILayout.Button("승리 → 확장 → 전리품"))show.Show("reward/level",true);
                }
                using(new EditorGUILayout.HorizontalScope()){
                    int count=EditorGUILayout.IntSlider("적 수",show.EnemyCount,1,hud.plates.Length);
                    if(count!=show.EnemyCount)show.CountEnemies(count);
                    if(GUILayout.Button("의도 숨기기",GUILayout.Width(108)))show.Show("enemy/hidden");
                }
                using(new EditorGUILayout.HorizontalScope()){
                    show.refuseNext=GUILayout.Toggle(show.refuseNext,"다음 요청 거절");
                    show.responseDelay=EditorGUILayout.Slider(show.responseDelay,0,2);
                    GUILayout.Label(show.responseDelay.ToString("0.00")+"초",GUILayout.Width(52));
                }
            }
            var bag=show.VisibleBag;if(!bag||show.Current=="battle/menu")return;
            if(!show.Run){
                using(new EditorGUI.DisabledScope(show.root.reduceMotion || show.root.CapturesGameInput || bag.Arriving || bag.Folded))
                using(new EditorGUILayout.HorizontalScope()){
                    GUILayout.Label("가방 표정",GUILayout.Width(64));
                    if(GUILayout.Button("눈 맞춤"))bag.PreviewExpression(BagExpression.Idle);
                    if(GUILayout.Button("마나 소진"))bag.PreviewExpression(BagExpression.Empty);
                    if(GUILayout.Button("체력 부족"))bag.PreviewExpression(BagExpression.Hurt);
                    if(GUILayout.Button("어깨끈"))bag.PreviewExpression(BagExpression.Strap);
                    if(GUILayout.Button("눈 찌르기"))bag.PreviewExpression(BagExpression.Protest);
                }
            }
            if(bag!=show.Bag)return;
            if(lastRoute!=show.Current){lastRoute=show.Current;cap=bag.mana.Limit;slotChoice=Mathf.Clamp((bag.grid.Count-12)/3,0,sizesBag.Length-1);}
            using(new EditorGUILayout.HorizontalScope()){
                if(GUILayout.Button("말하기"))bag.Say(show.active.line);
                if(show.active.screen!="dialogue"&&GUILayout.Button(bag.Folded?"펼치기":"접기"))bag.SetFolded(!bag.Folded,true);
                if(GUILayout.Button("공격"))React(BagReaction.Attack);
                if(GUILayout.Button("피격"))React(BagReaction.Hurt);
                if(GUILayout.Button("방어"))React(BagReaction.Guard);
                if(GUILayout.Button("사망"))React(BagReaction.Death);
            }
            if(show.active.screen=="dialogue")return;
            if(show.inventory && show.active.screen=="bag")return;
            int n=GUILayout.Toolbar(slotChoice,sizesBag);
            if(n!=slotChoice){
                slotChoice=n;
                var sample=show.samples.Resolve(n==4?"battle/expanded":n==1?"bag/range":"battle");
                var cells=new List<Vector2Int>(sample.cells);
                if(n==2||n==3||n>=5){
                    cells.Clear();
                    int count=12+3*n;
                    int columns=count>6*InventoryDesk.MaxRows?InventoryDesk.MaxColumns:6;
                    for(int i=0;i<count;i++)cells.Add(new Vector2Int(i%columns,i/columns));
                }
                show.PreviewGrid(sample,cells);
                bag.SetFolded(false,true);
            }
            if(GUILayout.Button("비정형 28칸과 ㄱ자·T자 아이템"))show.DemonstrateShape();
            int limit=EditorGUILayout.IntSlider("마나 상한",cap,1,30);
            int current=EditorGUILayout.IntSlider("현재 마나",bag.mana.Value,0,limit);
            if(limit!=cap||current!=bag.mana.Value){bag.mana.Display(current,limit);cap=limit;}
        }
        void React(BagReaction effect){
            show.Bag.React(effect);
            if(show.arena)show.arena.React(-1,effect==BagReaction.Attack);
            if(effect==BagReaction.Death)show.Say("다음엔 누가 날 메고 갈까?");
            if(!show.currentPanel.battle)return;
            var hud=show.currentPanel.battle;
            var origin=effect==BagReaction.Attack?hud.plates[0].anchoredPosition+Vector2.up*86.4f:new Vector2(762f,-601.2f);
            if(effect==BagReaction.Death)hud.Impact("0",origin,show.root.style.theme.text,show.root.reduceMotion);
            else hud.ShowValue(effect==BagReaction.Guard?BattleValue.Block:effect==BagReaction.Hurt?BattleValue.Hurt:BattleValue.Damage,
                effect==BagReaction.Guard?5:effect==BagReaction.Hurt?8:14,origin,show.root.reduceMotion);
        }
    }
}

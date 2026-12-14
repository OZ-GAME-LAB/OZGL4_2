using UnityEngine;
using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
namespace GameLab.UI
{
    public sealed partial class UiShowcase : MonoBehaviour
    {
        public UiRoot root;
        public Canvas display;
        public UiPanel[] panels,stages;
        public UiPanel stage{get;private set;}
        public bool showMock=false;
        public PreviewArena arena{get;private set;}
        public bool useArena=true;
        public void Background(int mode){
            showMock=mode==1;useArena=mode==0;
            ShowStage(showMock);
            if(!currentPanel||!currentPanel.battle)return;
            currentPanel.Render(active.layout);
            if(arena)arena.Display(useArena,EnemyCount,active.screen=="enemy"&&EnemyCount==1);
            if(!arena||!useArena){
                currentPanel.battle.Attach(null,null);
                currentPanel.battle.ShowCount(EnemyCount);
            }
            if(Current=="battle/menu")LockBehind();
        }
        public int EnemyCount{get;private set;}
        public void CountEnemies(int count){
            if(!currentPanel.battle)return;
            EnemyCount=Mathf.Clamp(count,1,currentPanel.battle.plates.Length);
            if(arena&&useArena)arena.Display(true,EnemyCount,active.screen=="enemy"&&EnemyCount==1);
            else currentPanel.battle.ShowCount(EnemyCount);
            for(int i=0;i<3;i++){
                var actor=stage?.Find("actor_actor_"+(i+1));
                if(actor!=null)actor.anchor.gameObject.SetActive(i<EnemyCount);
            }
            if(Current=="battle/menu"){currentPanel.battle.ShowCount(0);return;}
            if(Target>=EnemyCount)LookAt(0);
        }
        public void ShowStage(bool value){showMock=value;if(stage)stage.gameObject.SetActive(value);}
        public UiExamples samples;
        public const string StartRoute="title";
        public string Current => active?.route;
        public UiExample active {get; private set;}
        public UiPanel currentPanel {get; private set;}
        public bool repeat,hideControls;
        [Range(.25f,2f)] public float speed=1;
        readonly Stack<string> history=new();
        public bool CanReturn=>history.Count>0;
        public void DemonstrateShape(){
            if(!Bag)return;
            Show("battle");
            var board=new List<Vector2Int>();
            for(int i=0;i<30;i++)if(i!=5&&i!=24)board.Add(new Vector2Int(i%6,i/6));
            var template=samples.Resolve("battle").items;
            var l=new BagEntry{id="sample-L",kind="preview",title="ㄱ",cost=-1,icon=template[1].icon,trim=template[1].trim,position=Vector2Int.zero,
                size=new Vector2Int(2,2),cells=new[]{Vector2Int.zero,Vector2Int.right,Vector2Int.one}};
            var t=new BagEntry{id="sample-T",kind="preview",title="T",cost=-1,icon=template[3].icon,trim=template[3].trim,position=new Vector2Int(2,2),
                size=new Vector2Int(3,2),cells=new[]{Vector2Int.right,Vector2Int.zero,new Vector2Int(2,0),Vector2Int.one}};
            var demo=active.Copy();
            demo.items=new[]{l,t};demo.cells=board.ToArray();demo.choices=null;demo.slots=board.Count;
            Switch(demo);
        }
        public event System.Action<string> Request;
        public string lastAction;
        public float clock {get; private set;}
        public bool editorPlay = true;
        partial void BeforeChange();
        partial void AfterChange();
        partial void Playback();
        partial void BagCommand(string command, ref bool handled);
        void Awake()
        {
            arena=FindFirstObjectByType<PreviewArena>();
            display.gameObject.SetActive(false);
            foreach(var panel in panels){
                panel.gameObject.SetActive(false);
                panel.ActionRequested+=Handle;
            }
            foreach(var s in stages){s.gameObject.SetActive(false);s.ActionRequested+=Handle;}
            Show(StartRoute);
        }
        void Update()
        {
            clock+=Time.unscaledDeltaTime*speed;
            if(root.IsBlocked)return;
            var keys=Keyboard.current;
            if(currentPanel.search&&currentPanel.search.isFocused)return;
            if(currentPanel.film&&currentPanel.film.Busy){currentPanel.film.Input(keys);return;}
            if(keys!=null && keys.escapeKey.wasPressedThisFrame){
                if(!root.Cancel())Back();return;
            }
            if(keys!=null&&keys.f2Key.wasPressedThisFrame)hideControls=!hideControls;
            if(root.HasModal)return;
            Playback();
        }
        public void Show(string route, bool remember=false)
        {
            var next=samples.Resolve(route);
            if(next==null)return;
            if(!remember){history.Clear();returnPick=null;}
            else if(active!=null&&active.screen=="reward"&&next.screen=="bag")returnPick=chosen;
            if(remember && active!=null && route!=active.route && active.screen!=next.screen)history.Push(active.route);
            Switch(next);
        }
        void Switch(UiExample next)
        {
            bool navigate=active!=null && next.screen!=active.screen;
            BeforeChange();root.ResetView();
            if(EventSystem.current)EventSystem.current.SetSelectedGameObject(null);
            if(currentPanel)currentPanel.gameObject.SetActive(false);
            if(stage)stage.gameObject.SetActive(false);
            stage=null;
            active=next;clock=0;
            currentPanel=System.Array.Find(panels,p=>p.screenId==active.screen);
            if(active.screen=="battle"||active.screen=="enemy"){
                stage=stages[active.screen=="battle"?0:1];
                var backdrop=(RectTransform)stage.transform;
                backdrop.SetParent(root.screens,false);backdrop.SetAsFirstSibling();
                backdrop.anchorMin=backdrop.anchorMax=backdrop.pivot=Vector2.one*.5f;
                backdrop.localScale=Vector3.one;backdrop.anchoredPosition=Vector2.zero;
                stage.Render(active.layout);stage.gameObject.SetActive(showMock);
            }
            var tr=(RectTransform)currentPanel.transform;
            tr.SetParent(root.screens,false);
            tr.anchorMin=tr.anchorMax=tr.pivot=Vector2.one*.5f;
            tr.localScale=Vector3.one;tr.anchoredPosition=Vector2.zero;
            currentPanel.Render(active.layout);
            currentPanel.gameObject.SetActive(true);
            if(navigate)root.ShowTransition();
            AfterChange();
        }
        public void Back()
        {
            if(Current=="battle/menu"){Show("battle",true);return;}
            if(Current=="title/exit"){Show("title",true);return;}
            if(history.Count>0){
                Switch(samples.Resolve(history.Pop()));
                if(active.screen=="reward"&&returnPick!=null){chosen=returnPick;Choice("pick:"+chosen);returnPick=null;}
                return;
            }
            if(active.screen=="battle"||active.screen=="enemy")Show("battle/menu",true);
            else Show(active.screen=="title"?"title/exit":"village");
        }
        public void Handle(string command)
        {
            if(root.IsBlocked||string.IsNullOrWhiteSpace(command))return;
            lastAction=command;
            if(!command.StartsWith("target:")&&command!="action")Request?.Invoke(command);
            bool handled=false;
            BagCommand(command,ref handled);
            if(handled)return;
            var token=command.Split(':');
            string arg=token.Length>1?token[1]:"";
            string dest=null;
            switch(token[0]){
                case "go": dest=arg;break;
                case "variant": dest=active.screen+"/"+arg;break;
                case "manage":dest=arg=="prep"?"bag":"expand/"+arg;break;
                case "storage":case "mana":dest="expand/"+command;break;
                case "prep":dest="bag";break;
                case "event":dest=arg=="battle"?"battle":arg;break;
                case "resume":case "close-menu":case "apply":case "exit":Back();return;
                case "restart":dest="battle";break;
                case "pause": dest="battle/menu";break;
                case "sound":case "audio":case "enable-fx":root.muted=!root.muted;return;
                case "road":dest="map";break;
                case "next":dest="title";break;
                case "start":dest=active.mode=="again"?"village":"dialogue";break;
                case "replay":dest="opening";break;
                case "loaded":dest="title";break;
                case "retry":dest="loading";break;
                case "dialogue":dest=Current=="dialogue/guide"?"battle/aim":"village";break;
                case "claim":dest=active.mode=="level"?"expand":"map/camp";break;
                case "skip":dest="map/camp";break;
                case "forge":dest="forge/done";break;
                case "rest":dest="rest/full";break;
                case "new":dest=active.mode=="loss"?"dialogue/after":"village";break;
                case "trade":dest=active.mode=="sell"?"shop":"shop/sell";break;
                case "route":dest=arg=="3"?"map/camp":arg=="6"?"map/boss":"map";break;
                case "travel":dest=active.mode=="boss"?"enemy/final":active.mode=="camp"?"rest":"battle";break;
            }
            if(dest!=null)Show(dest,true);
        }
    }
}

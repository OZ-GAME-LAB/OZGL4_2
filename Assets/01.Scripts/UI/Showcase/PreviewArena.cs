using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
namespace GameLab.UI
{
    [DisallowMultipleComponent]
    public sealed class PreviewArena : MonoBehaviour
    {
        public Transform terrain,hero;
        public Transform[] actors,heads,feet;
        public Camera sceneCamera;
        public UiShowcase desk;
        public bool Visible=>terrain.gameObject.activeSelf;
        public int Count{get;private set;}
        float clock,amplitude;
        int moving=-1;
        Vector3 rest;
        public void Display(bool on,int count,bool boss=false){
            ResetPose();
            hero.gameObject.SetActive(true);
            terrain.gameObject.SetActive(on);
            sceneCamera.cullingMask=on?(1<<5)|1:1<<5;
            if(!on)return;
            Count=Mathf.Clamp(count,1,actors.Length);
            for(int i=0;i<actors.Length;i++){
                actors[i].gameObject.SetActive(i<Count);
                actors[i].localScale=Vector3.one*(boss?1.63f:1);
                actors[i].localPosition=Ground(Count==1?1332f:Count==2?1212f+294f*i:new[]{1088.4f,1356f,1636.8f}[i],
                    Count==1?810f:Count==2?638.4f+158.4f*i:new[]{720f,582f,790.8f}[i]);
            }
            var bindings=new BattleHud.Anchor[Count];
            for(int i=0;i<Count;i++)bindings[i]=new BattleHud.Anchor{id=i,head=heads[i],feet=feet[i],isTargetable=true};
            desk.currentPanel.battle.Attach(sceneCamera,bindings);
        }
        public void ShowClearedArena(bool on){
            ResetPose();
            terrain.gameObject.SetActive(on);
            sceneCamera.cullingMask=on?(1<<5)|1:1<<5;
            foreach(var actor in actors)actor.gameObject.SetActive(false);
            hero.gameObject.SetActive(false);
        }
        public Vector3 Ground(float x,float y){
            float dx=(x-960f)/1080f*11.8f,dy=(540f-y)/1080f*11.8f;
            var p=sceneCamera.transform.TransformPoint(new Vector3(dx,dy,0));
            Vector3 direction=sceneCamera.transform.forward;
            return p+direction*(-p.y/direction.y);
        }
        public void React(int index,bool attack){
            ResetPose();if(!Visible)return;
            moving=Mathf.Clamp(index,-1,Count-1);clock=0;amplitude=attack?.45f:-.23f;
            rest=Subject().position;
        }
        Transform Subject()=>moving<0?hero:actors[moving];
        void ResetPose(){if(amplitude!=0)Subject().position=rest;amplitude=0;}
        public static float CameraSize(float aspect)=>5.9f*Mathf.Max(1,(16f/9)/aspect);
        void Update(){
            if(!Visible||!desk||!desk.currentPanel||!desk.currentPanel.battle)return;
            sceneCamera.orthographicSize=CameraSize(sceneCamera.aspect);
            if(amplitude!=0){
                clock+=Time.unscaledDeltaTime*desk.speed;
                if(clock>.42f||desk.root.reduceMotion)ResetPose();
                else Subject().position=rest+sceneCamera.transform.right*amplitude*Mathf.Sin(clock*11)*Mathf.Exp(-clock*3);
            }
            var pointer=Pointer.current;
            if(pointer==null||desk.root.HasModal||desk.root.IsBlocked||desk.Current=="battle/menu"||
               (EventSystem.current&&EventSystem.current.IsPointerOverGameObject()))return;
            var ray=sceneCamera.ScreenPointToRay(pointer.position.ReadValue());
            if(!Physics.Raycast(ray,out var hit,100,1))return;
            for(int i=0;i<Count;i++)if(hit.transform.IsChildOf(actors[i])){
                if(desk.selection!=null)desk.LookAt(i);
                if(pointer.press.wasReleasedThisFrame)desk.Handle("target:"+i);
                break;
            }
        }
    }
}

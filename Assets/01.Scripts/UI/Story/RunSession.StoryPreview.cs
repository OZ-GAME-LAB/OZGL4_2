#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameLab.UI
{
    // 타이틀에서만 테스트 회차를 시작한다. 장면에 임의 외형을 씌우지 않고 앞선 선택을 재생한다.
    public sealed partial class RunSession
    {
        const string StoryMenu="GameLab/UI/스토리 확인/";
        const string Arch=StoryMenu+"3층부터";
        const string Call=StoryMenu+"5층 내 이름을 부르던 밤";
        const string Crossing=StoryMenu+"8층 그냥 불러 봤어";
        const string Signal=StoryMenu+"10층 돌 두드리는 소리";
        const string Warning=StoryMenu+"10층 포식";
        const string Ledger=StoryMenu+"12층 지나간 사람들";
        const string Camp=StoryMenu+"6층부터";
        const string Warm=StoryMenu+"13층 우정";
        const string Door=StoryMenu+"13층 해방";
        const string Chain=StoryMenu+"13층 포식";

        const string Return=StoryMenu+"13층 생환";

        static RunSession PreviewRun()
        {
            if(!Application.isPlaying || SceneManager.GetActiveScene().name is not ("BuildScene" or "DEV_UIIntegration"))return null;
            var r=FindFirstObjectByType<RunSession>();
            return r && r.Route=="title" && r.rooms.isActiveAndEnabled && !r.Root.CapturesGameInput?r:null;
        }
        [MenuItem(Call,true),MenuItem(Crossing,true),MenuItem(Signal,true),MenuItem(Warning,true),MenuItem(Ledger,true)]
        [MenuItem(Arch,true),MenuItem(Camp,true),MenuItem(Warm,true),MenuItem(Door,true),MenuItem(Chain,true),MenuItem(Return,true)]
        static bool CanPreviewStory()=>PreviewRun()!=null;
        [MenuItem(Arch)] static void StartAtArch()=>PreviewRun()?.StartChapter(3,0);
        [MenuItem(Call)] static void StartAtCall()=>PreviewRun()?.StartChapter(5,0);
        [MenuItem(Crossing)] static void StartAtCrossing()=>PreviewRun()?.StartChapter(8,0);
        [MenuItem(Signal)] static void StartAtSignal()=>PreviewRun()?.StartChapter(10,0);
        [MenuItem(Warning)] static void StartAtWarning()=>PreviewRun()?.StartChapter(10,2);
        [MenuItem(Ledger)] static void StartAtLedger()=>PreviewRun()?.StartChapter(12,0);
        [MenuItem(Camp)] static void StartAtCamp()=>PreviewRun()?.StartChapter(6,0);
        [MenuItem(Warm)] static void StartWarm()=>PreviewRun()?.StartChapter(13,0);
        [MenuItem(Door)] static void StartDoor()=>PreviewRun()?.StartChapter(13,1);
        [MenuItem(Chain)] static void StartChain()=>PreviewRun()?.StartChapter(13,2);

        [MenuItem(Return)] static void StartReturn()=>PreviewRun()?.StartChapter(13,3);

        void StartChapter(int floor,int route)
        {
            if (!BeginAdventure(false, default, preview: true)) return;
            void Replay(int n,params int[] choices)
            {
                int i=0;
                foreach(var beat in story.Chapter(n))
                    if(beat.options.Length>0)story.Answer=choices[i++];
                story.Finish(n);
                story.TakeLoan(false);
            }
            Replay(1,route==1?1:0);
            if(floor>3)Replay(3,0);
            if(floor>5)Replay(5);
            if(floor>6){
                Replay(6,0,route>=2?1:0,0);
                if(floor>7)Replay(7);
                if(floor>8)Replay(8);
                if(floor>9)Replay(9,0);
                if(floor>10)Replay(10,route==3?0:1);
                if(floor>11)Replay(11);
                if(floor>12)Replay(12,route is 1 or 2?1:0); // 생환은 10층과 12층에서 모두 저항한다.
                DressBag();
            }
            rooms.enabled=false;
            try{
                while(map.Available.Count>0 && map.Available[0].Floor<floor){
                    if(!map.Select(map.Available[0]))throw new InvalidOperationException("지도 경로를 확인하세요.");
                    map.CompleteCurrent();
                }
            }finally{rooms.enabled=true;}
            ui.Show("map");
        }
    }
}
#endif

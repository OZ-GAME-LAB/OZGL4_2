using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BattleItemCue
    {
        // 직접 공격은 검격에 맞추고 연계는 장비별 접촉 순서대로 표시
        System.Action waiting,active;
        internal void OnImpact(System.Action callback)=>waiting+=callback;
        void Land()
        {
            var hit=active;
            active=null;
            hit?.Invoke();
            LandLevel();
        }

        internal bool Flushing { get; private set; }

        internal void FinishSequence()
        {
            ReleaseWinding();
            // 첫 장비가 닿기 전에 지나온 관의 값은 빛이 아직 도착하지 않았어도 모두 보여 준다.
            if(swinging && gesture==Gesture.Pulse)RevealLevels(true);
            due.Clear();
            Flushing = true;
            try
            {
                Land();
                while(chain.Count>0)chain.Dequeue().hit?.Invoke();
                FlushUnclaimed();
            }
            finally { Flushing = false; }
            chainHead=null;
            routed=false;
            flowing=chainSwing=false;
            draining=false;
            drainPack=null;
            // predecessors.Clear();
            currentPack=null;
            currentLegs=null;
            currentLevels=null;
            route.Clear();
        }

        internal void FlushUnclaimed()
        {
            var pending=waiting;
            waiting=null;
            pending?.Invoke();
        }

        int Id=>entry.source.Record.FamilyId;
        bool Heavy=>Id is 11015 or 11016 or 11031 || entry.source.Record.Effect is EffectKey.SiegeHammer or EffectKey.Flail;
        bool Dagger=>Id is 11006 or 11018 or 11025;
        float ContactAt=>gesture switch{
            Gesture.Shot=>Launch+flightTime,
            Gesture.Blade when InfiniteStrike=>reduced?.105f:.503f,
            Gesture.Blade when Id==11034=>reduced?.105f:signature.dice.Grade switch{3=>.436f,2=>.331f,1=>.263f,_=>.219f},
            Gesture.Blade when Id==11019=>.258f,
            Gesture.Blade when Id==11020=>.264f,
            Gesture.Blade when Heavy=>Id==11013?.307f:.328f,
            Gesture.Blade when Dagger=>.174f,
            Gesture.Blade when Id==11009=>.274f,
            Gesture.Blade=>.222f,
            Gesture.Drink=>.312f,
            Gesture.Guard=>.162f,
            _=>.213f
        };

        // 상위 경로를 역추적해서 분기점에서 다음 장비까지 연결
        // readonly Dictionary<BagItem,BagItem> predecessors=new();
        // readonly HashSet<BagItem> reached=new();
        // 이미 그린 구간의 순번. 같은 장비로 돌아온 전류도 구간이 다르므로 다시 그린다.
        readonly HashSet<int> reached=new();
        // 전류가 지나간 구간. 코어를 확정하기 전에는 예측한 구간, 확정한 뒤에는 전투 판정의 구간을 쓴다.
        IReadOnlyList<ItemLinks.CurrentLeg> currentLegs;
        OZGL4.BattleCore.BattlePack currentPack;
        // 다음에 등록할 장비로 전류가 들어온 구간의 순번
        int arrival=-1;
        internal void ArriveBy(int leg)=>arrival=leg;
        bool routed;
        // float BranchStart=>gesture switch{
        //     Gesture.Blade when InfiniteStrike=>ContactAt+.59f,
        //     Gesture.Spin=>.43f,Gesture.Pulse=>.123f,_=>ContactAt+.126f
        // };
        // 다음 장비로 전류가 출발하는 시각. 캐릭터가 돌아오기를 기다리는 동안에는 flowAt 까지 늦춘다.
        float BranchStart=>Max(flowAt,gesture switch{
            Gesture.Blade when InfiniteStrike=>ContactAt+.59f,
            Gesture.Spin=>.43f,Gesture.Pulse=>.123f,_=>ContactAt+.126f
        });
        float Leg=>Min(.155f,.59f/Max(1,route.Count));
        // 가방 칸의 가운데를 연출 좌표로 바꾼다. offset 은 가방 좌표와 화면 칸의 차이다.
        Vector2 CellPoint(Vector2Int at,Vector2Int offset)=>rectTransform.InverseTransformPoint(bag.grid.CellCenter(at+offset));

        // void BuildPath(BagItem target)
        // 아직 그리지 않은 앞 구간부터 leg 번째 구간까지 이어 그릴 길을 만든다.
        // after 는 여러 길을 이어 그릴 때 이 길보다 먼저 지나는 구간의 수다.
        void BuildPath(int leg,int after=0)
        {
            if(after==0)
            {
                RevealLevels(true);
                due.Clear();
            }
            routed=true;
            if(gesture==Gesture.Spin)return;
            if(gesture==Gesture.Pulse)reached.Clear();
            route.Clear();
            if(gesture==Gesture.Pulse && after==0)AwaitLevels(-1,0);
            // var node=target;
            // while(predecessors.TryGetValue(node,out var parent)){
            //     route.Add((PointOf(parent),PointOf(node)));
            //     reached.Add(node);
            //     if(!reached.Add(parent))break;
            //     node=parent;
            // }
            var legs=currentPack?.CurrentLegs ?? currentLegs;
            if(legs==null || entry==null)return;
            int end=leg;
            var offset=entry.position-entry.source.Position;
            for(;leg>=0 && leg<legs.Count && reached.Add(leg);leg=legs[leg].previous)
                route.Add((CellPoint(legs[leg].exit,offset),CellPoint(legs[leg].entry,offset)));
            route.Reverse();
            // 새로 그리는 구간마다 그 끝에서 바뀐 값을 빛이 도착할 때 보여 준다.
            for(int i=0,at=end;i<route.Count;i++,at=legs[at].previous)AwaitLevels(at,after+route.Count-i);
            due.Sort((a,b)=>a.level.CompareTo(b.level));
        }

        void TracePath(VertexHelper vh,float time)
        {
            if(time<0)return;
            Color ink=gesture==Gesture.Spin?gold:new Color32(79,229,252,255);
            float leg=Leg;
            for(int i=0;i<route.Count;i++){
                float u=(time-i*leg)/leg;
                if(u<=0 || u>3.55f)continue;
                var (from,to)=route[i];
                float f=1-Step(1,3.55f,u);
                float head=Clamp01(u), tail=Clamp01((u-.82f)*.77f);
                var p=Vector2.Lerp(from,to,head);
                Ray(vh,p,from,.084f*pitch,ink,.68f*f);
                if(head>tail)Thread(vh,from,to,Vector2.zero,tail,head,time,ink,f,true);
                Halo(vh,p,.4f*pitch,ink,.64f*f);
                Star(vh,p,.245f*pitch,ink,f,16);
                float pop=Peak(.68f,1,2.55f,u);
                float radius=(.1f+.32f*Step(.68f,2.4f,u))*pitch;
                for(int j=0;j<2;j++)
                    Orbit(vh,to,radius,j*180+u*92,158,pitch*.056f,ink,pop);
            }
        }
    }
}

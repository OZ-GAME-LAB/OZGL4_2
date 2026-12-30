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
        }

        internal bool Flushing { get; private set; }

        internal void FinishSequence()
        {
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
            draining=false;
            drainPack=null;
            predecessors.Clear();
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
        readonly Dictionary<BagItem,BagItem> predecessors=new();
        readonly HashSet<BagItem> reached=new();
        bool routed;
        float BranchStart=>gesture switch{
            Gesture.Blade when InfiniteStrike=>ContactAt+.59f,
            Gesture.Spin=>.43f,Gesture.Pulse=>.123f,_=>ContactAt+.126f
        };
        float Leg=>Min(.155f,.59f/Max(1,route.Count));
        void BuildPath(BagItem target)
        {
            routed=true;
            if(gesture==Gesture.Spin)return;
            if(gesture==Gesture.Pulse)reached.Clear();
            route.Clear();
            var node=target;
            while(predecessors.TryGetValue(node,out var parent)){
                route.Add((PointOf(parent),PointOf(node)));
                reached.Add(node);
                if(!reached.Add(parent))break;
                node=parent;
            }
            route.Reverse();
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

using System.Collections.Generic;
using UnityEngine;

namespace GameLab.UI
{
    // 코어 전류의 양이 바뀌는 순간을 연출에 맞춰 숫자로 보여 준다. 값은 전투 판정이 계산한 것을 그대로 쓴다.
    public sealed partial class BattleItemCue
    {
        CurrentLevelView levelView;
        // 코어를 확정하기 전에 예측한 전류 값. 확정한 뒤에는 전투 판정의 값을 쓴다.
        IReadOnlyList<ItemLinks.CurrentLevel> currentLevels;
        IReadOnlyList<ItemLinks.CurrentLevel> Levels=>currentPack?.CurrentLevels ?? currentLevels;
        // 빛이 도착하기를 기다리는 값. after 는 지금 그리는 길에서 먼저 지나야 하는 구간의 수, level 은 값의 순번이다.
        readonly List<(int after,int level)> due=new();
        // 이미 보여 준 값의 순번
        readonly HashSet<int> shownLevels=new();
        // 화면에서 실제로 발동한 장비로 들어온 구간의 순번
        readonly HashSet<int> firedLegs=new();
        // 다음에 시작할 연출과 지금 연출 중인 장비로 전류가 들어온 구간의 순번. 전류로 발동하지 않았으면 -1
        int nextLeg=-1, cueLeg=-1;

        // leg 번째 구간 끝의 관에서 바뀐 값을 예약한다. leg 가 -1 이면 코어에서 나온 처음 값이다.
        void AwaitLevels(int leg,int after)
        {
            var levels=Levels;
            if(levels==null)return;
            for(int i=0;i<levels.Count;i++)
                if(levels[i].leg==leg && !levels[i].gear && !shownLevels.Contains(i))due.Add((after,i));
        }

        // 빛이 도착한 관의 값을 보여 준다. all 이면 남은 값을 기다리지 않고 모두 보여 준다.
        void RevealLevels(bool all=false)
        {
            for(int i=0;i<due.Count;i++)
            {
                if(!all && !reduced && elapsed<BranchStart+due[i].after*Leg)continue;
                ShowLevel(due[i].level);
                due.RemoveAt(i--);
            }
        }

        // 장비가 닿는 순간 마나를 쓰고 남은 전류를 보여 준다. 룰렛은 뽑힌 무기가 닿을 때 보여 준다.
        // 복제관의 추가 발동은 전류를 쓰지 않으므로 이미 보여 준 값을 다시 띄우지 않는다.
        void LandLevel()
        {
            int leg=cueLeg;
            cueLeg=-1;
            if(leg<0 || Flushing || gesture==Gesture.Spin || entry==null)return;
            firedLegs.Add(leg);
            var levels=Levels;
            if(levels==null)return;
            for(int i=0;i<levels.Count;i++)
                if(levels[i].leg==leg && levels[i].gear)ShowLevel(i);
        }

        // 앞선 장비가 모두 발동했는지 확인한다. 적이 모두 쓰러져 멈춘 장비 뒤의 값은 보여 주지 않는다.
        bool Reaches(int leg)
        {
            var legs=currentPack?.CurrentLegs ?? currentLegs;
            if(legs==null)return leg<0;
            for(;leg>=0 && leg<legs.Count;leg=legs[leg].previous)
                if(!ItemLinks.IsPipe(legs[leg].to.Record.Effect) && !firedLegs.Contains(leg))return false;
            return true;
        }

        // 값이 바뀐 칸의 위쪽에 띄운다. 갈림관은 갈래마다 나가는 쪽 경계에 띄운다.
        void ShowLevel(int index)
        {
            var levels=Levels;
            if(levels==null || index>=levels.Count || entry==null || !Reaches(levels[index].leg) || !shownLevels.Add(index))return;
            var level=levels[index];
            var offset=entry.position-entry.source.Position;
            var at=CellPoint(level.cell,offset);
            if(level.toward==Vector2Int.zero)at+=Vector2.up*(pitch*.33f);
            else at=(at+CellPoint(level.cell+level.toward,offset))*.5f;
            if(!levelView)levelView=CurrentLevelView.Attach(rectTransform);
            levelView.Show(at,level.power,pitch,reduced);
        }

        // 동작 줄이기에서는 벽까지 흐르는 빛을 그리지 않으므로, 마지막 장비 뒤에서 바뀐 값만 바로 보여 준다.
        void RevealTail()
        {
            if(!reduced || drainPack==null || chainHead==null || entry==null)return;
            var ends=drainPack.CurrentEnds;
            drainPack=null;
            if(ends==null)return;
            int after=0;
            foreach(var tail in ends)
            {
                BuildPath(tail.leg,after);
                after+=route.Count+1;
            }
            route.Clear();
            RevealLevels(true);
        }

        // 새 코어를 쓰거나 연출이 끊기면 떠 있는 숫자와 예약을 모두 지운다.
        void ClearLevels()
        {
            due.Clear();
            shownLevels.Clear();
            firedLegs.Clear();
            nextLeg=cueLeg=-1;
            if(levelView)levelView.HideAll();
        }
    }
}

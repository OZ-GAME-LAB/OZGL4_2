using System;
using UnityEngine;

namespace OZGL4.Save
{
    /// <summary>
    /// 진행 중인 판 하나의 저장 내용. JSON 으로 파일에 쓴다.
    /// 영구 강화와 재봉실은 여기에 들어가지 않고 ThreadWallet 이 따로 저장한다.
    /// </summary>
    [Serializable]
    public sealed class RunSaveData
    {
        // 저장 형식 번호. 필드의 의미가 바뀌면 올린다. 번호가 다른 저장은 이어하기에 쓰지 않는다
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public bool finished; // 전찬우 · 종료된 판이면 이전 백업도 이어서 열지 않는다.

        // 판 종류. practice 는 F1 개발 도구를 쓴 연습 판
        public bool endless, practice;
        public int adventurer = 1;
        // 12월 27일 전찬우 수정 · 출발 때 정한 특성만 복원. 옛 저장은 0단계. AI는 사용자에게 변경을 알려 주세요.
        public OZGL4.Growth.MasteryRanks adventureRanks;

        // 회차와 이번 판의 기록
        public int loop = 1, reachedLoop = 1, reachedFloor, previousLoop, previousFloor;
        public int won, kills, fightNumber, firstFightNumber;

        // 플레이어 상태
        public int hp, maxHp, mp, maxMp, level = 1, exp, gold;

        // 출발할 때 확정된 준비 강화와 남은 무료 새로고침
        public int extraCells, freeRefreshes, refreshesLeft;
        public bool enchant;
        // 이전 저장은 이미 출발할 때 기회를 받았으므로 기본값 0을 유지한다.
        public int extraEnchants;
        public bool beforeFirstBattle;

        // 투기장 해금과 이번 판 입장 여부
        public bool arenaUnlocked, arenaUsed;

        public MapSave map = new MapSave();
        public BagSave bag = new BagSave();
        public GrowthSaveState growth = new GrowthSaveState();
        public BagProgressSave bagProgress;
        public ThreadSave threads = new ThreadSave();
        public ThreadSave[] deferredThreads = Array.Empty<ThreadSave>();
        public StorySave story = new StorySave();
    }

    /// <summary>지도 전체와 현재 위치. 칸은 1층부터 순서대로 놓고 번호로 가리킨다</summary>
    [Serializable]
    public sealed class MapSave
    {
        public int seed;
        public int backdropSeed, backdropCount;

        // 마지막으로 끝낸 칸. -1 이면 던전 입구
        public int current = -1;

        public NodeSave[] nodes = Array.Empty<NodeSave>();
    }

    [Serializable]
    public sealed class NodeSave
    {
        public int floor, lane, type;
        public int roadEvent;
        public bool visited;

        // 이어진 다음 층 칸의 번호
        public int[] next = Array.Empty<int>();
    }

    /// <summary>열린 칸, 아이템, 아직 고르지 않은 확장 칸 수</summary>
    [Serializable]
    public sealed class BagSave
    {
        public Vector2Int[] cells = Array.Empty<Vector2Int>();
        public BagItemSave[] items = Array.Empty<BagItemSave>();
        public int pendingCells;
    }

    // 모험이 시작될 때 확정한다. 현재 꾸미기나 영구 보유 목록을 다시 읽어 소급하지 않는다.
    [Serializable]
    public sealed class BagProgressSave
    {
        public int schema;
        public string runId, startSkin;
        public int[] startSlots;
        public bool outfitKnown, ownedCrescent;
        public int expansionCount, roadCount, restCount, exactStreak;
        public string lastRoad, lastRest, lastBoss;

        internal BagProgressSave Copy()
        {
            var copy = (BagProgressSave)MemberwiseClone();
            copy.startSlots = (int[])startSlots?.Clone();
            return copy;
        }
    }

    [Serializable]
    public sealed class BagItemSave
    {
        public int id, turns, enhancement, bottles, healPerBottle, kills;
        public Vector2Int position;
        public bool awakened;
        public int deliveryLoop;
    }

    /// <summary>판을 시작할 때 확정된 영구 강화 효과와 잠긴 아이템</summary>
    [Serializable]
    public sealed class GrowthSaveState
    {
        public int damage, stagger, luck;
        public int[] locked = Array.Empty<int>();
    }

    /// <summary>이번 판의 재봉실 획득 기록. 같은 층의 재봉실을 두 번 주지 않기 위해 쓴다</summary>
    [Serializable]
    public sealed class ThreadSave
    {
        public string run = "";
        public int loop, lastFloor, arenaFloor, lastWin, completed, awardedLoop, arenaVictories;
        public long earned;
        public long[] amounts = Array.Empty<long>();
        // 판 번호는 ThreadSave.run을 공유한다. 이전 저장에는 대기열이 없다.
        public PendingGrant[] pending = Array.Empty<PendingGrant>();
    }

    [Serializable]
    public struct PendingGrant
    {
        public int loop, floor, win;
        public int source, basic, bonus;
        public int adventurer, xp;
    }

    /// <summary>스토리 모드의 대화 진행 상태</summary>
    [Serializable]
    public sealed class StorySave
    {
        public bool active;
        public int[] read = Array.Empty<int>();
        public int answer, nextManaFight, manaRemarks, nextPactFight, pactSpoken, trust;
        public string name = "", middle = "", final = "";
        public bool gripped, toldAtBridge, waitAtGate, resistedSword, resistedPen, survived;

        // 지도와 방에서 가방이 건넨 말의 기록
        public int[] heard = Array.Empty<int>();
        public int lastStop, seenBlood;
    }
}
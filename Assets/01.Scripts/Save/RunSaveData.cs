using Dungeon;
using System.Collections.Generic;
using System.Linq;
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
        // 출발 시 확정한 특성이다. 판을 도중에 불러와도 계정에서 다시 읽지 않는다.
        public OZGL4.Growth.MasteryRanks adventureRanks;

        // 회차와 이번 판의 기록
        public int loop = 1, reachedLoop = 1, reachedFloor, previousLoop, previousFloor;
        public int won, kills, fightNumber;

        // 플레이어 상태
        public int hp, maxHp, mp, maxMp, level = 1, exp, gold;

        // 출발할 때 확정된 준비 강화와 남은 무료 새로고침
        public int extraCells, freeRefreshes, refreshesLeft;
        public bool enchant;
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
        public int knightVersion;
        public int fishmanVersion;
        public int seed;
        public int backdropSeed, backdropCount;
        public int[] backdropVisits;

        // 마지막으로 끝낸 칸. -1 이면 던전 입구
        public int current = -1;

        public NodeSave[] nodes = Array.Empty<NodeSave>();

        // 투기장 길처럼 진행 중에 바뀐 칸도 있으므로 시드가 아니라 칸 전체를 저장한다
        internal static MapSave Capture(MapData data, MapNode current)
        {
            var all = data.Floors.SelectMany(row => row).ToList();
            var index = new Dictionary<MapNode, int>();
            for (int i = 0; i < all.Count; i++) index[all[i]] = i;
            return new MapSave
            {
                seed = data.Seed,
                knightVersion = data.KnightVersion,
                fishmanVersion = data.FishmanVersion,
                backdropSeed = data.BackdropSeed,
                backdropCount = data.BackdropCount,
                backdropVisits = (int[])data.BackdropVisits.Clone(),
                current = current != null ? index[current] : -1,
                nodes = all.Select(node => new NodeSave
                {
                    floor = node.Floor,
                    knightKey = node.KnightKey,
                    knightStarted = node.KnightStarted,
                    fishmanKey = node.FishmanKey,
                    fishmanStarted = node.FishmanStarted,
                    lane = node.Lane,
                    type = (int)node.Type,
                    visited = node.Visited,
                    roadEvent = node.RoadEvent,
                    next = node.Next.Select(n => index[n]).ToArray()
                }).ToArray()
            };
        }

        // 표지판과 투기장으로 달라진 방은 유지하고 좌표와 이동 경로를 검사한다.
        internal bool TryRestore(MapRules rules, out MapData data, out MapNode position)
        {
            data = null;
            position = null;
            if (backdropCount < 0 || nodes == null || nodes.Length == 0 || current < -1 || current >= nodes.Length ||
                rules == null || rules.columns <= 0 || rules.floorCount < 2 ||
                nodes.Length > (long)rules.columns * rules.floorCount) return false;

            var result = new MapData { Seed = seed, KnightVersion = knightVersion, FishmanVersion = fishmanVersion };
            var all = new MapNode[nodes.Length];
            var lanes = new HashSet<int>();
            for (int i = 0; i < nodes.Length; i++)
            {
                var node = nodes[i];
                if (node == null || node.floor < 1 || node.floor > rules.floorCount) return false;
                if (node.floor == result.FloorCount + 1)
                {
                    result.Floors.Add(new List<MapNode>());
                    lanes.Clear();
                }
                if (node.floor != result.FloorCount || node.lane < 0 || node.lane >= rules.columns ||
                    !lanes.Add(node.lane) || !Enum.IsDefined(typeof(NodeType), node.type)) return false;

                var type = (NodeType)node.type;
                if ((type == NodeType.FinalBoss) != (node.floor == rules.floorCount)) return false;
                all[i] = new MapNode { Floor = node.floor, Lane = node.lane, Type = type,
                    Visited = node.visited, RoadEvent = node.roadEvent };
                if (knightVersion == OZGL4.Monsters.Knights.KnightRoutes.Version)
                {
                    all[i].KnightKey = node.knightKey;
                    all[i].KnightStarted = node.knightStarted && node.visited;
                }
                if (fishmanVersion == OZGL4.Monsters.FishmanRoutes.Version && all[i].KnightKey == 0)
                {
                    all[i].FishmanKey = node.fishmanKey;
                    all[i].FishmanStarted = node.fishmanStarted && node.visited && node.fishmanKey != 0;
                }
                result.Floors[node.floor - 1].Add(all[i]);
            }
            if (result.FloorCount != rules.floorCount || result.Floors[result.FloorCount - 1].Count != 1) return false;

            // 저장 순서가 층 순서이므로 현재 칸을 볼 때 전 층의 연결은 모두 확인한 상태다.
            var reached = new bool[nodes.Length];
            for (int i = 0; i < nodes.Length; i++)
            {
                var node = all[i];
                if (node.Floor > 1 && !reached[i]) return false;
                foreach (int next in nodes[i].next ?? Array.Empty<int>())
                {
                    if (next < 0 || next >= all.Length || all[next].Floor != node.Floor + 1 ||
                        node.Next.Contains(all[next])) return false;
                    node.Next.Add(all[next]);
                    reached[next] = true;
                }
                if (node.Floor < result.FloorCount && node.Next.Count == 0) return false;
            }
            if (current >= 0 && all[current].Next.Count == 0) return false;

            result.BackdropSeed = backdropSeed;
            result.BackdropCount = backdropCount;
            // 이전 저장에는 종족별 기록이 없다. 기존 진행을 유지하고 각 묶음의 첫 장부터 시작한다.
            if (backdropVisits != null)
            {
                for (int i = 0; i < Math.Min(backdropVisits.Length, result.BackdropVisits.Length); ++i)
                    if (backdropVisits[i] >= 0 && backdropVisits[i] <= backdropCount)
                        result.BackdropVisits[i] = backdropVisits[i];
            }
            data = result;
            position = current >= 0 ? all[current] : null;
            return true;
        }
    }

    [Serializable]
    public sealed class NodeSave
    {
        public int floor, lane, type;
        public int knightKey;
        public int fishmanKey;
        public bool knightStarted;
        public bool fishmanStarted;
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
        public int lastMeal;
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
        public bool itemRules;
        public int[] extra = Array.Empty<int>(), tierLocks = Array.Empty<int>(), exchanges = Array.Empty<int>();
        public string runKey;
    }

    /// <summary>이번 판의 재봉실 획득 기록. 같은 층의 재봉실을 두 번 주지 않기 위해 쓴다</summary>
    [Serializable]
    public sealed class ThreadSave
    {
        public string run = "";
        public int loop, lastFloor, arenaFloor, lastWin, completed, awardedLoop, arenaVictories;
        public long earned;
        public long[] amounts = Array.Empty<long>();
        // 판 번호는 ThreadSave.run을 공유한다.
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

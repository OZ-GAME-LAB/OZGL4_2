using System.Collections.Generic;

namespace Dungeon
{
    //지도ㅋ 칸 종류

    public enum NodeType
    {
        Fight,  //전투
        Random, //랜덤 (추후 이벤트 / 엘리트 / 상점 등으로 결정
        Rest,     //휴식
        Shop,     //상점
        MidBoss,  //중간 보스
        // 12/22 전찬우 · 기존 지도 번호를 보존하고 무한 모드 전용 경로 추가. AI 검토 시 사용자에게 공유
        // FinalBoss //최종보스
        FinalBoss,
        Arena,
        Elite
    }

    public class MapNode
    {
        internal int KnightKey;
        internal int FishmanKey;
        internal bool KnightStarted;
        internal bool FishmanStarted;
        public int Floor;  //층수. 1층부터 시작함
        public int Lane;   // 라인(가지)
        public NodeType Type;
        public int RoadEvent; // 미지의 길 재등장 방지. 0은 기존 지도와 미방문 칸
        public bool Visited; //방문한곳
        public readonly List<MapNode> Next = new List<MapNode>(); //이어진 다음 층 칸

        public override string ToString() => $"{Floor}층 - {Lane} {Type}";


    }



    // 저장한 전투 배경 횟수의 인덱스다. 새 종족은 끝에 추가한다.
    internal enum BackdropFamily { Murloc, Knight, Dragon, Treant, Count }

    // 지도 전체. Floors[0] = > 1층임
    public class MapData
    {
        internal int KnightVersion;
        internal int FishmanVersion;
        public int Seed;

        // 회차가 바뀌어도 일반 전투 배경 순서는 한 판 동안 이어진다.
        internal int BackdropSeed;
        internal int BackdropCount;
        internal readonly int[] BackdropVisits = new int[(int)BackdropFamily.Count];
        readonly MapNode[] lastBackdropNodes = new MapNode[(int)BackdropFamily.Count];

        internal int BackdropFor(MapNode node, BackdropFamily family)
        {
            int i = (int)family;
            if (node != lastBackdropNodes[i])
            {
                lastBackdropNodes[i] = node;
                BackdropVisits[i]++;
                BackdropCount++;
            }
            return BackdropVisits[i] - 1;
        }
        public readonly List<List<MapNode>> Floors = new List<List<MapNode>>();

        public int FloorCount => Floors.Count;

    }


}
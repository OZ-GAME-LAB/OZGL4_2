using Dungeon;
using GameLab.Tools.StageMapSlicer;
using GameLab.UI;
using UnityEngine;

namespace GameLab.Scenery
{
    internal static class BattleBackdrops
    {
        const int OriginalCount = 5;
        const int RegularCount = OriginalCount + 3;
        const int Bridge = RegularCount;
        const int Summit = Bridge + 1;

        // 승인한 슬라이스마다 기준으로 쓴 원본의 전투 좌표와 카메라를 그대로 따른다.
        static readonly (string name, int source)[] Additions =
        {
            ("Delivery", 0), ("Smith", 4), ("Aisle", 2), ("Brook", 1), ("Raven", 4)
        };

        internal static BattleStageSet.Layout Choose(BattleStageSet stages, MapController map,
            MonsterGrade grade, int round)
        {
            if (stages.regular.Length != OriginalCount) return stages.For(round);
            if (grade == MonsterGrade.MidBoss) return Layout(stages, Bridge);
            if (grade == MonsterGrade.FinalBoss) return Layout(stages, Summit);
            if (!map || map.Data == null || map.Current == null ||
                (grade != MonsterGrade.Normal && grade != MonsterGrade.Elite))
                return stages.For(round);

            var data = map.Data;
            int index = data.BackdropFor(map.Current);
            return Layout(stages, Regular(data.BackdropSeed, index));
        }

        static BattleStageSet.Layout Layout(BattleStageSet stages, int id)
        {
            if (id < OriginalCount) return stages.regular[id];
            var (name, source) = Additions[id - OriginalCount];
            var original = stages.regular[source];
            var asset = Resources.Load<GameObject>(BattleScenerySettings.Folder + "Stages/" + name);
            if (asset && asset.TryGetComponent<StageLightingSettings>(out var prefab))
                return original.WithPrefab(prefab);
            Debug.LogError($"전투 맵 {name}을 불러오지 못해 원본을 표시합니다.");
            return original;
        }

        // 한 묶음에 일반 8종이 한 번씩 나온다. 이전 묶음의 끝과 겹치면 첫 두 장만 맞바꾼다.
        internal static int Regular(int seed, int index)
        {
            int pack = index / RegularCount;
            int slot = index % RegularCount;
            var order = Shuffle(seed, pack);
            if (pack > 0 && slot < 2 && order[0] == Shuffle(seed, pack - 1)[^1])
                slot = 1 - slot;
            return order[slot];
        }

        // 전투, 보상, 지도 생성에 쓰는 난수 상태를 건드리지 않는다.
        static int[] Shuffle(int seed, int pack)
        {
            var order = new int[RegularCount];
            for (int i = 0; i < order.Length; ++i) order[i] = i;
            uint state;
            unchecked
            {
                state = (uint)seed + 0x9e3779b9u * ((uint)pack + 1u);
                state ^= state >> 16;
                state *= 0x85ebca6bu;
                state ^= state >> 13;
                state *= 0xc2b2ae35u;
                state ^= state >> 16;
                if (state == 0) state = 0x6d2b79f5u;
            }
            for (int i = order.Length - 1; i > 0; --i)
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                int j = (int)(state % (uint)(i + 1));
                (order[i], order[j]) = (order[j], order[i]);
            }
            return order;
        }

#if UNITY_EDITOR
        internal static int AdditionalCount => Additions.Length;
        internal static BattleStageSet.Layout Preview(BattleStageSet stages, int index) =>
            Layout(stages, OriginalCount + index);
        internal static int IndexOf(StageLightingSettings prefab) =>
            prefab ? System.Array.FindIndex(Additions, item => item.name == prefab.name) : -1;
#endif
    }
}

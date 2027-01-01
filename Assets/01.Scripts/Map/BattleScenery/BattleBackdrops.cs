using Dungeon;
using GameLab.Tools.StageMapSlicer;
using GameLab.UI;
using OZGL4.Monsters;
using OZGL4.Monsters.Knights;
using UnityEngine;
#if UNITY_EDITOR
using System.Linq;
#endif

namespace GameLab.Scenery
{
    internal static class BattleBackdrops
    {
        const int OriginalCount = 5;

        // 원본의 전투 좌표와 카메라는 그대로 쓰고 슬라이스와 환경 연출만 교체한다.
        readonly struct Stage
        {
            internal readonly string name;
            readonly int source;

            internal Stage(string name, int source)
            {
                this.name = name;
                this.source = source;
            }

            internal BattleStageSet.Layout Load(BattleStageSet stages)
            {
                var original = stages.regular[source];
                var asset = Resources.Load<GameObject>(BattleScenerySettings.Folder + "Stages/" + name);
                if (asset && asset.TryGetComponent<StageLightingSettings>(out var prefab))
                    return original.WithPrefab(prefab);
                Debug.LogError($"전투 맵 {name}을 불러오지 못해 원본을 표시합니다.");
                return original;
            }
        }

        static readonly Stage MidBoss = new("Brook", 1);
        static readonly Stage FinalBoss = new("Raven", 4);

        // BackdropFamily의 저장 순서와 같다. 대장간 앞마당은 미리보기에서만 선택한다.
        static readonly Stage[][] ByFamily =
        {
            new Stage[] { new("ReedMarsh", 0), new("StoneBridge", 1), new("Landing", 0), new("RiversideCamp", 0) },
            new Stage[] { new("StoneGate", 2), new("WatchPost", 4), new("Ruins", 3), new("Chapel", 2) },
            new Stage[] { new("DragonNest", 0), new("DragonCave", 0), new("RockLedge", 0) },
            new Stage[] { new("RootPath", 0), new("FirTrail", 0), new("Hollow", 0) }
        };

        internal static BattleStageSet.Layout Choose(BattleStageSet stages,
            (MapController route, BattleStageDirector director) map, MonsterGrade grade, int round)
        {
            if (stages.regular.Length != OriginalCount) return stages.For(round);
            if (grade == MonsterGrade.MidBoss) return MidBoss.Load(stages);
            if (grade == MonsterGrade.FinalBoss) return FinalBoss.Load(stages);
            var route = map.route;
            if (!route || route.Data == null || route.Current == null ||
                (grade != MonsterGrade.Normal && grade != MonsterGrade.Elite))
                return stages.For(round);

            var family = FamilyOf(map.director.catalog);
            var data = route.Data;
            int index = data.BackdropFor(route.Current, family);
            var choices = ByFamily[(int)family];
            return choices[Regular(data.BackdropSeed, family, index)].Load(stages);
        }

        // 같은 몬스터 ID를 여러 편성에서 재사용하므로 이번에 소환한 모델을 먼저 확인한다.
        internal static BackdropFamily FamilyOf(ChaGroupCatalog catalog)
        {
            if (!catalog || !catalog.source) return BackdropFamily.Murloc;
            var lineup = catalog.source.Spawned;
            foreach (var actor in lineup)
            {
                var unit = actor.Unit;
                if (!unit) continue;
                if (unit.TryGetComponent<TreantGrowth>(out _)) return BackdropFamily.Treant;
                if (unit.KnightFight != null || unit.TryGetComponent<KnightRole>(out _) ||
                    unit.TryGetComponent<KnightVeil>(out _)) return BackdropFamily.Knight;
                if (unit.FormationSlot != null || unit.TryGetComponent<FishmanMotion>(out _))
                    return BackdropFamily.Murloc;
                if (unit.TryGetComponent<MonsterSpeedProfile>(out var profile) && profile.dragonVfx)
                    return BackdropFamily.Dragon;
            }

            // 전용 동작이 없는 모델은 소환에 쓰인 카탈로그로 구분한다.
            if (lineup.Count > 0)
            {
                int id = lineup[0].MonsterId;
                if (catalog.TryGetPrefab(id, out var model))
                {
                    if (catalog.second && catalog.second.TryGetPrefab(id, out var dragon) && model == dragon)
                        return BackdropFamily.Dragon;
                    if (catalog.third && catalog.third.TryGetPrefab(id, out var knight) && model == knight)
                        return BackdropFamily.Knight;
                }
            }
            return BackdropFamily.Murloc;
        }

        // 종족별로 전부 한 번씩 뽑는다. 새 묶음의 첫 장이 직전 장과 같으면 앞 두 장만 바꾼다.
        internal static int Regular(int seed, BackdropFamily family, int index)
        {
            int count = ByFamily[(int)family].Length;
            int pack = index / count;
            int slot = index % count;
            int familySeed = unchecked(seed + (int)family * 0x632be5ab);
            var order = Shuffle(familySeed, pack, count);
            if (pack > 0 && slot < 2 && order[0] == Shuffle(familySeed, pack - 1, count)[^1])
                slot = 1 - slot;
            return order[slot];
        }

        // 전투, 보상, 지도 생성에 쓰는 난수 상태를 건드리지 않는다.
        static int[] Shuffle(int seed, int pack, int count)
        {
            var order = new int[count];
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
        // 기존 F3 미리보기의 순서는 유지한다.
        static readonly Stage[] Additions = new Stage[]
        {
            new("Delivery", 0), new("Smith", 4), new("Aisle", 2), MidBoss, FinalBoss
        }.Concat(ByFamily.SelectMany(stages => stages)).ToArray();
        internal static int AdditionalCount => Additions.Length;
        internal static BattleStageSet.Layout Preview(BattleStageSet stages, int index) =>
            Additions[index].Load(stages);
        internal static int IndexOf(StageLightingSettings prefab) =>
            prefab ? System.Array.FindIndex(Additions, item => item.name == prefab.name) : -1;
#endif
    }
}

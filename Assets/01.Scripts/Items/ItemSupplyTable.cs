using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

// 상점과 전리품 공용. 골드, 무기 진열 시기, 상자 등급, 등급 안의 상대 가중치 순서.
internal static class ItemSupplyTable
{
    internal const int DefaultBase=12, DefaultStep=8, DefaultConsumable=8;
    internal static int DefaultPrice(ItemData item) =>
        Price(item.Data,DefaultBase,DefaultStep,DefaultConsumable);

    enum Season { Any, Early, Middle, Late }

    static readonly Dictionary<int,(int gold, Season season, int chest, int weight)> Terms = new()
    {
        {11001, (10, Season.Early,  1, 125)}, // 연습용 검
        {11002, (12, Season.Early,  1, 115)}, // 물안개 마법봉
        {11003, (18, Season.Any,    1,  85)}, // 그늘 구슬
        {11004, (24, Season.Middle, 2, 110)}, // 은깃 검
        {11005, (22, Season.Middle, 2,  95)}, // 달의 마도서
        {11006, (20, Season.Middle, 2, 105)}, // 까마귀 송곳니
        {11007, (32, Season.Late,   3, 100)}, // 불사조의 도끼
        {11008, (34, Season.Late,   3,  90)}, // 월광의 지팡이
        {11009, (26, Season.Middle, 3, 110)}, // 그믐낫
        {11010, (32, Season.Late,   3, 100)}, // 성문 파쇄망치
        {11011, (16, Season.Early,  1, 110)}, // 바람깃 활
        {11012, (24, Season.Middle, 2, 100)}, // 강철 석궁
        {11013, (20, Season.Middle, 2, 100)}, // 쇄도 철퇴
        {11014, (12, Season.Middle, 1,  80)}, // 잿빛 향로
        {11015, (14, Season.Early,  1,  95)}, // 산울림
        {11016, (26, Season.Middle, 2,  85)}, // 광맥 곡괭이
        {11017, (14, Season.Early,  1, 105)}, // 누더기 장갑

        {12001, (12, Season.Any,    1, 110)}, // 나무 방패
        {12002, (10, Season.Any,    1,  95)}, // 비탄의 가면
        {12003, (22, Season.Any,    2, 100)}, // 은매 방패
        {12004, (14, Season.Any,    2,  95)}, // 올빼미 가면
        {12005, (30, Season.Any,    3, 105)}, // 태양 방패
        {12006, (20, Season.Any,    3, 105)}, // 사자왕의 가면
        {12007, (16, Season.Any,    2,  95)}, // 초승달 부적

        {13001, (22, Season.Any,    2, 110)}, // 붉은 보석
        {13002, (12, Season.Any,    1, 105)}, // 홍옥 조각
        {13003, (12, Season.Any,    1, 105)}, // 청옥 조각
        {13004, (12, Season.Any,    1, 105)}, // 녹옥 조각
        {13005, (18, Season.Any,    2, 105)}, // 푸른 보석
        {13006, (22, Season.Any,    2, 110)}, // 초록 보석
        {13007, (36, Season.Any,    3,  95)}, // 왕관의 홍옥
        {13008, (28, Season.Any,    3, 105)}, // 왕관의 청옥
        {13009, (34, Season.Any,    3,  95)}, // 왕관의 녹옥
        {13010, (10, Season.Any,    1,  85)}, // 깃털 청옥
        {13011, (24, Season.Any,    2,  95)}, // 쌍홍옥
        {13012, (18, Season.Any,    2,  95)}, // 메아리 진주
        {13013, (24, Season.Any,    2,  95)}, // 쐐기 황옥
        {13014, (6, Season.Any,    1,  45)}, // 빛바랜 조각

        {14001, (8, Season.Any,    1, 140)}, // 작은 회복약
        {14002, (14, Season.Any,    1, 110)}, // 마나 물약
        {14003, (10, Season.Any,    1,  95)}, // 활력의 영약
        {14004, (6, Season.Any,    1,  90)}, // 쇠약의 독
        {14005, (10, Season.Any,    1,  95)}, // 태양의 불씨

        {15001, (26, Season.Any,    2, 100)}, // 맥동 코어
        {15002, (6, Season.Any,    1,  80)}, // 직선관
        {15003, (6, Season.Any,    1,  80)}, // 꺾임관
        {15004, (14, Season.Any,    2,  80)}, // 갈림관
        {15101, (14, Season.Any,    2,  80)}, // 증폭관
        {15102, (16, Season.Any,    2,  80)}, // 밸브관
        {15103, (28, Season.Any,    3,  80)}, // 복제관
        {15104, (18, Season.Any,    2,  80)}, // 초기화관
        {15105, (14, Season.Any,    2,  80)}, // 교차관
        {15106, (28, Season.Any,    3,  80)}, // 공명관
        {15107, (18, Season.Any,    2,  80)}, // 과열관
        {15005, (22, Season.Any,    2, 100)}, // 변환문
        {15006, (10, Season.Any,    1,  85)}, // 불씨 부적
        {15007, (26, Season.Any,    3, 100)}, // 달샘 등불
        {15008, (16, Season.Any,    2,  95)}, // 비상 주머니
        {15009, (12, Season.Any,    1,  70)}, // 도박사의 주사위
        {15010, (32, Season.Any,    3,  95)}, // 칼날 룰렛
        {11018, (14, Season.Early, 1,  90)}, // 양면 단검
        {11019, (22, Season.Middle, 2,  85)}, // 실밥 가위
        {11020, (16, Season.Early, 1,  65)}, // 포획 작살
        {11021, (18, Season.Middle, 2,  75)}, // 여진 쐐기
        {11023, (20, Season.Middle, 2,  90)}, // 잿불 풀무
        {11024, (22, Season.Middle, 2,  70)}, // 세 자매의 홀
        {11025, (14, Season.Early, 1,  75)}, // 허기진 송곳
        {11026, (12, Season.Early, 1, 105)}, // 끝불검
        {11027, (14, Season.Early, 1, 100)}, // 성벽검
        {11029, (26, Season.Middle, 2,  75)}, // 갈래거울
        {11030, (16, Season.Early, 1,  85)}, // 화덕 갈퀴
        {11031, (22, Season.Middle, 2,  80)}, // 되치기 망치
        {11034, (19, Season.Middle, 2,  75)}, // 사슬 주사위
        {12008, (16, Season.Any,   2,  90)}, // 바늘받이 방패
        {12010, (18, Season.Any,   2,  85)}, // 대장장이 앞치마
        {13015, (18, Season.Any,   2,  80)}, // 흐린 오팔
        {13016, (18, Season.Any,   2,  90)}, // 십자 비취
        {13017, (18, Season.Any,   2,  80)}, // 불씨 석류석
        {13019, (20, Season.Any,   2,  80)}, // 물결 월장석
        {13020, (20, Season.Any,   2,  75)}, // 혈석
        {13021, (18, Season.Any,   2,  75)}, // 화살 수정
        {13024, (18, Season.Any,   2,  80)}, // 금간 황수정
        {ItemLinks.PrismId, (14, Season.Any,   2,  80)}, // 굴절 프리즘
    };

    internal static bool Loot(int id, out int grade, out int weight)
    {
        bool known = Terms.TryGetValue(id, out var entry);
        grade = entry.chest;
        weight = entry.weight;
        return known && grade is >= 1 and <= 3 && weight > 0;
    }

    // 가방에 맥동 코어가 있으면 맥동 코어를 획득 후보에서 제외
    internal static bool CoreOwned(ItemRecord data, BagInventory bag) =>
        data.Effect == EffectKey.PulseCore && HasCore(bag);

    // 가방에 맥동 코어가 있는지 여부
    internal static bool HasCore(BagInventory bag) =>
        bag != null && bag.Items.Any(i => i.Record.Effect == EffectKey.PulseCore);

    internal static int Price(ItemRecord data, int basePrice, int tierStep, int consumablePrice)
    {
        if (Terms.TryGetValue(data.FamilyId, out var terms)) return terms.gold;
        return data.category == ItemCategory.Consumable ? consumablePrice : basePrice + (int)data.tier * tierStep;
    }

    // 무기별 상대 가중치. 같은 시기의 후보 수와 이미 뽑은 무기에 따라 실제 확률은 달라진다.
    static int Weight(ItemData weapon, float progress)
    {
        if (!Terms.TryGetValue(weapon.Data.FamilyId, out var terms)) return 100;
        int step = Mathf.RoundToInt(progress * 100);
        return terms.season switch
        {
            Season.Early => 150 - step,
            Season.Middle => 150 - 2 * Math.Abs(50 - step),
            Season.Late => 50 + step,
            _ => 100
        };
    }

    internal static IEnumerable<ItemData> Weapons(IEnumerable<ItemData> source, float progress, Random rng)
        => Draw(source.Select(item => (item, Weight(item, progress))), rng);

    // 남은 후보의 가중치 합에서 추첨. 뽑힌 품목은 다음 차례에서 제외.
    internal static IEnumerable<ItemData> Draw(IEnumerable<(ItemData item, int weight)> source, Random rng)
    {
        var remaining = source.ToList();
        int total = remaining.Sum(x => x.weight);
        while (remaining.Count > 0)
        {
            int roll = rng.Next(total);
            for (int i = 0; i < remaining.Count; i++)
            {
                var entry = remaining[i];
                roll -= entry.weight;
                if (roll >= 0) continue;
                total -= entry.weight;
                remaining.RemoveAt(i);
                yield return entry.item;
                break;
            }
        }
    }
}

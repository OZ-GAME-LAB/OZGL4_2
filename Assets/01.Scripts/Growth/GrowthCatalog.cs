using System;
using GameLab.UI;
using UnityEngine;

namespace OZGL4.Growth
{
    /// <summary>
    /// 영구 강화의 단계별 비용·효과와 아이템 해금 가격을 담는 데이터.
    /// Assets/03.Data/Resources/GrowthCatalog.asset 을 인스펙터에서 고치면 게임에 바로 반영된다.
    /// </summary>
    [CreateAssetMenu(menuName = "OZGL4/Growth Catalog", fileName = "GrowthCatalog")]
    public sealed class GrowthCatalog : ScriptableObject
    {
        /// <summary>강화 한 종류의 비용과 효과</summary>
        [Serializable]
        public sealed class Upgrade
        {
            public MemoryUpgrade type;

            [Tooltip("0단계일 때 화면에 보이는 수치")]
            public int baseValue;
            [Tooltip("처음 한 단계마다 늘어나는 수치 (백분율 5% 는 5)")]
            public int valuePerRank = 1;

            [Serializable]
            public struct Step
            {
                [Min(2)] public int firstRank;
                [Min(0)] public int increment;
            }

            [Tooltip("증가량이 달라지는 단계부터 오름차순으로 입력")]
            public Step[] steps = Array.Empty<Step>();

            [Tooltip("단계별 비용. 적은 개수가 최대 단계가 된다. 비워 두면 단계 제한 없음")]
            public int[] costs = Array.Empty<int>();

            [Header("단계 제한이 없을 때의 비용 = 첫 비용 + 증가량 x 단계 x (단계 - 1)")]
            [Min(0)] public int firstCost;
            [Min(0)] public int costGrowth;

            /// <summary>최대 단계 (0 = 제한 없음)</summary>
            public int Limit => costs.Length;

            /// <summary>해당 단계의 효과 수치</summary>
            public long Value(int rank)
            {
                long total = baseValue;
                int paid = 0, increment = valuePerRank;
                foreach (var step in steps)
                {
                    if (step.firstRank > rank) break;
                    int end = step.firstRank - 1;
                    total += (long)(end - paid) * increment;
                    paid = end;
                    increment = step.increment;
                }
                return total + (long)(rank - paid) * increment;
            }

            /// <summary>해당 단계로 올리는 비용. 최대 단계를 넘으면 0</summary>
            public long Cost(int rank)
            {
                if (Limit == 0) return firstCost + (long)costGrowth * rank * (rank - 1);
                return rank >= 1 && rank <= Limit ? costs[rank - 1] : 0;
            }
        }

        /// <summary>재봉실로 해금하는 아이템 하나</summary>
        [Serializable]
        public sealed class Unlock
        {
            [Tooltip("인스펙터에서 알아보기 위한 이름. 게임에는 쓰지 않는다")]
            public string memo;
            public int itemId;
            [Min(0)] public int price;
        }

        [Tooltip("영구 강화 화면 프리팹 (PF_MemoryLoom)")]
        public MemoryLoom screen;

        [Tooltip("영구 강화 목록")]
        public Upgrade[] upgrades = Array.Empty<Upgrade>();

        [Tooltip("도감에서 재봉실로 열 수 있는 원형과 가격. 무료 해금 조건과 구매 시점은 ItemProgress에서 정한다.")]
        public Unlock[] unlocks = Array.Empty<Unlock>();

        public Upgrade Find(MemoryUpgrade type) => Array.Find(upgrades, u => u.type == type);

        public Unlock FindUnlock(int itemId) => Array.Find(unlocks, u => u.itemId == itemId);
    }
}

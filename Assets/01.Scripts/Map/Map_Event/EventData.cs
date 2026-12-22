using System.Collections.Generic;
using UnityEngine;

namespace Dungeon
{
    /// <summary>랜덤 칸 이벤트의 결과 종류</summary>
    public enum EventResult
    {
        Heal,    // 체력 Amount 회복 (PlayerStatus.Heal)
        Damage,  // 체력 Amount 감소 (PlayerStatus.TakeDamage, 최소 1은 남김)
        Battle,  // 전투 시작 (RunFlow.StartBattle, 보상 배율 적용)

        // 2026-12-18 한승범 | 자잘한 이벤트용 (enum 숫자가 밀리지 않게 맨 뒤에 추가)
        Nothing,   // 아무 일도 없음. 글만 보여 준다 (분위기·복선용)
        GoldGain,  // 골드 Amount 획득 (BattleDemo.Gold)
        GoldLoss,  // 골드 최대 Amount 잃음 (가진 만큼만)

        // 2026-12-21 한승범 | 팀 작업 분배(12/18): 최대 마나 증가 이벤트, 투기장 이벤트
        MaxMpGain, // 최대 마나 Amount 증가 (PlayerStatus.IncreaseMaxMp, 상한까지만)
        Arena,     // (사용 안 함) 2026-12-22 한승범 | 투기장은 김지웅 님 ArenaRun 담당. 번호를 지키려고 남겨 둠, 고르면 일반 랜덤 전투

        // 2026-12-21 한승범 | 선택지 이벤트용 (도박꾼·버려진 가방 등)
        ItemGain,  // 아이템 1개 획득. Amount = 등급 (1~3, 0이면 1). 소모품·이벤트 아이템 제외
    }

    /// <summary>
    /// 2026-12-18 한승범 | 랜덤 칸 결과를 UI 에 넘기는 정보 (RunFlow.RandomEventRequested).
    /// UI 는 Title·Message 를 그대로 보여 주고, 필요하면 Result·Change 로 아이콘·숫자 연출을 한다.
    /// </summary>
    public readonly struct RandomEventInfo
    {
        public readonly int Id;              // EventData.Id (예: 1005)
        public readonly int Floor;           // 몇 층 랜덤 칸인지
        public readonly string Title;        // 창 제목 (비어 있던 경우 "N층 이벤트")
        public readonly string Body;         // 상황 설명 (없을 수 있음)
        public readonly string Message;      // 화면에 보여 줄 전체 글 (설명 + 결과, {amount} 치환 끝남)
        public readonly EventResult Result;  // Heal / Damage / Nothing / GoldGain / GoldLoss / MaxMpGain
        public readonly int Change;          // 실제 변화량. 체력·골드, +는 얻음 −는 잃음, Nothing 은 0

        public RandomEventInfo(int id, int floor, string title, string body, string message, EventResult result, int change)
        {
            Id = id;
            Floor = floor;
            Title = title;
            Body = body;
            Message = message;
            Result = result;
            Change = change;
        }
    }

    /// <summary>
    /// 2026-12-21 한승범 | 선택지 이벤트를 UI 에 넘기는 정보 (RunFlow.RandomChoiceRequested).
    /// UI 는 버튼을 Count 개 보여 주고, 누른 버튼 번호(0부터)를 함께 받은 함수에 넘기면 된다.
    /// </summary>
    public readonly struct RandomChoiceInfo
    {
        public readonly int Id;            // EventData.Id
        public readonly int Floor;         // 몇 층 랜덤 칸인지
        public readonly string Title;      // 창 제목
        public readonly string Body;       // 상황 설명
        public readonly string[] Labels;   // 버튼 큰 글씨
        public readonly string[] Hints;    // 버튼 작은 글씨 (대가·결과 미리보기)
        public readonly bool[] Enabled;    // 누를 수 있는지 (골드·체력이 모자라면 false)

        public int Count => Labels?.Length ?? 0;

        public RandomChoiceInfo(int id, int floor, string title, string body, string[] labels, string[] hints, bool[] enabled)
        {
            Id = id;
            Floor = floor;
            Title = title;
            Body = body;
            Labels = labels;
            Hints = hints;
            Enabled = enabled;
        }
    }

    /// <summary>
    /// 2026-12-21 한승범 | 선택지 하나. EventData 의 Choices 에 2~4개 넣으면 선택지 이벤트가 된다.
    /// 대가(체력·골드)를 먼저 내고, 실패 확률을 통과하면 결과를 얻는다.
    /// </summary>
    [System.Serializable]
    public class EventChoice
    {
        [Tooltip("버튼 큰 글씨 (예: 내기한다)")]
        public string label;

        [Tooltip("버튼 작은 글씨. 비우면 대가·결과로 자동으로 만든다 (예: 골드 -30 · 50% 2등급 아이템)")]
        public string hint;

        public EventResult result = EventResult.Nothing;

        [Tooltip("Heal·Damage: 체력 / GoldGain·GoldLoss: 골드 / MaxMpGain: 최대 마나 / ItemGain: 등급(1~3)")]
        [Min(0)] public int amount;

        [Tooltip("(대가) 고르면 먼저 잃는 체력. 현재 체력이 이보다 적거나 같으면 버튼이 잠긴다")]
        [Min(0)] public int hpCost;

        [Tooltip("(대가) 고르면 먼저 내는 골드. 골드가 모자라면 버튼이 잠긴다")]
        [Min(0)] public int goldCost;

        [Tooltip("실패 확률 (0 = 항상 성공, 0.5 = 반반). 실패해도 대가는 낸다")]
        [Range(0f, 1f)] public float failChance;

        [Tooltip("결과 글. {amount} 는 실제로 바뀐 수치로 바뀐다. 비우면 버튼 글씨를 쓴다")]
        [TextArea(1, 3)] public string resultText;

        [Tooltip("실제로 바뀐 게 없을 때 글 (예: 체력이 이미 가득 참)")]
        [TextArea(1, 3)] public string noChangeText;

        [Tooltip("실패했을 때 글")]
        [TextArea(1, 3)] public string failText;

        /// <summary>버튼 작은 글씨 (직접 적은 글이 없으면 자동)</summary>
        public string Hint
        {
            get
            {
                if (!string.IsNullOrEmpty(hint)) return hint;

                var parts = new List<string>();
                if (hpCost > 0) parts.Add($"체력 -{hpCost}");
                if (goldCost > 0) parts.Add($"골드 -{goldCost}");

                string gain = ResultHint(result, amount);
                if (!string.IsNullOrEmpty(gain))
                    parts.Add(failChance > 0f ? $"{Mathf.RoundToInt((1f - failChance) * 100f)}% {gain}" : gain);

                return string.Join(" · ", parts);
            }
        }

        public string BuildMessage(int changed)
        {
            if (changed == 0 && !string.IsNullOrEmpty(noChangeText)) return noChangeText;
            if (!string.IsNullOrEmpty(resultText)) return resultText.Replace("{amount}", changed.ToString());
            return string.IsNullOrEmpty(label) ? string.Empty : $"{label}.";
        }

        public string FailMessage => string.IsNullOrEmpty(failText) ? "아무 일도 일어나지 않았다." : failText;

        private static string ResultHint(EventResult result, int amount)
        {
            switch (result)
            {
                case EventResult.Heal: return $"체력 +{amount}";
                case EventResult.Damage: return $"체력 -{amount}";
                case EventResult.Battle: return "전투";
                case EventResult.GoldGain: return $"골드 +{amount}";
                case EventResult.GoldLoss: return $"골드 -{amount}";
                case EventResult.MaxMpGain: return $"최대 마나 +{amount}";
                case EventResult.Arena: return "투기장";
                case EventResult.ItemGain: return $"{Mathf.Clamp(amount, 1, 3)}등급 아이템";
                default: return string.Empty;   // Nothing
            }
        }
    }

    /// <summary>
    /// 랜덤 칸 이벤트 하나 (ScriptableObject).
    /// Project 창 → Create → Dungeon → Event Data 로 만들고, Assets/03.Data/Events/ 에 둔다.
    /// 이 데이터는 "무엇을 할지"만 적는다. 실제 회복·피해·전투 요청은 RunFlow 가 한다.
    /// </summary>
    [CreateAssetMenu(menuName = "Dungeon/Event Data", fileName = "Event_")]
    public class EventData : ScriptableObject
    {
        [Tooltip("이벤트 구분 번호 (예: 1001). 나중에 '본 이벤트 목록'에 쓴다")]
        [SerializeField] private int id;

        [Tooltip("창 제목. 비우면 'N층 이벤트'")]
        [SerializeField] private string title;

        [Tooltip("상황 설명 (선택). 결과 글 위에 보인다")]
        [SerializeField, TextArea(2, 4)] private string body;

        [SerializeField] private EventResult result;

        [Tooltip("Heal: 회복량 / Damage: 피해량 / GoldGain·GoldLoss: 골드 / MaxMpGain: 최대 마나. Battle·Nothing·Arena 는 쓰지 않음")]
        [SerializeField, Min(0)] private int amount;

        // 2026-12-21 한승범 | 대가 (예: 마나의 샘 = 최대 마나 +1, 대신 체력 -10)
        [Tooltip("(선택) 결과를 얻는 대신 잃는 체력. 이벤트로는 죽지 않게 최소 1은 남긴다. Battle·Arena 에는 쓰지 않음")]
        [SerializeField, Min(0)] private int hpCost;

        [Tooltip("뽑힐 비율. 셋 다 1이면 각각 1/3")]
        [SerializeField, Min(0f)] private float weight = 1f;

        [Tooltip("결과 글. {amount} 는 실제로 바뀐 수치로 바뀐다")]
        [SerializeField, TextArea(1, 3)] private string resultText;

        [Tooltip("실제로 바뀐 게 없을 때 글 (예: 체력이 이미 가득 참). 비우면 결과 글을 그대로 씀")]
        [SerializeField, TextArea(1, 3)] private string noChangeText;

        // 2026-12-21 한승범 | 선택지. 넣으면 위의 Result·Amount·Hp Cost·결과 글은 쓰지 않고, 고른 선택지대로 처리한다
        [Header("선택지 (비우면 선택 없이 위 결과가 바로 적용)")]
        [Tooltip("2~4개 (UI 버튼이 4개). 대가 없이 고를 수 있는 선택지(예: 그냥 지나간다)를 하나는 넣을 것")]
        [SerializeField] private EventChoice[] choices = new EventChoice[0];

        public int Id => id;
        public string Title => title;
        public string Body => body;
        public EventResult Result => result;
        public int Amount => amount;
        public int HpCost => hpCost;
        public float Weight => weight;

        // 2026-12-21 한승범 | 선택지
        public IReadOnlyList<EventChoice> Choices => choices;
        public bool HasChoices => choices != null && choices.Length > 0;

        /// <summary>
        /// 코드에서 임시 이벤트를 만든다 (에셋이 없을 때의 기본 동작용).
        /// 실제 이벤트는 에셋으로 만들 것.
        /// </summary>
        public static EventData CreateRuntime(int id, EventResult result, int amount,
            string resultText = "", string noChangeText = "", string title = "")
        {
            var data = CreateInstance<EventData>();
            data.name = $"Default_{result}";
            data.id = id;
            data.title = title;
            data.result = result;
            data.amount = amount;
            data.weight = 1f;
            data.resultText = resultText;
            data.noChangeText = noChangeText;
            return data;
        }

        /// <summary>창에 보여 줄 글 (설명 + 결과)</summary>
        public string BuildMessage(int changed)
        {
            string text = changed == 0 && !string.IsNullOrEmpty(noChangeText)
                ? noChangeText
                : (resultText ?? string.Empty).Replace("{amount}", changed.ToString());

            return string.IsNullOrEmpty(body) ? text : $"{body}\n{text}";
        }
    }
}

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
        Arena,     // 투기장 초대: 참가하면 ArenaRun 연속 전투 → 승리 수에 따라 보상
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

        public int Id => id;
        public string Title => title;
        public string Body => body;
        public EventResult Result => result;
        public int Amount => amount;
        public int HpCost => hpCost;
        public float Weight => weight;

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

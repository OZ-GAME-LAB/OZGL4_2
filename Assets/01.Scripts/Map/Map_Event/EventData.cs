using System;
using UnityEngine;

namespace Dungeon
{
    /// <summary>랜덤 이벤트 선택지를 골랐을 때 일어나는 일</summary>
    public enum EventEffect
    {
        None,         // 아무 일도 없음 (글만 보여 줌)
        Heal,         // 체력 Amount 회복
        HealPercent,  // 최대 체력의 Amount% 회복
        Damage,       // 체력 Amount 감소 (이벤트로는 죽지 않게 최소 1 남김)
        Battle,       // 전투 시작 (랜덤 칸 전투 → 보상 배율 적용)
    }

    /// <summary>이벤트 선택지 하나</summary>
    [Serializable]
    public class EventChoice
    {
        [Tooltip("버튼에 보일 글. 예: 물을 마신다")]
        [SerializeField] private string label;

        [SerializeField] private EventEffect effect;

        [Tooltip("Heal: 회복량 / HealPercent: % / Damage: 피해량. None·Battle은 쓰지 않음")]
        [SerializeField, Min(0)] private int amount;

        [Tooltip("고른 뒤 보일 글. {amount}는 실제 수치로 바뀐다. 비우면 기본 문구")]
        [SerializeField, TextArea(2, 4)] private string resultText;

        public string Label => label;
        public EventEffect Effect => effect;
        public int Amount => amount;
        public string ResultText => resultText;
    }

    /// <summary>
    /// 랜덤 칸 이벤트 하나 (ScriptableObject).
    /// Project 창 → Create → Dungeon → Event Data 로 만든다.
    /// </summary>
    [CreateAssetMenu(menuName = "Dungeon/Event Data", fileName = "Event_")]
    public class EventData : ScriptableObject
    {
        [SerializeField] private string title;

        [SerializeField, TextArea(3, 6)] private string description;

        [Tooltip("이벤트 그림 ")]
        [SerializeField] private Sprite illustration;

        [Tooltip("가방의 한마디 (있다면)")]
        [SerializeField, TextArea(1, 3)] private string bagLine;

        [Tooltip("선택지 1~3개")]
        [SerializeField] private EventChoice[] choices = new EventChoice[1];

        public string Title => title;
        public string Description => description;
        public Sprite Illustration => illustration;
        public string BagLine => bagLine;
        public EventChoice[] Choices => choices;
    }
}

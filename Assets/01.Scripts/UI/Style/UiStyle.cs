using UnityEngine;

namespace GameLab.UI
{
    [CreateAssetMenu(menuName="GameLab/UI/UiStyle")]
    public sealed class UiStyle : ScriptableObject
    {
        public UITheme theme;
        public UITypography typography;
        public UIMotionProfile motion;
        public UIFeedbackProfile feedback;
        public UISoundProfile sounds;
        public BagMotionProfile bag;
        [Tooltip("탐험 지도 삽화 2열 × 3행 · 전투, 미지, 휴식, 상점, 중간 보스, 최종 보스")]
        public Texture2D mapIllustrations;
        public Sprite arenaVista, eliteVista, arenaSeal, eliteSeal;
        public ArenaBoard arenaBoard;
    }
}

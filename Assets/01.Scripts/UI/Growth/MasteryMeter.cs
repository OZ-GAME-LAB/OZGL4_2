using System;
using OZGL4.Growth;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 선택, 성장, 결과 화면 모두 같은 누적 경험치 표에서 현재 구간을 읽는다.
    [Serializable]
    public sealed class MasteryMeter
    {
        public TMP_Text amount;
        public RectTransform fill, gleam, marker;
        public float width;

        int shown = -1;
        public void Display(int xp, float fraction = -1)
        {
            int level = AdventurerMastery.LevelAt(xp);
            bool maximum = level == AdventurerMastery.MaxLevel;
            int within = xp - AdventurerMastery.Threshold(level), cost = level * 20;
            if (xp != shown)
            {
                amount.text = maximum ? $"{AdventurerMastery.MaxXp} XP" : $"{within} / {cost} XP";
                shown = xp;
            }
            float n = fraction >= 0 ? fraction : maximum ? 1 : within / (float)cost;
            float length = width * Mathf.Clamp01(n);
            fill.gameObject.SetActive(length > .1f);
            gleam.gameObject.SetActive(length > .1f);
            marker.gameObject.SetActive(length > .1f);
            fill.sizeDelta = new Vector2(length, 7);
            gleam.sizeDelta = new Vector2(length * 1.18f, 31);
            gleam.anchoredPosition = new Vector2(length * .5f, 0);
            marker.anchoredPosition = new Vector2(length, 0);
        }
    }

    internal static class MasteryArt
    {
        // 녹화 중엔 프레임 간격을 따르고, 플레이 중에는 일시 정지와 관계없이 흐른다.
        internal static float MotionDelta => Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Time.unscaledDeltaTime;

        static readonly string[] Keys = { "Adventurer01", "Clockwork02", "Spellblade03", "Lucia04", "Berserker05", "Kunoichi06" };
        internal static Texture2D Portrait(int number, bool light = false) =>
            Resources.Load<Texture2D>("GameLab/" + (light ? "Starlight/" : "Adventurers/") + Keys[number - 1]);

        internal static void Anchor(RectTransform t, float x)
        {
            var current = t.anchoredPosition;
            t.anchoredPosition = new Vector2(x, current.y);
        }

        internal static void Fit(RawImage picture, Texture texture, float width, float height, float angle = 0)
        {
            picture.texture = texture;
            picture.enabled = texture;
            if (!texture) return;
            picture.uvRect = new Rect(0, 0, 1, 1);
            var size = new Vector2(texture.width, texture.height);
            picture.rectTransform.sizeDelta = size * Mathf.Min(width / size.x, height / size.y);
            picture.rectTransform.localEulerAngles = Vector3.forward * angle;
        }

        internal static void ShowTrait(RawImage icon, int number, Texture adventurer, Texture original, Texture berserker, Texture assassin)
        {
            icon.texture = number switch { 1 => adventurer, 5 => berserker, 6 => assassin, _ => original };
            icon.uvRect = number switch
            {
                1 => new Rect(386f / 1448, 722f / 1086, 334f / 1448, 334f / 1086),
                >= 2 and <= 4 => new Rect((number - 2) / 3f, 0, 1f / 3f, 1),
                _ => new Rect(0, 0, 1, 1)
            };
        }

        internal static readonly Color Cream = new Color32(255, 240, 211, 255);
        internal static readonly Color Gold = new Color32(255, 211, 132, 255);
        internal static readonly Color Beige = new Color32(223, 202, 174, 255);
        internal static readonly Color Mint = new Color32(141, 223, 201, 255);
        internal static readonly Color Coral = new Color32(244, 174, 150, 255);

        internal static void Reveal(CanvasGroup group, float phase, float dy)
        {
            group.alpha = phase;
            ((RectTransform)group.transform).anchoredPosition = new Vector2(0, -dy * (1 - phase));
        }
    }
}

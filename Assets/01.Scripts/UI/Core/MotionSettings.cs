using System;
using System.Globalization;
using UnityEngine;

namespace GameLab.UI
{
    // 저장 값은 배율의 백분율이다. 생략은 화면 전환에만 쓴다.
    internal static class MotionSettings
    {
        internal const int Skip = 0;
        internal static readonly int[] Transitions = { 100, 125, 150, 200, 250, 300, 350, Skip };
        internal static readonly int[] Combat = { 100, 125, 150, 200, 300 };

        internal static int Valid(int[] steps, int percent) => Array.IndexOf(steps, percent) >= 0 ? percent : 100;
        internal static string Label(int percent) => percent == Skip ? "생략" :
            (percent * .01f).ToString("0.##", CultureInfo.InvariantCulture) + "배";
    }

    // 원래 궤적과 효과음 시점을 함께 따라간다. 강조할 구간에 시간을 더 쓰되 전체 재생 시간은 유지한다.
    internal struct TransitionClock
    {
        readonly float rate, length, weight;
        readonly (float from, float to, float strength)[] cues;
        float elapsed, source;

        internal TransitionClock(float speed, float duration, params (float from, float to, float strength)[] focus)
        {
            rate = speed;
            length = duration;
            cues = focus;
            elapsed = source = 0;
            weight = Weight(duration, focus);
        }

        static float Weight(float t, (float from, float to, float strength)[] cues)
        {
            float w = t;
            foreach (var (a, b, strength) in cues)
            {
                if (b <= a || t <= a) continue;
                float u = Mathf.Min(1, (t - a) / (b - a));
                w += strength * (b - a) * u * u * (3 - 2 * u);
            }
            return w;
        }

        // 원본 시간의 증가분을 반환한다. 복사한 시계도 같은 지점부터 이어 간다.
        internal float Step(float dt)
        {
            if (rate <= 1 || dt <= 0) return dt;
            if (source >= length) return dt * rate;
            elapsed += dt;
            float previous = source;
            float next = elapsed * rate;
            if (next < length)
            {
                float target = next / length * weight;
                float lo = 0, hi = length;
                for (int i = 0; i < 19; i++)
                {
                    float mid = (lo + hi) * .5f;
                    if (Weight(mid, cues) < target) lo = mid;
                    else hi = mid;
                }
                next = (lo + hi) * .5f;
            }
            source = Mathf.Max(previous, next);
            return source - previous;
        }
    }
}
